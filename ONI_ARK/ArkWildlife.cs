using HarmonyLib;
using ProcGenGame;
using UnityEngine;

namespace ONI_ARK
{
    // The biome sampler still sees the original surface subworld, even after
    // DoSettleSim replaced its ground with open air and topsoil.
    [HarmonyPatch(typeof(WorldGen),"SpawnMobsAndTemplates")]
    internal static class ArkWildlife
    {
        static void Postfix(WorldGen __instance)
        {
            if(!Frontier.Ours(__instance.Settings?.world?.filePath))return;
            var spawn=__instance.SpawnData;
            if(spawn?.otherEntities==null)return;
            // The pod template keeps no creatures or plants of its own. Any left
            // up here would stand on the road and block the first deployment.
            int height=__instance.GetSize().y-System.Math.Max(0,__instance.Settings.world.hiddenY);
            int soil=Frontier.Surface(height)-Frontier.Soil;
            int removed=spawn.otherEntities.RemoveAll(p=>p!=null&&p.location_y>=soil);
            Debug.Log("[ONI_ARK] Frontier surface habitat removed="+removed+" floor="+(soil+Frontier.Soil));
        }
    }
}
