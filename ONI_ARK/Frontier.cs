using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using ProcGen;
using ProcGenGame;
using UnityEngine;

namespace ONI_ARK
{
    // All coordinates are local to the starter asteroid until the world is loaded.
    internal static class Frontier
    {
        internal const int Width=384, Height=256, Port=24, Home=61, Roof=32;
        internal const int Depth=8;
        internal const string WorldKey="worlds/ArkFrontier";
        internal static bool Ours(string path) => path!=null &&
            (path==WorldKey || path=="expansion1::"+WorldKey);
        internal static int Surface(int h) => h-38;
        // Granite requires Hard Digging. Keep the road level, but mark shafts
        // with contiguous soft caps above water, soil, fuel and each ore site.
        internal static bool AccessCap(int x)
        {
            if(ArkRoute.At(x,1)>=0||ArkRoute.At(x-14,1)>=0)return true;
            if((x>=14&&x<=17)||(x>=28&&x<=31)||Originium.Seam(x,2))return true;
            int first=Home+13;
            return x>=first-1&&(x-first+1)%30<=2;
        }
        internal static int Vein(int x,int depth)
        {
            if(depth<2 || depth>Depth)return -1;
            // Thirty metres between pockets. Leave sterile sections between sites.
            int shift=x-(Home+13)+15;
            if(shift<0)return -1;
            int site=shift/30, dx=shift%30-15;
            if(Math.Abs(dx)>5-Math.Abs(depth-5)/2)return -1;
            return (site + (depth>=6?2:0))%6;
        }
        internal static T Copy<T>(T item) where T:class =>
            (T)typeof(object).GetMethod("MemberwiseClone",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(item,null);
        static void Set(object obj,string key,object value)
        {
            var prop=AccessTools.Property(obj.GetType(),key);
            if(prop!=null && prop.GetSetMethod(true)!=null)prop.SetValue(obj,value,null);
            else (AccessTools.Field(obj.GetType(),key) ?? AccessTools.Field(obj.GetType(),"<"+key+">k__BackingField")).SetValue(obj,value);
        }
        internal static void Register()
        {
            var cache=SettingsCache.clusterLayouts.clusterCache;
            var worlds=SettingsCache.worlds.worldCache;
            foreach(string source in new[]{"clusters/SandstoneDefault","expansion1::clusters/VanillaSandstoneCluster"})
            {
                string prefix=source.StartsWith("expansion1::",StringComparison.Ordinal)?"expansion1::":"";
                string path=prefix+"clusters/ArkFrontier",worldKey=prefix+WorldKey;
                if(!cache.TryGetValue(source,out var template)||cache.ContainsKey(path))continue;
                var placement=template.worldPlacements[template.startWorldIndex];
                if(!worlds.TryGetValue(placement.world,out var vanilla))continue;
                var world=Copy(vanilla);
                var cluster=Copy(template);
                const string title="STRINGS.ONIARK.FRONTIER.NAME",description="STRINGS.ONIARK.FRONTIER.DESCRIPTION";
                Strings.Add(title,"罗德岛 · 横越荒原");
                Strings.Add(description,"博士，罗德岛已在荒原靠泊。请先安排干员进驻，建立供氧和食物补给。底舱右侧可接入电网和货运管线。前往 8 座深井开矿取水。舰载电源初始有 75 周期的源石和冷却液，之后需换站调配冷却液。");
                Set(world,"filePath",worldKey);
                Set(world,"worldsize",new Vector2I(Width,Height));
                Set(world,"name",title);
                Set(world,"description",description);
                Set(world,"seasons",new List<string>());
                Set(cluster,"filePath",path);
                Set(cluster,"coordinatePrefix",prefix.Length>0?"RI-S":"RI-A");
                cluster.name=title;
                cluster.description=description;
                cluster.welcomeMessage="博士，罗德岛已在荒原靠泊。请以舰内为基地，逐步招募至 8 人，连续生存 300 周期，并在 7 个不同矿区调配冷却液。\n\n先从打印舱下方取土，再从舰尾下方的砂岩口挖铜。把底舱右门旁的电源接到舰桥研究站，研究基础农业。舰内已备好米虱木种子。\n\n点击打印舱或舰桥研究站，查看「航行日志」。母港 61 米处可开井。冷却液余量降至 35 周期后，采挖深层源石并接入清水即可调配。";
                cluster.menuOrder=1;
                // The game mutates individual placement entries during DLC mixing.
                cluster.worldPlacements=template.worldPlacements.Select(x=>{
                    var item=Copy(x);
                    if(x.worldMixing!=null)item.worldMixing=Copy(x.worldMixing);
                    return item;
                }).ToList();
                cluster.worldPlacements[cluster.startWorldIndex].world=worldKey;
                worlds[worldKey]=world;
                cache.Add(path,cluster);
                Debug.Log("[ONI_ARK] Frontier registered "+path);
            }
        }
    }

    [HarmonyPatch(typeof(SettingsCache),"LoadFiles",new Type[]{typeof(List<Klei.YamlIO.Error>)})]
    internal static class ExpeditionMenu
    {
        static void Postfix()
        {
            try {Frontier.Register();}
            catch(Exception e){Debug.LogWarning("[ONI_ARK] Cannot register expedition: "+e);}
        }
    }

    // The front end can reuse cached world data from before Harmony was loaded.
    [HarmonyPatch(typeof(CustomGameSettings),nameof(CustomGameSettings.LoadClusters))]
    internal static class ReloadExpeditionMenu
    {
        static void Prefix()
        {
            try {Frontier.Register();}
            catch(Exception e){Debug.LogWarning("[ONI_ARK] Cannot refresh expedition: "+e);}
        }
    }

    [HarmonyPatch(typeof(WorldGenSimUtil),nameof(WorldGenSimUtil.DoSettleSim))]
    internal static class FrontierTerrain
    {
        internal static readonly SimHashes[] Ore={SimHashes.Cuprite,SimHashes.Algae,SimHashes.Carbon,
            SimHashes.IronOre,SimHashes.Dirt,SimHashes.GoldAmalgam};
        static void Prefix(WorldGenSettings settings,ref WorldgenSimData simData,Klei.Data data,
                           List<TemplateSpawning.TemplateSpawner> templateSpawnTargets)
        {
            if(!Frontier.Ours(settings.world.filePath))return;
            int w=Grid.WidthInCells,h=Grid.HeightInCells;
            int floor=Frontier.Surface(h-Math.Max(0,data.world.hiddenY));
            var start=templateSpawnTargets?.Find(t=>t.container.buildings!=null &&
                t.container.buildings.Exists(b=>b.id==HeadquartersConfig.ID));
            if(start==null || w<120 || floor<70 || simData.cells.Length!=w*h)
                throw new InvalidOperationException("Frontier requires a starter pod and valid terrain dimensions");
            // Move a private copy of the start POI. Never edit the cached vanilla template.
            var home=Frontier.Copy(start.container);
            home.cells=new List<TemplateClasses.Cell>();
            home.buildings=home.buildings.Where(b=>b.id!=TileConfig.ID).ToList();
            home.otherEntities=new List<TemplateClasses.Prefab>();
            home.backwallEntities=new List<TemplateClasses.Prefab>();
            start.container=home;
            start.position=new Vector2I(Frontier.Port,floor+2);
            data.gameSpawnData.baseStartPos=start.position;
            // Only this new map reserves the road. No ruins in the navigation band.
            templateSpawnTargets.RemoveAll(t=>t!=start && t.bounds.yMax>=floor-ArkRoute.Bottom-2);
            var elements=new Dictionary<SimHashes,ushort>();
            foreach(var type in Ore.Concat(new[]{SimHashes.SandStone,SimHashes.Granite,SimHashes.Oxygen,
                    ArkCloud.Id,Originium.Id,SimHashes.Vacuum,SimHashes.Unobtanium,SimHashes.Water}))
                elements[type]=ElementLoader.GetElementIndex(type);
            for(int x=1;x<w-1;x++)
            for(int y=floor-ArkRoute.Bottom-2;y<h-1;y++)
            {
                int index=Grid.XYToCell(x,y),dy=y-floor;
                var element=SimHashes.SandStone;
                float mass=900;
                if(x<5||x>=w-5){element=SimHashes.Unobtanium;mass=20000;}
                else if(dy>Frontier.Roof){element=SimHashes.Vacuum;mass=0;}
                else if(dy==Frontier.Roof){element=ArkCloud.Id;mass=20000;}
                else if(dy>0){element=SimHashes.Oxygen;mass=1.8f;}
                else if(dy==0)
                {
                    if(!Frontier.AccessCap(x)){element=SimHashes.Granite;mass=1400;}
                }
                else if(ArkRoute.Deposit(x,-dy,out var vein,out var kg)){element=vein;mass=kg;}
                else if(Originium.Seam(x,-dy)){element=Originium.Id;mass=120;}
                else if(x>=10 && x<=20 && dy<=-3 && dy>=-7){element=SimHashes.Water;mass=950;}
                else if(x>21 && x<33 && dy<=-2 && dy>=-6){element=SimHashes.Dirt;mass=1000;}
                else
                {
                    int k=Frontier.Vein(x,-dy);
                    if(k>=0)
                    {
                        element=Ore[k];
                        mass=element==SimHashes.Dirt?400:element==SimHashes.Algae?450:
                             element==SimHashes.Cuprite&&x<Frontier.Home+30?300:120;
                    }
                }
                simData.cells[index]=default;
                simData.cells[index].SetValues(elements[element],295.15f,mass);
                simData.diseaseCells[index]=Sim.DiseaseCell.Invalid;
                if(simData.backwallCells!=null && index<simData.backwallCells.Length && dy>=0)
                    simData.backwallCells[index].SetValues(elements[SimHashes.Vacuum],0f,295.15f);
            }
            Debug.Log("[ONI_ARK] Frontier terrain "+w+"x"+h+" road y="+floor);
        }
    }
}
