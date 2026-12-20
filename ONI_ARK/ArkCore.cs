using UnityEngine;

namespace ONI_ARK
{
    // Power demand must not veto a delivery needed by the traction drive.
    [HarmonyLib.HarmonyPatch(typeof(ManualDeliveryKG),nameof(ManualDeliveryKG.Pause))]
    static class ArkFuelDelivery
    {
        static bool Prefix(ManualDeliveryKG __instance,bool __0,string __1)=>
            !__0||__1!="Circuit has sufficient energy"||__instance.RequestedItemTag!=Originium.Fuel;
    }

    // Use ONI's generator, battery threshold, delivery errand and power port.
    // Both the generator and the drive draw from this same physical storage.
    public sealed class ArkCoreConfig:IBuildingConfig
    {
        readonly GeneratorConfig model=new GeneratorConfig();
        public override BuildingDef CreateBuildingDef()
        {
            const string key="STRINGS.BUILDINGS.PREFABS.ARKCORE.";
            Strings.Add(key+"NAME","罗德岛 · 源石动力炉");
            Strings.Add(key+"DESC","新开局装满 4,500 kg 源石，可连续发电 75 周期。行驶会额外消耗源石，干员可采矿补给。");
            Strings.Add(key+"EFFECT","每格消耗 1 kg 源石。接线后可发电 800 W，工作时消耗 0.1 kg/s。可用自动化控制发电。");
            var d=BuildingTemplates.CreateBuildingDef(Originium.Engine,3,3,"generatorphos_kanim",
                100,30f,new[]{800f},new[]{"Metal"},1600f,BuildLocationRule.OnFloor,
                default(EffectorValues),default(EffectorValues),.2f);
            d.RequiresPowerOutput=true;d.GeneratorWattageRating=Originium.Watts;
            d.GeneratorBaseCapacity=Originium.Watts;d.PowerOutputOffset=new CellOffset(0,0);
            d.LogicInputPorts=LogicOperationalController.CreateSingleInputPortList(new CellOffset(0,0));
            d.ViewMode=OverlayModes.Power.ID;d.AudioCategory="HollowMetal";
            d.SelfHeatKilowattsWhenActive=1f;d.ContinuouslyCheckFoundation=false;
            d.Invincible=true;d.Repairable=false;d.Overheatable=false;
            return d;
        }
        public override void ConfigureBuildingTemplate(GameObject go,Tag tag)
        {
            model.ConfigureBuildingTemplate(go,tag);
            ConfigureFuel(go);
        }
        internal static void ConfigureFuel(GameObject go)
        {
            var store=go.GetComponent<Storage>();
            store.capacityKg=Originium.Capacity;store.showInUI=true;
            var delivery=go.GetComponent<ManualDeliveryKG>();
            delivery.RequestedItemTag=Originium.Fuel;
            // The drive must accept fuel even if the generator lacks coolant or a circuit.
            delivery.operationalRequirement=Operational.State.Functional;
            delivery.capacity=store.capacityKg;delivery.refillMass=100f;
            var engine=go.GetComponent<EnergyGenerator>();
            engine.formula=new EnergyGenerator.Formula{
                inputs=new[]{new EnergyGenerator.InputItem(Originium.Fuel,Originium.Rate,Originium.Capacity)},
                outputs=new EnergyGenerator.OutputItem[0],meterTag=Originium.Fuel
            };
        }
        public override void DoPostConfigureComplete(GameObject go)=>model.DoPostConfigureComplete(go);
    }
}
