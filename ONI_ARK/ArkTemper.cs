using System.Collections.Generic;
using Database;
using HarmonyLib;
using TUNING;

namespace ONI_ARK
{
    // Every operator is copied from one native personality, whose stress and
    // joy reactions would otherwise be shared by the whole crew. Roll both from
    // the game's own lists each time a candidate is generated. Colonists who
    // have already been hired carry their traits in the save and never come here.
    [HarmonyPatch(typeof(MinionStartingStats),"GenerateTraits")]
    internal static class ArkTemper
    {
        static readonly List<string> stickers=new List<string>();
        // Called before our own personalities are added to the database.
        internal static void Learn(IEnumerable<Personality> natives)
        {
            stickers.Clear();
            foreach(var p in natives)
                if(!string.IsNullOrEmpty(p.stickerType)&&!stickers.Contains(p.stickerType))stickers.Add(p.stickerType);
        }
        // Reactions tied to a DLC belong to its bionic models.
        static Klei.AI.Trait Roll(List<DUPLICANTSTATS.TraitVal> list)
        {
            var known=new List<Klei.AI.Trait>();
            foreach(var t in list)
            {
                if(t.requiredDlcIds!=null&&t.requiredDlcIds.Length>0)continue;
                var trait=Db.Get().traits.TryGet(t.id);
                if(trait!=null)known.Add(trait);
            }
            return known.Count==0?null:known[UnityEngine.Random.Range(0,known.Count)];
        }
        internal static void Postfix(MinionStartingStats __instance)
        {
            if(!Recruitment.Pool.Contains(__instance.personality))return;
            __instance.stressTrait=Roll(DUPLICANTSTATS.STRESSTRAITS)??__instance.stressTrait;
            __instance.joyTrait=Roll(DUPLICANTSTATS.JOYTRAITS)??__instance.joyTrait;
            if(stickers.Count>0)__instance.stickerType=stickers[UnityEngine.Random.Range(0,stickers.Count)];
        }
    }
}
