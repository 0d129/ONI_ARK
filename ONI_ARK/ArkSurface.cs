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
            int top=p.WorldOffset.y+Frontier.Surface(p.WorldSize.y-p.HiddenYOffset)+ArkSurface.Roof(p);
            for(int y=p.WorldOffset.y;y<top;y++)
            for(int x=p.WorldOffset.x;x<p.WorldOffset.x+p.WorldSize.x;x++)
            {
                int c=Grid.XYToCell(x,y);
                if((uint)c>=(uint)__0.Length||__0[c]!=255)continue;
                __0[c]=(byte)SubWorld.ZoneType.Wasteland;
                var zones=__instance.worldZoneTypes;
                if(zones!=null&&c<zones.Length)zones[c]=SubWorld.ZoneType.Wasteland;
            }
        }
    }

    // The simulation and the biome texture are built in separate passes. Append the
    // same bounded polygon during both passes, without changing the stored Voronoi map.
    [HarmonyPatch]
    static class ArkSurface
    {
        static System.Collections.Generic.IEnumerable<System.Reflection.MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(SubworldZoneRenderData),"GenerateTexture");
            yield return AccessTools.Method(typeof(SubworldZoneRenderData),"OnActiveWorldChanged");
        }
        internal static int Roof(WorldContainer p)
        {
            int ground=Frontier.Surface(p.WorldSize.y-p.HiddenYOffset);
            int roof=Frontier.Roof;
            int old=Grid.XYToCell(p.WorldOffset.x+6,p.WorldOffset.y+ground+17);
            if(Grid.IsValidCell(old)&&Grid.Element!=null&&Grid.Element[old]!=null&&
               (Grid.Element[old].id==ArkCloud.Id||Grid.Element[old].id==SimHashes.Glass))roof=17;
            return roof;
        }
        static void Prefix(out WorldDetailSave.OverworldCell __state)
        {
            __state=null;
            var map=SaveLoader.Instance?.clusterDetailSave?.overworldCells;
            var p=ClusterManager.Instance?.WorldContainers?.Find(w=>w!=null&&w.IsStartWorld);
            if(map==null || p==null || !Frontier.Ours(p.worldName))return;
            int ground=Frontier.Surface(p.WorldSize.y-p.HiddenYOffset);
            int roof=Roof(p);
            var band=new Rect(p.WorldOffset.x,p.WorldOffset.y+ground,
                              p.WorldSize.x,roof);
            __state=new WorldDetailSave.OverworldCell{
                poly=new Polygon(band),zoneType=SubWorld.ZoneType.Wasteland,tags=new TagSet()
            };
            map.Add(__state);
        }
        static void Finalizer(WorldDetailSave.OverworldCell __state)
        {
            if(__state!=null)SaveLoader.Instance?.clusterDetailSave?.overworldCells?.Remove(__state);
        }
    }
}
