using System;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace ONI_ARK
{
    // Keep the stock planet, its animation, the carousel input and DLC badges.
    // Only lay Amiya's portrait over it, from the head atlas already registered.
    [HarmonyPatch(typeof(DestinationAsteroid2),nameof(DestinationAsteroid2.SetAsteroid))]
    internal static class ArkDestination
    {
        const string Layer="Ark Amiya",Operator="char_002_amiya_kanim",Face="arkrelax00";
        static Sprite head;
        static bool warned;
        static void Postfix(ColonyDestinationAsteroidBeltData __0,Image ___asteroidImage)
        {
            var source=___asteroidImage!=null?___asteroidImage.rectTransform:null;
            if(source==null||source.parent==null)return;
            var layer=source.parent.Find(Layer);
            if(layer!=null)layer.gameObject.SetActive(false);
            if(__0==null||!Frontier.Ours(__0.startWorldPath))return;
            try
            {
                if(head==null)
                {
                    if(!Assets.TryGetAnim(Operator,out var anim)||anim==null)return;
                    head=Def.GetSpriteFromKAnimFile(anim,null,null,null,Face,true,Face);
                    if(head==null)return;
                }
                if(layer==null)
                {
                    var root=new GameObject(Layer,typeof(RectTransform),typeof(LayoutElement));
                    root.GetComponent<LayoutElement>().ignoreLayout=true;
                    root.layer=source.gameObject.layer;
                    layer=root.transform;
                    layer.SetParent(source.parent,false);
                    var obj=new GameObject("Portrait",typeof(RectTransform),typeof(Image));
                    obj.layer=root.layer;
                    var portrait=obj.GetComponent<Image>();
                    portrait.sprite=head;portrait.preserveAspect=true;portrait.raycastTarget=false;
                    var rect=portrait.rectTransform;
                    rect.SetParent(layer,false);
                    // Large and centred, with the planet's rim still visible all round.
                    rect.anchorMin=new Vector2(.17f,.08f);
                    rect.anchorMax=new Vector2(.83f,.86f);
                    rect.offsetMin=rect.offsetMax=Vector2.zero;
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
