using System;
using System.Collections.Generic;
using Database;
using HarmonyLib;

namespace ONI_ARK
{
    // Only personalities whose accessory registration succeeded are added.
    // Keep the game's database intact for world loading and scripted events.
    internal static class Recruitment
    {
        // The standard download ships the twelve curated operators. Whoever has
        // the full set of packs, here or in the offline edition, may recruit all.
        internal static bool Everyone =>
#if ARK_ONLINE
            WorkshopLoader.Cache?.Full == true;
#else
            true;
#endif
        internal static readonly List<Personality> Pool = new List<Personality>();
        internal static int Count => Pool.Count;

        [ThreadStatic] internal static Personality Drawing;
        [ThreadStatic] internal static Personality Requested;

        internal static void Reset()
        {
            Pool.Clear();
            Drawing = Requested = null;
        }

        internal static void Add(Personality p) => Pool.Add(p);

        internal static List<Personality> Choices(CharacterContainer card, List<CharacterContainer> cards)
        {
            var reserved = new HashSet<HashedString>();
            var alive = new HashSet<HashedString>();
            if (cards != null)
                foreach (var other in cards)
                    if (other != null && other != card && other.Stats?.personality != null)
                        reserved.Add(other.Stats.personality.IdHash);
            foreach (var identity in Components.LiveMinionIdentities.Items)
                if (identity != null) alive.Add(identity.personalityResourceId);
            var available = Pool.FindAll(p => !p.Disabled && !reserved.Contains(p.IdHash) && !alive.Contains(p.IdHash));
            // Even a colony with every operator must stay inside the approved pool.
            if (available.Count == 0)
                available = Pool.FindAll(p => !p.Disabled && !reserved.Contains(p.IdHash));
            if (available.Count == 0) available = Pool.FindAll(p => !p.Disabled);
            return available;
        }

        internal static Personality Pick(CharacterContainer card, List<CharacterContainer> cards)
        {
            var choices = Choices(card,cards);
            if (choices.Count == 0)
                throw new InvalidOperationException("[ONI_ARK] No operators registered. Check the DLL and anim/assets package.");
            if (Requested != null && choices.Contains(Requested)) return Requested;
            if (choices.Count > 1 && card.Stats != null) choices.Remove(card.Stats.personality);
            return choices[UnityEngine.Random.Range(0,choices.Count)];
        }
    }

    // The original generator still handles starter restrictions, aptitudes,
    // traits, attributes, outfits and the animation preview.
    [HarmonyPatch(typeof(CharacterContainer),nameof(CharacterContainer.GenerateCharacter))]
    internal static class RecruitCard
    {
        private static void Prefix(CharacterContainer __instance, List<CharacterContainer> ___containers,
            out Personality __state)
        {
            __state = Recruitment.Drawing;
            Recruitment.Drawing = Recruitment.Pick(__instance,___containers);
        }

        private static void Finalizer(Personality __state)
        {
            Recruitment.Drawing = __state;
        }
    }

    [HarmonyPatch(typeof(Personalities),nameof(Personalities.GetRandom),
        new Type[] {typeof(List<Tag>), typeof(bool), typeof(bool)})]
    internal static class RecruitPersonality
    {
        private static bool Prefix(ref Personality __result)
        {
            if (Recruitment.Drawing == null) return true;
            __result = Recruitment.Drawing;
            return false;
        }
    }

    // Some cluster presets insert named duplicants on the following frame.
    [HarmonyPatch(typeof(CharacterContainer),nameof(CharacterContainer.SetMinion))]
    internal static class RecruitPreset
    {
        private static bool Prefix(CharacterContainer __instance, MinionStartingStats __0,
            CharacterSelectionController ___controller)
        {
            if (___controller == null || __0 == null || Recruitment.Pool.Contains(__0.personality)) return true;
            __instance.GenerateCharacter(___controller.IsStarterMinion);
            return false;
        }
    }

    [HarmonyPatch(typeof(CharacterContainer),"SetInfoText")]
    internal static class OperatorCard
    {
        private sealed class Option : IListableOption
        {
            internal readonly Personality Person;
            internal Option(Personality person) { Person=person; }
            public string GetProperName() => Person.Name;
        }

        private static void Postfix(CharacterContainer __instance, CharacterSelectionController ___controller,
            DropDown ___modelDropDown, List<CharacterContainer> ___containers)
        {
            if (!Recruitment.Pool.Contains(__instance.Stats?.personality)) return;
            if (___controller == null || !___controller.IsStarterMinion) return;
            var menu = ___modelDropDown;
            if (menu == null || ReferenceEquals(menu.targetData,__instance)) return;
            // The operator skins all use the standard model. Reuse the native
            // model control, leaving the adjacent aptitude filter independent.
            menu.transform.parent.gameObject.SetActive(true);
            menu.addEmptyRow = true;
            menu.Initialize(new List<IListableOption>(), (item, data) =>
            {
                var previous = Recruitment.Requested;
                try
                {
                    Recruitment.Requested = (item as Option)?.Person;
                    __instance.Reshuffle(true);
                }
                finally { Recruitment.Requested = previous; }
            }, null, (entry, data) =>
            {
                if (entry.image != null) entry.image.sprite = Assets.GetSprite("ui_duplicant_minion_selection");
            }, false, __instance);
            menu.CustomizeEmptyRow("随机招募", Assets.GetSprite("ui_duplicant_any_selection"));
            if (menu.selectedLabel != null) menu.selectedLabel.SetText("干员档案");
            menu.openButton.GetComponent<ToolTip>()?.SetSimpleTooltip("从候选名单中调任一名干员。\n有专属档案的干员由档案决定两项兴趣与一项特长，其余随机生成。另选的技能偏好也会保留。");
            menu.openButton.ClearOnClick();
            menu.openButton.onClick += () =>
            {
                if (!menu.open)
                {
                    var choices = Recruitment.Choices(__instance,___containers);
                    choices.Sort((a,b) => string.Compare(a.Name,b.Name,StringComparison.CurrentCulture));
                    // Avoid destroying hundreds of native row objects on reopen.
                    bool changed = menu.Entries.Count != choices.Count;
                    for (int i=0; !changed && i<choices.Count; ++i)
                        changed = (menu.Entries[i] as Option)?.Person != choices[i];
                    if (changed)
                    {
                        var entries = new List<IListableOption>(choices.Count);
                        foreach (var p in choices) entries.Add(new Option(p));
                        menu.ChangeContent(entries);
                    }
                }
                menu.OnClick();
            };
        }
    }
}
