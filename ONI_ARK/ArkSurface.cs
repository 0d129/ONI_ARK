using HarmonyLib;
using ProcGen;
using UnityEngine;
using Klei;
using Delaunay.Geo;

namespace ONI_ARK
{
    // Also cover the load interval before the zone texture has refreshed.
    [HarmonyPatch(typeof(Grid),nameof(Grid.IsCellOpenToSpace))]
    static class SurfaceExposure
    {
        static void Postfix(int __0,ref bool __result)
        {
            if(__result&&Landship.Active!=null&&Landship.Active.InAtmosphere(__0))__result=false;
        }
    }

    [HarmonyPatch(typeof(SubworldZoneRenderData),nameof(SubworldZoneRenderData.GetSubWorldZoneType))]
    static class CoveredBiome
    {
        static void Postfix(int __0,ref SubWorld.ZoneType __result)
        {
            if(__result==SubWorld.ZoneType.Space&&Landship.Active!=null&&Landship.Active.InAtmosphere(__0))
                __result=SubWorld.ZoneType.Wasteland;
        }
    }

    // The native simulation gets a separate byte array. ONI writes 255 for
    // space in GenerateTexture, independent of the managed cell query.
    [HarmonyPatch(typeof(SubworldZoneRenderData),"InitSimZones")]
    static class CoveredSimulation
    {
        static void Prefix(SubworldZoneRenderData __instance,byte[] __0)
        {
            var p=ClusterManager.Instance?.WorldContainers?.Find(w=>w!=null&&w.IsStartWorld);
            if(p==null||!Frontier.Ours(p.worldName)||__0==null)return;
            var (ground,roof)=ArkSurface.Levels(p);
            int top=p.WorldOffset.y+ground+roof+1; // the cloud row itself is sheltered
            for(int y=p.WorldOffset.y;y<p.WorldOffset.y+p.WorldSize.y;y++)
            for(int x=p.WorldOffset.x;x<p.WorldOffset.x+p.WorldSize.x;x++)
            {
                int c=Grid.XYToCell(x,y);
                if((uint)c>=(uint)__0.Length||(__0[c]==255)==(y>=top))continue;
                var zone=y>=top?SubWorld.ZoneType.Space:SubWorld.ZoneType.Wasteland;
                __0[c]=y>=top?(byte)255:(byte)zone;
                var zones=__instance.worldZoneTypes;
                if(zones!=null&&c<zones.Length)zones[c]=zone;
            }
        }
    }

    // The simulation and the biome texture are built in separate passes. Append the
    // same bounded polygons during both passes, without changing the stored Voronoi map.
    [HarmonyPatch]
    static class ArkSurface
    {
        static System.Collections.Generic.IEnumerable<System.Reflection.MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(SubworldZoneRenderData),"GenerateTexture");
            yield return AccessTools.Method(typeof(SubworldZoneRenderData),"OnActiveWorldChanged");
        }
        static bool Barrier(WorldContainer p,int y,bool glass)
        {
            foreach(int x in new[]{ArkVeil.Marker,6})
            {
                int c=Grid.XYToCell(p.WorldOffset.x+x,p.WorldOffset.y+y);
                if(!Grid.IsValidCell(c)||Grid.Element==null||Grid.Element[c]==null)continue;
                var id=Grid.Element[c].id;
                if(id==ArkCloud.Id||glass&&id==SimHashes.Glass)return true;
            }
            return false;
        }
        // The end of the cloud row is walled in and cannot be dug. It tells
        // apart the maps of each release before the printing pod has loaded:
        // current, 1.8 to 1.11, and older.
        internal static (int ground,int roof) Levels(WorldContainer p)
        {
            int h=p.WorldSize.y-p.HiddenYOffset,old=Frontier.OldSurface(h);
            int ground=Frontier.Surface(h);
            if(Barrier(p,ground+Frontier.Roof,false))return (ground,Frontier.Roof);
            if(Barrier(p,old+Frontier.Roof,false))return (old,Frontier.Roof);
            return Barrier(p,old+17,true)?(old,17):(ground,Frontier.Roof);
        }
        static void Prefix(out WorldDetailSave.OverworldCell[] __state)
        {
            __state=null;
            var map=SaveLoader.Instance?.clusterDetailSave?.overworldCells;
            var p=ClusterManager.Instance?.WorldContainers?.Find(w=>w!=null&&w.IsStartWorld);
            if(map==null || p==null || !Frontier.Ours(p.worldName))return;
            var (ground,roof)=Levels(p);
            WorldDetailSave.OverworldCell Band(int from,int to,SubWorld.ZoneType zone)=>new WorldDetailSave.OverworldCell{
                poly=new Polygon(new Rect(p.WorldOffset.x,p.WorldOffset.y+from,p.WorldSize.x,to-from)),
                zoneType=zone,tags=new TagSet()
            };
            // Native biomes reach above the new cloud. Only the part beyond is space.
            __state=new[]{Band(ground-Frontier.Soil,ground+roof+1,SubWorld.ZoneType.Wasteland),
                          Band(ground+roof+1,p.WorldSize.y,SubWorld.ZoneType.Space)};
            map.AddRange(__state);
        }
        static void Finalizer(WorldDetailSave.OverworldCell[] __state)
        {
            var map=SaveLoader.Instance?.clusterDetailSave?.overworldCells;
            if(__state!=null&&map!=null)foreach(var cell in __state)map.Remove(cell);
        }
    }
}
