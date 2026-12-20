using System;
using System.Collections.Generic;

namespace ONI_ARK
{
    // ONI shares both shoes and both legs across views. Torso 20+ is
    // the rear outfit, even in research frames with a forward-facing head.
    internal sealed class CuoraFacing
    {
        private static readonly KAnimHashedString Torso = "torso";
        private static readonly KAnimHashedString Leg = "leg";
        private const int Priority = 1;
        private readonly Accessorizer owner;
        private readonly SymbolOverrideController overrides;
        private readonly Part[] parts;
        private bool rear;
        private bool falling;
        private int stride;
        private readonly double[] dx = new double[4], dy = new double[4];
        private readonly Dictionary<int,KAnim.Build.Symbol> bends = new Dictionary<int,KAnim.Build.Symbol>();
        private readonly KAnim.Build build;
        private readonly KAnim.Build.Symbol fallPelvis;
        private readonly Part legs, pelvis, feet, sleeve, hand;
        private readonly KAnim.Build.Symbol clear, cuff;
        private readonly Dictionary<KAnim.Anim,KAnim.Build.Symbol[]> sequences =
            new Dictionary<KAnim.Anim,KAnim.Build.Symbol[]>();
        private KAnim.Build.Symbol paired;
        private bool walking;
        private readonly LiveLegs live;
        private bool dynamicLegs;
        private int lastIndex = -1;
        private KBatchGroupData lastData;

        private sealed class Part
        {
            public readonly AccessorySlot Slot;
            public readonly HashedString Target;
            public readonly KAnim.Build.Symbol Front, Back;
            public KAnim.Build.Symbol Installed;

            public Part(KAnim.Build build, AccessorySlot slot, string name)
            {
                Slot = slot;
                Target = name;
                Front = build.GetSymbol(name + "_" + Patches.Id(build));
                Back = build.GetSymbol("arkback" + name.Replace("_", ""));
            }
        }

        internal CuoraFacing(KAnim.Build build, Accessorizer owner, SymbolOverrideController overrides)
        {
            this.owner = owner;
            this.overrides = overrides;
            this.build = build;
            if (build.GetSymbol("arkbackfoot") == null) return;
            live = new LiveLegs(Patches.Id(build));
            var slots = Db.Get().AccessorySlots;
            legs = new Part(build, slots.Leg, "leg");
            pelvis = new Part(build, slots.Pelvis, "pelvis");
            feet = new Part(build, slots.Foot, "foot");
            sleeve = new Part(build, slots.ArmLower, "arm_lower_sleeve");
            hand = new Part(build, slots.Hand, "hand_paint");
            clear = build.GetSymbol("arkgaitclear");
            cuff = build.GetSymbol("arkwalkcuff");
            fallPelvis = build.GetSymbol("arkfallpelvis");
            parts = new[] {
                feet, legs, pelvis, new Part(build, slots.Arm, "arm_sleeve"), sleeve, hand
            };
        }

        // Mirrors tools/stride.py. Project the torso's up vector through
        // the inverse leg basis, including reflection. Each ordinal has
        // just one texture, so sum the vectors if both legs share it.
        private int Stride(KBatchGroupData data, KAnim.Anim.Frame frame, Matrix2x3 t)
        {
            for (int i=0;i<4;i++) dx[i]=dy[i]=0;
            for (int i=0;i<frame.numElements;i++)
            {
                var e=data.GetFrameElement(frame.firstElementIdx+i);
                int j=e.frame;
                if (e.symbol!=Leg || j<0 || j>=4) continue;
                var m=e.transform;
                double a=m.m00,b=m.m10,c=m.m01,d=m.m11;
                int sign=a*d>=b*c ? 1 : -1;
                dx[j]+=sign*(c*t.m11-d*t.m01);
                dy[j]+=sign*(a*t.m11-b*t.m01);
            }
            int code=0;
            for (int j=0;j<4;j++)
            {
                if (dx[j]==0 && dy[j]==0) continue;
                double angle=Math.Atan2(dx[j],dy[j])*180/Math.PI;
                if (Math.Abs(angle)<=30) continue;
                int step=Math.Min(5,(int)(Math.Abs(angle)/25));
                code|=(step+(angle<0 ? 5 : 0))<<(4*j);
            }
            return code;
        }

        private KAnim.Build.Symbol BentLegs()
        {
            int key = stride | (rear ? 65536 : 0);
            if (!bends.TryGetValue(key, out var symbol))
            {
                symbol = build.GetSymbol((rear ? "arkbstride" : "arkfstride") + stride);
                bends[key] = symbol;
            }
            return symbol;
        }

        // Only these six native clips have baked pelvis-local leg pairs.
        // Index by the actual ONI frame, including pause and speed changes.
        private KAnim.Build.Symbol[] Lookup(KAnim.Anim anim)
        {
            if (clear == null || anim.animFile == null) return null;
            string bank = anim.animFile.name;
            string tag = bank == "anim_loco_walk_kanim" ? "walk" :
                         bank == "anim_loco_new_kanim" ? "run" : null;
            const string prefix = "floor_floor_1_0_";
            if (tag == null || !anim.name.StartsWith(prefix, StringComparison.Ordinal)) return null;
            string phase = anim.name.Substring(prefix.Length);
            bool slow = tag == "walk";
            int count = phase == "pre" ? (slow ? 6 : 4) :
                        phase == "loop" ? (slow ? 36 : 16) :
                        phase == "pst" ? (slow ? 13 : 11) : 0;
            if (count == 0 || anim.numFrames != count) return null;
            var sequence = new KAnim.Build.Symbol[count];
            for (int i = 0; i < count; ++i)
            {
                sequence[i] = build.GetSymbol("ark" + tag + phase + i.ToString("D2"));
                if (sequence[i] == null) return null;
            }
            return sequence;
        }

        internal void Sync(KBatchedAnimController controller, KAnim.Anim anim, bool changed)
        {
            if (parts == null || overrides == null) return;
            var data = controller.GetBatch()?.group?.data;
            int index = controller.GetCurrentFrameIndex();
            if (data == null || index < 0) return;
            if (lastIndex != index || lastData != data)
            {
                if (!data.TryGetFrame(index, out var frame)) return;
                lastIndex = index;
                lastData = data;
                if (dynamicLegs) overrides.MarkDirty();
                if (!sequences.TryGetValue(anim, out var sequence))
                    sequences[anim] = sequence = Lookup(anim);
                int local = index - anim.firstFrameIdx;
                var pose = sequence != null && local >= 0 && local < sequence.Length ? sequence[local] : null;
                if (!changed && pose != null && paired != null && pelvis.Installed == paired)
                {
                    // No external writes. Only the paired leg image advances.
                    paired = pose;
                    if (pose != pelvis.Installed)
                    {
                        overrides.AddSymbolOverride(pelvis.Target, pose, Priority);
                        pelvis.Installed = pose;
                    }
                    return;
                }
                changed |= pose != paired;
                paired = pose;
                walking = pose != null && anim.animFile.name == "anim_loco_walk_kanim";
                bool next = false;
                int code = 0;
                bool fall = anim.name=="fall_loop" && anim.animFile.name=="anim_loco_new_kanim";
                for (int i = 0; i < frame.numElements; i++)
                {
                    var e = data.GetFrameElement(frame.firstElementIdx + i);
                    if (e.symbol != Torso) continue;
                    next = e.frame >= 20;
                    code = Stride(data, frame, e.transform);
                    if (fall && code == 0) code = 11;
                    break;
                }
                changed |= rear != next || stride != code || fall != falling;
                rear = next;
                stride = code;
                falling = fall;
            }
            if (changed) Reconcile(true);
        }

        private void Reconcile(bool active)
        {
            // Snapshot once on a turn or external outfit change. Do not
            // displace another mod's slot or remove a different override.
            var entries = overrides.GetSymbolOverrides;
            bool Available(Part p)
            {
                if (owner == null || p.Front == null || owner.GetAccessory(p.Slot)?.symbol != p.Front)
                    return false;
                foreach (var e in entries)
                    if (e.targetSymbol == p.Target && e.priority >= Priority && e.sourceSymbol != p.Installed)
                        return false;
                return true;
            }
            // Replace each group atomically. A missing part or a different
            // outfit must never result in invisible shoes or an extra hand.
            bool pair = active && paired != null && Available(legs) && Available(feet) && Available(pelvis);
            bool nextLive = active && paired == null && clear != null &&
                            Available(legs) && Available(feet) && Available(pelvis);
            if (nextLive != dynamicLegs) overrides.MarkDirty();
            dynamicLegs = nextLive;
            bool fist = pair && walking && cuff != null && Available(hand) && Available(sleeve);
            foreach (var part in parts)
            {
                if (part.Front == null) continue;
                KAnim.Build.Symbol current = null;
                foreach (var entry in entries)
                    if (entry.targetSymbol == part.Target && entry.priority == Priority)
                        current = entry.sourceSymbol;
                if (current != null && current != part.Installed) continue;
                KAnim.Build.Symbol desired = null;
                if (active && owner != null && owner.GetAccessory(part.Slot)?.symbol == part.Front)
                {
                    if (pair && part == pelvis) desired = paired;
                    else if (pair && (part == legs || part == feet)) desired = clear;
                    else if (fist && part == hand) desired = clear;
                    else if (fist && part == sleeve) desired = cuff;
                    else
                    {
                        if (rear) desired = part.Back;
                        if (part == legs && stride != 0) desired = BentLegs() ?? desired;
                        if (part == pelvis && falling) desired = fallPelvis;
                    }
                }
                if (desired == current) continue;
                if (desired != null)
                    overrides.AddSymbolOverride(part.Target, desired, Priority);
                else
                    overrides.RemoveSymbolOverride(part.Target, Priority);
                part.Installed = desired;
            }
        }

        internal void ApplyLegs(KBatchedAnimController controller)
        {
            if (dynamicLegs && lastIndex >= 0 && lastData == controller.GetBatch()?.group?.data)
                live.Apply(controller, overrides, lastIndex);
        }

        internal void Clear()
        {
            if (parts != null) Reconcile(false);
            live?.Release();
            lastIndex = -1;
            rear = false;
            falling = false;
            stride = 0;
            paired = null;
            walking = false;
        }
    }
}
