using UnityEngine;

namespace ONI_ARK
{
    public sealed partial class Landship
    {
        [KSerialization.Serialize] bool provisioned;

        // Use the initial bunker-fill window so loading a legacy colony or
        // commissioning a replacement socket cannot award a second shipment.
        void Provision()
        {
            if(!assembled||!firstFillPending||provisioned)return;
            provisioned=true;
            int cell=Cell(position,9);
            Drop(BasicSingleHarvestPlantConfig.SEED_ID,24);
            Drop(FieldRationConfig.ID,6);

            void Drop(string id,int count)
            {
                var item=Scenario.SpawnPrefab(cell,0,0,id,Grid.SceneLayer.Ore);
                if(item==null)
                {
                    Debug.LogWarning("[ONI_ARK] Missing starter supply "+id);
                    return;
                }
                item.SetActive(true);
                var element=item.GetComponent<PrimaryElement>();
                element.Units=count;
                element.Temperature=295.15f;
                Debug.Log("[ONI_ARK] Starter supply "+id+" x"+count+" cell "+cell);
            }
        }
    }
}
