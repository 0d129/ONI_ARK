using System;
using System.IO;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace ONI_ARK
{
    // Runtime textures don't reliably inherit import-time mip limits.
    // Keep the same object and normalized UVs across both settings.
    internal static class ArkTextures
    {
        sealed class Entry
        {
            internal Texture2D Texture;
            internal int Width,Height;
            internal TextureFormat Format;
            internal byte[] Top;
            // Trilinear blending otherwise mixes in a mip below screen size.
            internal float Bias;
            internal void Switch(bool low)
            {
                if (low==(Top!=null)) return;
                int w=low?Width/2:Width,h=low?Height/2:Height;
                var tex=Texture;
                byte[] original=tex.GetRawTextureData();
                int cut=Format==TextureFormat.DXT5?BlockMip.Bytes(Width,Height):Width*Height*4;
                if (original.Length!=BlockMip.Total(tex.width,tex.height,Format==TextureFormat.DXT5))
                    throw new InvalidDataException("Unexpected mip chain "+tex.name);
                byte[] next=new byte[low?original.Length-cut:original.Length+cut];
                byte[] rest=low?new byte[cut]:Top;
                if (low)
                {
                    Buffer.BlockCopy(original,0,rest,0,cut);
                    Buffer.BlockCopy(original,cut,next,0,next.Length);
                }
                else
                {
                    Buffer.BlockCopy(rest,0,next,0,cut);
                    Buffer.BlockCopy(original,0,next,cut,original.Length);
                }
                if(next.Length!=BlockMip.Total(w,h,Format==TextureFormat.DXT5))
                    throw new InvalidDataException("Mipmap size "+tex.name);
                int oldWidth=tex.width,oldHeight=tex.height;
                if(!tex.Reinitialize(w,h,Format,true))throw new InvalidOperationException("Resize "+tex.name);
                try
                {
                    tex.LoadRawTextureData(next);
                    tex.Apply(false,false);
                    tex.mipMapBias=Bias;
                    Top=low?rest:null;
                }
                catch
                {
                    tex.Reinitialize(oldWidth,oldHeight,Format,true);
                    tex.LoadRawTextureData(original);
                    tex.Apply(false,false);
                    throw;
                }
            }
        }
        static readonly Dictionary<int,Entry> managed=new Dictionary<int,Entry>();
        static readonly HashSet<string> names=Roster();
        static HashSet<string> Roster()
        {
            var set=new HashSet<string>(StringComparer.Ordinal){Patches.Animation};
            using(var stream=typeof(Patches).Assembly.GetManifestResourceStream("ONI_ARK.roster"))
            using(var reader=new StreamReader(stream))
                while(reader.ReadLine() is string line)
                {
                    string[] fields=line.Split('\t');
                    if(fields.Length>=2)set.Add(fields[1]+"_kanim");
                }
            return set;
        }
        internal static bool Low=>QualitySettings.GetQualityLevel()==1;
        internal static bool BC3=>SystemInfo.SupportsTextureFormat(TextureFormat.DXT5);
        internal static void Register(string name,Texture2D tex,float bias=0)
        {
            if(tex==null)return;
            int id=tex.GetInstanceID();
            if(managed.TryGetValue(id,out var current)&&current.Texture==tex)return;
            try
            {
                int w=tex.width,h=tex.height;
                if(!tex.isReadable||w%8!=0||h%8!=0)
                    throw new InvalidDataException("Unreadable or unaligned "+w+"x"+h);
                if(tex.mipmapCount!=BlockMip.Count(w,h)||tex.format!=TextureFormat.RGBA32)
                {
                    var level=tex.GetPixels32(0);
                    if(!tex.Reinitialize(w,h,TextureFormat.RGBA32,true))throw new InvalidOperationException("Mip allocation");
                    tex.SetPixels32(level);
                }
                tex.Apply(true,false);
                tex.filterMode=FilterMode.Trilinear;
                tex.wrapMode=TextureWrapMode.Clamp;
                if(BC3)
                {
                    tex.Compress(false);
                    tex.Apply(false,false);
                }
                if(tex.mipmapCount!=BlockMip.Count(w,h)||
                  (tex.format!=TextureFormat.DXT5&&tex.format!=TextureFormat.RGBA32))
                    throw new InvalidDataException("Unexpected format "+tex.format+" mips="+tex.mipmapCount);
                tex.mipMapBias=bias;
                var entry=new Entry{Texture=tex,Width=w,Height=h,Format=tex.format,Bias=bias};
                managed[id]=entry;
                entry.Switch(Low);
            }
            catch(Exception e){Debug.LogWarning("[ONI_ARK] texture "+name+" "+e.Message);}
        }
        internal static void Attach(string name,KAnimFile.Mod mod)
        {
            if(mod==null||!names.Contains(name))return;
            foreach(var texture in mod.textures)Register(name,texture);
        }
        internal static void Forget(Texture2D tex)
        {
            if(tex!=null)managed.Remove(tex.GetInstanceID());
        }
        internal static void Sync()
        {
            bool low=Low;
            int count=0,compressed=0,failed=0;
            long bytes=0;
            var dead=new List<int>();
            foreach(var item in managed)
            {
                var e=item.Value;
                if(e.Texture==null){dead.Add(item.Key);continue;}
                try
                {
                    e.Switch(low);
                    count++;
                    if(e.Texture.format==TextureFormat.DXT5)compressed++;
                    bytes+=BlockMip.Total(e.Texture.width,e.Texture.height,e.Texture.format==TextureFormat.DXT5);
                }
                catch(Exception ex)
                {
                    if(++failed==1)Debug.LogWarning("[ONI_ARK] mip change "+ex.Message);
                }
            }
            foreach(int id in dead)managed.Remove(id);
            Debug.Log($"[ONI_ARK] mip low={low} textures={count} BC3={compressed} failed={failed} GPU bytes={bytes}");
        }
    }

    [HarmonyPatch(typeof(ModUtil),nameof(ModUtil.AddKAnimMod))]
    internal static class ArkAtlasLoad
    {
        static void Prefix(string __0,KAnimFile.Mod __1)=>ArkTextures.Attach(__0,__1);
    }

    [HarmonyPatch]
    internal static class ArkQualityChange
    {
        static System.Reflection.MethodBase TargetMethod()=>AccessTools.Method("GraphicsOptionsScreen:ApplySettings");
        static void Postfix()=>ArkTextures.Sync();
    }

    [HarmonyPatch]
    internal static class ArkQualityStartup
    {
        static System.Reflection.MethodBase TargetMethod()=>AccessTools.Method("GraphicsOptionsScreen:SetLowResFromPrefs");
        static void Postfix()=>ArkTextures.Sync();
    }
}