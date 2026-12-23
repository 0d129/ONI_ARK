"""Package a Release online build for ONI. No upload or Steam account access."""
from pathlib import Path
from hashlib import sha256
from zipfile import ZipFile, ZIP_DEFLATED
import json, re, sys

ROOT = Path(__file__).resolve().parents[1]
SRC = ROOT / "ONI_ARK"
BIN = SRC / "bin/Online/netstandard2.1"
TITLE = "[测试版] 罗德岛 · 横越荒原 | 明日方舟 × 缺氧"

def require(value, reason):
    if not value:
        raise ValueError(reason)

def build(folder):
    yaml = (SRC / "mod_info.yaml").read_text(encoding="utf-8-sig")
    version = re.search(r"(?m)^version: *(\d+\.\d+\.\d+) *$", yaml).group(1)
    assembly = (BIN / "ONI_ARK.dll").read_bytes()
    require(100000 < len(assembly) < 1024 * 1024, "Expected the small online DLL")
    for key in (b"WorkshopLoader", b"ArkCache", b"OfflineImport", b"AddOptions", b"get_Full", b"EnsureView", b"ArkHold", b"ArkRoute",
                b"ArkPowerSocketConfig", b"ToggleRecall", b"ONI_ARK.roster", b"ONI_ARK.index"):
        require(key in assembly, "Missing feature " + repr(key))
    for key in (b"SeaTrial", b"LabShore", b"SeaLab", b"M42Cycle", b"ArkWindowsExit", b"SeaFilm"):
        require(key not in assembly, "Test-only component " + repr(key))
    for name, rows in (("index", 439), ("roster", 437)):
        raw = (SRC / "Manifests" / (name+".tsv")).read_bytes()
        require(len(raw.splitlines()) == rows and raw in assembly, name+" manifest mismatch")
    require((version+".0").encode() in assembly, "Assembly version mismatch")
    mod = (SRC/"mod.yaml").read_text(encoding="utf-8-sig")
    require('staticID: "testMod-Cuora"' in mod, "Changed save identity")
    mod = re.sub(r"(?m)^title:.*$", "title: "+json.dumps(TITLE,ensure_ascii=False), mod)
    mod = re.sub(r"(?m)^description:.*$", 'description: "首次选标准安装（约 49 MB）或完整安装（约 1.19 GB），标准招募 12 人，完整招募全部干员。可从 GitHub 自动下载，或在「资源包」中导入离线 ZIP。请先备份，安装完成后按提示重启。"', mod)
    files = {"ONI_ARK.dll": assembly, "mod.yaml": mod.encode("utf8"), "mod_info.yaml": yaml.encode("utf8")}
    content = folder/"content"
    require(not folder.exists(), "Use a fresh folder to preserve releases")
    content.mkdir(parents=True)
    archive = folder/"ONI_ARK.zip"
    with ZipFile(archive,"x",compression=ZIP_DEFLATED,compresslevel=9) as z:
        for k, data in files.items():
            (content/k).write_bytes(data)
            z.writestr(k,data)
    with ZipFile(archive) as z:
        require(z.namelist()==list(files) and z.testzip() is None, "ZIP layout or integrity")
        for name,data in files.items():
            require(z.read(name)==data, "ZIP mismatch "+name)
    def write(name, s):
        (folder/name).write_text(s+"\n", encoding="utf8",newline="\n")
    write("title.txt",TITLE)
    write("manifest.json",json.dumps({n:sha256(d).hexdigest() for n,d in files.items()},indent=2))
    print(version,archive.stat().st_size,sha256(archive.read_bytes()).hexdigest().upper())

if __name__ == "__main__":
    if len(sys.argv)!=2:
        sys.exit("Usage: python tools/workshop_online.py NEW_OUTPUT_FOLDER")
    build(Path(sys.argv[1]).resolve())
