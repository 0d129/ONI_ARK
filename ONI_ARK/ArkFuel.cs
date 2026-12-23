using System;
using System.Collections.Generic;
using ElementData;
using UnityEngine;

namespace ONI_ARK
{
    internal static class Originium
    {
        internal const string Name="ONIArkOriginium", Engine="ArkCore";
        internal static readonly SimHashes Id=(SimHashes)Hash.SDBMLower(Name);
        internal static readonly Tag Fuel=new Tag(Name);
        internal const float StepKg=1f,Rate=.1f,Watts=800f;
        internal const int StartCycles=75;
        internal static readonly float Capacity=Constants.SECONDS_PER_CYCLE*Rate*StartCycles;
        internal const float PowerDraw=Rate*.2f; // EnergyGenerator.EnergySim200ms
        internal static void Register(List<ElementEntry> defs)
        {
            if(defs.Exists(e=>e.elementId==Name))return;
            const string key="STRINGS.ELEMENTS.ONIARKORIGINIUM.";
            Strings.Add(key+"NAME","源石");
            Strings.Add(key+"DESC","烟晶般的黑色切面里透着橙金色的光，含有高能结晶，带放射性。挖掘后送至舰载电源接口，供行驶和发电使用。");
            var ore=Frontier.Copy(defs.Find(e=>e.elementId=="Granite"));
            ore.elementId=Name;ore.localizationID=key+"NAME";ore.description=key+"DESC";
            ore.materialCategory="Other";ore.tags=Array.Empty<string>();
            ore.hardness=10;ore.radiationPer1000Mass=125f;
            defs.Add(ore);
        }
        internal static void Material()
        {
            var ore=ElementLoader.FindElementByHash(Id);
            if(ore==null)return;
            var s=ore.substance;
            // Diamond is the stock rock with a shine map, the closest cut stone.
            var baseRock=ElementLoader.FindElementByHash(SimHashes.Diamond).substance;
            s.material=baseRock.material;s.anim=baseRock.anim;
            s.colour=new Color32(214,120,44,255);s.uiColour=new Color32(247,152,60,255);
            ArkCrystal.Dress(s);
            Debug.Log("[ONI_ARK] Originium "+ore.idx+" tag="+ore.tag);
        }
        internal const float CellKg=160f;
        internal const int Shallowest=28;
        // Irregular pockets through the native strata, denser with depth. The
        // terrain seed decides them, so sharing a seed shares the same veins.
        internal static int Scatter(int seed,int width,int top,Func<int,int,bool> host,Action<int,int> place)
        {
            const int floor=12;
            var rng=new System.Random(seed^0x0A7C);
            var centres=new List<(int x,int y)>();
            int wanted=width*Math.Max(0,top-floor)/1000,cells=0;
            for(int tries=0;tries<wanted*30&&centres.Count<wanted;tries++)
            {
                int x=rng.Next(12,width-12);
                int y=top-(int)((top-floor)*Math.Sqrt(rng.NextDouble()));
                if(!host(x,y)||centres.Exists(c=>(c.x-x)*(c.x-x)+(c.y-y)*(c.y-y)<100))continue;
                centres.Add((x,y));
                double a=1.8+2.6*rng.NextDouble(),b=1.1+1.5*rng.NextDouble(),turn=Math.PI*rng.NextDouble();
                double cos=Math.Cos(turn),sin=Math.Sin(turn);
                for(int dx=-5;dx<=5;dx++)for(int dy=-5;dy<=5;dy++)
                {
                    double u=(dx*cos+dy*sin)/a,v=(dy*cos-dx*sin)/b;
                    double edge=.75+.5*rng.NextDouble();
                    int px=x+dx,py=y+dy;
                    if(u*u+v*v>edge||py>top||py<2||!host(px,py))continue;
                    place(px,py);cells++;
                }
            }
            return cells;
        }
    }

    public sealed partial class Landship
    {
        [KSerialization.Serialize] bool seeded;
        [KSerialization.Serialize] bool installed;
        [KSerialization.Serialize] bool firstFillPending;
        Storage bunker;
        void FillNewColony()
        {
            if(!firstFillPending||!assembled||bunker==null||!bunker.isSpawned)return;
            firstFillPending=false;
            try
            {
                float need=Originium.Capacity-Available;
                if(need>0)bunker.AddOre(Originium.Id,need,295.15f,byte.MaxValue,0,false,false);
                Debug.Log("[ONI_ARK] Starting Originium "+Available+" kg");
            }
            catch(Exception e){Debug.LogWarning("[ONI_ARK] Starting Originium "+e);}
        }

        // At 4.5 t, subtracting a float 0.02 kg from each 200 ms sample
        // loses about 38 s over a full charge. Compute the next balance in
        // grams, leaving storage, heat and disease updates to the game.
        [HarmonyLib.HarmonyPatch(typeof(Storage),nameof(Storage.ConsumeIgnoringDisease),new Type[]{typeof(Tag),typeof(float)})]
        internal static class MeterPower
        {
            internal static void Prefix(Storage __instance,Tag __0,ref float __1)
            {
                if(Math.Abs(__1-Originium.PowerDraw)>1e-6f||__0!=Originium.Fuel||Active==null||__instance!=Active.bunker)return;
                float mass=Active.Available;
                if(mass<__1)return;
                int draw=(int)Math.Round(1000d*Originium.PowerDraw);
                int left=(int)Math.Round(1000d*mass)-draw;
                // Keep the last dose >= the generator's native availability check.
                float target=left==draw?__1:left/1000f;
                __1=mass-target;
            }
        }
        float Available=>bunker==null?0:bunker.GetMassAvailable(Originium.Fuel);
        bool Fueled()
        {
            if(Available>=Originium.StepKg)return true;
            Halt(bunker==null?"请补装电源接口":"源石不足 · 请挖掘并运至舰载电源接口");
            return false;
        }
        void Commission()
        {
            if(!assembled)return;
            // Older maps get the nearby seam only in intact natural sandstone.
            if(!seeded)
            {
                for(int x=33;x<=36;x++)for(int depth=1;depth<=3;depth++)
                {
                    int c=Grid.OffsetCell(port,x-origin,-1-depth);
                    if(!Grid.IsValidCellInWorld(c,world)||Grid.Foundation[c]||Grid.Element[c].id!=SimHashes.SandStone||
                       Grid.Mass[c]<899f||Layer(c,ObjectLayer.FoundationTile)!=null||Layer(c,ObjectLayer.Building)!=null)continue;
                    SimMessages.ReplaceElement(c,Originium.Id,CellEventLogger.Instance.TemplateLoader,120f,Grid.Temperature[c],255,0,-1);
                }
                seeded=true;
            }
            FitDock();
        }
    }
}
