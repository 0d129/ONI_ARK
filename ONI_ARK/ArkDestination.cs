using System;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace ONI_ARK
{
    // Keep the stock planet animation, carousel input and DLC badges.
    // Only add two non-interactive images from the already registered head atlases.
    [HarmonyPatch(typeof(DestinationAsteroid2),nameof(DestinationAsteroid2.SetAsteroid))]
    internal static class ArkDestination
    {
        static readonly string[] operators={"char_002_amiya","char_003_kalts"};
        static readonly Sprite[] heads=new Sprite[2];
        static bool warned;
        static void Postfix(ColonyDestinationAsteroidBeltData __0,Image ___asteroidImage)
        {
            if(___asteroidImage==null)return;
            var source=___asteroidImage.rectTransform;
            var parent=source.parent;
            if(parent==null)return;
            var layer=parent.Find("Ark Expedition Pair");
            if(layer!=null)layer.gameObject.SetActive(false);
            if(__0==null||!Frontier.Ours(__0.startWorldPath))return;
            try
            {
                for(int i=0;i<2;i++)
                {
                    if(heads[i]!=null)continue;
                    if(!Assets.TryGetAnim(operators[i]+"_kanim",out var anim)||anim==null)return;
                    heads[i]=Def.GetSpriteFromKAnimFile(anim,null,null,null,"arkrelax00",true,"arkrelax00");
                    if(heads[i]==null)return;
                }
                if(layer==null)
                {
                    var root=new GameObject("Ark Expedition Pair",typeof(RectTransform),typeof(LayoutElement));
                    root.GetComponent<LayoutElement>().ignoreLayout=true;
                    root.layer=source.gameObject.layer;
                    layer=root.transform;
                    layer.SetParent(parent,false);
                    for(int i=0;i<2;i++)
                    {
                        var obj=new GameObject(operators[i],typeof(RectTransform),typeof(Image));
                        obj.layer=root.layer;
                        var badge=obj.GetComponent<Image>();
                        badge.raycastTarget=false;badge.preserveAspect=true;badge.sprite=heads[i];
                        var rect=badge.rectTransform;
                        rect.SetParent(layer,false);
                        rect.anchorMin=new Vector2(i==0?.39f:.615f,.105f);
                        rect.anchorMax=new Vector2(i==0?.64f:.865f,i==0?.46f:.39f);
                        rect.offsetMin=rect.offsetMax=Vector2.zero;
                    }
                }
                var r=(RectTransform)layer;
                r.anchorMin=source.anchorMin;r.anchorMax=source.anchorMax;r.pivot=source.pivot;
                r.sizeDelta=source.sizeDelta;r.anchoredPosition=source.anchoredPosition;
                r.localScale=source.localScale;
                layer.gameObject.SetActive(true);
            }
            catch(Exception e)
            {
                if(layer!=null)layer.gameObject.SetActive(false);
                if(!warned)Debug.LogWarning("[ONI_ARK] Expedition icon "+e);
                warned=true;
            }
        }
    }
}
