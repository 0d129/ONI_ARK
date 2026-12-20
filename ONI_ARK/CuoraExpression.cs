using System;
using HarmonyLib;
using UnityEngine;

namespace ONI_ARK
{
    // Speech and blinking can write directly to the GPU slots after accessory
    // selection. Skip only their drawing steps, not speech or state updates.
    [HarmonyPatch(typeof(SpeechMonitor.Instance), nameof(SpeechMonitor.Instance.DrawMouth))]
    internal static class CuoraMouth
    {
        private static bool Prefix(SpeechMonitor.Instance __instance) =>
            !CuoraExpression.OwnsFace(__instance.SymbolOverrideController);
    }

    [HarmonyPatch(typeof(BlinkMonitor), nameof(BlinkMonitor.UpdateBlinking))]
    internal static class CuoraBlink
    {
        private static bool Prefix(BlinkMonitor.Instance __0) =>
            !CuoraExpression.OwnsFace(__0.SymbolOverrideController);
    }

    [HarmonyPatch(typeof(FaceGraph), nameof(FaceGraph.ApplyShape), new Type[0])]
    internal static class CuoraShape
    {
        private static bool Prefix(FaceGraph __instance) => !CuoraExpression.OwnsFace(__instance);
    }

    [HarmonyPatch(typeof(MinionIdentity), "OnSpawn")]
    internal static class CuoraSpawn
    {
        private static void Postfix(MinionIdentity __instance)
        {
            var accessories = __instance.GetComponent<Accessorizer>();
            if (accessories == null || __instance.GetComponent<CuoraExpression>() != null)
                return;
            var head = accessories.GetAccessory(Db.Get().AccessorySlots.HeadShape)?.symbol;
            if (head == null || Patches.Id(head.build) == 0 || head != head.build.GetSymbol("headshape_" + Patches.Id(head.build)))
                return;
            var body=__instance.GetComponent<KBatchedAnimController>();
            if(body!=null){body.animScale*=1.1f;body.SetDirty();}
            // Older, static-only packs stay usable.
            if (head.build.GetSymbol("arkrelax00") == null)
                return;
            __instance.gameObject.AddComponent<CuoraExpression>().Bind(accessories, head);
        }
    }

    // Only the four head view slots change. The base animation owns all timing
    // of limbs, contact points, draw order and facing direction.
    public sealed class CuoraExpression : MonoBehaviour
    {
        private static readonly HashedString Target = "snapto_headshape";
        private const int Priority = 1;
        private Accessorizer accessories;
        private KBatchedAnimController controller;
        private SymbolOverrideController overrides;
        private KAnim.Build.Symbol original;
        private KAnim.Build.Symbol last;
        private KAnim.Build.Symbol[][] tracks;
        private KAnim.Anim previous;
        private int track;
        private float elapsed;
        private int writtenVersion;
        private CuoraFacing facing;

        internal static bool OwnsFace(Component owner)
        {
            if (owner == null)
                return false;
            var player = owner.GetComponent<CuoraExpression>();
            return player != null && player.isActiveAndEnabled && player.tracks != null &&
                player.accessories != null &&
                player.accessories.GetAccessory(Db.Get().AccessorySlots.HeadShape)?.symbol == player.original;
        }

        internal void Bind(Accessorizer owner, KAnim.Build.Symbol head)
        {
            controller = GetComponent<KBatchedAnimController>();
            overrides = GetComponent<SymbolOverrideController>();
            accessories = owner;
            original = head;
            facing = new CuoraFacing(head.build, owner, overrides);
            tracks = new[] { Read("relax",30), Read("move",30), Read("interact",18), Read("sleep",32) };
            Debug.Log("[ONI_ARK] Operator face ready.");
        }

        private KAnim.Build.Symbol[] Read(string name, int count)
        {
            var frames = new KAnim.Build.Symbol[count];
            for (int i = 0; i < count; i++)
                frames[i] = original.build.GetSymbol("ark" + name + i.ToString("D2")) ?? original;
            return frames;
        }

        private static int Select(KAnim.Anim anim)
        {
            var bank = anim.animFile.name;
            if (bank.IndexOf("sleep", StringComparison.OrdinalIgnoreCase) >= 0 && anim.name == "working_loop")
                return 3;
            if (anim.name == "idle_emote" || bank.IndexOf("react_wave", StringComparison.OrdinalIgnoreCase) >= 0)
                return 2;
            return bank.IndexOf("loco_", StringComparison.OrdinalIgnoreCase) >= 0 ? 1 : 0;
        }

        private void Update()
        {
            if (controller == null || overrides == null || accessories == null || tracks == null)
                return;
            var anim = controller.GetCurrentAnim();
            if (anim == null || (SpeedControlScreen.Instance != null && SpeedControlScreen.Instance.IsPaused))
                return;
            if (anim != previous)
            {
                previous = anim;
                int next = Select(anim);
#if CUORA_TEST
                Debug.Log("[ONI_ARK] QA " + anim.animFile.name + "/" + anim.name + " face=" + next);
#endif
                if (track != next)
                    elapsed = 0;
                track = next;
            }
            var frames = tracks[track];
            float fps = track == 3 ? 8f : 15f;
            elapsed = (elapsed + Time.deltaTime * fps) % frames.Length;
            var symbol = frames[(int)elapsed];
            bool changed = writtenVersion != overrides.version;
            if (last != null && changed && !StillOwnsSlot())
                last = null;
            if (accessories.GetAccessory(Db.Get().AccessorySlots.HeadShape)?.symbol != original)
            {
                Clear();
                return;
            }
            // A body turn can occur between face samples, or while the
            // character looks over her shoulder. Always evaluate it first.
            facing.Sync(controller, anim, changed);
            writtenVersion = overrides.version;
            if (symbol == last) return;
            // Do not displace another mod's override at this priority.
            if (last == null && overrides.GetSymbolOverrideIdx(Target, Priority) >= 0)
                return;
            overrides.AddSymbolOverride(Target, symbol, Priority);
            writtenVersion = overrides.version;
            last = symbol;
        }

        private bool StillOwnsSlot()
        {
            int i = overrides.GetSymbolOverrideIdx(Target, Priority);
            return i >= 0 && overrides.GetSymbolOverrides[i].sourceSymbol == last;
        }

        internal void ApplyLegs(SymbolOverrideController source)
        {
            if (source == overrides && source.version == writtenVersion && controller != null)
                facing?.ApplyLegs(controller);
        }

        private void Clear()
        {
            if (overrides != null)
                facing?.Clear();
            if (last != null && overrides != null && StillOwnsSlot())
                overrides.RemoveSymbolOverride(Target, Priority);
            last = null;
        }

        private void OnDisable() => Clear();
    }
}
