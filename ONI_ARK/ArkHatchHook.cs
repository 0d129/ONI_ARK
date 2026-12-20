using HarmonyLib;
namespace ONI_ARK
{
    public sealed partial class Landship
    {
        static bool hatchHookReady;
        partial void InstallHatchGuard()
        {
            if(hatchHookReady)return;
            // Patching Door at mod load runs its static initializer before the
            // remote-control animation exists. Install after prefab registration.
            new Harmony("ONI_ARK.Hatch").Patch(AccessTools.Method(typeof(Door),"Sim200ms"),
                prefix:new HarmonyMethod(typeof(ArkHatchGuard),nameof(ArkHatchGuard.Prefix)));
            hatchHookReady=true;
        }
    }
}