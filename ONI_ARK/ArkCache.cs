#if ARK_ONLINE
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Linq;
using System.Text.RegularExpressions;

namespace ONI_ARK
{
    // A compiled-in digest and byte count pin every archive. No DLLs, paths or URLs
    // come from the network. Only known data members are opened, never extracted.
    internal sealed class ArkCache
    {
        // Individual downloads and the two GitHub source archives must agree.
        internal static string Revision(bool starter)=>starter?
            "3a4593d880f6474dc60b2610f17a94a7d8bea265":"5785b90b77914cf1b0de8b04c587bf33ad636b31";

        internal sealed class Bundle
        {
            internal string Name, Hash, FileName;
            internal int Size, Skin;
            internal bool Starter;
            internal string Url => "https://raw.githubusercontent.com/0d129/ONI_ARK/" +
                Revision(Starter) + "/bundles/" + Name + ".zip";
            internal bool Good(string path)
            {
                if(!File.Exists(path) || new FileInfo(path).Length!=Size)return false;
                using(var stream=File.OpenRead(path))
                using(var sha=SHA256.Create())
                    return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","").ToLowerInvariant()==Hash;
            }
            internal byte[] Read(string member)
            {
                using(var stream=File.OpenRead(FileName))
                using(var zip=new ZipArchive(stream,ZipArchiveMode.Read))
                {
                    var item=zip.GetEntry(member);
                    if(item==null && member=="legs.bin")return null;
                    if(item==null || item.Length<=0 || item.Length>32*1024*1024)
                        throw new InvalidDataException(Name+"/"+member);
                    using(var r=new BinaryReader(item.Open()))
                    {
                        var bytes=r.ReadBytes((int)item.Length);
                        if(bytes.Length!=item.Length)throw new EndOfStreamException(Name);
                        return bytes;
                    }
                }
            }
        }
        internal readonly Dictionary<int,Bundle> Active=new Dictionary<int,Bundle>();
        internal readonly HashSet<string> Animations=new HashSet<string>(StringComparer.Ordinal);
        internal readonly List<Bundle> Missing=new List<Bundle>();
        internal int Finished;
        internal long Bytes;
        internal readonly long Total, StarterSize, FullSize;
        internal readonly int OperatorCount, ExtraCount;
        internal readonly bool? Choice;
        internal bool Full => Choice==true;
        const string Preference="download-mode.txt";

        // Keep the legacy list intact. An explicit UI selection supersedes its
        // wildcard, but named additions remain available for old saves.
        internal static void Select(string folder,bool full)
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder,Preference),full?"all":"starter");
        }

        internal ArkCache(Stream index,string folder,CancellationToken stop=default)
        {
            Directory.CreateDirectory(folder);
            string requests=Path.Combine(folder,"operators.txt");
            var extra=new HashSet<string>(File.Exists(requests)?File.ReadAllLines(requests):Array.Empty<string>(),StringComparer.OrdinalIgnoreCase);
            var pref=Path.Combine(folder,Preference);
            if(File.Exists(pref))
            {
                var mode=File.ReadAllText(pref).Trim();
                if(mode=="all")Choice=true;
                if(mode=="starter")Choice=false;
            }
            else if(extra.Contains("all"))Choice=true;
            using(var r=new StreamReader(index))
            {
                string line;
                while((line=r.ReadLine())!=null)
                {
                    stop.ThrowIfCancellationRequested();
                    var f=line.Split('\t');
                    if(f.Length!=5 || !Regex.IsMatch(f[0],@"^(landship|char_[0-9A-Za-z_]+)$") ||
                        !Regex.IsMatch(f[4],@"^[0-9a-f]{64}$"))throw new InvalidDataException("catalog");
                    var b=new Bundle{Name=f[0],Skin=int.Parse(f[1]),Starter=f[2]=="1",Size=int.Parse(f[3]),Hash=f[4],
                        FileName=Path.Combine(folder,f[4]+".zip")};
                    if(b.Size<=0 || b.Size>=24*1024*1024)throw new InvalidDataException(b.Name);
                    FullSize+=b.Size;
                    if(b.Skin!=0)OperatorCount++;
                    if(b.Starter)StarterSize+=b.Size;
                    else if(extra.Contains(b.Name) || extra.Contains(f[1]))ExtraCount++;
                    else if(!Full)continue;
                    Active.Add(b.Skin,b);
                    if(b.Skin!=0)Animations.Add(b.Name+"_kanim");
                    if(!b.Good(b.FileName)){Missing.Add(b);Total+=b.Size;}
                }
            }
            if(!Active.ContainsKey(0)||!Active.ContainsKey(1150)||Animations.Count<14)throw new InvalidDataException("starter catalog");
            // Finish essentials first in case the player downgrades mid-transfer.
            if(Full)Missing.Sort((a,b)=>b.Starter.CompareTo(a.Starter));
        }
        internal async Task Download(HttpClient client,CancellationToken stop=default)
        {
            int next=-1;
            async Task Worker()
            {
                int i;
                while((i=Interlocked.Increment(ref next))<Missing.Count)
                {
                    stop.ThrowIfCancellationRequested();
                    var b=Missing[i];
                    if(!b.Good(b.FileName))
                    {
                        for(int attempt=0;;attempt++)
                        {
                            try {await Fetch(client,b,stop).ConfigureAwait(false);break;}
                            catch(Exception e)
                            {
                                stop.ThrowIfCancellationRequested();
                                if(attempt>=2)throw new IOException(b.Name+": "+e.Message,e);
                                await Task.Delay(1200*(attempt+1),stop).ConfigureAwait(false);
                            }
                        }
                    }
                    Interlocked.Increment(ref Finished);
                }
            }
            await Task.WhenAll(Enumerable.Range(0,3).Select(_=>Worker())).ConfigureAwait(false);
        }
        async Task Fetch(HttpClient client,Bundle b,CancellationToken stop)
        {
            string temp=b.FileName+"."+Guid.NewGuid().ToString("N")+".part";
            int count=0;
            try
            {
                using(var limit=CancellationTokenSource.CreateLinkedTokenSource(stop))
                {
                    limit.CancelAfter(TimeSpan.FromMinutes(3));
                    using(var reply=await client.GetAsync(b.Url,HttpCompletionOption.ResponseHeadersRead,limit.Token).ConfigureAwait(false))
                    {
                        reply.EnsureSuccessStatusCode();
                        using(var input=await reply.Content.ReadAsStreamAsync().ConfigureAwait(false))
                        using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                        {
                            var buf=new byte[65536];
                            int n;
                            while((n=await input.ReadAsync(buf,0,buf.Length,limit.Token).ConfigureAwait(false))>0)
                            {
                                if(n>b.Size-count)throw new InvalidDataException("over size");
                                output.Write(buf,0,n);
                                count+=n;
                                Interlocked.Add(ref Bytes,n);
                            }
                        }
                    }
                }
                if(!b.Good(temp))throw new InvalidDataException("invalid length or SHA256");
                if(File.Exists(b.FileName))
                {
                    if(b.Good(b.FileName))return;
                    File.Delete(b.FileName);
                }
                File.Move(temp,b.FileName);
            }
            catch{Interlocked.Add(ref Bytes,-count);throw;}
            finally{if(File.Exists(temp))File.Delete(temp);}
        }
    }
}
#endif
