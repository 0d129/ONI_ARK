using System.Collections.Generic;
using HarmonyLib;
using KSerialization;

namespace ONI_ARK
{
    public sealed partial class Landship
    {
        // RollCall ends after the first successful cell. The boarding rule lasts
        // until this voyage actually halts, even across a save or a stop order.
        [Serialize] bool keepCrewAboard;
        static volatile CabinBoundary cabinBoundary;

        // TraversePath also runs on ONI's async path workers. Publish only
        // immutable grid data; never dereference Unity objects on those threads.
        sealed class CabinBoundary
        {
            internal readonly Landship Owner;
            internal readonly int Origin;
            readonly int width;
            readonly bool[] cabin;
            internal CabinBoundary(Landship owner,int origin,ArkPlan layout,CabinBoundary previous)
            {
                Owner=owner;
                Origin=origin;
                width=Grid.WidthInCells;
                if(previous!=null&&ReferenceEquals(previous.Owner,owner)&&previous.width==width)
                {
                    cabin=previous.cabin;
                    return;
                }
                cabin=new bool[width*(layout.Top+1)];
                for(int y=1;y<layout.Top;y++)
                {
                    var span=layout.Row(y);
                    for(int x=span.left+1;x<span.right;x++)
                        if(!layout.Rim(x,y))cabin[y*width+x+layout.Half]=true;
                }
            }
            internal bool Inside(int cell)
            {
                int i=cell-Origin;
                return (uint)i<(uint)cabin.Length&&cabin[i];
            }
        }

        // This is the native permission check shared by new probes and validation
        // of cached paths. Inbound traversal remains possible. Doors, access lists,
        // critters, work assignments and ordinary voyages are left untouched.
        [HarmonyPatch(typeof(MinionPathFinderAbilities),nameof(MinionPathFinderAbilities.TraversePath))]
        static class CabinExit
        {
            static bool Prefix(ref PathFinder.PotentialPath __0,int __1,ref bool __result)
            {
                var bound=cabinBoundary;
                if(bound==null||!bound.Inside(__1)||bound.Inside(__0.cell))return true;
                __result=false;
                return false;
            }
        }

        void RefreshCabinPaths(CabinBoundary bound,bool leaving)
        {
            foreach(var crew in Components.LiveMinionIdentities.Items)
            {
                if(crew==null||!bound.Inside(Grid.PosToCell(crew.gameObject)))continue;
                var nav=crew.GetComponent<Navigator>();
                if(nav==null||!nav.isSpawned||nav.PathGrid==null)continue;
                // A walk accepted before Course may already be entering the
                // airlock. Cancel only that outward route, never an indoor job.
                if(leaving&&nav.IsMoving())
                {
                    var nodes=nav.path.nodes;
                    if(nodes!=null)for(int i=1;i<nodes.Count;i++)
                    {
                        if(bound.Inside(nodes[i].cell))continue;
                        nav.Stop(false,true);
                        break;
                    }
                }
                nav.UpdateProbe(true);
            }
        }
        partial void SyncCabinBoundary()
        {
            var old=cabinBoundary;
            bool own=old!=null&&ReferenceEquals(old.Owner,this);
            if(direction==0)
            {
                keepCrewAboard=false;
                if(own)
                {
                    cabinBoundary=null;
                    RefreshCabinPaths(old,false);
                }
                return;
            }
            if(!active||!assembled||!ReferenceEquals(Active,this))return;
            if(recalling)keepCrewAboard=true;
            if(!keepCrewAboard)return;
            int origin=Cell(position-shape.Half,0);
            if(own&&old.Origin==origin)return;
            var next=new CabinBoundary(this,origin,shape,old);
            cabinBoundary=next;
            if(!own)RefreshCabinPaths(next,true);
        }

        // The ship moves in LateUpdate. A ladder's old world cells must not
        // be offered as escape destinations before the next navigation update.
        static readonly System.Reflection.FieldInfo SafeHistory =
            AccessTools.Field(typeof(FallMonitor.Instance),"safeCells");
        partial void RefreshRiderNavigation(ShipCells cells)
        {
            SyncCabinBoundary();
            var grids=new HashSet<NavGrid>();
            foreach(var crew in Components.LiveMinionIdentities.Items)
            {
                if(crew==null||!Aboard(Grid.PosToCell(crew.gameObject)))continue;
                var nav=crew.GetComponent<Navigator>();
                if(nav==null||!nav.isSpawned||nav.NavGrid==null)continue;
                if(grids.Add(nav.NavGrid))ArkSystems.Run("cabin navigation",()=>nav.NavGrid.UpdateGraph());
                ArkSystems.Run("rider navigation",()=>{
                    var fall=nav.GetSMI<FallMonitor.Instance>();
                    if(fall!=null && SafeHistory?.GetValue(fall) is List<int> history)
                        for(int i=0;i<history.Count;i++)history[i]=cells.Map(history[i]);
                    nav.UpdateProbe(true);
                });
            }
        }

        partial void ReleaseCabinBoundary()
        {
            var old=cabinBoundary;
            if(old!=null&&ReferenceEquals(old.Owner,this))cabinBoundary=null;
        }
    }
}
