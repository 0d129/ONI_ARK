using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace ONI_ARK
{
    // In U60 the neutronium veto precedes every building-layer check. Retain
    // the original validation (including occupied cells, ports and world).
    // Only the material comparison for a utility through our keel is different.
    [HarmonyPatch]
    internal static class ArkFeedthrough
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            foreach(var m in AccessTools.GetDeclaredMethods(typeof(BuildingDef)))
                if(!m.IsStatic&&(m.Name=="IsAreaValid"||(m.Name=="IsAreaClear"&&m.GetParameters().Length==9)))
                    yield return m;
        }

        static SimHashes ForUtility(SimHashes actual,BuildingDef def,int c)
        {
            if(actual!=SimHashes.Unobtanium||!ArkDock.Shore(def.ObjectLayer))return actual;
            var ship=Landship.Active;
            if(ship==null||!ship.Aboard(c)||ship.LocalMount(c).y!=0)return actual;
            var floor=Grid.Objects[c,(int)ObjectLayer.FoundationTile];
            return Landship.Locked(floor)?SimHashes.SandStone:actual;
        }

        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions,MethodBase original)
        {
            var code=new List<CodeInstruction>(instructions);
            var grid=AccessTools.Field(typeof(Grid),nameof(Grid.Element));
            var id=AccessTools.Field(typeof(Element),nameof(Element.id));
            for(int i=4;i<code.Count;i++)
            {
                if(!code[i].LoadsConstant((int)SimHashes.Unobtanium)||!code[i-1].LoadsField(id)||
                    code[i-2].opcode!=OpCodes.Ldelem_Ref||!(code[i-3].opcode==OpCodes.Ldloc||code[i-3].opcode.Name.StartsWith("ldloc."))||!code[i-4].LoadsField(grid))continue;
                code.InsertRange(i,new[]{
                    new CodeInstruction(OpCodes.Ldarg_0),code[i-3].Clone(),
                    CodeInstruction.Call(typeof(ArkFeedthrough),nameof(ForUtility))
                });
                return code;
            }
            Debug.LogWarning("[ONI_ARK] No keel utility check found in "+original);
            return code;
        }
    }
}
