using UnityEngine;

namespace ONI_ARK
{
    // ONI's Tracker caches a world matrix for the meter. This bypasses the
    // normal KBatchedAnimController.GetTransformMatrix() upload entirely.
    internal sealed class ArkMeter
    {
        readonly KBatchedAnimController dial;
        readonly KBatchedAnimController host;
        readonly KBatchedAnimTracker tracker;
        KBatchedAnimInstanceData pending;
        Matrix2x3 unshifted;

        ArkMeter(KBatchedAnimController view,KBatchedAnimTracker link)
        {dial=view;tracker=link;host=link.controller;}

        internal static ArkMeter Find(KBatchedAnimController view)
        {
            var link=view.GetComponent<KBatchedAnimTracker>();
            // MeterController supplies a symbol per dial (for example a
            // WashBasin has separate clean and dirty gauges). All building
            // symbol trackers use the same matrix path. Leave crew and
            // world-point trackers such as tool beams to the native renderer.
            if(link==null||link.useTargetPoint||link.controller==null||
               link.controller.gameObject==view.gameObject||link.controller.GetComponent<Building>()==null)return null;
            return new ArkMeter(view,link);
        }

        // Same scale and symbol transform as KBatchedAnimTracker.UpdateFrame.
        // Recompute even for a dormant tracker. Never add dx to a previous draw.
        internal void Align(float dx)
        {
            if(dial==null||tracker==null||host==null||tracker.controller!=host||tracker.useTargetPoint)return;
            var data=dial.GetBatchInstanceData();
            if(data==null)return;
            var anchor=host.GetSymbolLocalTransform(tracker.symbol,out bool visible);
            if(!visible)return;
            var scale=new Vector2(dial.animWidth*dial.animScale,-dial.animHeight*dial.animScale);
            unshifted=host.GetTransformMatrix(scale)*anchor;
            var draw=unshifted;
            draw.m02+=dx;
            data.SetOverrideTransformMatrix(draw);
            if(dx!=0)pending=data;
        }

        internal void Restore()
        {
            if(pending==null)return;
            pending.SetOverrideTransformMatrix(unshifted);
            pending=null;
        }
    }
}
