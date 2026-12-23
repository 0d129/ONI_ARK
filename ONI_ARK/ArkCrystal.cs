using System;
using System.IO;
using HarmonyLib;
using UnityEngine;

namespace ONI_ARK
{
    // Own look of originium: the rock face of a vein, and the loose ore with
    // its icon. See tools/originium_art.cjs. A missing file leaves stock art.
    internal static class ArkCrystal
    {
        const string Ore="ark_originium_kanim";
        static bool registered;
        static byte[] Bytes(string name)
        {
            using(var input=typeof(ArkCrystal).Assembly.GetManifestResourceStream("ONI_ARK.originium."+name))
            {
                if(input==null)throw new FileNotFoundException(name);
                using(var copy=new MemoryStream()){input.CopyTo(copy);return copy.ToArray();}
            }
        }
        static Texture2D Texture(string name,bool tiled)
        {
            var tex=new Texture2D(2,2,TextureFormat.RGBA32,true){name="Ark "+name};
            if(!ImageConversion.LoadImage(tex,Bytes(name),false))throw new InvalidDataException(name);
            tex.wrapMode=tiled?TextureWrapMode.Repeat:TextureWrapMode.Clamp;
            tex.filterMode=FilterMode.Trilinear;
            return tex;
        }
        internal static void Dress(Substance s)
        {
            if(ReferenceEquals(s.material,null))return;
            try
            {
                var face=new Material(s.material){name="Ark originium"};
                face.SetTexture("_MainTex",Texture("rock.jpg",true));
                face.SetTexture("_ShineMask",Texture("shine.jpg",true));
                face.SetColor("_ShineColour",new Color(1f,.72f,.42f,.45f));
                face.SetColor("_ColourTint",new Color(1.2f,1.16f,1.1f));
                s.material=face;
                if(Assets.TryGetAnim(Ore,out var anim)&&anim!=null)
                {
                    s.anim=anim;
                    AccessTools.Field(typeof(Substance),"anims")?.SetValue(s,new[]{anim});
                }
                else Debug.LogWarning("[ONI_ARK] Originium ore animation is missing");
            }
            catch(Exception e){Debug.LogWarning("[ONI_ARK] Originium art "+e);}
        }
        // The same window as KMod.Mod.LoadAnimation: after the group file is
        // ready, before the game builds its animation table.
        [HarmonyPatch(typeof(KMod.Manager),nameof(KMod.Manager.Load))]
        static class Register
        {
            static void Prefix(KMod.Content __0)
            {
                if(registered||(__0&KMod.Content.Animation)==0)return;
                registered=true;
                try
                {
                    var data=new KAnimFile.Mod{build=Bytes("ore_build.bytes"),anim=Bytes("ore_anim.bytes")};
                    data.textures.Add(Texture("ore.png",false));
                    if(!data.IsValid()||ModUtil.AddKAnimMod(Ore,data)==null)throw new InvalidDataException(Ore);
                }
                catch(Exception e){Debug.LogWarning("[ONI_ARK] Originium ore "+e);}
            }
        }
    }
}
