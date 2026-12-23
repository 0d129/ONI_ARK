"""Build and verify the two ONI_ARK offline downloads with Python 3.11+."""

import argparse
import hashlib
import re
from dataclasses import dataclass
from pathlib import Path
from tempfile import TemporaryDirectory
from zipfile import ZIP_STORED, ZipFile, ZipInfo


@dataclass(frozen=True)
class Bundle:
    name: str
    starter: bool
    size: int
    digest: str

    def check(self, data: bytes):
        if len(data) != self.size or hashlib.sha256(data).hexdigest() != self.digest:
            raise ValueError(f"Manifest size or SHA-256 mismatch for {self.name}")


def catalog(project: Path) -> list[Bundle]:
    manifest = project / "ONI_ARK/Manifests/index.tsv"
    entries = []
    names, skins = set(), set()
    for line in manifest.read_text(encoding="utf-8-sig").splitlines():
        name, skin, flag, size, digest = line.split("\t")
        if not (re.fullmatch(r"landship|char_[0-9A-Za-z_]+", name)
                and name.lower() not in names and int(skin) not in skins
                and (int(skin) == 0) == (name == "landship")
                and flag in {"0", "1"} and 0 < int(size) < 24 * 1024**2
                and re.fullmatch(r"[0-9a-f]{64}", digest)):
            raise ValueError(f"Invalid or duplicate entry {name}")
        entries.append(Bundle(name + ".zip", flag == "1", int(size), digest))
        names.add(name.lower())
        skins.add(int(skin))
    if len(entries) != 439 or sum(b.starter for b in entries) != 15:
        raise ValueError("Expected 439 bundles including 15 starter bundles")
    if not any(b.name == "landship.zip" and b.starter for b in entries):
        raise ValueError("Missing starter scenery")
    return entries


def pack(path: Path, source: Path, bundles: list[Bundle]) -> str:
    with ZipFile(path, "x", compression=ZIP_STORED) as archive:
        for b in bundles:
            with (source / b.name).open("rb") as stream:
                data = stream.read(b.size + 1)
            b.check(data)
            # Explicit metadata keeps output independent of host and local mtimes.
            info = ZipInfo(b.name, (1980, 1, 1, 0, 0, 0))
            info.create_system = 3
            info.external_attr = 0o100644 << 16
            archive.writestr(info, data, compress_type=ZIP_STORED)
    with ZipFile(path) as archive:
        if archive.namelist() != [b.name for b in bundles]:
            raise ValueError(f"Unexpected archive entries in {path.name}")
        for b, info in zip(bundles, archive.infolist(), strict=True):
            if info.compress_type != ZIP_STORED or info.file_size != b.size:
                raise ValueError(f"Incorrect ZIP metadata for {b.name}")
            b.check(archive.read(info))
    with path.open("rb") as stream:
        digest = hashlib.file_digest(stream, "sha256").hexdigest()
    print(path.name, len(bundles), "bundles,", path.stat().st_size, "bytes,", digest, flush=True)
    return f"{digest}  {path.name}\n"


def build(project: Path, source: Path, output: Path):
    entries = catalog(project)
    if output.exists():
        raise FileExistsError(f"Use a fresh output directory: {output}")
    output.parent.mkdir(parents=True, exist_ok=True)
    with TemporaryDirectory(dir=output.parent) as temporary:
        stage = Path(temporary) / "packages"
        stage.mkdir()
        sums = pack(stage / "ONI_ARK-starter.zip", source, [b for b in entries if b.starter])
        sums += pack(stage / "ONI_ARK-full.zip", source, entries)
        (stage / "SHA256SUMS.txt").write_text(sums, encoding="ascii", newline="\n")
        stage.rename(output)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("bundles", type=Path, help="Directory of individual operator and scenery ZIPs")
    parser.add_argument("output", type=Path, help="New release directory")
    parser.add_argument("--project", type=Path, default=Path(__file__).resolve().parents[1],
                        help="Project root containing ONI_ARK/Manifests/index.tsv")
    args = parser.parse_args()
    build(args.project, args.bundles, args.output)
