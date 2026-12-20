using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using HarmonyLib;

namespace ONI_ARK
{
    // In-flight objects keep their identity, state machines, storage, orders
    // and assignments. The hull renderer alone can use disposable copies.
    internal sealed class ArkMotion
    {
        readonly int dx;
        readonly ShipCells map;
        readonly ArkNetworks networks;
        readonly GameObject[] objects;
        readonly (int cell,int layer,GameObject go,bool solid)[] slots;
        readonly ArkSystems systems;
        internal ArkMotion(int step,ShipCells cells,HashSet<GameObject> live,
            List<(int cell,int layer,GameObject go,bool solid)> original)
        {
            dx=step;map=cells;
            objects=live.ToArray();
            slots=original.Where(p=>live.Contains(p.go)).ToArray();
            foreach(var slot in slots)if(!cells.Moves.ContainsKey(slot.cell))
                throw new InvalidOperationException("A live slot is outside the hull");
            networks=new ArkNetworks(map);
            systems=new ArkSystems(objects,map,dx);
        }
        internal void Move()
        {
            systems.Detach();
            // A neighbour may already have been replaced by a new rim block.
            foreach(var slot in slots)
                if(Grid.Objects[slot.cell,slot.layer]==slot.go)Grid.Objects[slot.cell,slot.layer]=null;
            foreach(var slot in slots)Grid.Objects[map.Map(slot.cell),slot.layer]=slot.go;
            foreach(var go in objects)
            {
                var t=go.transform;
                t.SetPosition(t.GetPosition()+new Vector3(dx,map.Rise,0));
                var b=go.GetComponent<Building>();
                if(b==null)continue;
                if(!b.isSpawned)b.RefreshCells();
                else ArkSystems.Run("building "+b.Def.PrefabID,()=>{
                    try{b.UpdatePosition();}
                    catch{b.RefreshCells();throw;}
                });
            }
            systems.Index();
            networks.Apply();
        }
        internal void MoveNavigator(Navigator nav)
        {
            if(nav==null)return;
            nav.cachedCell=map.Map(nav.cachedCell);
            int anchor=nav.GetAnchorCell();
            if(map.Moves.ContainsKey(anchor))ArkNetworks.Required(typeof(Navigator),"AnchorCell").SetValue(nav,map.Map(anchor));
            int reservation=nav.GetReservedCell();
            if(map.Moves.ContainsKey(reservation))
                AccessTools.Method(typeof(Navigator),"SetReservedCell",new[]{typeof(int)})
                    .Invoke(nav,new object[]{map.Map(reservation)});
            // Shift the remaining route, but leave world-space reachability
            // probes alone. ONI validates any land/ship crossing on its next tick.
            var nodes=nav.path.nodes;
            if(nodes!=null)for(int i=0;i<nodes.Count;i++)
            {
                var node=nodes[i];
                node.cell=map.Map(node.cell);
                nodes[i]=node;
            }
            if(!nav.IsMoving())return;
            var locator=ArkNetworks.Required(typeof(Navigator),"targetLocator").GetValue(nav) as KPrefabID;
            if(locator!=null&&nav.target==locator)
            {
                int c=Grid.PosToCell(locator.gameObject);
                if(map.Moves.ContainsKey(c))nav.UpdateTarget(map.Map(c));
            }
            var driver=nav.transitionDriver;
            if(driver==null)return;
            var target=ArkNetworks.Required(typeof(TransitionDriver),"targetPos");
            target.SetValue(driver,(Vector3)target.GetValue(driver)+new Vector3(dx,map.Rise,0));
        }
        internal void Finish()
        {
            systems.Attach();
            foreach(var go in objects)
            {
                if(go.GetComponent<Building>()==null)
                {
                    var area=go.GetComponent<OccupyArea>();
                    if(area!=null)ArkSystems.Run("occupancy",()=>area.UpdateOccupiedArea());
                }
                foreach(var storage in go.GetComponents<Storage>())ArkSystems.Run("storage",()=>storage.UpdateStoredItemCachedCells());
                foreach(var work in go.GetComponents<Workable>())ArkSystems.Run("work",()=>work.RefreshReachability());
            }
        }
    }
}
