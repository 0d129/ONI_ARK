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
        // From the top: open space, the cloud row, the air around the ship and
        // the plain. Everything below the topsoil is the untouched ONI asteroid.
        internal const int Sky=84, OldSky=38, Soil=7, Bedrock=60;
        internal const string WorldKey="worlds/ArkFrontier";
        internal static bool Ours(string path) => path!=null &&
            (path==WorldKey || path=="expansion1::"+WorldKey);
        internal static int Surface(int h) => h-Sky;
        // Colonies founded before 1.12 keep their original road.
        internal static int OldSurface(int h) => h-OldSky;
        // Low hills on both sides of the berth, up to 4 cells. The plain is level
        // under the whole landship. Never below the road, or its tracks would hang.
        internal const int Flat=36;
        internal static int Rise(int x,int seed)
        {
            int away=Math.Abs(x-Home)-Flat;
            if(away<=0)return 0;
            double p=(seed&1023)*.53;
            double wave=1.35+1.1*Math.Sin(x*.071+p)+.75*Math.Sin(x*.19+p*1.7)+.35*Math.Sin(x*.43+p*.6);
            return Math.Max(0,(int)Math.Round(wave*Math.Min(1,away/10.0)));
        }
        // Local position of the crew's arrival, two cells above the pod's deck.
        internal static Vector2I Arrival(int floor)=>new Vector2I(Home+ArkPlan.PodX,floor+ArkPlan.PodY+3);
        // The hull plates the pod, the ration box and the first crew stand on.
        // The ship is assembled around them on the first tick.
        static void Berth(TemplateContainer home,TemplateClasses.Prefab sample)
        {
            for(int x=ArkPlan.BerthLeft;x<=ArkPlan.BerthRight;x++)
            {
                var plate=Copy(sample);
                Set(plate,"id",ArkPlan.Plate);
                Set(plate,"element",SimHashes.Unobtanium);
                Set(plate,"location_x",x-ArkPlan.PodX);
                Set(plate,"location_y",-2);
                home.buildings.Insert(0,plate);
            }
        }
        internal static void Moor(TemplateContainer home,List<TemplateClasses.Prefab> stock)
        {
            var sample=stock.Find(b=>b.id==TileConfig.ID);
            if(sample==null)throw new InvalidOperationException("Starter template has no floor");
            Berth(home,sample);
        }
        // Uneven lower edge of the topsoil, 3 to 7 cells thick.
        internal static int SoilDepth(int x,int seed)
        {
            double p=(seed&1023)*.37;
            return 5+(int)Math.Round(1.2*Math.Sin(x*.083+p)+.8*Math.Sin(x*.31+p*2.3));
        }
        internal static bool Bury(TemplateSpawning.TemplateSpawner t,int top,List<RectInt> taken)
        {
            for(int drop=t.bounds.yMax-top;t.bounds.yMin-drop>Bedrock;drop++)
            {
                var b=t.bounds;b.y-=drop;
                if(taken.Exists(r=>b.xMin<=r.xMax+1&&b.xMax>=r.xMin-1&&b.yMin<=r.yMax+1&&b.yMax>=r.yMin-1))continue;
                t.bounds=b;t.position=new Vector2I(t.position.x,t.position.y-drop);
                taken.Add(b);
                return true;
            }
            return false;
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
                Strings.Add(description,"博士，罗德岛已在荒原靠泊。请先安排干员进驻，建立供氧和食物补给。底舱右侧可接入电网和货运管线。平原之下是未经勘探的地层，源石矿脉散布在深处。舰载电源初始有 75 周期的源石和冷却液，之后需前往不同矿区调配冷却液。");
                Set(world,"filePath",worldKey);
                Set(world,"worldsize",new Vector2I(Width,Height));
                Set(world,"name",title);
                Set(world,"description",description);
                Set(world,"seasons",new List<string>());
                // Grow the native starting biome under the harbour, not mid-map. Any
                // closer to the edge and some seeds lack room for its neighbours.
                Set(world,"startingBasePositionHorizontal",new MinMax(.2f,.2f));
                Set(world,"startingBasePositionVertical",new MinMax(.6f,.6f));
                // Half the ring around that biome lies beyond the map edge. One
                // satellite pocket of each kind fits on every seed, two do not.
                Set(world,"subworldFiles",vanilla.subworldFiles.Select(s=>{
                    if(s.minCount<2||!s.name.Contains("/SandstoneMini"))return s;
                    var pocket=Copy(s);Set(pocket,"minCount",1);return pocket;
                }).ToList());
                Set(cluster,"filePath",path);
                Set(cluster,"coordinatePrefix",prefix.Length>0?"RI-S":"RI-A");
                cluster.name=title;
                cluster.description=description;
                cluster.welcomeMessage="博士，罗德岛已在荒原靠泊。请以舰内为基地，逐步招募至 8 人，连续生存 300 周期，并在 7 个不同矿区调配冷却液。\n\n打印舱和口粮箱都在舰尾三层。沿舯部梯子下到底舱，从气闸出舰后向下挖，浅层有泥土、铜矿、藻类和水。把底舱右门旁的电源接到舰桥研究站，研究基础农业。舰内已备好米虱木种子。\n\n源石矿脉随机分布在地层深处，请尽早安排勘探。点击打印舱或舰桥研究站，查看「航行日志」。冷却液余量降至 35 周期后，靠泊矿区，用源石和清水即可调配。";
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
            Frontier.Moor(home,start.container.buildings);
            start.container=home;
            start.position=Frontier.Arrival(floor);
            data.gameSpawnData.baseStartPos=start.position;
            // Geysers, ruins and teleporters that would stand in the open air
            // sink until they clear the topsoil and every other structure.
            var ruins=new List<RectInt>();
            foreach(var t in templateSpawnTargets)
                if(t!=start&&t.bounds.yMax<floor-Frontier.Soil-1)ruins.Add(t.bounds);
            templateSpawnTargets.RemoveAll(t=>t!=start&&t.bounds.yMax>=floor-Frontier.Soil-1&&
                !Frontier.Bury(t,floor-Frontier.Soil-2,ruins));
            var elements=new Dictionary<SimHashes,ushort>();
            foreach(var type in new[]{SimHashes.SandStone,SimHashes.Dirt,SimHashes.Oxygen,
                    ArkCloud.Id,Originium.Id,SimHashes.Vacuum,SimHashes.Unobtanium})
                elements[type]=ElementLoader.GetElementIndex(type);
            int seed=data.globalTerrainSeed;
            var cells=simData.cells;var germs=simData.diseaseCells;
            for(int x=0;x<w;x++)
            for(int y=floor-Frontier.SoilDepth(x,seed),rise=Frontier.Rise(x,seed);y<h;y++)
            {
                int index=Grid.XYToCell(x,y),dy=y-floor;
                var element=SimHashes.SandStone;
                float mass=900;
                if(dy>Frontier.Roof){element=SimHashes.Vacuum;mass=0;}
                else if(x<5||x>=w-5){element=dy==Frontier.Roof&&x==ArkVeil.Marker?ArkCloud.Id:SimHashes.Unobtanium;mass=20000;}
                else if(dy==Frontier.Roof){element=ArkCloud.Id;mass=20000;}
                else if(dy>rise){element=SimHashes.Oxygen;mass=1.8f;}
                else if(dy!=rise&&Math.Sin(x*.19+seed%97)+Math.Sin(x*.047+dy*.6)>.35){element=SimHashes.Dirt;mass=700;}
                cells[index]=default;
                cells[index].SetValues(elements[element],295.15f,mass);
                germs[index]=Sim.DiseaseCell.Invalid;
                if(simData.backwallCells!=null && index<simData.backwallCells.Length && dy>=0)
                    simData.backwallCells[index].SetValues(elements[SimHashes.Vacuum],0f,295.15f);
            }
            bool Host(int x,int y)
            {
                var cell=cells[Grid.XYToCell(x,y)];
                var rock=ElementLoader.elements[cell.elementIdx];
                // Leave biome borders, magma and buried structures alone.
                return rock.IsSolid&&rock.hardness<200&&cell.temperature<450f&&
                    !ruins.Exists(r=>x>=r.xMin-2&&x<=r.xMax+2&&y>=r.yMin-2&&y<=r.yMax+2);
            }
            int ore=Originium.Scatter(seed,w,floor-Originium.Shallowest,Host,(x,y)=>{
                int c=Grid.XYToCell(x,y);
                cells[c].SetValues(elements[Originium.Id],cells[c].temperature,Originium.CellKg);
                germs[c]=Sim.DiseaseCell.Invalid;
            });
            Debug.Log("[ONI_ARK] Originium cells "+ore);
            Debug.Log("[ONI_ARK] Frontier terrain "+w+"x"+h+" road y="+floor);
        }
    }
}
