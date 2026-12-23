#if ARK_ONLINE
using System;
using System.IO;
using System.IO.Compression;
using System.Threading;

namespace ONI_ARK
{
    internal static class OfflineImport
    {
        internal static string Url(bool full)=>
            "https://github.com/0d129/ONI_ARK/archive/"+ArkCache.Revision(!full)+".zip";

        // Only look for our two published archives and the equivalent short
        // names. Do not open unrelated ZIPs or use the archive's own index.
        internal static string Find(bool full,string downloads,string desktop)
        {
            string newest=null;
            System.DateTime stamp=System.DateTime.MinValue;
            foreach(bool large in full?new[]{true}:new[]{false,true})
            {
                foreach(string dir in new[]{downloads,desktop})
                {
                    if(string.IsNullOrEmpty(dir))continue;
                    foreach(string suffix in new[]{ArkCache.Revision(!large),large?"full":"starter"})
                    {
                        string file=Path.Combine(dir,"ONI_ARK-"+suffix+".zip");
                        if(!File.Exists(file))continue;
                        System.DateTime time;
                        try {time=File.GetLastWriteTimeUtc(file);}
                        catch(UnauthorizedAccessException){continue;}
                        catch(IOException){continue;}
                        if(newest==null || time>stamp){newest=file;stamp=time;}
                    }
                }
                if(newest!=null)break;
            }
            return newest;
        }

        // Use the same pinned names, digests and cache paths as the network loader.
        // Archive paths are never used as filesystem paths, even for nested ZIPs.
        internal static void Run(ArkCache plan,string archive,CancellationToken stop=default)
        {
            stop.ThrowIfCancellationRequested();
            Interlocked.Exchange(ref plan.Bytes,0);
            Interlocked.Exchange(ref plan.Finished,0);
            if(plan.Missing.Count==0)return;
            var buffer=new byte[65536];
            using(var file=File.OpenRead(archive))
            using(var zip=new ZipArchive(file,ZipArchiveMode.Read))
            {
                string prefix="";
                foreach(bool starter in new[]{true,false})
                {
                    string candidate="ONI_ARK-"+ArkCache.Revision(starter)+"/bundles/";
                    if(zip.GetEntry(candidate+"landship.zip")!=null){prefix=candidate;break;}
                }
                foreach(var bundle in plan.Missing)
                {
                    stop.ThrowIfCancellationRequested();
                    if(!bundle.Good(bundle.FileName))
                        CopyVerified(zip,prefix,bundle,buffer,stop);
                    // Report only verified bytes, including work kept after a retry.
                    Interlocked.Add(ref plan.Bytes,bundle.Size);
                    Interlocked.Increment(ref plan.Finished);
                }
            }
        }

        static void CopyVerified(ZipArchive zip,string prefix,ArkCache.Bundle bundle,byte[] buffer,CancellationToken stop)
        {
            string name=bundle.Name+".zip";
            var entry=zip.GetEntry(prefix+name);
            if(entry==null || entry.FullName!=prefix+name)
                throw new InvalidDataException("离线包缺少 "+name+"，请检查下载范围。");
            if(entry.Length!=bundle.Size)
                throw new InvalidDataException("资源大小不符："+name);

            string target=bundle.FileName;
            string temp=target+"."+Guid.NewGuid().ToString("N")+".part";
            try
            {
                using(var input=entry.Open())
                using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                {
                    int remaining=bundle.Size;
                    while(remaining>0)
                    {
                        stop.ThrowIfCancellationRequested();
                        int n=input.Read(buffer,0,Math.Min(buffer.Length,remaining));
                        if(n==0)throw new InvalidDataException("资源不完整："+name);
                        output.Write(buffer,0,n);
                        remaining-=n;
                    }
                    if(input.ReadByte()!=-1)throw new InvalidDataException("资源过长："+name);
                }
                if(!bundle.Good(temp))throw new InvalidDataException("资源校验失败："+name);
                stop.ThrowIfCancellationRequested();
                if(!File.Exists(target))File.Move(temp,target);
                else if(!bundle.Good(target))File.Replace(temp,target,null);
            }
            finally {if(File.Exists(temp))File.Delete(temp);}
        }
    }
}
#endif
