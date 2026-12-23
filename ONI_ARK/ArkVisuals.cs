using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace ONI_ARK
{
    internal sealed partial class ArkScenery
    {
        internal enum ExteriorLayer { Mount, Rotor, Cover, Haze, Trim }
        Material exterior,trim;

        // Both TerrainBG gas planes and Klei/BatchedAnimationHuman use the
        // world transparent queue. A later queue OR a positive sortingOrder
        // bypasses depth sorting and draws across people walking past the ship.
        internal void Exterior(SpriteRenderer view,ExteriorLayer layer)
        {
            bool rim=layer==ExteriorLayer.Trim;
            ref Material shared=ref (rim?ref trim:ref exterior);
            if(shared==null)
            {
                var source=view.sharedMaterial;
                shared=source!=null?new Material(source):new Material(Shader.Find("Sprites/Default"));
                resources.Add(shared);
                shared.name=rim?"Ark solid rim":"Ark exterior";
                // Only the non-traversable, door-free cuts from Fitting.Trim
                // need to paint over ONI's block tile mesh.
                shared.renderQueue=rim?RenderQueues.BlockTiles+1:RenderQueues.WorldTransparent;
            }
            view.sharedMaterial=shared;
            view.sortingOrder=0;
            var p=view.transform.localPosition;
            float z;
            if(rim)z=Grid.GetLayerZ(Grid.SceneLayer.TileFront)-.01f;
            else
            {
                // Preserve the mechanical stack without crossing BuildingBack,
                // BuildingUse or Move. Grid.GetLayerZ includes LayerMultiplier.
                float gas=Grid.GetLayerZ(Grid.SceneLayer.GasFront);
                float back=Grid.GetLayerZ(Grid.SceneLayer.BuildingBack);
                z=gas+(back-gas)*((int)layer+1)/((int)ExteriorLayer.Trim+1);
            }
            view.transform.localPosition=new Vector3(p.x,p.y,z);
        }

        internal static ArkScenery Moving;
        internal float Shift {get;private set;}
        int originCell=-1,centreX,bottom;
        readonly HashSet<(bool[,] flags,int x,int y)> drawn=new HashSet<(bool[,],int,int)>();
        internal void Prepare(bool[,] flags,int x,int y)
        {
            if(drawn.Add((flags,x,y)))flags[x,y]=true;
        }
        void Invalidate()
        {
            // Do this on a change of phase, not on every paused render.
            foreach(var c in drawn)c.flags[c.x,c.y]=true;
            drawn.Clear();
            ArkFastTrack.Invalidate();
        }
        float scannedAt=-1;
        ArkPlan plan;
        readonly HashSet<GameObject> objects=new HashSet<GameObject>();
        readonly HashSet<KBatchedAnimController> actors=new HashSet<KBatchedAnimController>();
        readonly List<ArkMeter> meters=new List<ArkMeter>();
        internal void UploadMeters()
        {
            foreach(var meter in meters)meter.Align(Shift);
        }
        internal void RestoreMeters()
        {
            foreach(var meter in meters)meter.Restore();
        }
        readonly List<KBatchedAnimController> children=new List<KBatchedAnimController>();

        internal bool Contains(int x,int y)=>plan.Inside(x-centreX,y-bottom);
        internal bool Intersects(int x,int y)=>x*16<=centreX+plan.Half&&x*16+15>=centreX-plan.Half&&
            y*16<=bottom+plan.Top&&y*16+15>=bottom;
        internal bool Rider(KBatchedAnimController actor)=>actors.Contains(actor);

        void Collect(GameObject go)
        {
            if(go==null||!objects.Add(go))return;
            go.GetComponentsInChildren(false,children);
            foreach(var child in children)
            {
                if(child==null||!actors.Add(child))continue;
                // Check child controllers only. Don't search the hierarchy of
                // every tile during every upload.
                if(child.gameObject==go)continue;
                var meter=ArkMeter.Find(child);
                if(meter!=null)meters.Add(meter);
            }
        }
        void Scan(int cell,float remaining)
        {
            originCell=cell;scannedAt=remaining;
            var centre=Grid.CellToXY(cell);centreX=centre.x;bottom=centre.y;
            actors.Clear();meters.Clear();objects.Clear();
            foreach(var k in plan.Footprint)
            {
                if(!plan.Inside(k.x,k.y))continue;
                int c=Grid.OffsetCell(cell,k.x,k.y);
                for(int i=0;i<(int)ObjectLayer.NumLayers;i++)
                {
                    var go=Grid.Objects[c,i];
                    if(go==null)continue;
                    if(i!=(int)ObjectLayer.Pickupables){Collect(go);continue;}
                    for(var p=go.GetComponent<Pickupable>()?.objectLayerListItem;p!=null;p=p.nextItem)
                        if(p.gameObject.GetComponent<Pickupable>()?.storage==null)Collect(p.gameObject);
                }
            }
            // Use this render pass's bounds. On a paused reload the simulation
            // has not yet assigned Landship.Active (it may still be another save).
            foreach(var crew in Components.LiveMinionIdentities.Items)
            {
                if(crew==null)continue;
                int c=Grid.PosToCell(crew.gameObject);
                if(!Grid.IsValidCellInWorld(c,world))continue;
                var xy=Grid.CellToXY(c);
                if(Contains(xy.x,xy.y))Collect(crew.gameObject);
            }
            objects.Clear();children.Clear();
        }
        void DirtyActors()
        {
            foreach(var a in actors)if(a!=null)a.SetDirty();
        }
        void ClearVisuals()
        {
            Invalidate();
            if(Moving==this)Moving=null;
            Shift=0;originCell=-1;
            DirtyActors();actors.Clear();meters.Clear();
        }
        internal void Glide(int cell,ArkPlan layout,float offset,float distance,float remaining)
        {
            if(ship==null)return;
            if(!Visible||Math.Abs(offset)<.00001f)offset=0;
            Berth(cell,layout);
            if(lastAngle!=distance)
            {
                lastAngle=distance;
                foreach(var hub in rotors)
                    hub.rotor.localRotation=Quaternion.Euler(0,0,-distance*265*hub.ratio);
            }
            if(offset==Shift&&(offset==0||originCell==cell&&scannedAt==remaining))return;
            ship.transform.position=Origin(cell)+new Vector3(offset,0,0);
            if(offset==0){ClearVisuals();return;}
            Invalidate();
            plan=layout;
            Shift=offset;
            Moving=this;
            if(originCell!=cell||scannedAt!=remaining)
            {
                DirtyActors(); // repaint anyone who disembarked without the offset
                Scan(cell,remaining);
            }
            DirtyActors();
        }
    }

    // Offset only the transform sent to the GPU. Workables, sockets, pathfinding
    // and save data must see the native transform, even during a transfer.
    [HarmonyPatch(typeof(KAnimBatchManager),nameof(KAnimBatchManager.UpdateDirty))]
    static class ArkUpload
    {
        [ThreadStatic] internal static ArkScenery Current;
        static void Prefix()
        {
            Current=ArkScenery.Moving;
            Current?.UploadMeters();
        }
        static void Finalizer()
        {
            var art=Current;
            Current=null;
            art?.RestoreMeters();
        }
    }
    [HarmonyPatch(typeof(KBatchedAnimController),nameof(KBatchedAnimController.GetTransformMatrix),new Type[0])]
    static class ArkActorMatrix
    {
        static void Postfix(KBatchedAnimController __instance,ref Matrix2x3 __result)
        {
            var art=ArkUpload.Current;
            if(art!=null&&art.Rider(__instance))__result.m02+=art.Shift;
        }
    }

    // The native renderer shares 16x16 mesh chunks with the shore. Translate
    // only vertices appended for an onboard cell. Dirty the original chunk for
    // the next draw so going off screen, pausing and stopping leave no residue.
    [HarmonyPatch]
    static class ArkTileMesh
    {
        internal static Type Info(string type)=>AccessTools.Inner(typeof(Rendering.BlockTileRenderer),type);
        static MethodBase TargetMethod()=>AccessTools.Method(Info("RenderInfo"),"Rebuild");
        static void Prefix(int __1,int __2,bool[,] ___dirtyChunks,Mesh[,] ___meshChunks)
        {
            var hull=ArkScenery.Hull;
            if(hull!=null&&(___dirtyChunks[__1,__2]||___meshChunks[__1,__2]!=null)&&hull.Mend(___dirtyChunks,__1,__2))
                ___dirtyChunks[__1,__2]=true;
            var art=ArkScenery.Moving;
            if(art!=null&&art.Intersects(__1,__2)&&(___dirtyChunks[__1,__2]||___meshChunks[__1,__2]!=null))
                art.Prepare(___dirtyChunks,__1,__2);
        }
        internal static void Slide(List<Vector3> vertices,int start,float shift)
        {
            for(int i=start;i<vertices.Count;i++)
            {
                var v=vertices[i];v.x+=shift;vertices[i]=v;
            }
        }
    }
    [HarmonyPatch]
    static class ArkTileFace
    {
        static MethodBase TargetMethod()=>AccessTools.Method(ArkTileMesh.Info("RenderInfo"),"AddVertexInfo");
        static void Postfix(int __2,int __3,List<Vector3> __6)
        {
            var hull=ArkScenery.Hull;
            if(hull!=null&&__6.Count>=4&&hull.Aboard(__2,__3))ArkGleam.Mark(__6.Count-4,__6.Count,__2);
            var art=ArkScenery.Moving;
            if(art==null||!art.Contains(__2,__3)||__6.Count<4)return;
            ArkTileMesh.Slide(__6,__6.Count-4,art.Shift);
        }
    }
    [HarmonyPatch]
    static class ArkTileDecor
    {
        static MethodBase TargetMethod()=>AccessTools.Method(ArkTileMesh.Info("DecorRenderInfo"),"AddDecor");
        static void Prefix(List<Vector3> __5,out int __state)=>__state=__5.Count;
        static void Postfix(int __0,int __1,List<Vector3> __5,int __state)
        {
            var hull=ArkScenery.Hull;
            if(hull!=null&&__5.Count>__state&&hull.Aboard(__0,__1))ArkGleam.Mark(__state,__5.Count,__0);
            var art=ArkScenery.Moving;
            if(art!=null&&art.Contains(__0,__1))ArkTileMesh.Slide(__5,__state,art.Shift);
        }
    }
}
