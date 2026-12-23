using HarmonyLib;
using UnityEngine;

namespace ONI_ARK
{
    // The cloud row holds no matter. Its cells are empty but gas-tight, so
    // buildings, tiles, liquids, critters and rockets all pass freely. World
    // generation still writes the solid cloud element, which keeps the air in
    // while the map settles. The first load swaps it for this property.
    internal static class ArkVeil
    {
        internal const byte GasTight=1; // Sim.Cell.Properties.GasImpermeable
        // Inside the neutronium side wall. Survives as a marker of the map's age.
        internal const int Marker=2;
        static int first=-1,last=-2;
        internal static bool Holds(int c)=>c>=first&&c<=last;
        internal static void Release(){first=-1;last=-2;}
        static void Fill(int c,SimHashes id,float mass)=>
            SimMessages.ReplaceElement(c,id,CellEventLogger.Instance.TemplateLoader,mass,295.15f,255,0,-1);
        // Idempotent. Runs before the first simulated step of a session and on
        // every tick after it, so nothing can wear a hole into the row.
        internal static void Keep(int start,int width)
        {
            first=start+5;last=start+width-6;
            int mark=start+Marker;
            bool marked=Grid.Element[mark].id==ArkCloud.Id;
            if(!marked&&Grid.Element[mark].id==SimHashes.Unobtanium)Fill(mark,ArkCloud.Id,20000);
            for(int c=first;c<=last;c++)
            {
                var id=Grid.Element[c].id;
                // The oldest maps had a glass roof. Player-built glass is a foundation.
                bool lid=id==ArkCloud.Id||id==SimHashes.Glass&&!Grid.Foundation[c]&&Grid.Solid[c];
                // Never lose the only cell that identifies this map.
                if(lid&&(marked||c!=first+1))Fill(c,SimHashes.Vacuum,0);
                if((Grid.Properties[c]&GasTight)==0)SimMessages.SetCellProperties(c,GasTight,-1);
            }
        }
    }

    // Demolishing a tile clears the properties of its cell. Leave the cloud's own.
    [HarmonyPatch(typeof(SimMessages),nameof(SimMessages.ClearCellProperties))]
    internal static class ArkVeilGuard
    {
        static void Prefix(int __0,ref byte __1)
        {
            if(ArkVeil.Holds(__0))__1=(byte)(__1&~ArkVeil.GasTight);
        }
    }
}
