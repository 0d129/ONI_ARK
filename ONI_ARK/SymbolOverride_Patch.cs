using HarmonyLib;

namespace ONI_ARK
{
    [HarmonyPatch(typeof(SymbolOverrideController), nameof(SymbolOverrideController.AddSymbolOverride),
        new System.Type[] { typeof(HashedString), typeof(KAnim.Build.Symbol), typeof(int) })]
    public static class SymbolOverride_Patch
    {
        // MinionIdentity normally looks up cheeks in the vanilla head atlas.
        public static bool Prefix(SymbolOverrideController __instance, HashedString target_symbol,
            ref KAnim.Build.Symbol source_symbol)
        {
            if (source_symbol != null || target_symbol != new HashedString("snapto_cheek"))
                return true;

            var accessories = __instance.GetComponent<Accessorizer>();
            if (accessories == null)
                return true;
            var mouth = accessories.GetAccessory(Db.Get().AccessorySlots.Mouth);
            var build = mouth?.symbol?.build;
            int skin = Patches.Id(build);
            if (skin == 0 || mouth.symbol != build.GetSymbol("mouth_" + skin)) return true;
            source_symbol = build.GetSymbol("cheek_" + skin);
            if (source_symbol != null)
                return true;
            Debug.LogWarning("[ONI_ARK] Missing Cuora cheek, skipping overlay.");
            return false;
        }
    }
}
