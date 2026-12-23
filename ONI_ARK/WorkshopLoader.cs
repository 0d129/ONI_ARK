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
        // Only the roster validated before KAnim registration can be used in
        // this session. A menu download must never replace that live catalog.
        internal static ArkCache Cache;
        static bool loaded, offerChoice, minimized;
        static string folder,downloads,desktop;
        static KMod.Mod owner;
        static ConfirmDialogScreen dialog;
        static LocText progress;
        static float last;
        static Transfer current;
        static bool? selection;

        sealed class Transfer
        {
            internal volatile ArkCache Plan;
            internal readonly CancellationTokenSource Stop=new CancellationTokenSource();
            internal volatile bool Importing;
            internal bool OfflineOnly;
            internal Task Work;
        }

        public override void OnLoad(Harmony h)
        {
            owner=mod;
            string home=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            downloads=string.IsNullOrEmpty(home)?null:Path.Combine(home,"Downloads");
            desktop=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            folder=Path.Combine(Application.persistentDataPath,"ONI_ARK","cache");
            // These two entries are needed even when the actual mod is not
            // ready to load, and also when a player returns with a warm cache.
            h.Patch(AccessTools.Method(typeof(MainMenu),nameof(MainMenu.ScreenUpdate)),
                postfix:new HarmonyMethod(typeof(WorkshopLoader),nameof(Notify)));
            h.Patch(AccessTools.Method(typeof(ModsScreen),"BuildDisplay"),
                postfix:new HarmonyMethod(typeof(WorkshopLoader),nameof(AddOptions)));
            try {Cache=Open();}
            catch(Exception e)
            {
                current=new Transfer{Work=Task.FromException(e)};
                return;
            }
            selection=Cache.Choice;
            offerChoice=!selection.HasValue;
            if(Cache.Missing.Count==0)
            {
                Debug.Log("[ONI_ARK] Verified cached data: "+Cache.Active.Count+" packs");
                base.OnLoad(h);
                loaded=true;
            }
            else if(!offerChoice)Begin(Cache);
        }

        static ArkCache Open(CancellationToken stop=default)=>new ArkCache(typeof(WorkshopLoader).Assembly.GetManifestResourceStream("ONI_ARK.index"),folder,stop);
        static ConfirmDialogScreen Show(GameObject parent)=>Util.KInstantiateUI<ConfirmDialogScreen>(
            ScreenPrefabs.Instance.ConfirmDialogScreen.gameObject,parent,true);

        static void AddOptions(ModsScreen __instance,Transform ___entryParent)
        {
            if(owner==null || ___entryParent==null)return;
            // Old rows are destroyed at frame end, the newest one is last.
            for(int i=___entryParent.childCount-1;i>=0;i--)
            {
                var row=___entryParent.GetChild(i);
                if(row.name!=owner.title)continue;
                var manage=row.GetComponent<HierarchyReferences>()?.GetReference<KButton>("ManageButton");
                if(manage==null || manage.transform.parent.Find("ArkPackOptions")!=null)return;
                var opt=Util.KInstantiateUI<KButton>(manage.gameObject,manage.transform.parent.gameObject,false);
                opt.name="ArkPackOptions";
                opt.ClearOnClick();
                opt.isInteractable=true;
                opt.GetComponentInChildren<LocText>(true).text="资源包";
                opt.GetComponent<ToolTip>()?.SetSimpleTooltip("选择安装范围、导入离线包或查看进度。");
                opt.onClick+=()=>{
                    var parent=__instance.gameObject;
                    if(current==null)Manage(parent);
                    else {minimized=false;UpdateTransfer(parent);}
                };
                opt.gameObject.SetActive(true);
                return;
            }
        }

        enum Source { Auto, Online, Offline }

        static void Manage(GameObject parent)
        {
            offerChoice=false;
            Show(parent).PopupConfirmDialog(
                "自动安装会先检查本地 ZIP，再从 GitHub 补齐缺少的资源。\n"+
                "也可以自行下载 ZIP，选择「离线导入」全程不联网。\n"+
                "切换范围会保留已校验的文件，按提示重启后生效。",
                ()=>Choose(parent),()=>{},"离线导入",()=>Choose(parent,true),
                "罗德岛 · 资源包","选择安装","返回");
        }

        static void Choose(GameObject parent,bool offline=false)
        {
            offerChoice=false;
            string state=selection.HasValue?"当前："+(selection.Value?"完整安装":"标准安装")+"。":"";
            var c=Cache;
            string details=c==null?"标准安装约 49 MB，完整安装共约 1.19 GB。\n":
                $"标准安装（推荐）　约 {c.StarterSize/1e6:F0} MB，包含新档所需资源。\n"+
                $"完整安装　共约 {c.FullSize/1e9:F2} GB，{c.OperatorCount} 名干员全部可招募，也适合旧档。\n";
            void Pick(bool full)
            {
                if(offline)Manual(parent,full);
                else Select(parent,full);
            }
            Show(parent).PopupConfirmDialog("欢迎登舰，博士。\n"+details+
                "标准安装可招募 12 人。完整安装开放全部干员，占用更多内存。\n"+
                (selection==true?"存档里有 12 人以外的干员时，请保持完整安装。\n":"")+
                (offline?"选择范围后可获取 ZIP 链接或直接导入。\n":
                    "优先导入下载目录或桌面上的离线包，缺包时从 GitHub 下载。\n")+
                (c!=null && c.ExtraCount>0?"标准安装也会保留手动指定的干员。\n":"")+
                state+(loaded?"更改范围后重启生效。":"安装并重启前请勿打开相关存档。"),
                ()=>Pick(false),()=>{},"完整安装",()=>Pick(true),
                offline?"罗德岛 · 离线导入":"罗德岛 · 资源部署","标准安装","稍后");
        }

        static void Manual(GameObject parent,bool full,bool notFound=false)
        {
            bool large=full || (Cache!=null && Cache.ExtraCount>0);
            string name=large?"ONI_ARK-full.zip":"ONI_ARK-starter.zip";
            void Import()
            {
                if(OfflineImport.Find(large,downloads,desktop)==null)Manual(parent,full,true);
                else Select(parent,full,Source.Offline);
            }
            void Browser()
            {
                Application.OpenURL(OfflineImport.Url(large));
                Manual(parent,full);
            }
            Show(parent).PopupConfirmDialog(
                (notFound?"未找到对应的 ZIP。请检查文件名和位置。\n":"")+
                (large?"完整离线包（约 1.19 GB）":"标准离线包（约 49 MB）")+
                "可从 GitHub 下载，或从另一台电脑复制。\n"+
                "将 ZIP 放在系统默认下载目录或桌面，无需解压。\n"+
                "保留原名，或改名为 "+name+"。\n下载完成后点「一键导入」。",
                Import,()=>Manage(parent),"浏览器下载",Browser,
                "罗德岛 · "+(full?"完整安装":"标准安装"),"一键导入","返回");
        }

        static void Select(GameObject parent,bool full,Source source=Source.Auto)
        {
            if(!full)current?.Stop.Cancel();
            try {ArkCache.Select(folder,full);}
            catch(Exception e)
            {
                Debug.LogWarning("[ONI_ARK] preference: "+e.Message);
                Show(parent).PopupConfirmDialog("无法保存选择。请检查缓存目录的写入权限与磁盘空间。",
                    ()=>Select(parent,full,source),()=>{},null,null,"罗德岛 · 选择未保存","重试","稍后");
                return;
            }
            selection=full;
            if(current==null && loaded && Cache.Full==full)return;
            Begin(null,source);
            UpdateTransfer(parent);
        }

        static void Begin(ArkCache plan=null,Source source=Source.Auto)
        {
            var previous=current;
            previous?.Stop.Cancel();
            minimized=false;
            var job=current=new Transfer{Plan=plan,OfflineOnly=source==Source.Offline};
            job.Work=Task.Run(async ()=>{
                // Switching to the starter pack waits for all three workers to
                // close their .part files before the new scan starts.
                if(previous!=null)
                {
                    try {await previous.Work.ConfigureAwait(false);}
                    catch(Exception) when(previous.Stop.IsCancellationRequested){}
                    finally {previous.Stop.Dispose();}
                }
                job.Plan=plan??Open(job.Stop.Token);
                if(job.Plan.Missing.Count==0)return;
                if(source!=Source.Online)
                {
                    string archive=OfflineImport.Find(job.Plan.Missing.Exists(b=>!b.Starter),downloads,desktop);
                    if(archive!=null || source==Source.Offline)
                    {
                        job.Importing=true;
                        if(archive==null)throw new FileNotFoundException("找不到离线包");
                        OfflineImport.Run(job.Plan,archive,job.Stop.Token);
                        return;
                    }
                }
                using(var client=new HttpClient())
                    await job.Plan.Download(client,job.Stop.Token).ConfigureAwait(false);
            });
        }

        static string Status()
        {
            var c=current.Plan;
            return (c==null?"正在校验本地资源…":
                (current.Importing?"正在导入并校验本地 ZIP。\n":"正在从 GitHub 下载缺少的资源。\n")+
                $"{Volatile.Read(ref c.Finished)} / {c.Missing.Count} 包　{Interlocked.Read(ref c.Bytes)/1e6:F1} / {c.Total/1e6:F1} MB")+
                "\n收起后会继续安装，可在模组列表点「资源包」查看进度。"+
                (loaded?"":"\n本次启动尚未加载模组，请勿打开相关存档。");
        }

        static void Notify(MainMenu __instance,bool __0)
        {
            if((!offerChoice && current==null) || Time.unscaledTime<last ||
                !__instance.gameObject.activeInHierarchy || ScreenPrefabs.Instance==null ||
                ScreenPrefabs.Instance.ConfirmDialogScreen==null)return;
            last=Time.unscaledTime+.3f;
            // Wait for language / restart dialogs. An open progress window
            // still needs refreshes while it is the topmost modal.
            if(!__0 && dialog==null)return;
            if(offerChoice)Choose(__instance.gameObject);
            else UpdateTransfer(__instance.gameObject);
        }

        static void UpdateTransfer(GameObject parent)
        {
            if(!current.Work.IsCompleted)
            {
                if(minimized)return;
                if(dialog==null)
                {
                    dialog=Show(parent);
                    void Close(){dialog=null;progress=null;minimized=true;}
                    bool downgrade=selection==true;
                    var fallback=current.OfflineOnly?Source.Offline:Source.Auto;
                    dialog.onDeactivateCB=Close;
                    dialog.PopupConfirmDialog(Status(),Close,null,downgrade?"改用标准包":null,
                        downgrade?(System.Action)(()=>{Close();Select(parent,false,fallback);}):null,
                        "罗德岛 · 正在安装","收起");
                    progress=AccessTools.Field(typeof(ConfirmDialogScreen),"popupMessage")?.GetValue(dialog) as LocText;
                }
                else if(progress!=null)progress.text=Status();
                return;
            }
            var done=current;
            current=null;
            done.Stop.Dispose();
            if(dialog!=null && dialog.gameObject.activeInHierarchy)dialog.Deactivate();
            dialog=null;
            progress=null;
            if(done.Work.IsFaulted || done.Work.IsCanceled)
            {
                Debug.LogWarning("[ONI_ARK] cache: "+done.Work.Exception?.GetBaseException());
                bool full=selection==true;
                string tip=done.Importing?
                    "离线包未通过校验或无法读取。请检查文件是否完整、版本是否匹配及磁盘空间。":
                    "下载或校验失败。请检查磁盘空间和 GitHub 连接，或用浏览器下载 ZIP 离线导入。";
                Show(parent).PopupConfirmDialog(tip+"\n已验证的资源会保留。"+
                    (loaded?"当前已加载的干员仍可使用。":"请在安装并重启后再读档。"),
                    ()=>{if(selection.HasValue)Select(parent,full,Source.Online);else Choose(parent);},
                    ()=>{},"离线导入",()=>Manual(parent,full),"罗德岛 · 资源未就绪",done.Importing?"在线重试":"重试","稍后");
            }
            else if(!loaded || Cache.Full!=done.Plan.Full)
                Show(parent).PopupConfirmDialog("资源已通过校验。请重启游戏以加载"+(done.Plan.Full?"完整资源":"标准资源")+"。\n已有资源可离线使用。",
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
