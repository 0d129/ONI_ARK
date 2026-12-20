using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace ONI_ARK
{
    // These are scenario-only buildings. No plan-screen recipe or player cost.
    public abstract class ArkMountConfig:IBuildingConfig
    {
        public override BuildingDef CreateBuildingDef()
        {
            var id=GetType().Name.Replace("Config","");
            var spec=Fitting.Types[id];
            string key="STRINGS.BUILDINGS.PREFABS."+id.ToUpperInvariant()+".";
            Strings.Add(key+"NAME","罗德岛 · "+spec.Label);
            Strings.Add(key+"DESC",id=="ArkBalloon"?"甲板绞盘收紧缆绳，黄白色气囊在罗德岛上空标出舰桥的位置。":"工程部负责维护的陆行舰固定部件。");
            Strings.Add(key+"EFFECT","占用舰外空间，随舰移动。当前无额外功能。");
            var d=BuildingTemplates.CreateBuildingDef(id,spec.W,spec.H,"storagelocker_kanim",100,
                1f,new[]{100f},new[]{"Metal"},9999f,BuildLocationRule.Anywhere,
                default(EffectorValues),default(EffectorValues),1f);
            d.ObjectLayer=spec.Layer;
            d.SceneLayer=Grid.SceneLayer.BuildingBack;
            d.Invincible=true;
            d.Overheatable=false;d.Floodable=false;d.Entombable=false;
            d.ContinuouslyCheckFoundation=false;
            d.Repairable=false;
            return d;
        }
        public override void ConfigureBuildingTemplate(GameObject go,Tag prefab_tag)
        {
            GeneratedBuildings.MakeBuildingAlwaysOperational(go);
        }
        public override void DoPostConfigureComplete(GameObject go){go.AddOrGet<ArkMount>();}
    }
    public sealed class ArkCapConfig:ArkMountConfig{}
    public sealed class ArkToeConfig:ArkMountConfig{}
    public sealed class ArkSpineConfig:ArkMountConfig{}
    public sealed class ArkBrowConfig:ArkMountConfig{}
    public sealed class ArkCanopyConfig:ArkMountConfig{}
    public sealed class ArkWebConfig:ArkMountConfig{}
    public sealed class ArkRibConfig:ArkMountConfig{}
    public sealed class ArkJointConfig:ArkMountConfig{}
    public sealed class ArkSillConfig:ArkMountConfig{}
    public sealed class ArkFrameConfig:ArkMountConfig{}
    public sealed class ArkStackConfig:ArkMountConfig{}
    public sealed class ArkPloughConfig:ArkMountConfig{}
    public sealed class ArkBraceConfig:ArkMountConfig{}
    public sealed class ArkRampConfig:ArkMountConfig{}
    public sealed class ArkWindowConfig:ArkMountConfig{}
    public sealed class ArkPoleConfig:ArkMountConfig{}
    public sealed class ArkCraneConfig:ArkMountConfig{}
    public sealed class ArkDishConfig:ArkMountConfig{}
    public sealed class ArkDomeConfig:ArkMountConfig{}
    public sealed class ArkBalloonConfig:ArkMountConfig{}
    public sealed class ArkSolarConfig:ArkMountConfig{}
    public sealed class ArkExhaustConfig:ArkMountConfig{}
    public sealed class ArkRadioConfig:ArkMountConfig{}
    public sealed class ArkTailConfig:ArkMountConfig{}
    public sealed class ArkSkirtConfig:ArkMountConfig{}
    public sealed class ArkGearConfig:ArkMountConfig{}
    public sealed class ArkTrackConfig:ArkMountConfig{}

    [HarmonyPatch(typeof(GeneratedBuildings),nameof(GeneratedBuildings.LoadGeneratedBuildings))]
    static class MountRegistration
    {
        static void Prefix(ref List<Type> __0)
        {
            var all=new List<Type>(__0);
            if(!all.Contains(typeof(ArkCoreConfig)))all.Add(typeof(ArkCoreConfig));
            foreach(string id in Fitting.Types.Keys.Concat(ArkDock.Layout(false).Select(p=>p.Id)))
            {
                var type=typeof(ArkMount).Assembly.GetType("ONI_ARK."+id+"Config",true);
                if(!all.Contains(type))all.Add(type);
            }
            __0=all;
        }
    }

    public sealed class ArkMount:KMonoBehaviour
    {
        SpriteRenderer view;
        int first;
        protected override void OnSpawn()
        {
            base.OnSpawn();
            var anim=GetComponent<KBatchedAnimController>();
            if(anim!=null){anim.TintColour=new Color32(0,0,0,0);anim.enabled=false;}
            EnsureView();
        }
        // Paint can run in the same LateUpdate as a transfer, before the new
        // building's OnSpawn. Give the replacement its sprite in that frame.
        void EnsureView()
        {
            if(view!=null)return;
            var b=GetComponent<BuildingComplete>();
            first=b.PlacementCells.Min();
            var obj=new GameObject(b.Def.PrefabID+" sprite");
            obj.transform.SetParent(transform,false);
            obj.transform.position=Grid.CellToPosLBC(first,Grid.SceneLayer.BuildingBack);
            view=obj.AddComponent<SpriteRenderer>();
        }
        void LateUpdate()
        {
            var art=Landship.Active?.Art;
            if(view!=null&&view.sprite==null&&art!=null)
            {
                var pos=Landship.Active.LocalMount(first);
                Bind(art,pos.x,pos.y);
            }
        }
        internal void Bind(ArkScenery art,int x,int y)
        {
            EnsureView();
            if(view.sprite!=null)return;
            view.sprite=art.Image(x,y);
            if(view.sprite==null)return;
            // The building still owns the renderer. Use one shared visual
            // transform for all the cuts, including the frame of a transfer.
            view.transform.SetParent(art.Deck,false);
            view.transform.localScale=Vector3.one;
            view.transform.localPosition=new Vector3(x,y,0);
            art.Exterior(view,ArkScenery.ExteriorLayer.Mount);
        }
        protected override void OnCleanUp()
        {
            if(view!=null&&view.transform.parent!=transform)
            {
                view.enabled=false;
                UnityEngine.Object.Destroy(view.gameObject);
            }
            base.OnCleanUp();
        }
    }
    // Native Building slots protect the normal layer. Check other layers as
    // well, including a multi-cell footprint whose origin is outside a mount.
    [HarmonyPatch]
    static class MountReservation
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            foreach(var m in typeof(BuildingDef).GetMethods())
            {
                var a=m.GetParameters();
                if(((m.Name=="IsValidPlaceLocation"&&a.Length==6)||(m.Name=="IsValidBuildLocation"&&a.Length==5))&&
                    a[1].ParameterType==typeof(int))yield return m;
            }
        }
        static void Postfix(BuildingDef __instance,int __1,Orientation __2,ref string __4,ref bool __result)
        {
            var ship=Landship.Active;
            if(!__result||ship==null)return;
            foreach(var offset in __instance.PlacementOffsets)
            {
                int c=Grid.OffsetCell(__1,Rotatable.GetRotatedCellOffset(offset,__2));
                if(!ship.Reserved(c)||(ship.LocalMount(c).y<0&&ArkDock.Shore(__instance.ObjectLayer)))continue;
                __result=false;__4="陆行舰部件占用此处";return;
            }
        }
    }
}
