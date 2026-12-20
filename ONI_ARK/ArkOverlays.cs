using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace ONI_ARK
{
    public sealed partial class Landship
    {
        readonly ArkOverlays overlays=new ArkOverlays();

        internal void RegisterWidget(GameObject owner,GameObject widget)
        {
            // Native overlays recycle the same UI for different buildings.
            overlays.Bind(Aboard(Grid.PosToCell(owner))?owner:null,widget);
        }
    }

    // Keep the original ONI offset, including transformer orientation and
    // multiple text rows. Only X changes on this horizontal map.
    internal sealed class ArkOverlays
    {
        readonly Dictionary<GameObject,(GameObject owner,float dx)> anchors=
            new Dictionary<GameObject,(GameObject,float)>();
        readonly List<GameObject> released=new List<GameObject>();
        internal void Bind(GameObject owner,GameObject widget)
        {
            if(widget==null)return;
            if(owner==null){anchors.Remove(widget);return;}
            anchors[widget]=(owner,widget.transform.position.x-owner.transform.position.x);
        }
        internal void Update(float shift)
        {
            if(anchors.Count==0)return;
            foreach(var pair in anchors)
            {
                var widget=pair.Key;
                var a=pair.Value;
                if(widget==null||a.owner==null||!widget.activeSelf)
                {released.Add(widget);continue;}
                var p=widget.transform.position;
                float x=a.owner.transform.position.x+a.dx+shift;
                if(p.x!=x)widget.transform.position=new Vector3(x,p.y,p.z);
            }
            foreach(var key in released)anchors.Remove(key);
            released.Clear();
        }
    }

    [HarmonyPatch(typeof(OverlayModes.Power),"AddPowerLabels")]
    internal static class ArkWatts
    {
        static void Prefix(int ___freePowerLabelIdx,out int __state)=>__state=___freePowerLabelIdx;
        static void Postfix(KMonoBehaviour __0,int __state,int ___freePowerLabelIdx,List<LocText> ___powerLabels)
        {
            var ship=Landship.Active;
            if(ship==null)return;
            for(int i=__state;i<___freePowerLabelIdx;i++)
                ship.RegisterWidget(__0.gameObject,___powerLabels[i].gameObject);
        }
    }

    [HarmonyPatch(typeof(OverlayModes.Power),"AddBatteryUI")]
    internal static class ArkCharge
    {
        static void Postfix(Battery __0,List<BatteryUI> ___batteryUIList,int ___freeBatteryUIIdx)
        {
            var ship=Landship.Active;
            if(ship!=null&&___freeBatteryUIIdx>0)
                ship.RegisterWidget(__0.gameObject,___batteryUIList[___freeBatteryUIIdx-1].gameObject);
        }
    }

    [HarmonyPatch(typeof(OverlayModes.Crop),"AddCropUI")]
    internal static class ArkHarvest
    {
        static void Postfix(HarvestDesignatable __0,List<GameObject> ___harvestableNotificationList,int ___freeHarvestableNotificationIdx)
        {
            var ship=Landship.Active;
            if(ship!=null&&___freeHarvestableNotificationIdx>0)
                ship.RegisterWidget(__0.gameObject,___harvestableNotificationList[___freeHarvestableNotificationIdx-1]);
        }
    }

    // ONI copies visible entries for hit testing. Correct the source first.
    [HarmonyPatch(typeof(StatusItemRenderer),"RenderEveryTick")]
    internal static class ArkStatus
    {
        internal static void Prefix(StatusItemRenderer.Entry[] ___entries,int ___entryCount)
        {
            var ship=Landship.Active;
            if(ship==null)return;
            float shift=ArkScenery.Moving?.Shift??0;
            for(int i=0;i<___entryCount;i++)
            {
                ref var entry=ref ___entries[i];
                if(!entry.isBuilding||entry.transform==null)continue;
                var p=entry.transform.position;
                if(shift==0&&entry.buildingPos.x==p.x)continue;
                if(ship.Aboard(Grid.PosToCell(entry.transform.gameObject)))
                    entry.buildingPos=new Vector3(p.x+shift,p.y,p.z);
            }
        }
    }

    // Logic overlay creates its own world-space icons when ports enter view.
    [HarmonyPatch]
    internal static class ArkSignal
    {
        static MethodBase TargetMethod()=>AccessTools.Constructor(AccessTools.Inner(typeof(OverlayModes.Logic),"UIInfo"),
            new[]{typeof(ILogicUIElement),typeof(LogicModeUI)});
        static void Postfix(ILogicUIElement __0,GameObject ___instance)
        {
            var ship=Landship.Active;
            if(ship==null||___instance==null)return;
            int cell=__0.GetLogicUICell();
            if(!ship.Aboard(cell))return;
            // Gate ports can occupy the automation layer with no foreground
            // building underneath. Their UI still needs the fractional shift.
            var owner=Grid.Objects[cell,(int)ObjectLayer.LogicGate]??Grid.Objects[cell,(int)ObjectLayer.Building];
            if(owner!=null)ship.RegisterWidget(owner,___instance);
        }
    }

    // Power, pipe and logic sockets are freshly positioned by ONI at draw time.
    [HarmonyPatch]
    internal static class ArkSocket
    {
        static MethodBase TargetMethod()=>AccessTools.Method(typeof(EntityCellVisualizer),"DrawUtilityIcon",
            new[]{typeof(int),typeof(Sprite),typeof(GameObject).MakeByRefType(),typeof(Color),typeof(float),typeof(bool)});
        static void Postfix(int __0,GameObject __2)
        {
            var ship=Landship.Active;
            var moving=ArkScenery.Moving;
            if(ship!=null&&moving!=null&&__2!=null&&ship.Aboard(__0))
                __2.transform.position+=new Vector3(moving.Shift,0,0);
        }
    }
}
