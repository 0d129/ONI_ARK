#if ARK_ONLINE
using System;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using HarmonyLib;
using UnityEngine;

namespace ONI_ARK
{
    // A network miss must not leave half a roster or trigger an automatic save load.
    public sealed class WorkshopLoader : KMod.UserMod2
    {
        internal static volatile ArkCache Cache;
        static Task transfer;
        static bool notified, progressShown;
        static string folder;
        static ConfirmDialogScreen dialog;
        static LocText progress;
        static float last;

        public override void OnLoad(Harmony h)
        {
            folder=Path.Combine(Application.persistentDataPath,"ONI_ARK","cache");
            try
            {
                Cache=Open();
                if(Cache.Missing.Count==0)
                {
                    Debug.Log("[ONI_ARK] Verified cached data: "+Cache.Active.Count+" packs");
                    base.OnLoad(h);
                    return;
                }
                Begin();
            }
            catch(Exception e){transfer=Task.FromException(e);}
            h.Patch(AccessTools.Method(typeof(MainMenu),"Update"),
                postfix:new HarmonyMethod(typeof(WorkshopLoader),nameof(Notify)));
        }

        static ArkCache Open()=>new ArkCache(typeof(WorkshopLoader).Assembly.GetManifestResourceStream("ONI_ARK.index"),folder);
        static void Begin()
        {
            notified=false;
            progressShown=false;
            transfer=Task.Run(async ()=>{
                var cache=Open();
                Cache=cache;
                using(var client=new HttpClient())await cache.Download(client).ConfigureAwait(false);
            });
        }

        static string Status()
        {
            var c=Cache;
            return c==null?"正在检查本地资源…":
                "正在从 GitHub 下载罗德岛资源。请等待校验完成后重启游戏。\n"+
                $"{Volatile.Read(ref c.Finished)} / {c.Missing.Count} 包　{Interlocked.Read(ref c.Bytes)/1048576.0:F1} / {c.Total/1048576.0:F1} MiB\n"+
                "收起后会继续下载。本次启动尚未加载模组，请勿打开相关存档。";
        }

        static void Notify(MainMenu __instance)
        {
            if(notified || transfer==null || Time.unscaledTime<last || !__instance.gameObject.activeInHierarchy)return;
            last=Time.unscaledTime+.4f;
            if(ScreenPrefabs.Instance==null || ScreenPrefabs.Instance.ConfirmDialogScreen==null)return;
            ConfirmDialogScreen Show()=>Util.KInstantiateUI<ConfirmDialogScreen>(
                ScreenPrefabs.Instance.ConfirmDialogScreen.gameObject,__instance.gameObject,true);
            if(!transfer.IsCompleted)
            {
                if(!progressShown)
                {
                    progressShown=true;
                    dialog=Show();
                    dialog.PopupConfirmDialog(Status(),()=>{},null,null,null,"罗德岛 · 首次下载","收起");
                    progress=AccessTools.Field(typeof(ConfirmDialogScreen),"popupMessage")?.GetValue(dialog) as LocText;
                }
                else if(progress!=null)progress.text=Status();
                return;
            }
            notified=true;
            if(dialog!=null && dialog.gameObject.activeInHierarchy)dialog.Deactivate();
            if(transfer.IsFaulted || transfer.IsCanceled)
            {
                Debug.LogWarning("[ONI_ARK] cache: "+transfer.Exception?.GetBaseException());
                Show().PopupConfirmDialog("资源下载或校验失败。请检查 GitHub 连接和磁盘空间。已验证的包会保留，重试只补齐缺少的资源。\n本次启动未加载模组，请勿打开相关存档。",
                    Begin,()=>{},null,null,"罗德岛 · 资源未就绪","重试","稍后");
            }
            else Show().PopupConfirmDialog("资源已下载并通过校验。重启后即可创建「罗德岛 · 横越荒原」测试档。\n以后已有资源可离线使用。",
                ()=>App.instance.Restart(),()=>{},null,null,"罗德岛 · 资源就绪","重启游戏","稍后");
        }
        internal static Stream Data(int skin,string name)
        {
            if(!Cache.Active.TryGetValue(skin,out var b))return null;
            var bytes=b.Read(name);
            return bytes==null?null:new MemoryStream(bytes,false);
        }
    }

    // Same window and API as KMod.Mod.LoadAnimation, after KAnimGroupFile init.
    [HarmonyPatch(typeof(KMod.Manager),nameof(KMod.Manager.Load))]
    internal static class WorkshopAnimations
    {
        static void Prefix(KMod.Content __0)
        {
            if((__0&KMod.Content.Animation)==0)return;
            int count=0;
            foreach(var b in WorkshopLoader.Cache.Active.Values)
            {
                if(b.Skin==0)continue;
                var data=new KAnimFile.Mod{build=b.Read("build.bytes"),anim=b.Read("anim.bytes")};
                var tex=new Texture2D(2,2,TextureFormat.RGBA32,true);
                if(!ImageConversion.LoadImage(tex,b.Read("atlas.png"),false))throw new InvalidDataException(b.Name);
                data.textures.Add(tex);
                if(!data.IsValid()||ModUtil.AddKAnimMod(b.Name+"_kanim",data)==null)throw new InvalidDataException(b.Name);
                count++;
            }
            Debug.Log("[ONI_ARK] Registered "+count+" downloaded KAnim sets");
        }
    }
}
#endif
