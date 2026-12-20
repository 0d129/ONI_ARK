using System.Collections.Generic;
using Database;
using HarmonyLib;
using TUNING;

namespace ONI_ARK
{
    // Skin is the stable identity used by our own personality registration.
    // Keep interests in the native generation pipeline, before trait conflicts
    // and starting levels are resolved. Existing colonists are never rewritten.
    internal sealed class ArkDossier
    {
        internal readonly string Main,Support,Talent,Brief;
        ArkDossier(string main,string support,string talent,string brief)
        {Main=main;Support=support;Talent=talent;Brief=brief;}

        static readonly Dictionary<int,ArkDossier> records=new Dictionary<int,ArkDossier>{
            {11041,new ArkDossier("Hauling","Technicals","Twinkletoes","企鹅物流资深信使。负责联络和押运，适合在机房与仓库之间快速补给。")},
            {10120,new ArkDossier("MedicalAid","Farming","BedsideManner","行动预备组 A1 医疗干员。关心队员的饮食与健康，负责病房护理和食材栽培。")},
            {1150,new ArkDossier("Building","Mining","StrongArm","重装干员，爱好棒球。擅长负重和防守，适合开凿通路、加固舱壁。")},
            {10172,new ArkDossier("Research","Hauling","FastLearner","喀兰贸易董事长，长于战略规划和贸易调度。可负责研究与物资周转。")},
            {10181,new ArkDossier("Farming","MedicalAid","GreenThumb","罗德岛疗养庭院的管理者。栽培芳香植物，为医疗组提供支持。")},
            {10185,new ArkDossier("Cooking","Art","GrantSkill_Cooking1","曾在伦蒂尼姆实习制作甜点。可接手厨房，也擅长精细装饰。")},
            {10190,new ArkDossier("Ranching","Hauling","GrantSkill_Ranching1","在叙拉古荒野生活过的猎人。熟悉动物习性，懂得回收和储存物资。")},
            {10196,new ArkDossier("Cooking","MedicalAid","GrantSkill_Cooking1","乌萨斯学生自治团成员。备好热食，也照料需要恢复体力的同伴。")},
            {10293,new ArkDossier("Technicals","Research","Greasemonkey","来自伊比利亚，常做药剂实验。适合操作精炼设备，研究材料的加工方法。")},
            {10298,new ArkDossier("MedicalAid","Research","GrantSkill_Medicine2","毕业于帕勒莫市立医科学院。负责医疗急救，也可参与药理研究。")},
            {10347,new ArkDossier("Basekeeping","Hauling","Twinkletoes","前哥伦比亚辅警，反应敏捷。负责巡检、清理通道及紧急物资运送。")},
            {10405,new ArkDossier("Research","Basekeeping","NightOwl","来自切尔诺伯格，承担舰内巡逻任务。擅长甄别线索，适合研究和夜间巡检。")}
        };
        internal static ArkDossier For(int skin)=>records.TryGetValue(skin,out var d)?d:null;
        internal static ArkDossier For(Personality p)=>p!=null&&Recruitment.Pool.Contains(p)?For(p.headShape):null;
    }

    [HarmonyPatch(typeof(MinionStartingStats),"GenerateStats")]
    internal static class ArkTalent
    {
        internal static void Prefix(MinionStartingStats __instance,ref string guaranteedTraitID)
        {
            if(!string.IsNullOrEmpty(guaranteedTraitID))return;
            var d=ArkDossier.For(__instance.personality);
            if(d!=null&&Db.Get().traits.TryGet(d.Talent)!=null&&DUPLICANTSTATS.GetTraitVal(d.Talent).id==d.Talent)
                guaranteedTraitID=d.Talent;
        }
    }

    [HarmonyPatch(typeof(MinionStartingStats),"GenerateAptitudes")]
    internal static class ArkInterests
    {
        internal static void Postfix(MinionStartingStats __instance,string guaranteedAptitudeID)
        {
            var d=ArkDossier.For(__instance.personality);
            if(d==null)return;
            var groups=Db.Get().SkillGroups.resources;
            var main=groups.Find(g=>g.Id==d.Main&&g.allowAsAptitude);
            var support=groups.Find(g=>g.Id==d.Support&&g.allowAsAptitude);
            if(main==null||support==null)return;
            var list=__instance.skillAptitudes;
            var chosen=groups.Find(g=>g.Id==guaranteedAptitudeID);
            list.Clear();
            list[main]=list[support]=DUPLICANTSTATS.APTITUDE_BONUS;
            if(chosen!=null)list[chosen]=DUPLICANTSTATS.APTITUDE_BONUS;
        }
    }
}
