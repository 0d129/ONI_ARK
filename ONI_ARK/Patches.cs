using System.Collections.Generic;
using System.Reflection;
using Database;
using HarmonyLib;
using Klei.AI;

namespace ONI_ARK
{
    [HarmonyPatch(typeof(Db), nameof(Db.Initialize))]
    public static class Patches
    {
        internal const string Animation = "char_150_snakek_kanim";
        internal const int Skin = 1150;
        private const string PersonalityKey = "MY_UNIQUE_DUPE_001";

        private static readonly Dictionary<KAnim.Build,int> Builds = new Dictionary<KAnim.Build,int>();
        internal static int Id(KAnim.Build build) =>
            build != null && Builds.TryGetValue(build,out var id) ? id : 0;

        public static void Postfix()
        {
            var db = Db.Get();
            Builds.Clear();
            Recruitment.Reset();
            var template = db.Personalities.GetPersonalityFromNameStringKey("Meep");
            if (template == null) return;
            ArkTemper.Learn(db.Personalities.resources.FindAll(p => p.model == template.model));
            var s = db.AccessorySlots;
            var parts = new Dictionary<string, AccessorySlot>
            {
                { "headshape", s.HeadShape }, { "mouth", s.Mouth }, { "eyes", s.Eyes },
                { "belt", s.Belt }, { "neck", s.Neck }, { "hair", s.Hair },
                { "hat_hair", s.HatHair }, { "cuff", s.Cuff }, { "foot", s.Foot },
                { "hand_paint", s.Hand }, { "pelvis", s.Pelvis }, { "leg", s.Leg },
                { "leg_skin", s.LegSkin }, { "torso", s.Body }, { "arm_sleeve", s.Arm },
                { "arm_lower_sleeve", s.ArmLower }, { "arm_upper", s.ArmUpperSkin },
                { "arm_lower", s.ArmLowerSkin }
            };

            // CharacterContainer indexes this map directly. A missing outfit ID
            // intentionally selects the character's own default clothing.
            var outfits = typeof(CharacterContainer).GetField("defaultShirtIdxToDefaultOutfitID",
                BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null) as Dictionary<int, string>;
            if (outfits == null)
            {
                Debug.LogWarning("[ONI_ARK] Unsupported outfit selector, skipping registration.");
                return;
            }
            bool Register(int skin, string animation, string key, string display, bool curated)
            {
                if (db.Personalities.GetPersonalityFromNameStringKey(key) != null) return false;
                var anim = Assets.GetAnim(animation);
                if (anim == null || anim.GetData()?.build == null) return false;
                ArkTextures.Attach(animation,anim.mod);
                // Validate the entire set before publishing any accessories.
                var build = anim.GetData().build;
                foreach (var part in parts)
                {
                    string name = part.Key + "_" + skin;
                    HashCache.Get().Add(name);
                    if (build.GetSymbol(name) == null || part.Value.Lookup(name) != null)
                    {
                        Debug.LogWarning("[ONI_ARK] Missing or conflicting accessory " + name);
                        return false;
                    }
                }

                if (!outfits.ContainsKey(skin))
                    outfits.Add(skin, skin.ToString());

                foreach (var part in parts)
                {
                    string name = part.Key + "_" + skin;
                    var accessory = new Accessory(id: name, parent: db.Accessories, slot: part.Value,
                        batchSource: anim.batchTag, symbol: build.GetSymbol(name), animFile: anim);
                    part.Value.accessories.Add(accessory);
                    // Db.Initialize has already collected ResourceTable. Save
                    // loads resolve ResourceRef by GUID there, not via slots.
                    if(accessory.Guid!=null)db.ResourceTable.Add(accessory);
                    db.Accessories.Add(accessory);
                }

                Builds[build] = skin;
                var personality = Create(template,key,display,skin);
                // The game's own starter flag stays with the curated crew. It feeds
                // screens and random draws elsewhere that never read our pool.
                personality.startingMinion = curated;
                db.Personalities.Add(personality);
                if (curated || Recruitment.Everyone) Recruitment.Add(personality);
                return true;
            }
            Register(Skin, Animation, PersonalityKey, "蛇屠箱", true);
            // Keep old test keys resolvable by existing saves, out of the starting roster.
            foreach (string n in new[] { "2", "3" })
            {
                string key = "MY_UNIQUE_DUPE_00" + n;
                if (db.Personalities.GetPersonalityFromNameStringKey(key) == null)
                    db.Personalities.Add(Create(template, key, "测试小人-阿尔法" + n, 0));
            }
            using (var stream = typeof(Patches).Assembly.GetManifestResourceStream("ONI_ARK.roster"))
            {
                if (stream == null) return;
                int total=0, registered=0;
                using (var reader = new System.IO.StreamReader(stream))
                {
                    string line;
                    while ((line=reader.ReadLine()) != null)
                    {
                        var fields = line.Split('\t');
                        if (fields.Length!=4 || !int.TryParse(fields[0],out int id) || id<=Skin) continue;
#if ARK_ONLINE
                        if (!WorkshopLoader.Cache.Active.ContainsKey(id)) continue;
#endif
                        total++;
                        if (Register(id,fields[1]+"_kanim","ONI_ARK_"+fields[1].ToUpperInvariant(),fields[2],fields[3]=="1"))
                            registered++;
                    }
                }
                ArkTextures.Sync();
                Debug.Log("[ONI_ARK] Additional operator registrations "+registered+"/"+total);
                Debug.Log("[ONI_ARK] Recruitable operators: "+Recruitment.Count+(Recruitment.Everyone?" (full set)":" (curated)"));
            }
        }

        private static Personality Create(Personality t, string key, string name, int skin)
        {
            return new Personality(
                name_string_key: key, name: name, Gender: t.genderStringKey,
                PersonalityType: t.personalityType, StressTrait: t.stresstrait,
                JoyTrait: t.joyTrait, StickerType: t.stickerType, CongenitalTrait: t.congenitaltrait,
                headShape: skin != 0 ? skin : t.headShape, mouth: skin != 0 ? skin : t.mouth,
                neck: skin != 0 ? skin : t.neck, eyes: skin != 0 ? skin : t.eyes,
                hair: skin != 0 ? skin : t.hair, body: skin != 0 ? skin : t.body,
                belt: skin != 0 ? skin : t.belt, cuff: skin != 0 ? skin : t.cuff,
                foot: skin != 0 ? skin : t.foot, hand: skin != 0 ? skin : t.hand,
                pelvis: skin != 0 ? skin : t.pelvis, leg: skin != 0 ? skin : t.leg,
                arm_skin: skin != 0 ? skin : t.arm_skin, leg_skin: skin != 0 ? skin : t.leg_skin,
                description: ArkDossier.For(skin)?.Brief ?? (skin == 0 ? t.description : "罗德岛人事档案 · " + name),
                isStartingMinion: skin != 0, graveStone: t.graveStone,
                model: t.model, SpeechMouth: t.speech_mouth);
        }
    }
}
