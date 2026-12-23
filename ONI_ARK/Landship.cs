using System;
using System.Linq;
using System.Collections.Generic;
using HarmonyLib;
using KSerialization;
using UnityEngine;

namespace ONI_ARK
{
    [HarmonyPatch(typeof(HeadquartersConfig),nameof(HeadquartersConfig.DoPostConfigureComplete))]
    internal static class PortControl
    {
        static void Postfix(GameObject __0)=>__0.AddOrGet<Landship>();
    }

    [HarmonyPatch(typeof(ResearchCenterConfig),nameof(ResearchCenterConfig.DoPostConfigureComplete))]
    internal static class ConsoleControl
    {
        static void Postfix(GameObject __0)=>__0.AddOrGet<ArkConsole>();
    }

    public sealed class ArkConsole:KMonoBehaviour
    {
        protected override void OnSpawn()
        {
            base.OnSpawn();
            Subscribe((int)GameHashes.RefreshUserMenu,OnMenu);
        }
        void OnMenu(object data)
        {
            var ship=Landship.Active;
            if(ship!=null && ship.Aboard(Grid.PosToCell(gameObject)))ship.Menu(gameObject);
        }
    }

    [HarmonyPatch(typeof(BuildingDef),nameof(BuildingDef.CanReplace))]
    static class ProtectedReplacement
    {
        static void Postfix(GameObject __0,ref bool __result)
        {
            if(__result && Landship.Locked(__0))__result=false;
        }
    }
    [HarmonyPatch(typeof(Deconstructable),nameof(Deconstructable.QueueDeconstruction),new Type[]{typeof(bool)})]
    static class ProtectedDismantling
    {
        static bool Prefix(Deconstructable __instance)=>!Landship.Locked(__instance.gameObject);
    }
    [HarmonyPatch(typeof(BuildingHP),nameof(BuildingHP.DoDamage))]
    static class ProtectedDamage
    {
        static bool Prefix(BuildingHP __instance)=>!Landship.Locked(__instance.gameObject);
    }

    // Fixed hatches are invincible. A delayed door-close callback can arm
    // the melt check while ONI still reports gas at the new coordinates.
    internal static class ArkHatchGuard
    {
        internal static void Prefix(Door __instance,ref bool ___do_melt_check)
        {
            if(___do_melt_check&&Landship.Active!=null&&Landship.Locked(__instance.gameObject))
                ___do_melt_check=false;
        }
    }

    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed partial class Landship:KMonoBehaviour,ISim200ms
    {
        internal static Landship Active;
        static readonly Tag Frame=new Tag("ONI_ARK_FixedHull");
        static readonly Tag OldKit=new Tag("ONI_ARK_MobileFixture");
        [Serialize] int position=Frontier.Home;
        [Serialize] bool initialized;
        [Serialize] bool assembled;
        [Serialize] bool surfaceCleared;
        [Serialize] int direction;
        [Serialize] float remaining;
        // 1.2 save migration only. Empty these bins once at the original harbour.
        [Serialize] float[] cargo=null;
        [Serialize] float[] energy=null;

        // Road-level cell of the home harbour, the reference for every hull
        // coordinate. The pod used to stand there. Colonies that begin with the
        // pod aboard save the cell, because the pod now travels with the ship.
        [Serialize] int harbour=-1;
        internal bool Carried=>harbour>=0;
        int port,origin,width,world;
        [Serialize] int version;
        [Serialize] bool single;
        ArkPlan shape=new ArkPlan();
        int ceiling=>shape.Classic?17:Frontier.Roof;
        bool stepDue,upgradeDue,inspectHatches,retrofitDue;
        GameObject pendingFocus;
        ArkScenery scenery;
        readonly ArkGlide glide=new ArkGlide();
        bool ready,active,previewAttempted;
        string state="准备就绪";
        internal int Lift=>version>=3?1:0;
        int Ground(int x,int y=0)=>Grid.OffsetCell(port,x-origin,y);
        int Cell(int x,int y=0)=>Ground(x,y+Lift);
        static GameObject Layer(int c,ObjectLayer l)=>Grid.Objects[c,(int)l];
        internal static bool Locked(GameObject go)=>go!=null&&go.GetComponent<KPrefabID>()?.HasTag(Frame)==true;
        internal bool Aboard(int c)
        {
            if(!active||!assembled||!Grid.IsValidCellInWorld(c,world))return false;
            var a=Grid.CellToXY(c);var b=Grid.CellToXY(Cell(position));
            return shape.Inside(a.x-b.x,a.y-b.y);
        }
        internal bool InAtmosphere(int c)
        {
            if(!active||!Grid.IsValidCellInWorld(c,world))return false;
            var at=Grid.CellToXY(c);
            var start=Grid.CellToXY(port);
            return at.y-start.y<ceiling;
        }
        internal ArkScenery Art=>scenery;
        internal (int x,int y) LocalMount(int cell)
        {
            var p=Grid.CellToXY(cell);var start=Grid.CellToXY(Cell(position));
            return (p.x-start.x,p.y-start.y);
        }
        internal bool Reserved(int c)
        {
            if(!active||!assembled||!Grid.IsValidCellInWorld(c,world))return false;
            if(!shape.Mounts.Contains(LocalMount(c)))return false;
            return IsMount(Layer(c,ObjectLayer.Building))||IsMount(Layer(c,ObjectLayer.AttachableBuilding));
        }
        static bool IsMount(GameObject g)=>g!=null && Fitting.Types.ContainsKey(g.GetComponent<BuildingComplete>()?.Def.PrefabID??"");
        static void Protect(GameObject go)
        {
            var id=go.GetComponent<KPrefabID>();
            if(!id.HasTag(Frame))id.AddTag(Frame,true);
            var hp=go.GetComponent<BuildingHP>();
            if(hp!=null)hp.invincible=true;
            var d=go.GetComponent<Deconstructable>();
            if(d!=null && d.allowDeconstruction)d.SetAllowDeconstruction(false);
        }
        protected override void OnSpawn()
        {
            base.OnSpawn();
            Subscribe((int)GameHashes.RefreshUserMenu,PortMenu);
            // The sim forgets cell properties between sessions. Close the cloud
            // row before its first step, like any tile restores its own.
            // The hull's plan is not chosen yet: 1.2 and 1.3 maps have the low roof.
            bool low=version==1||version==0&&initialized;
            if(LocatePort(out _))ArkVeil.Keep(Ground(0,(low?17:Frontier.Roof)-1),width);
        }
        void Veil()=>ArkVeil.Keep(Ground(0,ceiling-1),width);
        partial void SyncCabinBoundary();
        partial void ReleaseCabinBoundary();
        protected override void OnCleanUp()
        {
            ReleaseCabinBoundary();
            active=false;ready=true;
            scenery?.Dispose();scenery=null;
            if(Active==this){Active=null;ArkVeil.Release();}
            base.OnCleanUp();
        }
        internal void Button(GameObject go,string label,System.Action click,float order,string help,bool enabled=true)
        {
            Game.Instance.userMenu.AddButton(go,new KIconButtonMenu.ButtonInfo("action_building_disabled",
                label,click,global::Action.NumActions,null,null,null,help,enabled),order);
        }
        void PortMenu(object data)
        {
            if(!active)return;
            if(!assembled)Button(gameObject,"部署陆行舰",Deploy,1,"请留出母港东侧的连续平地。"+state);
            else Menu(gameObject);
        }
        partial void VoyageLog(GameObject go);
        partial void NewRoute();
        partial void RouteTick(float dt);
        partial void ResetDestination();
        partial void CheckDestination();
        internal void Menu(GameObject go)
        {
            if(!assembled)return;
            DockMenu(go);VoyageLog(go);
            if(direction==0)
            {
                Button(go,recalling?"取消归舰":"全员归舰",ToggleRecall,.8f,
                    "召回本星球在舰外的干员。全员入舱后手动选择方向。航行期间只在舱内活动，停稳后可离舰。取消后不再点名。");
                Button(go,"向西行驶",()=>Course(-1),1,"每 2 模拟秒左移一格，沿途方块与建筑会被撞碎。",InRange(position-1));
                Button(go,"向东行驶",()=>Course(1),2,"每 2 模拟秒右移一格，沿途方块与建筑会被撞碎。",InRange(position+1));
                Button(go,"向西一格",()=>Single(-1),3,"左移一格后停车，撞碎途经的建筑。",InRange(position-1));
                Button(go,"向东一格",()=>Single(1),4,"右移一格后停车，撞碎途经的建筑。",InRange(position+1));
            }
            else Button(go,single?"正在靠停":"停车",RequestStop,1,"舰桥将在走完当前一格后停车，照常消耗 1 kg 源石。",!single);
            string info=direction==0?state:single?"本格结束后停车":((direction>0?"向东":"向西")+"行驶 · 每格 2 秒");
            Button(go,"定位舰桥 · "+position+" m",Locate,5,"陆行舰 · "+info);
            Button(go,"源石 "+Available.ToString("0.0")+" kg · "+info,Refresh,6,
                "每格消耗 1 kg。舰载供电时另耗 0.1 kg/s，输出 800 W。请从地层中开采源石。点击刷新。");
        }
        void Locate()=>CameraController.Instance.SetTargetPos(Grid.CellToPos(Cell(position,shape.Top/2)),shape.Top+6,true);
        void Refresh()
        {
            var selected=SelectTool.Instance?.selected;
            if(selected!=null&&(selected.gameObject==gameObject||selected.GetComponent<ArkConsole>()!=null))
                Game.Instance.userMenu.Refresh(selected.gameObject);
        }
        // Reuse the serialized one-step order. Keep remaining and stepDue
        // intact until the normal commit has moved the ship and charged fuel.
        void RequestStop()
        {
            if(direction==0||single)return;
            single=true;
            Refresh();
        }
        void Halt(string message){ResetDestination();stepDue=false;direction=0;single=false;remaining=0;state=message;SyncCabinBoundary();Refresh();}
        bool InRange(int center)=>center-(shape.Classic?15:27)>=5 && center+(shape.Classic?15:26)<width-5;

        partial void InstallHatchGuard();
        // Resolve coordinates without installing hooks, migrating or spawning a colony.
        bool LocatePort(out bool resolved)
        {
            resolved=false;
            if(ClusterManager.Instance==null)return false;
            port=Grid.PosToCell(gameObject);
            if(!Grid.IsValidCell(port))return false;
            world=Grid.WorldIdx[port];
            var p=ClusterManager.Instance.GetWorld(world);
            if(p==null)return false;
            resolved=true;
            if(!p.IsStartWorld||!Frontier.Ours(p.worldName))return false;
            if(!Carried&&!initialized)
            {
                int road=p.WorldOffset.y+Frontier.Surface(p.WorldSize.y-p.HiddenYOffset);
                if(port==Grid.XYToCell(p.WorldOffset.x+Frontier.Home+ArkPlan.PodX,road+ArkPlan.PodY+2))
                    harbour=Grid.XYToCell(p.WorldOffset.x+Frontier.Port,road+1);
            }
            if(Carried)port=harbour;
            origin=Grid.CellToXY(port).x-p.WorldOffset.x;
            width=p.WorldSize.x;
            return Math.Abs(origin-Frontier.Port)<=1;
        }
        void Attach()
        {
            if(!LocatePort(out ready))return;
            // Existing 1.2/1.3 worlds have a lower ceiling. Never bulldoze the
            // old colony or resume a saved 34-cell countdown.
            if(version==0){version=initialized?1:3;direction=0;remaining=0;}
            shape=new ArkPlan(version==1);
            if(assembled&&!InRange(position))return;
            InstallHatchGuard();
            Active=this;active=true;
            if(!surfaceCleared)
            {
                // M19/M20 stamped a 100 kg natural sandstone wall. Remove only
                // that signature, never constructed wallpaper or geology below.
                if(initialized)
                {
                    // A course ordered before ramming existed must not destroy
                    // an old colony on the first post-upgrade tick.
                    direction=0;remaining=0;single=false;
                    ushort vacuum=ElementLoader.GetElementIndex(SimHashes.Vacuum);
                    for(int x=5;x<width-5;x++)for(int y=-1;y<ceiling;y++)
                    {
                        int c=Ground(x,y);
                        if(!Grid.IsValidCellInWorld(c,world)||!BackwallManager.HasBackwall(c))continue;
                        var wall=BackwallManager.At(c);
                        if(wall.Element.id==SimHashes.SandStone&&Math.Abs(wall.Mass-100)<.1f)
                            SimMessages.SetBackwallData(c,vacuum,0f,295.15f);
                    }
                }
                surfaceCleared=true;
            }
            Veil();
            if(!initialized)
            {
                NewRoute();initialized=true;seeded=true;firstFillPending=true;
                if(Carried)
                {
                    // The latrine needs the lowest deck, so the hull comes first.
                    Deploy();
                    if(assembled)Scenario.PlaceBuilding(port,position-9-origin,1+Lift,OuthouseConfig.ID,SimHashes.SandStone);
                }
                else Scenario.PlaceBuilding(port,-8,0,OuthouseConfig.ID,SimHashes.SandStone);
                ElementLoader.FindElementByHash(SimHashes.Dirt).substance.SpawnResource(
                    Grid.CellToPosCCC(Carried?Cell(position-11,1):Ground(origin-6),Grid.SceneLayer.Ore),400,295.15f,byte.MaxValue,0);
            }
            else if(!assembled)Legacy();
            if(!assembled)Deploy();
            else
            {
                RestoreLocks();
                inspectHatches=true;
                if(version==2)upgradeDue=true;
                else {Refit();Reveal();retrofitDue=true;}
            }
            EnsureScenery();
            Debug.Log("[ONI_ARK] Ark habitat "+position+" assembled="+assembled+" "+state);
        }
        void EnsureScenery()
        {
            if(scenery!=null)return;
            try
            {
                scenery=new ArkScenery();
                scenery.Init(world,Ground(0),width,ceiling,shape);
                if(assembled)scenery.Paint(Cell(position));
            }
            catch(Exception e){Debug.LogWarning("[ONI_ARK] Scenery "+e);scenery?.Dispose();scenery=null;}
        }
        void Legacy()
        {
            // Never erase furniture or a colony built in an old parking space.
            for(int x=5;x<width-5;x++)
            {
                var go=Layer(Cell(x),ObjectLayer.Building);
                var id=go?.GetComponent<KPrefabID>();
                if(id==null||!id.HasTag(OldKit))continue;
                go.GetComponent<Deconstructable>()?.SetAllowDeconstruction(true);
                id.RemoveTag(OldKit);
            }
            if(cargo==null||energy==null)return;
            for(int i=0;i<Math.Min(Math.Min(cargo.Length,energy.Length),FrontierTerrain.Ore.Length);i++)
            {
                if(cargo[i]<=0)continue;
                if(ElementLoader.FindElementByHash(FrontierTerrain.Ore[i]).substance.SpawnResource(
                    Grid.CellToPosCCC(Cell(origin+3),Grid.SceneLayer.Ore),cargo[i],energy[i]/cargo[i],byte.MaxValue,0)!=null)
                    cargo[i]=energy[i]=0;
            }
        }
        void Reveal()
        {
            for(int x=-shape.Half-3;x<=shape.Half+3;x++)
            for(int y=-1;y<=ceiling;y++)if(Grid.IsValidCellInWorld(Cell(position+x,y),world))Grid.Reveal(Cell(position+x,y));
        }
        void RestoreLocks()
        {
            foreach(var part in shape.Blueprint())
            {
                if(!part.Fixed)continue;
                if(Fitting.Types.ContainsKey(part.Id))continue;
                int c=Cell(position+part.X,part.Y);
                var go=Layer(c,part.Id=="ExteriorWall"?ObjectLayer.Backwall:ObjectLayer.FoundationTile)??Layer(c,ObjectLayer.Building);
                if(Locked(go))Protect(go);
            }
        }
        void Deploy()
        {
            if(assembled)return;
            // A new ship is built around the pod and its first crew, never beside them.
            int center=shape.Home;
            if(!Carried)while(InRange(center)&&!Empty(center))center++;
            if(!InRange(center)){state="没有足够的部署空间";return;}
            var plan=shape.Blueprint().ToList();
            foreach(var part in plan)
                if(Assets.GetBuildingDef(part.Id)==null){state="缺少建筑 "+part.Id;return;}
            var placed=new List<GameObject>();
            try
            {
                foreach(var part in plan)
                {
                    if(Carried&&part.Id==ArkPlan.Plate)
                    {
                        var plate=Layer(Cell(center+part.X,part.Y),ObjectLayer.FoundationTile);
                        if(plate?.GetComponent<BuildingComplete>()?.Def.PrefabID==part.Id){Protect(plate);continue;}
                    }
                    var go=Scenario.PlaceBuilding(port,center+part.X-origin,part.Y+Lift,part.Id,part.Material);
                    if(go==null)throw new InvalidOperationException(part.Id);
                    placed.Add(go);
                    if(part.Fixed)Protect(go);
                }
            }
            catch(Exception ex)
            {
                foreach(var go in placed)Util.KDestroyGameObject(go);
                state="部署失败，请检查日志";
                Debug.LogWarning("[ONI_ARK] "+ex);
                return;
            }
            position=center;assembled=true;scenery?.Paint(Cell(position));
            Reveal();
            Commission();Halt("已靠泊");
        }
        static bool Structure(ObjectLayer l)=>l!=ObjectLayer.Minion && l!=ObjectLayer.Pickupables &&
            l!=ObjectLayer.Critter && l!=ObjectLayer.Mover && l!=ObjectLayer.Rover;
        bool Empty(int center)
        {
            foreach(var k in shape.Footprint)
            {
                int c=Cell(center+k.x,k.y);
                if(!Grid.IsValidCellInWorld(c,world)||Grid.Solid[c]||Grid.Element[c].IsLiquid)return false;
                for(int j=0;j<(int)ObjectLayer.NumLayers;j++)if(Grid.Objects[c,j]!=null)return false;
            }
            return true;
        }
        bool Route(int target)
        {
            if(Math.Abs(target-position)!=1||!InRange(target))return false;
            // Scan the whole destination before issuing any destructive command.
            foreach(var k in shape.Footprint)
            {
                int c=Cell(target+k.x,k.y);
                if(!Grid.IsValidCellInWorld(c,world))return false;
                if(Carried)continue;
                if(c==port)return false;
                var b=Layer(c,ObjectLayer.Building);
                if(b!=null&&(b==gameObject||b.GetComponent<BuildingComplete>()?.Def.PrefabID==HeadquartersConfig.ID))return false;
            }
            return true;
        }
        void Single(int sign){if(direction!=0)return;Course(sign);single=direction!=0;}
        void Course(int sign)
        {
            if(!active||!assembled||direction!=0||Math.Abs(sign)!=1)return;
            if(version==2){upgradeDue=true;return;}
            if(recalling&&!RollCall())return;
            if(!Fueled())return;
            if(!Route(position+sign)){Halt(Carried?"已到地图边界":"打印舱或地图边界");return;}
            direction=sign;SyncCabinBoundary();
            foreach(var hold in holds)if(hold!=null)hold.SetMode(ArkHold.Seal);
            remaining=ArkPlan.Seconds;
            Refresh();
        }
        public void Sim200ms(float dt)
        {
            if(!ready){Attach();if(ready)SyncCabinBoundary();return;}
            if(active)Veil();
            if(!active||!assembled)return;
            RouteTick(dt);
            if(recalling&&Docked&&(nextRollCall-=dt)<=0)RollCall();
            if(direction==0||stepDue)return;
            remaining-=dt;
            if(remaining<.0001f)stepDue=true;
        }
        // Do not add/remove buildings while ONI is enumerating its sim lists.
        void LateUpdate()
        {
            // A save may stay paused indefinitely before the first Sim200ms.
            // Only preview an existing current hull. The first tick still owns
            // repairs, cargo, provisioning and any legacy migration.
            if(!ready)
            {
                if(!previewAttempted && initialized && assembled && version==3 &&
                   surfaceCleared && LocatePort(out _) && InRange(position))
                {
                    previewAttempted=true;
                    EnsureScenery();
                }
                if(scenery==null)return;
                scenery.Show(true);
            }
            else
            {
                AdvanceVoyage();
                if(!active||!assembled||scenery==null)return;
            }
            float offset=glide.Sample(ArkScenery.Now,position,direction,remaining);
            scenery.Glide(Cell(position),shape,offset,position-shape.Home+offset,remaining);
            overlays.Update(scenery.Shift);
        }
        void AdvanceVoyage()
        {
            // A retrofit may retire a live generator. Defer it past Sim200ms.
            if(retrofitDue){retrofitDue=false;Commission();}
            if(upgradeDue)
            {
                upgradeDue=false;Halt("升级底盘");
                try
                {
                    Transfer(position,true);
                    if(version==3)
                    {
                        Commission();scenery?.Paint(Cell(position));Halt("已升高底盘");
                    }
                }
                catch(Exception e){Debug.LogWarning("[ONI_ARK] Lift "+e);Halt("升高失败，请检查日志");}
            }
            if(active&&assembled&&inspectHatches&&!upgradeDue)
            {
                inspectHatches=false;
                try{EnsureHatches();}
                catch(Exception ex){Debug.LogWarning("[ONI_ARK] Hatch recovery "+ex);}
            }
            if(active&&firstFillPending){Provision();FillNewColony();}
            scenery?.Show(assembled);
            if(pendingFocus!=null)
            {
                var go=pendingFocus;pendingFocus=null;
                if(SelectTool.Instance!=null&&SelectTool.Instance.selected==null)
                    SelectTool.Instance.Select(go.GetComponent<KSelectable>(),true);
            }
            if(!stepDue||!active||direction==0)return;
            stepDue=false;
            int target=position+direction;
            try
            {
                if(!Route(target)){Halt(Carried?"已到地图边界":"到达打印舱或边界");return;}
                if(!Fueled())return;
                if(!EnsureHatches()){Halt("固定气闸占地冲突");return;}
                // Someone may have stepped back outside during the first two seconds.
                if(recalling&&!RollCall()){Halt(state);return;}
                Transfer(target);
                if(position!=target)return;
                SyncCabinBoundary();
                recalling=false;
                inspectHatches=true;
                bunker.ConsumeIgnoringDisease(Originium.Fuel,Originium.StepKg);
                scenery?.Paint(Cell(position));
                if(!shape.Classic)scenery?.Drive(direction);
                if(!single&&Available<Originium.StepKg){Halt("源石不足");return;}
                CheckDestination();
                if(single||!Route(position+direction))Halt("已停车");
                else {remaining=ArkPlan.Seconds;Refresh();}
            }
            catch(Exception e){Debug.LogWarning("[ONI_ARK] Transfer: "+e);Halt("行驶异常，请检查日志");}
        }
    }
}
