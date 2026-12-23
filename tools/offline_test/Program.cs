using ONI_ARK;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
static void Check(bool b,string reason){if(!b)throw new Exception(reason);}
static void Expect<T>(Action action) where T:Exception {try{action();}catch(T){return;}throw new Exception("Expected "+typeof(T).Name);}
var root=Directory.CreateTempSubdirectory("oni-ark-test-").FullName;
try
{
string P(string name)=>Path.Combine(root,name);
void Clean(string dir)=>Check(!Directory.EnumerateFiles(dir,"*.part").Any(),"leaked temporary file");
string Digest(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
void Add(ZipArchive zip,string key, ReadOnlySpan<byte> data)
{
    using var s=zip.CreateEntry(key,CompressionLevel.NoCompression).Open();
    s.Write(data);
}
byte[] MakeInner(int i,int size=1024)
{
    using var stream=new MemoryStream();
    using(var z=new ZipArchive(stream,ZipArchiveMode.Create,true))
    {
        var data=new byte[size];new Random(i).NextBytes(data);
        Add(z,i==0?"test.png":"atlas.png",data);
    }
    return stream.ToArray();
}
var items=Enumerable.Range(0,16).Select(i=>new {Name=i==0?"landship":"char_"+i.ToString("D3"),Skin=i==0?0:1149+i,Data=MakeInner(i)}).ToArray();
string Catalog(byte[] last=null)=>string.Join("\n",items.Select((b,i)=>{
    var d=(i==14 && last!=null)?last:b.Data;
    return $"{b.Name}\t{b.Skin}\t{(i<15?1:0)}\t{d.Length}\t{Digest(d)}";
}));
void Build(string path,Func<int,string> name=null,Func<int,byte[],byte[]> change=null)
{
    using var z=new ZipArchive(File.Create(path),ZipArchiveMode.Create);
    foreach(var (b,i) in items.Select((b,i)=>(b,i))){
        string key=name?.Invoke(i)??b.Name+".zip";
        if(key!="")Add(z,key,change?.Invoke(i,b.Data)??b.Data);
    }
    Add(z,"../../outside.txt","escaped"u8);
    Add(z,"rogue.dll","non-executable test bytes"u8);
    Add(z,"subdir/landship.zip",items[0].Data);
    Add(z,Path.Combine(root,"escaped-test.txt"),"invalid"u8);
}
ArkCache New(string dir, bool all=false,string index=null){
    ArkCache.Select(dir,all);
    return new ArkCache(new MemoryStream(Encoding.UTF8.GetBytes(index??Catalog())),dir);
}
void Complete(ArkCache a){
    Check(a.Total==a.Bytes && a.Finished==a.Missing.Count,"progress mismatch");
    Check(a.Active.Values.All(b=>b.Good(b.FileName)),"invalid cached archive");
}
string full=P("full.zip");
Build(full);
var p=New(P("app"));
OfflineImport.Run(p,full);Complete(p);
Check(Directory.EnumerateFiles(P("app")).Count()==16,"extra files in cache");
Check(!File.Exists(P("escaped-test.txt")),"unexpected absolute path");
Check(New(P("app")).Missing.Count==0,"offline restart");
Check(New(P("app"),true).Missing.Count==1,"selection filtering");
Console.WriteLine("PASS full-to-starter, known names only, offline restart, progress");
var upgrade=New(P("app"),true);
var preserved=upgrade.Active[1150].FileName;
var time=File.GetLastWriteTimeUtc(preserved);
OfflineImport.Run(upgrade,full);Complete(upgrade);
Check(time==File.GetLastWriteTimeUtc(preserved),"overwrote valid file");
Check(New(P("app"),true).Missing.Count==0,"all restart");
var nothing=New(P("app"),true);
OfflineImport.Run(nothing,P("missing.zip"));Complete(nothing);
Console.WriteLine("PASS delta, preserve valid cache, no work with absent archive");
var encoded=upgrade.Active[1150];
File.WriteAllBytes(encoded.FileName,new byte[encoded.Size]);
var repair=New(P("app"),true);
Check(repair.Missing.Count==1,"corruption not detected");
OfflineImport.Run(repair,full);Complete(repair);Clean(P("app"));
Console.WriteLine("PASS replace one corrupted target");
foreach(string mode in new[]{"missing","traversal","absolute","backslash","wrongsize","badhash","badouter"}){
    string path=P(mode+".zip");
    Build(path,i=>i!=4?null:mode switch {
        "missing"=>"",
        "traversal"=>"../char_004.zip",
        "absolute"=>"/char_004.zip",
        "backslash"=>@"sub\char_004.zip",
        _=>null
    },(i,d)=>i!=4?d:mode switch {"wrongsize"=>d[1..],"badhash"=>new byte[d.Length],_=>d});
    if(mode=="badouter")File.WriteAllBytes(path,"broken"u8.ToArray());
    var plan=New(P(mode));
    Expect<InvalidDataException>(()=>OfflineImport.Run(plan,path));
    var partial=plan.Missing.Take(plan.Finished).ToArray();
    Check(plan.Finished==(mode=="badouter"?0:4) && plan.Bytes==partial.Sum(b=>b.Size),"partial progress");
    Clean(P(mode));
    Check(!File.Exists(plan.Active[1153].FileName),"published invalid");
    OfflineImport.Run(plan,full);Complete(plan);Clean(P(mode));
    Console.WriteLine("PASS reject "+mode+", cleanup, retry");
}
var cancel=New(P("cancel"));
Expect<OperationCanceledException>(()=>OfflineImport.Run(cancel,full,new CancellationToken(true)));
Check(cancel.Bytes==0 && cancel.Finished==0,"pre-cancel progress");
var big=MakeInner(125,21*1024*1024);
string bigPath=P("big.zip");
Build(bigPath,null,(i,d)=>i==14?big:d);
var inflight=New(P("abort"),false,Catalog(big));
using(var stop=new CancellationTokenSource()){
    var task=Task.Run(()=>OfflineImport.Run(inflight,bigPath,stop.Token));
    Check(SpinWait.SpinUntil(()=>Volatile.Read(ref inflight.Finished)>=14 && Directory.EnumerateFiles(P("abort"),"*.part").Any(),3000),"did not observe active part file");
    stop.Cancel();
    Expect<OperationCanceledException>(()=>task.GetAwaiter().GetResult());
}
Clean(P("abort"));
Check(inflight.Finished==14 && New(P("abort"),false,Catalog(big)).Missing.Count==1,"aborted incomplete or discarded completed files");
Console.WriteLine("PASS pre-cancel and mid-copy cancellation with .part cleanup and resume");

string downloads=P("Downloads"),desktop=P("Desktop");
Directory.CreateDirectory(downloads);
Directory.CreateDirectory(desktop);
string Locate(bool large)=>OfflineImport.Find(large,downloads,desktop);
Check(Locate(true)==null && Locate(false)==null,"detected unrelated zip");
string github="ONI_ARK-"+ArkCache.Revision(true);
string fromBrowser=Path.Combine(downloads,github+".zip");
Build(fromBrowser,i=>github+"/bundles/"+items[i].Name+".zip");
Check(Locate(false)==fromBrowser && Locate(true)==null,"wrong archive scope");
var pinned=New(P("pinned"));
OfflineImport.Run(pinned,Locate(false));Complete(pinned);
string portable=Path.Combine(desktop,"ONI_ARK-full.zip");
File.Copy(full,portable);
Check(Locate(true)==portable && Locate(false)==fromBrowser,"wrong user folder precedence");
Check(OfflineImport.Find(false,null,desktop)==portable,"full can supply standard");
Check(OfflineImport.Url(false).EndsWith(ArkCache.Revision(true)+".zip"),"wrong link");
Console.WriteLine("PASS GitHub archive, desktop, Downloads, scope and URL");
if(args.Length>0){
    string actualDir=P("real");
    string index=File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"index.tsv"));
    var basic=New(actualDir,false,index);
    OfflineImport.Run(basic,args[0]);Complete(basic);
    Check(basic.Finished==15 && basic.Bytes==50691155,"unexpected starter");
    Console.WriteLine("PASS real standard ZIP: 15 verified packages");
    if(args.Length>1)
    {
        var all=New(actualDir,true,index);
        Check(all.Missing.Count==424 && all.Total==1145542841,"full delta");
        OfflineImport.Run(all,args[1]);Complete(all);
        var again=New(actualDir,true,index);
        Check(again.Missing.Count==0 && again.Active.Count==439,"offline restart");
        var basicOnly=New(P("subset"),false,index);
        OfflineImport.Run(basicOnly,args[1]);Complete(basicOnly);
        Check(basicOnly.Finished==15,"full to starter");
        Console.WriteLine("PASS real full ZIP: 424 delta, 439 verified, offline restart, standard subset");
    }
}
}
finally
{
    Directory.Delete(root,true);
}
