using HarmonyLib;
using UnityEngine;

namespace ONI_ARK
{
    // The controller first installs the normal outfit. Append our own atlas
    // only for a player that still owns all three slots. A full atlas list,
    // outfit change or invalid input leaves the original overrides intact.
    [HarmonyPatch(typeof(SymbolOverrideController),nameof(SymbolOverrideController.ApplyOverrides))]
    internal static class ApplyCuoraLegs
    {
        private static void Postfix(SymbolOverrideController __instance)
        {
            var player=__instance.GetComponent<CuoraExpression>();
            if (player!=null && player.isActiveAndEnabled) player.ApplyLegs(__instance);
        }
    }

    internal sealed class LiveLegs
    {
        private static readonly KAnimHashedString Pelvis="pelvis",Foot="foot",Leg="leg",Torso="torso";
        private readonly LegSolver solver;
        internal LiveLegs(int skin)
        {
#if ARK_ONLINE
            using (var file = WorkshopLoader.Data(skin,"legs.bin"))
#else
            var key = skin == Patches.Skin ? "ONI_ARK.legs" : "ONI_ARK.legs." + skin;
            using (var file = typeof(LiveLegs).Assembly.GetManifestResourceStream(key))
#endif
                if (file != null) solver = new LegSolver(LegRig.Read(file));
        }
        private readonly BlockMip mip=new BlockMip();
        private bool low;
        private readonly LegRaster image=new LegRaster();
        private readonly KAnim.Anim.FrameElement[] feet=new KAnim.Anim.FrameElement[4];
        private readonly KAnim.Anim.FrameElement[] hips=new KAnim.Anim.FrameElement[2];
        private readonly Texture2D[] textures=new Texture2D[2];
        private readonly KAnim.Build.SymbolFrameInstance[] sprites=new KAnim.Build.SymbolFrameInstance[2];
        private int count,prepared=-1;
        private KBatchGroupData group;

        private static Pose2 Matrix(Matrix2x3 m) => new Pose2(m.m00,m.m10,m.m01,m.m11,m.m02,m.m12);

        private bool Prepare(KBatchGroupData data,int index)
        {
            if(low!=ArkTextures.Low){low=ArkTextures.Low;prepared=-1;}
            if (prepared==index && group==data) return count>0;
            count=0;
            group=data;
            prepared=index;
            if (!data.TryGetFrame(index,out var frame)) return false;
            int nf=0,nh=0,torso=-1;
            for (int i=0;i<frame.numElements;i++)
            {
                var e=data.GetFrameElement(frame.firstElementIdx+i);
                if (e.multAlpha<=0) continue;
                if (e.symbol==Foot)
                {
                    if (nf>=feet.Length) return false;
                    feet[nf++]=e;
                }
                if (e.symbol==Pelvis)
                {
                    if (nh>=hips.Length) return false;
                    hips[nh++]=e;
                }
                if (e.symbol==Torso && torso<0) torso=e.frame;
            }
            if (nh==0 || nf==0) return false;
            // Restraint animations repeat the pelvis at the same location.
            // Hug animations actually contain two complete, separate actors.
            // When two instances share an ordinal the engine has just one
            // GPU slot. Let each parent mirror the primary local solution.
            int actors=nh==2 && nf==4 && hips[0].frame!=hips[1].frame?2:1;
            for (int i=0;i<actors;i++)
            {
                var h=hips[i];
                var a=feet[2*i];
                var b=feet[2*i+1];
                bool back=(actors==1 && torso>=0?torso:h.frame)>=20;
                if (!solver.Solve(back,Matrix(h.transform),a.frame,Matrix(a.transform),
                                  nf==1?-1:b.frame,Matrix(b.transform))) return false;
                image.Draw(solver);
                int size=low?LegRaster.Size/2:LegRaster.Size;
                bool bc=ArkTextures.BC3;
                var format=bc?TextureFormat.DXT5:TextureFormat.RGBA32;
                if (textures[i]==null)
                    textures[i]=new Texture2D(size,size,format,true)
                        {name="Ark legs",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear};
                else if(textures[i].width!=size&&!textures[i].Reinitialize(size,size,format,true))
                    size=textures[i].width;
                textures[i].LoadRawTextureData(mip.Draw(image.Pixels,LegRaster.Size,size!=LegRaster.Size,bc));
                textures[i].Apply(false,false);
                // Raw row zero is the character's top, so V grows downward.
                sprites[i]=new KAnim.Build.SymbolFrameInstance {
                    bboxMin=new Vector2(image.X,image.Y),
                    bboxMax=new Vector2(image.X+image.Extent,image.Y+image.Extent),
                    uvMin=Vector2.zero,uvMax=Vector2.one
                };
            }
            count=actors;
            return true;
        }

        internal void Apply(KBatchedAnimController ctrl,SymbolOverrideController owner,int index)
        {
            var batch=ctrl.GetBatch();
            var data=batch?.group?.data;
            if (solver==null || data==null || !Prepare(data,index)) return;
            var list=owner.GetAtlasList();
            if (batch.atlases.Count+list.Count+count>KAnimBatchManager.MaxAtlasesByMaterialType[(int)ctrl.materialType])
                return;
            var pelvis=data.GetSymbol(Pelvis);
            var leg=data.GetSymbol(Leg);
            var foot=data.GetSymbol(Foot);
            if (pelvis==null || leg==null || foot==null) return;
            int first=pelvis.GetFrameIdx(hips[0].frame);
            int second=count==2?pelvis.GetFrameIdx(hips[1].frame):-1;
            if (first<0 || (count==2 && (second<0 || first==second))) return;
            for (int i=0;i<count;i++) sprites[i].buildImageIdx=list.Add(textures[i]);
            var blank=new KAnim.Build.SymbolFrameInstance { buildImageIdx=sprites[0].buildImageIdx };
            void Hide(KAnim.Build.Symbol s)
            {
                for (int i=0;i<s.numFrames;i++) ctrl.SetSymbolOverride(s.firstFrameIdx+i,ref blank);
            }
            Hide(leg);
            Hide(foot);
            Hide(pelvis);
            ctrl.SetSymbolOverride(first,ref sprites[0]);
            if (count==2) ctrl.SetSymbolOverride(second,ref sprites[1]);
        }

        internal void Release()
        {
            prepared=-1;
            group=null;
            foreach (var t in textures) if (t!=null) Object.Destroy(t);
        }
    }
}
