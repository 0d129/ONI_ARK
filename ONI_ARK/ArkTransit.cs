using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ONI_ARK
{
    public sealed partial class Landship
    {
        partial void RefreshRiderNavigation(ShipCells cells);
        // A permeable tile owns a solid-change filter independently of its
        // contents. Move it live so the old floor cannot remove the newly
        // installed filter when two adjacent tiles overlap during a shift.
        static readonly HashSet<string> Paving=new HashSet<string>{
            "Tile","MetalTile","GlassTile","InsulationTile","PlasticTile","BunkerTile"
        };
        sealed class PartMove
        {
            internal BuildingComplete Source;
            internal GameObject Destination;
            internal int Cell;
            internal bool Keep,Reuse;
            internal bool Same(PartMove other)
            {
                var a=Source.gameObject;var b=other.Source.gameObject;
                return Locked(a)==Locked(b) &&
                    a.GetComponent<PrimaryElement>().ElementID==b.GetComponent<PrimaryElement>().ElementID &&
                    a.GetComponent<BuildingHP>()?.HitPoints==b.GetComponent<BuildingHP>()?.HitPoints &&
                    a.GetComponent<BuildingFacade>()?.CurrentFacade==b.GetComponent<BuildingFacade>()?.CurrentFacade;
            }
            internal void Create(int dx,int dy)
            {
                var go=Source.gameObject;
                var primary=go.GetComponent<PrimaryElement>();
                var elements=go.GetComponent<Deconstructable>()?.constructionElements;
                Cell=Grid.OffsetCell(Source.GetCell(),dx,dy);
                Destination=Source.Def.Build(Cell,Source.Orientation,null,
                    elements!=null&&elements.Length>0?(IList<Tag>)elements:Source.Def.DefaultElementsWithPrimary(primary.Element.tag),
                    primary.Temperature,go.GetComponent<BuildingFacade>()?.CurrentFacade,false,Source.creationTime);
                if(Destination==null)throw new InvalidOperationException("Cannot build "+go.name);
                if(Locked(go))Protect(Destination);
                var hp=go.GetComponent<BuildingHP>();
                if(hp!=null)Destination.GetComponent<BuildingHP>().SetHitPoints(hp.HitPoints);
                var pr=go.GetComponent<Prioritizable>();
                if(pr!=null)Destination.GetComponent<Prioritizable>().SetMasterPriority(pr.GetMasterPriority());
            }
        }
        readonly struct Atmosphere
        {
            readonly int to;
            readonly SimHashes id;
            readonly float mass,temperature;
            readonly byte germs;
            readonly int count;
            internal Atmosphere(int c,int d,bool entering=false)
            {
                if(entering&&Grid.Solid[c])
                {
                    to=d;id=SimHashes.Vacuum;mass=0;temperature=295.15f;germs=255;count=0;
                    return;
                }
                to=d;id=Grid.Element[c].id;mass=Grid.Mass[c];temperature=Grid.Temperature[c];
                germs=Grid.DiseaseIdx[c];count=Grid.DiseaseCount[c];
            }
            internal void Apply()=>SimMessages.ReplaceElement(to,id,CellEventLogger.Instance.TemplateLoader,
                mass,temperature,germs,count,-1);
        }
        static void Shift(GameObject go,int dx,bool outside=false,int dy=0)
        {
            // Stop only displaced pedestrians. Stop() on a worker can finish
            // its movement chore and invalidate the current Workable.
            if(outside)go.GetComponent<Navigator>()?.Stop(false,true);
            var t=go.transform;
            t.SetPosition(t.GetPosition()+new Vector3(dx,dy,0));
            var item=go.GetComponent<Pickupable>();
            if(item==null)return;
            int cell=Grid.PosToCell(go);
            item.UpdateCachedCell(cell);
            item.objectLayerListItem?.Refresh(cell);
        }
        // A vent or a spill above an open cell creates travelling drops. Until
        // impact their mass is owned by FallingWater, not by the Grid. Preserve
        // the parallel contents list, velocity and fractional position. Only
        // source hull cells move, never an incoming drop outside the hull.
        static class FallingDrops
        {
            static readonly System.Reflection.FieldInfo physics=typeof(FallingWater).GetField("physics",
                System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
            static readonly System.Reflection.FieldInfo pos=physics?.FieldType.GetGenericArguments()[0].GetField("position");
            internal static void Move(ShipCells cells,int dx,int dy)
            {
                var owner=FallingWater.instance;
                if(owner==null)return;
                if(pos==null||!(physics.GetValue(owner) is System.Collections.IList drops))
                    throw new MissingFieldException("FallingWater.physics.position");
                for(int i=0;i<drops.Count;i++)
                {
                    object item=drops[i];
                    var p=(Vector2)pos.GetValue(item);
                    if(!cells.Moves.ContainsKey(Grid.PosToCell(p)))continue;
                    p.x+=dx;p.y+=dy;
                    pos.SetValue(item,p);
                    drops[i]=item; // ParticlePhysics is a struct.
                }
            }
        }
        static void Release(GameObject go)
        {
            // Send the normal ONI deletion event, then finish Unity cleanup before
            // writing gas into the former door/tile. Delayed cleanup vacuums it.
            Util.KDestroyGameObject(go);
            if(go!=null)UnityEngine.Object.DestroyImmediate(go);
        }
        // Recover only the two blueprint airlocks. Never clear player objects
        // or a different terrain solid in order to make the door fit.
        bool EnsureHatches()
        {
            var row=shape.Row(0);
            return EnsureHatch(row.left)&&EnsureHatch(row.right);
        }
        bool EnsureHatch(int x)
        {
            int low=Cell(position+x,1),high=Cell(position+x,2);
            GameObject door=null;
            foreach(int c in new[]{low,high})
            foreach(var layer in new[]{ObjectLayer.FoundationTile,ObjectLayer.Building})
            {
                var seen=Layer(c,layer);
                if(seen==null)continue;
                if((door!=null&&door!=seen)||seen.GetComponent<Door>()==null||
                    seen.GetComponent<BuildingComplete>()?.Def.PrefabID!="ManualPressureDoor"||
                    !Locked(seen))return false;
                door=seen;
            }
            if(door==null)
            {
                foreach(int c in new[]{low,high})
                {
                    if(Grid.Element[c].IsSolid&&Grid.Element[c].id!=SimHashes.Unobtanium)return false;
                    if(Layer(c,ObjectLayer.ReplacementTile)!=null)return false;
                }
                foreach(int c in new[]{low,high})if(Grid.Element[c].id==SimHashes.Unobtanium)
                    SimMessages.ReplaceElement(c,SimHashes.Vacuum,CellEventLogger.Instance.TemplateLoader,0,295.15f,255,0,-1);
                door=Scenario.PlaceBuilding(port,position+x-origin,1+Lift,"ManualPressureDoor",SimHashes.Cuprite);
                if(door==null)return false;
                Protect(door);
                Debug.Log("[ONI_ARK] Recovered fixed hatch at "+low);
            }
            var b=door.GetComponent<BuildingComplete>();
            if(b.GetCell()!=low||b.PlacementCells.Length!=2||!b.PlacementCells.Contains(high))return false;
            foreach(int c in new[]{low,high})
            {
                Grid.Objects[c,(int)ObjectLayer.FoundationTile]=door;
                if(b.Def.ObjectLayer==ObjectLayer.Building)Grid.Objects[c,(int)ObjectLayer.Building]=door;
                Grid.RenderedByWorld[c]=false;
            }
            return true;
        }
        void Refit()
        {
            if(shape.Classic)return;
            // Old saves may have a building where a former decoration was.
            // Never erase it merely by loading a colony.
            foreach(var a in Fitting.All)
            {
                var old=Layer(Cell(position+a.X,a.Y),a.Layer);
                if(IsMount(old)){Protect(old);continue;}
                if(a.Cells().Any(k=>{
                    int c=Cell(position+k.x,k.y);
                    if(Layer(c,a.Layer)!=null)return true;
                    if(shape.Inside(k.x,k.y))return false;
                    if(Grid.Solid[c])return true;
                    for(int i=0;i<(int)ObjectLayer.NumLayers;i++)
                        if(Structure((ObjectLayer)i)&&Grid.Objects[c,i]!=null&&!(k.y<0&&ArkDock.Shore((ObjectLayer)i)))return true;
                    return false;
                }))continue;
                var go=Scenario.PlaceBuilding(port,position+a.X-origin,a.Y+Lift,a.Id,SimHashes.Unobtanium);
                if(go!=null)Protect(go);
            }
        }
        static void Crush(GameObject go)
        {
            if(go==null)return;
            if(SelectTool.Instance?.selected!=null && SelectTool.Instance.selected.gameObject==go)
                SelectTool.Instance.Select(null,true);
            foreach(var storage in go.GetComponents<Storage>())storage.DropAll();
            if(go.GetComponent<BuildingComplete>()!=null)
                go.GetComponent<Deconstructable>()?.SpawnItemsFromConstruction(null);
            Release(go);
        }
        int StepAside(int c,int target)
        {
            var at=Grid.CellToXY(c);var originCell=Grid.CellToXY(Cell(target));
            int x=at.x-originCell.x,y=at.y-originCell.y;
            bool Swept(int u)=>shape.Footprint.Contains((u,y))||shape.Footprint.Contains((u,y+1));
            if(!Swept(x))return 0;
            int dx=target-position;
            // Keep walkers outside the moving wall, preferring a nearby
            // supported cell on the same side. Never remove a minion as debris.
            for(int d=1;d<=shape.Half+8;d++)
            {
                int u=x+d*dx;
                if(Swept(u))continue;
                int dest=Cell(target+u,y);
                if(target+u<5||target+u>=width-5)break;
                if(!Grid.IsValidCellInWorld(dest,world)||Grid.Solid[dest]||Grid.Solid[Grid.OffsetCell(dest,0,1)])continue;
                if(!Grid.Solid[Grid.OffsetCell(dest,0,-1)]||Grid.Element[dest].IsLiquid)continue;
                if(Layer(dest,ObjectLayer.Building)!=null)continue;
                return d*dx;
            }
            return 0;
        }
        void Transfer(int target,bool raise=false)
        {
            int dx=target-position;
            int dy=raise?1:0;
            if(Math.Abs(dx)+dy!=1)throw new ArgumentOutOfRangeException(nameof(target));
            ArkFastTrack.SyncConduits();
            ArkSystems.FlushCellMessages();
            var original=new List<(int cell,int layer,GameObject go,bool solid)>();
            var filled=new HashSet<int>();
            var airCells=new HashSet<int>();
            var objects=new HashSet<GameObject>();
            var live=new HashSet<GameObject>();
            var cells=new ShipCells();
            var parts=new List<PartMove>();
            var impact=new HashSet<GameObject>();
            var rock=new List<int>();
            var retired=new HashSet<GameObject>();
            if(raise)foreach(var a in Fitting.Retired)
            {
                var old=Layer(Cell(position+a.X,a.Y),a.Layer);
                if(IsMount(old)&&Locked(old)&&old.GetComponent<BuildingComplete>().Def.PrefabID==a.Id)
                {retired.Add(old);objects.Add(old);}
            }
            if(!shape.Classic)foreach(var a in Fitting.All)
            {
                var go=Layer(Cell(position+a.X,raise?Math.Max(a.Y,0):a.Y),a.Layer);
                if(!IsMount(go)||go.GetComponent<BuildingComplete>().Def.PrefabID!=a.Id||!objects.Add(go))continue;
                var b=go.GetComponent<BuildingComplete>();
                foreach(int c in b.PlacementCells)original.Add((c,(int)a.Layer,go,Grid.Solid[c]));
                if(!raise||a.Y>=0)parts.Add(new PartMove{Source=b});
            }
            var riders=new HashSet<GameObject>();
            var atmosphere=new List<Atmosphere>();
            if(raise)for(int x=-shape.Half;x<=shape.Half;x++)
            {
                // A cutaway may have disjoint intervals along a column.
                for(int lo=0;lo<=shape.Top;lo++)
                {
                    if(!shape.Inside(x,lo))continue;
                    int hi=lo;
                    while(shape.Inside(x,hi+1))hi++;
                    int tail=Cell(position+x,lo),nose=Cell(position+x,hi+1);
                    cells.Column(tail,Cell(position+x,hi));
                    atmosphere.Add(new Atmosphere(nose,tail,true));filled.Add(tail);airCells.Add(nose);
                    lo=hi;
                }
            }
            else for(int y=0;y<=shape.Top;y++)
            {
                var row=shape.Row(y);
                cells.Row(Cell(position+row.left,y),Cell(position+row.right,y),dx);
                int nose=Cell(target+(dx>0?row.right:row.left),y);
                int tail=Cell(position+(dx>0?row.left:row.right),y);
                atmosphere.Add(new Atmosphere(nose,tail,true));
                filled.Add(tail);airCells.Add(nose);
            }
            var walkers=new List<(GameObject go,int offset)>();
            foreach(var crew in Components.LiveMinionIdentities.Items)
            {
                int cell=Grid.PosToCell(crew.gameObject);
                if(Aboard(cell))riders.Add(crew.gameObject);
                else if(!raise&&Grid.IsValidCellInWorld(cell,world))
                {
                    int step=StepAside(cell,target);
                    if(step!=0)walkers.Add((crew.gameObject,step));
                }
            }
            for(int y=0;y<=shape.Top;y++)
            for(int x=-shape.Half;x<=shape.Half;x++)
            {
                if(!shape.Inside(x,y))continue;
                int c=Cell(position+x,y);
                bool edge=shape.Rim(x,y);
                var tile=Layer(c,ObjectLayer.FoundationTile);
                if(!Locked(edge?(tile??Layer(c,ObjectLayer.Building)):Layer(c,ObjectLayer.Backwall)))
                {
                    var actual=edge?(tile??Layer(c,ObjectLayer.Building)):Layer(c,ObjectLayer.Backwall);
                    Debug.LogWarning("[ONI_ARK] Hull gap local "+x+","+y+" cell "+c+" layer "+(edge?"rim":"wall")+
                        " found "+(actual==null?"empty":actual.name)+" element "+Grid.Element[c].id);
                    Halt((edge?"舰体":"墙纸")+"不完整 ("+x+","+y+")");return;
                }
                // Navigation treats mesh and airflow tiles as solid. Their
                // gas/liquid remains in the simulation cell, separate from
                // the tile material. Carry vacuum too, to clear the old cell.
                if(!Grid.Element[c].IsSolid && (!edge||shape.Hatch(x,y)) &&
                    (!Grid.Solid[c] || (tile!=null && tile.GetComponent<SimCellOccupier>()?.doReplaceElement==false)))
                {
                    int d=Grid.OffsetCell(c,dx,dy);
                    atmosphere.Add(new Atmosphere(c,d));
                    filled.Add(d);airCells.Add(c);
                }
                if(!edge && Grid.Solid[c] && tile==null && Layer(c,ObjectLayer.Building)==null){Halt("舱内有天然固体");return;}
                for(int i=0;i<(int)ObjectLayer.NumLayers;i++)
                {
                    var l=(ObjectLayer)i;
                    var go=Grid.Objects[c,i];
                    if(go==null)continue;
                    if(l==ObjectLayer.Pickupables)
                    {
                        var p=go.GetComponent<Pickupable>()?.objectLayerListItem;
                        for(;p!=null;p=p.nextItem)
                        {
                            var item=p.gameObject.GetComponent<Pickupable>();
                            if(item!=null && item.storage==null && Aboard(Grid.PosToCell(p.gameObject)))
                                riders.Add(p.gameObject);
                        }
                        continue;
                    }
                    if(l==ObjectLayer.Minion)continue;
                    if(!Structure(l)){riders.Add(go);continue;}
                    original.Add((c,i,go,Grid.Solid[c]));
                    if(!objects.Add(go))continue;
                    var b=go.GetComponent<Building>();
                    if(b!=null&&b.PlacementCells.Any(k=>!Aboard(k)))
                    {Halt("有建筑跨越舰体边界");return;}
                    var done=go.GetComponent<BuildingComplete>();
                    bool plain=done!=null&&Paving.Contains(done.Def.PrefabID)&&
                        go.GetComponent<Deconstructable>()?.IsMarkedForDeconstruction()!=true&&
                        !go.GetComponents<Workable>().Any(w=>w.worker!=null);
                    if(done!=null&&go.GetComponent<Door>()==null&&!ArkDock.Live(done.Def.PrefabID)&&(Locked(go)||plain))
                        parts.Add(new PartMove{Source=done});
                    else live.Add(go);
                }
            }
            var motion=new ArkMotion(dx,cells,live,original);
            // Only structures in the actual target (including exterior mounts)
            // can be crushed. A recessed gap or the road underneath is untouched.
            foreach(var k in shape.Footprint)
            {
                int c=Cell(target+k.x,k.y+dy);
                if(Aboard(c))continue;
                bool buildingTile=Grid.Foundation[c]||Layer(c,ObjectLayer.FoundationTile)!=null;
                for(int j=0;j<(int)ObjectLayer.NumLayers;j++)
                {
                    var go=Grid.Objects[c,j];
                    if(go==null||objects.Contains(go)||!Structure((ObjectLayer)j))continue;
                    if(k.y<0&&ArkDock.Shore((ObjectLayer)j))continue;
                    if(raise){Halt("上方有建筑，清空后重试升高");return;}
                    if(go==gameObject||go.GetComponent<BuildingComplete>()?.Def.PrefabID==HeadquartersConfig.ID)
                    {Halt("打印舱阻挡");return;}
                    original.Add((c,j,go,Grid.Solid[c]));
                    impact.Add(go);
                }
                if(Grid.Solid[c]&&!buildingTile)
                {
                    if(raise){Halt("上方有岩石，无法升高");return;}
                    rock.Add(c);
                }
            }
            // Match by world cell, never by local ordinal. A piece at the head
            // of a retained run needs a new neighbour but is not itself removed.
            var reusable=new Dictionary<(int,string),PartMove>();
            foreach(var m in parts)
            {
                string id=m.Source.Def.PrefabID;
                if(id=="ExteriorWall"||id=="Tile"||id=="MetalTile"||id=="GlassTile")
                    reusable.Add((m.Source.GetCell(),id),m);
            }
            foreach(var pair in reusable)
            {
                var next=(Grid.OffsetCell(pair.Key.Item1,dx,dy),pair.Key.Item2);
                if(reusable.TryGetValue(next,out var there)&&pair.Value.Same(there))
                {pair.Value.Reuse=true;there.Keep=true;}
            }
            parts.RemoveAll(m=>m.Reuse && m.Keep);
            var copying=parts.Where(m=>!m.Reuse).ToList();
            var selected=SelectTool.Instance?.selected;
            var focus=selected==null?null:copying.Find(m=>m.Source.gameObject==selected.gameObject);
            var moved=new List<(GameObject go,int offset)>();
            try
            {
                foreach(var m in copying)m.Create(dx,dy);
                foreach(var go in riders){Shift(go,dx,false,dy);moved.Add((go,dx));}
                foreach(var person in walkers){Shift(person.go,person.offset,true);moved.Add(person);}
            }
            catch
            {
                foreach(var person in moved)Shift(person.go,-person.offset,false,-dy);
                foreach(var m in copying)if(m.Destination!=null)Release(m.Destination);
                foreach(var entry in original)
                {
                    Grid.Objects[entry.cell,entry.layer]=entry.go;
                    if(Grid.Solid[entry.cell]!=entry.solid)
                        Grid.SetSolid(entry.cell,entry.solid,CellEventLogger.Instance.SimCellOccupierForceSolid);
                }
                throw;
            }
            if(focus!=null)SelectTool.Instance.Select(null,true);
            foreach(var go in retired)Release(go);
            foreach(var go in impact)Crush(go);
            int wake=Cell(position+(shape.Classic?-dx*(shape.Half+1):dx>0?-27:26),shape.Classic?0:-1);
            foreach(int c in rock)
            {
                var e=Grid.Element[c];
                // Leave the rubble in the wake. At the point of impact it would
                // be inside the hull that has just taken the place of the rock.
                if(e.IsSolid&&Grid.Mass[c]>0)
                    e.substance.SpawnResource(Grid.CellToPosCCC(wake,Grid.SceneLayer.Ore),Grid.Mass[c]*.5f,
                        Grid.Temperature[c],Grid.DiseaseIdx[c],Grid.DiseaseCount[c]/2);
                SimMessages.ReplaceElement(c,SimHashes.Vacuum,CellEventLogger.Instance.TemplateLoader,0,295.15f,255,0,-1);
            }
            foreach(var m in parts)if(!m.Keep)Release(m.Source.gameObject);
            motion.Move();
            ArkSystems.Run("falling liquid",()=>FallingDrops.Move(cells,dx,dy));
            position=target;
            if(raise)version=3;
            // All values were read before any writes. Clear displaced gas so
            // incoming solids cannot push a second copy into adjacent rooms.
            foreach(int c in airCells)if(!filled.Contains(c))
                SimMessages.ReplaceElement(c,SimHashes.Vacuum,CellEventLogger.Instance.TemplateLoader,0,295.15f,255,0,-1);
            foreach(var air in atmosphere)air.Apply();
            // Build marks the tile slots immediately, but Unity normally waits
            // until Start to run the occupier. The old tile has already queued
            // a vacuum. Let the native occupier submit its replacement after
            // that removal and before this step commits the simulation buffer.
            foreach(var m in copying)
            {
                var go=m.Destination;
                var occ=go.GetComponent<SimCellOccupier>();
                if(occ==null||!occ.doReplaceElement||occ.isSpawned)continue;
                var def=go.GetComponent<BuildingComplete>().Def;
                if(!def.IsFoundation||def.TileLayer!=ObjectLayer.FoundationTile)continue;
                ArkSystems.Run("copied floor",()=>{
                    occ.Spawn();
                    Grid.Foundation[m.Cell]=true;
                });
            }
            foreach(var rider in riders)
            {
                var nav=rider.GetComponent<Navigator>();
                if(nav!=null)ArkSystems.Run("navigation",()=>motion.MoveNavigator(nav));
            }
            motion.Finish();
            ArkSystems.FlushCellMessages();
            RefreshRiderNavigation(cells);
            Refit();Reveal();
            if(focus!=null)pendingFocus=focus.Destination;
        }
    }
}
