using System.Collections.Generic;
using KSerialization;
using UnityEngine;

namespace ONI_ARK
{
    internal static class ArkDock
    {
        internal const string Gas="ArkGasPort",Liquid="ArkLiquidPort",Solid="ArkSolidPort",Power="ArkPowerSocket";
        internal static bool Live(string id)=>id==Power||id==Gas||id==Liquid||id==Solid||id==Originium.Engine;
        internal static float Capacity(string id)=>id==Gas?1000f:id==Liquid?5000f:id==Solid?20000f:0f;
        internal static string Label(string id)=>id==Gas?"气体":id==Liquid?"液体":"固体";
        internal static IEnumerable<ArkPlan.Part> Layout(bool classic)
        {
            int x=classic?0:3;
            foreach(string id in new[]{Gas,Liquid,Solid})
                yield return new ArkPlan.Part(x++,1,id,SimHashes.Cuprite,true);
            yield return new ArkPlan.Part(classic?14:7,1,Power,SimHashes.Cuprite,true);
        }
        // A utility segment occupies both a network slot and a tile slot.
        // The track sweep visits every slot, including replacement blueprints.
        // Exempt the whole segment, but leave bridge/connector layers exposed.
        internal static bool Shore(ObjectLayer layer)=>layer==ObjectLayer.Wire||layer==ObjectLayer.LogicWire||
            layer==ObjectLayer.GasConduit||layer==ObjectLayer.LiquidConduit||layer==ObjectLayer.SolidConduit||
            layer==ObjectLayer.WireTile||layer==ObjectLayer.LogicWireTile||
            layer==ObjectLayer.GasConduitTile||layer==ObjectLayer.LiquidConduitTile||layer==ObjectLayer.SolidConduitTile||
            layer==ObjectLayer.ReplacementWire||layer==ObjectLayer.ReplacementLogicWire||
            layer==ObjectLayer.ReplacementGasConduit||layer==ObjectLayer.ReplacementLiquidConduit||
            layer==ObjectLayer.ReplacementSolidConduit;
    }

    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class ArkHold:KMonoBehaviour
    {
        internal const int Load=0,Seal=1,Unload=2;
        [Serialize] int mode=Load;
        internal bool Exporting {get;private set;}
        internal string Summary
        {
            get
            {
                var store=GetComponent<Storage>();
                return ArkDock.Label(GetComponent<BuildingComplete>().Def.PrefabID)+" "+
                    store.MassStored().ToString("0.##")+" / "+store.capacityKg+" kg · "+
                    (mode==Load?"装货":mode==Unload?"卸货":"封存");
            }
        }
        protected override void OnSpawn()
        {
            base.OnSpawn();
            Subscribe((int)GameHashes.RefreshUserMenu,OnMenu);
            Apply();
        }
        internal void SetMode(int next)
        {
            mode=next;
            Apply();
            if(SelectTool.Instance?.selected?.gameObject==gameObject)Game.Instance.userMenu.Refresh(gameObject);
        }
        internal void Apply()
        {
            bool docked=Landship.Active!=null&&Landship.Active.Docked;
            bool load=docked&&mode==Load;
            Exporting=docked&&mode==Unload;
            var rail=GetComponent<SolidConduitConsumer>();
            if(rail!=null)rail.capacityKG=load?GetComponent<Storage>().capacityKg:0f;
            else
            {
                GetComponent<ConduitConsumer>().isOn=load;
                GetComponent<ConduitDispenser>().isOn=Exporting;
            }
        }
        void OnMenu(object data)
        {
            var ship=Landship.Active;
            if(ship==null)return;
            ship.Button(gameObject,Summary,()=>Game.Instance.userMenu.Refresh(gameObject),1,"点击刷新。离港时所有货舱自动封存，到站后手动开舱。");
            ship.Button(gameObject,"装货",()=>SetMode(Load),2,"从下方白口接收货物，满仓后停止。",ship.Docked&&mode!=Load);
            ship.Button(gameObject,"封存",()=>SetMode(Seal),3,"关闭进出口。",ship.Docked&&mode!=Seal);
            ship.Button(gameObject,"卸货",()=>SetMode(Unload),4,"通过上方绿口输出货物。",ship.Docked&&mode!=Unload);
        }
        // ONI exposes no isOn switch on the rail dispenser. Gate only our own
        // outputs, without disabling the shared Operational or faking a full hold.
        [HarmonyLib.HarmonyPatch(typeof(SolidConduitDispenser),"ConduitUpdate")]
        internal static class RailGate
        {
            internal static bool Prefix(SolidConduitDispenser __instance)
            {
                var hold=__instance.GetComponent<ArkHold>();
                return hold==null||hold.Exporting;
            }
        }
    }

    public sealed partial class Landship
    {
        readonly List<ArkHold> holds=new List<ArkHold>();
        internal bool Docked=>active&&assembled&&direction==0&&!upgradeDue;
        bool completeDock;
        void DockMenu(GameObject go)
        {
            if((!installed||!completeDock)&&Docked)
                Button(go,"补装舰体接口",()=>{Commission();Refresh();},.5f,
                    shape.Classic?"请在底舱右门向内第 1 格预留电源位，在中梯右侧第 2 至 4 格预留两格高。":
                    "请清空底舱右气闸内侧第 1 格和第 3 至 5 格的设备，预留两格高。原有设施不会被覆盖。");
            string manifest="";
            foreach(var hold in holds)if(hold!=null)manifest+=hold.Summary+"\n";
            Button(go,"查看货舱 · "+holds.Count+" / 3",LocateDock,7,manifest+"点击定位底舱。选择接口切换装货、封存或卸货。");
        }
        void LocateDock()=>CameraController.Instance.SetTargetPos(Grid.CellToPos(Cell(position+(shape.Classic?1:5),1)),9,true);
        void FitDock()
        {
            holds.Clear();
            GameObject socket=null;
            foreach(var part in ArkDock.Layout(shape.Classic))
            {
                int c=Cell(position+part.X,part.Y);
                var go=Layer(c,ObjectLayer.Building);
                if(go==null)
                {
                    bool free=true;
                    for(int i=0;i<(part.Id==ArkDock.Power?1:2);i++)
                    {
                        int k=Grid.OffsetCell(c,0,i);
                        if(Grid.Solid[k]||Layer(k,ObjectLayer.Building)!=null||Layer(k,ObjectLayer.FoundationTile)!=null||
                           Layer(k,ObjectLayer.LadderTile)!=null){free=false;break;}
                    }
                    if(!free)continue;
                    go=Scenario.PlaceBuilding(port,position+part.X-origin,part.Y+Lift,part.Id,part.Material);
                }
                if(go?.GetComponent<BuildingComplete>()?.Def.PrefabID!=part.Id)continue;
                Protect(go);
                if(part.Id==ArkDock.Power)socket=go;
                else
                {
                    var hold=go.GetComponent<ArkHold>();
                    holds.Add(hold);
                    if(direction!=0)hold.SetMode(ArkHold.Seal);
                    else hold.Apply();
                }
            }
            completeDock=holds.Count==3;
            bunker=socket?.GetComponent<Storage>();
            // Pre-interface ships used a locked generator. Keep it working if
            // the socket position is occupied. Transfer physical contents once.
            for(int y=1;y<shape.Top;y+=4)for(int x=-shape.Half;x<=shape.Half;x++)
            {
                if(!shape.Inside(x,y))continue;
                var old=Layer(Cell(position+x,y),ObjectLayer.Building);
                if(!Locked(old)||old.GetComponent<BuildingComplete>()?.Def.PrefabID!=Originium.Engine)continue;
                var store=old.GetComponent<Storage>();
                if(bunker==null){bunker=store;Protect(old);break;}
                store.Transfer(bunker,false,true);
                Release(old);
                break;
            }
            installed=socket!=null;
        }
    }
}
