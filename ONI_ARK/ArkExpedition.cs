using System;
using KSerialization;
using UnityEngine;

namespace ONI_ARK
{
    public sealed partial class Landship
    {
        [Serialize] bool expedition, openField;
        [Serialize] double coolant, eightDays;
        [Serialize] int surveyed, credited, spent, destination;
        [Serialize] bool expeditionWon;
        static readonly Tag CleanWater=new Tag("Water");
        static readonly Operational.Flag Cooling=new Operational.Flag("ArkCoolant",Operational.Flag.Type.Requirement);
        Operational cooled;
        bool cooling;
        partial void NewRoute()
        {
            if(initialized)return;
            // 1.12 maps have no lined wells. Every berth is open from the start.
            var p=ClusterManager.Instance.GetWorld(world);
            expedition=openField=p!=null&&Grid.CellToXY(port).y-1-p.WorldOffset.y==
                Frontier.Surface(p.WorldSize.y-p.HiddenYOffset);
            if(openField)surveyed=ArkRoute.Full;
            if(expedition)coolant=ArkRoute.Max;
        }
        int CrewHere()
        {
            int n=0;
            foreach(var m in Components.LiveMinionIdentities.Items)
                if(m!=null&&Grid.IsValidCellInWorld(Grid.PosToCell(m.gameObject),world))n++;
            return n;
        }
        void CoolPower()
        {
            var op=bunker?.GetComponent<Operational>();
            if(op==null||!op.isSpawned||cooled==op&&cooling==(coolant>0))return;
            cooled=op;cooling=coolant>0;
            op.SetFlag(Cooling,cooling);
        }
        partial void RouteTick(float dt)
        {
            if(!expedition)return;
            int before=(int)Math.Ceiling(coolant);
            ArkRoute.Advance(dt/600d,CrewHere(),ref coolant,ref eightDays);
            CoolPower();
            if(!expeditionWon&&ArkRoute.Complete(eightDays,credited)){expeditionWon=true;Refresh();}
            if(before!=(int)Math.Ceiling(coolant))Refresh();
        }
        Storage WaterHold()
        {
            foreach(var h in holds)
                if(h!=null&&h.GetComponent<BuildingComplete>()?.Def.PrefabID==ArkDock.Liquid)
                    return h.GetComponent<Storage>();
            return null;
        }
        int LocalSite=>expedition&&Docked?ArkRoute.At(position):-1;
        // Old maps take ore from their own well. New maps mine it anywhere and
        // spend a dose from the ship's bunker, always keeping one step of fuel.
        int Samples(int i)=>openField?(i>=0&&Available>=ArkRoute.Ore+Originium.StepKg?ArkRoute.SamplesRequired:0):ArkRoute.Samples(i,surveyed,credited,(x,depth)=>
        {
            int c=Cell(x,-2-depth);
            return Grid.IsValidCellInWorld(c,world)&&!Grid.Solid[c]&&!Grid.Foundation[c];
        });
        void OpenShaft()
        {
            int i=LocalSite;
            if(i<0||(surveyed&(1<<i))!=0)return;
            int c=Cell(ArkRoute.Center(i),-2-ArkRoute.Lid);
            for(int dx=-1;dx<=1;dx++)
            {
                int k=Grid.OffsetCell(c,dx,0);
                if(!Grid.IsValidCellInWorld(k,world)||Grid.Foundation[k]||Grid.Element[k].id!=SimHashes.Unobtanium||
                   Layer(k,ObjectLayer.FoundationTile)!=null)return;
            }
            surveyed|=1<<i;
            for(int dx=-1;dx<=1;dx++)
            {
                int k=Grid.OffsetCell(c,dx,0);
                SimMessages.ReplaceElement(k,SimHashes.SandStone,CellEventLogger.Instance.TemplateLoader,900,Grid.Temperature[k],255,0,-1);
            }
            state="井盖已解锁 · 请从砂岩口下挖";Refresh();
        }
        void Blend()
        {
            int i=LocalSite;
            var tank=WaterHold();
            if(tank==null||!ArkRoute.Ready(i,surveyed,spent,Samples(i),tank.GetMassAvailable(CleanWater),coolant))return;
            tank.ConsumeIgnoringDisease(CleanWater,ArkRoute.Water);
            if(openField)bunker.ConsumeIgnoringDisease(Originium.Fuel,ArkRoute.Ore);
            coolant+=ArkRoute.Dose;
            ArkRoute.RecordBlend(i,ref credited,ref spent);
            state="完成调配 · 冷却液增加 40 周期";
            CoolPower();Refresh();
        }
        partial void ResetDestination()=>destination=0;
        partial void CheckDestination(){if(destination!=0&&position==destination)single=true;}
        void ToNextSite()
        {
            if(!expedition||!Docked)return;
            int i=ArkRoute.Next(position,spent);
            if(i<0||i==LocalSite)return;
            int target=ArkRoute.Center(i);
            Course(Math.Sign(target-position));
            if(direction!=0)destination=target;
        }
        void RouteMenu(GameObject go)
        {
            if(!expedition)return;
            int i=LocalSite,j=ArkRoute.Next(position,spent),n=Samples(i);
            float water=WaterHold()?.GetMassAvailable(CleanWater)??0;
            string label=coolant<=0?"电源停机 · 缺冷却液":"冷却液 · "+coolant.ToString("0.0")+" 周期";
            string tip="冷却液每周期损耗一份，耗尽时仅舰载电源停机。行驶仍可用源石。\n"+
                "矿区位于 61 至 341 米，每隔 40 米一处，偏差不超过 3 米即算靠泊。\n"+
                (openField?"源石矿脉散布在地层深处，采到后运至舰载电源接口。\n"+
                "剩余 ≤35 周期时可消耗源石 200 kg 和液仓清水 1 吨，补 40 周期。每处矿区每轮限一次，八处用完后须换站。\n":
                "首次调配前须开井，从井心向下挖，采掉深 12 至 14 格处至少 3 格源石。回访无需重采。\n"+
                "剩余 ≤35 周期时可消耗液仓清水 1 吨，补 40 周期。每井每轮限一次，八井用完后须换站。\n")+
                "液仓清水 "+water.ToString("0")+" kg。点击刷新。";
            Button(go,label,Refresh,9,tip);
            if(!Docked)return;
            if(i>=0&&(surveyed&(1<<i))==0)
                Button(go,"开启深井 · "+ArkRoute.Center(i)+" m",OpenShaft,10,tip+"\n左侧泥土，右侧藻类，金属矿下有水。");
            else if(i>=0&&(spent&(1<<i))==0)
                Button(go,openField?"调配冷却液":"调配冷却液 · "+Math.Min(ArkRoute.SamplesRequired,n)+"/"+ArkRoute.SamplesRequired,Blend,10,tip,
                    ArkRoute.Ready(i,surveyed,spent,n,water,coolant));
            if(j>=0&&j!=i)
                Button(go,(openField?"驶向矿区 · ":"驶向深井 · ")+ArkRoute.Center(j)+" m",ToNextSite,11,
                    "前往最近未调配的矿区，逐格行驶并自动停车。建议先全员归舰，沿途会撞碎建筑。");
        }
    }
}
