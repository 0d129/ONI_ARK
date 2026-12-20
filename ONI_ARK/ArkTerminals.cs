using UnityEngine;

namespace ONI_ARK
{
    // Only the blueprint/retrofit installs these terminals. No construction recipes.
    public abstract class ArkTerminalConfig:IBuildingConfig
    {
        protected static BuildingDef Terminal(string id,int height,string anim,string name,string effect)
        {
            string key="STRINGS.BUILDINGS.PREFABS."+id.ToUpperInvariant()+".";
            Strings.Add(key+"NAME","罗德岛 · "+name);
            Strings.Add(key+"DESC","陆行舰底舱固定接口，随舰移动。");
            Strings.Add(key+"EFFECT",effect);
            var d=BuildingTemplates.CreateBuildingDef(id,1,height,anim,100,1f,new[]{100f},new[]{"Metal"},
                9999f,BuildLocationRule.Anywhere,default(EffectorValues),default(EffectorValues),.2f);
            d.Invincible=true;d.Floodable=false;d.Overheatable=false;d.Entombable=false;
            d.ShowInBuildMenu=false;d.Repairable=false;d.ContinuouslyCheckFoundation=false;
            return d;
        }
    }

    public sealed class ArkPowerSocketConfig:ArkTerminalConfig
    {
        public override BuildingDef CreateBuildingDef()
        {
            var d=Terminal(ArkDock.Power,1,"switchpower_kanim","舰载电源接口",
                "接上电线即可从舰内动力系统取电，最大输出 800 W。发电消耗 0.1 kg/s 源石，行驶另耗 1 kg/格。可接自动化信号控制供电。");
            d.DefaultAnimState="on";
            d.RequiresPowerOutput=true;d.GeneratorWattageRating=Originium.Watts;
            d.GeneratorBaseCapacity=Originium.Watts;d.PowerOutputOffset=new CellOffset(0,0);
            d.LogicInputPorts=LogicOperationalController.CreateSingleInputPortList(new CellOffset(0,0));
            d.ViewMode=OverlayModes.Power.ID;
            GeneratedBuildings.RegisterWithOverlay(OverlayScreen.WireIDs,ArkDock.Power);
            return d;
        }
        public override void ConfigureBuildingTemplate(GameObject go,Tag tag)
        {
            var engine=go.AddOrGet<EnergyGenerator>();
            engine.hasMeter=false;engine.SetSliderValue(50f,0);engine.powerDistributionOrder=9;
            var store=go.AddOrGet<Storage>();
            Prioritizable.AddRef(go);
            var delivery=go.AddOrGet<ManualDeliveryKG>();
            delivery.SetStorage(store);
            delivery.choreTypeIDHash=Db.Get().ChoreTypes.PowerFetch.IdHash;
            ArkCoreConfig.ConfigureFuel(go);
        }
        public override void DoPostConfigureComplete(GameObject go)
        {
            go.AddOrGet<LogicOperationalController>();
        }
    }

    public abstract class ArkCargoPortConfig:ArkTerminalConfig
    {
        protected abstract string Id { get; }
        public override BuildingDef CreateBuildingDef()
        {
            bool gas=Id==ArkDock.Gas,rail=Id==ArkDock.Solid;
            var d=Terminal(Id,2,gas?"valvegas_kanim":rail?"conveyorout_kanim":"valveliquid_kanim",
                ArkDock.Label(Id)+"货舱接口","容量 "+ArkDock.Capacity(Id)+" kg。下口装货，上口卸货。靠泊后选择模式，行驶中自动封存。");
            if(rail)d.DefaultAnimState="on";
            d.InputConduitType=d.OutputConduitType=gas?ConduitType.Gas:rail?ConduitType.Solid:ConduitType.Liquid;
            d.UtilityInputOffset=new CellOffset(0,0);d.UtilityOutputOffset=new CellOffset(0,1);
            d.ViewMode=gas?OverlayModes.GasConduits.ID:rail?OverlayModes.SolidConveyor.ID:OverlayModes.LiquidConduits.ID;
            GeneratedBuildings.RegisterWithOverlay(gas?OverlayScreen.GasVentIDs:rail?OverlayScreen.SolidConveyorIDs:OverlayScreen.LiquidVentIDs,Id);
            return d;
        }
        public override void ConfigureBuildingTemplate(GameObject go,Tag tag)
        {
            var store=BuildingTemplates.CreateDefaultStorage(go,false);
            store.capacityKg=ArkDock.Capacity(Id);store.showDescriptor=true;store.showInUI=true;
            store.allowItemRemoval=false;store.showCapacityStatusItem=true;
            store.SetDefaultStoredItemModifiers(Storage.StandardSealedStorage);
            if(Id==ArkDock.Solid)
            {
                var input=go.AddOrGet<SolidConduitConsumer>();
                input.storage=store;input.capacityTag=GameTags.Any;input.capacityKG=0;input.alwaysConsume=true;
                var output=go.AddOrGet<SolidConduitDispenser>();
                output.storage=store;output.alwaysDispense=true;
            }
            else
            {
                var input=go.AddOrGet<ConduitConsumer>();
                input.conduitType=Id==ArkDock.Gas?ConduitType.Gas:ConduitType.Liquid;
                input.storage=store;input.capacityKG=store.capacityKg;input.capacityTag=GameTags.Any;
                input.ignoreMinMassCheck=true;input.forceAlwaysSatisfied=true;
                input.alwaysConsume=true;input.isOn=false;
                var output=go.AddOrGet<ConduitDispenser>();
                output.storage=store;output.conduitType=input.conduitType;
                output.alwaysDispense=true;output.elementFilter=null;output.isOn=false;
            }
            go.AddOrGet<ArkHold>();
        }
        public override void DoPostConfigureComplete(GameObject go){}
    }
    public sealed class ArkGasPortConfig:ArkCargoPortConfig { protected override string Id=>ArkDock.Gas; }
    public sealed class ArkLiquidPortConfig:ArkCargoPortConfig { protected override string Id=>ArkDock.Liquid; }
    public sealed class ArkSolidPortConfig:ArkCargoPortConfig { protected override string Id=>ArkDock.Solid; }
}
