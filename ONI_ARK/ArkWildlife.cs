using HarmonyLib;
using ProcGenGame;
using UnityEngine;

namespace ONI_ARK
{
    // The biome sampler still sees the original surface subworld, even after
    // DoSettleSim replaced its regolith with our own road and sealed aquifers.
    [HarmonyPatch(typeof(WorldGen),"SpawnMobsAndTemplates")]
    internal static class ArkWildlife
    {
        static void Postfix(WorldGen __instance)
        {
            if(!Frontier.Ours(__instance.Settings?.world?.filePath))return;
            var spawn=__instance.SpawnData;
            if(spawn?.otherEntities==null)return;
            int surface=spawn.baseStartPos.y-2;
            bool Replaced(TemplateClasses.Prefab p)=>p!=null&&ArkRoute.Displaced(p.id,p.location_y-surface);
            int removed=spawn.otherEntities.RemoveAll(Replaced)+(spawn.pickupables?.RemoveAll(Replaced)??0);
            Debug.Log("[ONI_ARK] Frontier surface habitat removed="+removed+" floor="+surface);
        }
    }
}
