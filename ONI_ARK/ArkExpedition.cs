using System;
using KSerialization;
using UnityEngine;

namespace ONI_ARK
{
    public sealed partial class Landship
    {
        [Serialize] bool expedition;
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
            expedition=ArkRoute.HasWells(InRange,(x,depth)=>{
                int c=Cell(x,-2-depth);
                if(!Grid.IsValidCellInWorld(c,world))return null;
                return Grid.Element[c].id;
            });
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
        int Samples(int i)=>ArkRoute.Samples(i,surveyed,credited,(x,depth)=>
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
                "矿区位于 61 至 341 米，每隔 40 米一处，偏差不超过 3 米可开井。\n"+
                "首次调配前须开井，从井心向下挖，采掉深 12 至 14 格处至少 3 格源石。回访无需重采。\n"+
                "剩余 ≤35 周期时可消耗液仓清水 1 吨，补 40 周期。每井每轮限一次，八井用完后须换站。\n"+
                "液仓清水 "+water.ToString("0")+" kg。点击刷新。";
            Button(go,label,Refresh,9,tip);
            if(!Docked)return;
            if(i>=0&&(surveyed&(1<<i))==0)
                Button(go,"开启深井 · "+ArkRoute.Center(i)+" m",OpenShaft,10,tip+"\n左侧泥土，右侧藻类，金属矿下有水。");
            else if(i>=0&&(spent&(1<<i))==0)
                Button(go,"调配冷却液 · "+Math.Min(ArkRoute.SamplesRequired,n)+"/"+ArkRoute.SamplesRequired,Blend,10,tip,
                    ArkRoute.Ready(i,surveyed,spent,n,water,coolant));
            if(j>=0&&j!=i)
                Button(go,"驶向深井 · "+ArkRoute.Center(j)+" m",ToNextSite,11,
                    "前往最近未调配的深井，逐格行驶并自动停车。建议先全员归舰，沿途会撞碎建筑。");
        }
    }
}
