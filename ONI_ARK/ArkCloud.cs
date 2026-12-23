using System.Collections.Generic;
using ElementData;
using HarmonyLib;
using UnityEngine;

namespace ONI_ARK
{
    // A solid stand-in for the cloud while a new map settles, and the marker in
    // the side wall afterwards. See ArkVeil for the row the colony lives with.
    [HarmonyPatch(typeof(ElementLoader),nameof(ElementLoader.CollectElementsFromYAML))]
    static class ArkCloud
    {
        internal const string Name="ONIArkCloud";
        internal static readonly SimHashes Id=(SimHashes)Hash.SDBMLower(Name);
        static void Postfix(List<ElementEntry> __result)
        {
            Originium.Register(__result);
            const string key="STRINGS.ELEMENTS.ONIARKCLOUD.";
            Strings.Add(key+"NAME","云层");
            Strings.Add(key+"DESC","隔绝太空与地表大气的稳定云层。只挡气体，建筑、液体和火箭均可穿过。");
            if(__result.Exists(e=>e.elementId==Name))return;
            var cloud=Frontier.Copy(__result.Find(e=>e.elementId=="Unobtanium"));
            cloud.elementId=Name;
            cloud.localizationID=key+"NAME";
            cloud.description=key+"DESC";
            cloud.highTempTransitionTarget=Name;
            cloud.lightAbsorptionFactor=0f;
            cloud.radiationAbsorptionFactor=0f;
            cloud.hardness=255;
            __result.Add(cloud);
        }
    }

    [HarmonyPatch(typeof(ElementLoader),nameof(ElementLoader.Load))]
    static class CloudMaterial
    {
        static void Postfix()
        {
            Originium.Material();
            var e=ElementLoader.FindElementByHash(ArkCloud.Id);
            if(e==null)return;
            var s=e.substance;
            var template=ElementLoader.FindElementByHash(SimHashes.Diamond).substance;
            s.material=template.material;
            s.anim=template.anim;
            s.colour=new Color32(213,232,240,88);
            s.uiColour=new Color32(199,224,239,255);
            // The visible band has its own translucent sprite. Never hide other terrain.
            AccessTools.Field(typeof(Substance),"renderedByWorld")?.SetValue(s,false);
            Debug.Log("[ONI_ARK] Cloud element "+e.idx+" hardness="+e.hardness+" absorption="+e.lightAbsorptionFactor);
        }
    }
}
