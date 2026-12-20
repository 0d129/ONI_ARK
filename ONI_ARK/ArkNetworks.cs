using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace ONI_ARK
{
    // A permutation, not a series of overwriting copies. Within each row the
    // incoming (cleared) cell becomes the outgoing cell. This also keeps
    // invalid conduit IDs and empty conveyor handles in their native form.
    internal sealed class ShipCells
    {
        internal readonly Dictionary<int,int> Moves=new Dictionary<int,int>();
        readonly Dictionary<int,int> wrap=new Dictionary<int,int>();
        internal int Rise { get; private set; }
        internal void Column(int bottom,int top)
        {
            Rise=1;
            for(int c=bottom;c<=top;c+=Grid.WidthInCells)Moves.Add(c,c+Grid.WidthInCells);
            wrap.Add(top+Grid.WidthInCells,bottom);
        }
        internal void Row(int left,int right,int dx)
        {
            if((dx!=1&&dx!=-1)||left>right)throw new ArgumentException("Invalid hull row");
            for(int i=left;i<=right;i++)Moves.Add(i,i+dx);
            wrap.Add(dx>0?right+1:left-1,dx>0?left:right);
        }
        internal int Map(int cell)=>Moves.TryGetValue(cell,out int dst)?dst:cell;
        internal int Rotate(int c)=>wrap.TryGetValue(c,out int dest)?dest:Map(c);
        internal void GridData(Array grid)
        {
            // A single saved element suffices since each row is contiguous.
            foreach(var edge in wrap)
            {
                object spare=grid.GetValue(edge.Key);
                int tail=edge.Value;
                if(Rise==1)
                {
                    for(int k=edge.Key;k>tail;k-=Grid.WidthInCells)grid.SetValue(grid.GetValue(k-Grid.WidthInCells),k);
                }
                else if(edge.Key>tail)Array.Copy(grid,tail,grid,tail+1,edge.Key-tail);
                else Array.Copy(grid,edge.Key+1,grid,edge.Key,tail-edge.Key);
                grid.SetValue(spare,tail);
            }
        }
        internal void Keys<T>(Dictionary<int,T> table,Func<T,T> valueMap=null)
        {
            var saved=new List<KeyValuePair<int,T>>();
            foreach(var pair in table)
                if(Moves.ContainsKey(pair.Key))saved.Add(pair);
            foreach(var pair in saved)table.Remove(pair.Key);
            foreach(var pair in saved)table[Map(pair.Key)]=valueMap==null?pair.Value:valueMap(pair.Value);
        }
        internal void Nodes(HashSet<int> nodes,UtilityNetworkGridNode[] grid)
        {
            var saved=nodes.Where(c=>Moves.ContainsKey(c)).ToList();
            foreach(int c in saved)
            {
                // Connections to a stationary exterior are detached at both ends.
                Sever(grid,c,c-1,UtilityConnections.Left,UtilityConnections.Right);
                Sever(grid,c,c+1,UtilityConnections.Right,UtilityConnections.Left);
                Sever(grid,c,c-Grid.WidthInCells,UtilityConnections.Down,UtilityConnections.Up);
                Sever(grid,c,c+Grid.WidthInCells,UtilityConnections.Up,UtilityConnections.Down);
            }
            foreach(int c in saved)nodes.Remove(c);
            foreach(int c in saved)nodes.Add(Map(c));
            GridData(grid);
        }
        void Sever(UtilityNetworkGridNode[] grid,int c,int next,UtilityConnections bit,UtilityConnections inverse)
        {
            if(Moves.ContainsKey(next)||(grid[c].connections&bit)==0)return;
            grid[c].connections&=~bit;
            if(next>=0&&next<grid.Length)grid[next].connections&=~inverse;
        }
    }

    // The public network APIs incrementally connect/disconnect each cell and may
    // destroy a previous occupant. ONI has no batch move API. Validate the
    // installed data layout before any placement or destructive world operations.
    internal sealed class ArkNetworks
    {
        internal static FieldInfo Required(Type type,string field)
        {
            return type.GetField(field,BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public)
                ??throw new MissingFieldException(type.FullName,field);
        }
        static T Read<T>(object obj,string name)
        {
            return (T)Required(obj.GetType(),name).GetValue(obj)??throw new InvalidOperationException(name);
        }
        readonly ShipCells cells;
        readonly List<System.Action> shifts=new List<System.Action>();
        readonly List<IUtilityNetworkMgr> dirty=new List<IUtilityNetworkMgr>();
        int[] railDestinations;
        internal ArkNetworks(ShipCells map)
        {
            cells=map;
            var g=Game.Instance;
            Bind(g.gasConduitSystem,g.gasConduitFlow);
            Bind(g.liquidConduitSystem,g.liquidConduitFlow);
            Bind(g.solidConduitSystem,g.solidConduitFlow);
            Bind(g.electricalConduitSystem,null);
            Bind(g.logicCircuitSystem,null);
        }
        void Bind(IUtilityNetworkMgr manager,object flow)
        {
            var physical=Read<HashSet<int>>(manager,"physicalNodes");
            var visual=Read<HashSet<int>>(manager,"visualNodes");
            var items=Read<Dictionary<int,object>>(manager,"items");
            var endpoints=Read<Dictionary<int,object>>(manager,"endpoints");
            var links=Read<Dictionary<int,int>>(manager,"links");
            var semi=Read<Dictionary<int,object>>(manager,"semiVirtualLinks");
            if(!cells.Moves.Keys.Any(k=>physical.Contains(k)||visual.Contains(k)||items.ContainsKey(k)||
                  endpoints.ContainsKey(k)||links.ContainsKey(k)||semi.ContainsKey(k)))return;
            var pg=Read<UtilityNetworkGridNode[]>(manager,"physicalGrid");
            var vg=Read<UtilityNetworkGridNode[]>(manager,"visualGrid");
            Array content=null;List<int> indices=null;HashSet<int> replacements=null;
            if(flow!=null)
            {
                content=Read<Array>(flow,"grid");
                indices=Read<List<int>>(Read<object>(flow,"soaInfo"),"cells");
                replacements=Read<HashSet<int>>(flow,"replacements");
                if(content.Rank!=1||content.Length!=pg.Length)throw new InvalidOperationException("Unexpected flow grid");
                if(ReferenceEquals(flow,Game.Instance.solidConduitFlow))
                    railDestinations=cells.Moves.Where(p=>physical.Contains(p.Key)).Select(p=>p.Value).ToArray();
            }
            if(vg.Length!=pg.Length||cells.Moves.Values.Any(c=>c<0||c>=pg.Length))
                throw new InvalidOperationException("Network grid size mismatch");
            shifts.Add(()=>{
                cells.Nodes(physical,pg);
                cells.Nodes(visual,vg);
                cells.Keys(items);
                cells.Keys(endpoints);
                cells.Keys(links,cells.Map);
                cells.Keys(semi);
                if(content!=null)
                {
                    // GridNode.contents is the entire native packet. Move the
                    // SOA reverse index with it, including temperature/disease
                    // handles and the original Pickupable handle on rails.
                    cells.GridData(content);
                    for(int i=0;i<indices.Count;i++)indices[i]=cells.Rotate(indices[i]);
                    if(replacements.Count>0)
                    {
                        var pending=replacements.Select(cells.Rotate).ToArray();
                        replacements.Clear();replacements.UnionWith(pending);
                    }
                }
            });
            dirty.Add(manager);
        }
        static void AlignRailCargo(int cell)
        {
            // Stored rail packets have no world Pickupables slot. A blocked
            // packet also has no lastFlow direction for RenderEveryTick to
            // interpolate. Keep ONI's existing handle, including on a full rail.
            var flow=Game.Instance.solidConduitFlow;
            var handle=flow.GetContents(cell).pickupableHandle;
            if(!handle.IsValid())return;
            var item=flow.GetPickupable(handle);
            if(item==null)return;
            item.gameObject.transform.SetPosition(Grid.CellToPosCCC(cell,Grid.SceneLayer.SolidConduitContents));
            item.UpdateCachedCell(cell);
        }
        internal void Apply()
        {
            foreach(var shift in shifts)shift();
            // The contents array and SOA reverse index must agree before
            // looking up a packet, especially in adjacent occupied cells.
            if(railDestinations!=null)foreach(int cell in railDestinations)
                ArkSystems.Run("rail cargo",()=>AlignRailCargo(cell));
            // Allow ONI's own circuit tick to refresh bridges, consumers and
            // logic groups after all five maps and transforms agree.
            foreach(var manager in dirty)manager.ForceRebuildNetworks();
        }
    }
}
