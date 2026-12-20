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
            Strings.Add(key+"DESC","含有高能结晶的黑色放射性矿物。挖掘后送至舰载电源接口，供行驶和发电使用。");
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
            var baseRock=ElementLoader.FindElementByHash(SimHashes.Obsidian).substance;
            s.material=baseRock.material;s.anim=baseRock.anim;
            s.colour=new Color32(93,60,77,255);s.uiColour=new Color32(247,152,60,255);
            Debug.Log("[ONI_ARK] Originium "+ore.idx+" tag="+ore.tag);
        }
        // Starter seam west of the bow. Other seams lie between existing deposits.
        internal static bool Seam(int x,int depth)
        {
            if(depth<1||depth>7)return false;
            if(x>=33&&x<=36&&depth<=3)return true;
            return x>=54&&Math.Abs((x-54)%30-5)+Math.Abs(depth-4)<=3;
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
