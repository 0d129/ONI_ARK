using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace ONI_ARK
{
    // A move is split into three global passes. Do not interleave removal
    // and re-registration of adjacent devices: their footprints overlap.
    internal sealed class ArkSystems
    {
        // Equivalent to the no-elapsed-time branch of Game.SimEveryTick.
        // Commit queued grid writes and consume callbacks before copying cells.
        // The native sim is pipelined. The first frame submits the queued
        // writes and returns the previous buffer. The next retrieves committed
        // cells and callbacks. Do both before capturing mass and after placement
        // so falling water never collides with the old walls. LateUpdate only.
        static readonly MethodInfo syncCells=AccessTools.Method(typeof(Game),"UnsafeSim200ms",new[]{typeof(float)});
        internal static void FlushCellMessages()
        {
            if(syncCells==null)throw new MissingMethodException("Game.UnsafeSim200ms(float)");
            var zero=new object[]{0f};
            syncCells.Invoke(Game.Instance,zero);
            syncCells.Invoke(Game.Instance,zero);
        }
        readonly List<System.Action> detach=new List<System.Action>();
        readonly List<System.Action> index=new List<System.Action>();
        readonly List<System.Action> attach=new List<System.Action>();
        readonly ShipCells cells;
        readonly int dx;
        static readonly HashSet<string> Addresses=new HashSet<string>{
            "cell","gameCell","originCell","inputCell","outputCell","filteredCell","powerCell","<PowerCell>k__BackingField","utilityCell",
            "gasInputCell","liquidInputCell","solidInputCell","gasOutputCell","liquidOutputCell","solidOutputCell"
        };
        static readonly Dictionary<Type,FieldInfo[]> schemas=new Dictionary<Type,FieldInfo[]>();
        static readonly HashSet<string> Ports=new HashSet<string>{
            "LogicEventHandler","LogicEventSender","LogicPortVisualizer","MoveableLogicGateVisualizer","NetworkItem"
        };
        readonly HashSet<object> indexed=new HashSet<object>();
        static FieldInfo[] Fields(Type type)
        {
            if(schemas.TryGetValue(type,out var known))return known;
            var list=new List<FieldInfo>();
            for(Type t=type;t!=null&&t!=typeof(KMonoBehaviour)&&t!=typeof(object);t=t.BaseType)
            foreach(var field in t.GetFields(BindingFlags.Instance|BindingFlags.NonPublic|
                                             BindingFlags.Public|BindingFlags.DeclaredOnly))
            {
                var ft=field.FieldType;
                if((ft==typeof(int)&&(Addresses.Contains(field.Name)||
                       (t==typeof(LogicUtilityNetworkLink)&&(field.Name=="cell_one"||field.Name=="cell_two"))||
                       (t==typeof(AirConditioner)&&field.Name=="cooledAirOutputCell")||
                       (t==typeof(LogicHammer)&&field.Name=="resonator_cell")))||
                   (t==typeof(SteamTurbine)&&ft==typeof(int[])&&field.Name=="srcCells")||
                   (ft==typeof(HandleVector<int>.Handle)&&
                    (field.Name.EndsWith("PartitionerEntry",StringComparison.OrdinalIgnoreCase)||
                     field.Name.EndsWith("ChangedEntry",StringComparison.Ordinal)))||
                   // End caps look for a like neighbour beside this footprint,
                   // and a heater warms it. Both read it once, on spawn.
                   (ft==typeof(Extents)&&((field.Name=="extents"&&t.Assembly==typeof(Building).Assembly)||
                       field.Name=="ladderDetectionExtents"||
                       (t==typeof(LogicDuplicantSensor)&&field.Name=="pickupableExtents")))||
                   (t==typeof(LogicGateVisualizer)&&field.Name=="visChildren")||Ports.Contains(ft.Name)||
                   (ft.IsArray&&Ports.Contains(ft.GetElementType().Name)))list.Add(field);
            }
            return schemas[type]=list.ToArray();
        }
        void Cache(object owner)
        {
            if(owner==null||!indexed.Add(owner))return;
            foreach(var field in Fields(owner.GetType()))
            {
                object value=field.GetValue(owner);
                if(value is int addr)
                {
                    // The hammer points at a neighbour, possibly just beyond
                    // the ship. Move its query, never the object it points at.
                    int dest=owner is LogicHammer&&field.Name=="resonator_cell"&&Grid.IsValidCell(addr)
                        ?Grid.OffsetCell(addr,dx,cells.Rise):cells.Map(addr);
                    if(addr!=dest)index.Add(()=>field.SetValue(owner,dest));
                }
                else if(owner is SteamTurbine && value is int[] intake && field.Name=="srcCells")
                {
                    // Like the signal hammer these are queries, not owned tiles.
                    // Preserve references and move even the ports under the hull.
                    index.Add(()=>{
                        for(int i=0;i<intake.Length;i++)
                            if(Grid.IsValidCell(intake[i]))intake[i]=Grid.OffsetCell(intake[i],dx,cells.Rise);
                    });
                }
                else if(value is Extents area)
                {
                    area.x+=dx;area.y+=cells.Rise;
                    index.Add(()=>field.SetValue(owner,area));
                }
                else if(value is HandleVector<int>.Handle handle)
                {
                    if(!handle.IsValid())continue;
                    var partition=GameScenePartitioner.Instance;
                    if(!partition.Lookup(handle,out var entry)||entry==null)continue;
                    if(entry.obj is KMonoBehaviour component&&owner is KMonoBehaviour source&&
                        component.gameObject!=source.gameObject)continue;
                    int x=entry.x+dx,y=entry.y+cells.Rise;
                    // Detach may free a subscription before Index runs. A
                    // non-default handle alone does not validate its generation.
                    index.Add(()=>{
                        if(partition.Lookup(handle,out var current)&&ReferenceEquals(entry,current))
                            partition.UpdatePosition(handle,x,y);
                    });
                }
                // Includes the private IOVisualizer list of a gate blueprint.
                // These cells also participate in placement checks with the
                // automation overlay closed.
                else if(value is System.Collections.IEnumerable ports){foreach(var port in ports)Cache(port);}
                else if(value!=null)Cache(value);
            }
        }
        internal ArkSystems(GameObject[] objects,ShipCells map,int step)
        {
            cells=map;dx=step;
            PrepareCopiedFloors();
            foreach(var go in objects)
            {
                var b=go.GetComponent<Building>();
                foreach(var comp in go.GetComponents<KMonoBehaviour>())
                {
                    if(comp==null||!comp.isSpawned||comp is Building||comp is Structure)continue;
                    Cache(comp);
                    // Neighbours announced themselves while half the ship had
                    // moved. Look again once every slot and footprint is in place.
                    if(Caps(comp.GetType()) is MethodInfo caps)
                        validate.Add(()=>{if(comp!=null&&comp.isSpawned)caps.Invoke(comp,null);});
                    if(comp is RequireOutputs output)
                    {
                        // Clearing Grid.Objects notifies the old port immediately.
                        // Its listener moves AFTER the destination pipe was added.
                        // The flow tick only checks room and cannot clear NeedGasOut.
                        var connection=Method(typeof(RequireOutputs),"UpdateConnectionState",typeof(bool));
                        var room=Method(typeof(RequireOutputs),"UpdatePipeRoomState",typeof(bool));
                        validate.Add(()=>{
                            if(output==null||!output.isSpawned)return;
                            connection.Invoke(output,new object[]{false});
                            room.Invoke(output,new object[]{false});
                        });
                    }
                    if(comp is ElementFilter filter)
                    {
                        // The filtered outlet owns a separate subscription and status.
                        var check=Method(typeof(ElementFilter),"UpdateConduitExistsStatus");
                        validate.Add(()=>{if(filter!=null&&filter.isSpawned)check.Invoke(filter,null);});
                    }
                    if(comp is RequireInputs input&&input.RequiresInputConduit)
                    {
                        // The current game's input tick only checks requirements.
                        // Do not call ConduitUpdate, which actually transfers mass.
                        validate.Add(()=>{if(input!=null&&input.isSpawned)input.Sim200ms(0f);});
                    }
                    if(comp is LogicPorts ports)
                    {
                        if(ports.inputPorts!=null)foreach(var port in ports.inputPorts)Cache(port);
                        if(ports.outputPorts!=null)foreach(var port in ports.outputPorts)Cache(port);
                    }
                    if(comp is LogicDuplicantSensor sensor)
                    {
                        // Re-evaluate line of sight after all doors and solids
                        // are back. The native 200 ms tick samples the new box.
                        var dirty=ArkNetworks.Required(typeof(LogicDuplicantSensor),"pickupablesDirty");
                        var refresh=Method(typeof(LogicDuplicantSensor),"RefreshReachableCells");
                        validate.Add(()=>{
                            if(sensor==null)return;
                            dirty.SetValue(sensor,true);
                            refresh.Invoke(sensor,null);
                        });
                    }
                }
                if(b!=null&&b.isSpawned)PrepareBuilding(go,b);
                // A building can have multiple controllers, including a separate
                // foreground. A dirty flag alone cannot move a culled batch.
                var views=new List<KBatchedAnimController>();
                go.GetComponentsInChildren(false,views);
                foreach(var view in views)attach.Add(()=>Rebind(view));
            }
            // The open overlay has its own partition. Only reindex elements
            // owned by a moving component, never previews sharing its cells.
            var logic=Game.Instance.logicCircuitManager;
            if(logic==null||logic.onElemRemoved==null||logic.onElemAdded==null)return;
            var notified=new HashSet<ILogicUIElement>();
            foreach(var element in logic.GetVisElements())
            {
                if(element==null||!indexed.Contains(element)||!map.Moves.ContainsKey(element.GetLogicUICell())||
                   !notified.Add(element))continue;
                detach.Add(()=>logic.onElemRemoved?.Invoke(element));
                attach.Add(()=>logic.onElemAdded?.Invoke(element));
            }
        }
        static readonly Dictionary<Type,MethodInfo> capped=new Dictionary<Type,MethodInfo>();
        static MethodInfo Caps(Type type)
        {
            if(capped.TryGetValue(type,out var known))return known;
            return capped[type]=Fields(type).Any(f=>f.Name=="extents")
                ?type.GetMethod("UpdateEndCaps",BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,null,Type.EmptyTypes,null):null;
        }
        static MethodInfo Method(Type t,string name,params Type[] args)
        {
            return AccessTools.Method(t,name,args)??throw new MissingMethodException(t.Name,name);
        }
        static readonly MethodInfo refreshView=AccessTools.Method(typeof(KBatchedAnimController),"RefreshVisibilityListener",Type.EmptyTypes);
        static readonly MethodInfo validateView=AccessTools.Method(typeof(KBatchedAnimController),"ValidateRegistration",Type.EmptyTypes);
        static void Rebind(KBatchedAnimController view)
        {
            if(view==null)return;
            // An idle generator's tracker can be asleep on the commit frame.
            // Refresh its permanent world-space anchor, even on a single step.
            ArkMeter.Find(view)?.Align(0);
            view.SetDirty();
            if(!view.enabled)return;
            refreshView?.Invoke(view,null);
            validateView?.Invoke(view,null);
            view.SetDirty();
        }
        // A copied deck tile entering a shaft or a vacated permeable tile has been placed,
        // but ReplaceAndDisplaceElement publishes its Solid bit next sim tick.
        // Mirror SolidCells for just that gap before foundation callbacks run.
        // The actual occupier still owns all sim changes and its ready event.
        void PrepareCopiedFloors()
        {
            const int layer=(int)ObjectLayer.FoundationTile;
            foreach(var pair in cells.Moves)
            {
                int src=pair.Key,dst=pair.Value;
                // The sim removes the old tile asynchronously too. A stale solid at
                // head height in a new ladder shaft can trigger TryEntombedEscape
                // before the next 200ms navigation tick. Only clear a former
                // foundation that is actually vacant after the move.
                if(!Grid.Solid[src] && !Grid.HasDoor[src] && Grid.Solid[dst] &&
                    !Grid.DupePassable[dst] && !Grid.HasDoor[dst])
                {
                    var outgoing=Grid.Objects[dst,layer];
                    var leaving=outgoing?.GetComponent<BuildingComplete>()?.Def;
                    if(leaving!=null && leaving.IsFoundation && leaving.TileLayer==ObjectLayer.FoundationTile &&
                       outgoing.GetComponent<SimCellOccupier>()?.doReplaceElement==true)
                        attach.Add(()=>{
                            if(!Grid.Solid[dst] || Grid.DupePassable[dst] || Grid.HasDoor[dst] ||
                               Grid.Objects[dst,layer]!=null)return;
                            Grid.SetSolid(dst,false,CellEventLogger.Instance.SimCellOccupierDestroy);
                            Dirty(dst);
                        });
                    continue;
                }
                if(!Grid.Solid[src]||Grid.DupePassable[src]||Grid.HasDoor[src])continue;
                if(Grid.Solid[dst])
                {
                    // Airflow and mesh are solid for walking, but DestroySelf
                    // clears that bit synchronously *after* the new floor is
                    // marked. Recheck only these overlaps before validation.
                    if(Grid.DupePassable[dst]||Grid.HasDoor[dst])continue;
                    var outgoing=Grid.Objects[dst,layer];
                    if(outgoing==null||outgoing.GetComponent<SimCellOccupier>()?.doReplaceElement!=false)continue;
                    var leaving=outgoing.GetComponent<BuildingComplete>()?.Def;
                    if(leaving==null||!leaving.IsFoundation||leaving.TileLayer!=ObjectLayer.FoundationTile)continue;
                }
                var old=Grid.Objects[src,layer];
                if(old==null)continue;
                var def=old.GetComponent<BuildingComplete>()?.Def;
                if(def==null||!def.IsFoundation||def.TileLayer!=ObjectLayer.FoundationTile||
                   old.GetComponent<SimCellOccupier>()?.doReplaceElement!=true)continue;
                attach.Add(()=>{
                    if(Grid.Solid[dst]||Grid.DupePassable[dst]||Grid.HasDoor[dst])return;
                    var placed=Grid.Objects[dst,layer];
                    if(placed==null||ReferenceEquals(placed,old))return;
                    var floor=placed.GetComponent<BuildingComplete>();
                    if(floor==null||floor.Def!=def||floor.GetCell()!=dst)return;
                    var occ=placed.GetComponent<SimCellOccupier>();
                    if(occ==null||!occ.doReplaceElement||occ.IsReady())return;
                    Grid.SetSolid(dst,true,CellEventLogger.Instance.SimCellOccupierForceSolid);
                    Dirty(dst);
                });
            }
        }
        // RequiresFoundation is a separate component manager. Its cached
        // origin and both notification regions otherwise stay at the old port.
        void MoveFoundation(GameObject go)
        {
            var manager=GameComps.RequiresFoundations;
            if(manager==null)return;
            var h=manager.GetHandle(go);
            if(!h.IsValid())return;
            index.Add(()=>{
                // Re-read after the old hull has been released. It may already
                // have notified this building of a temporary loss of support.
                var data=manager.GetData(h);
                int dest=Grid.PosToCell(go);
                var oldPos=Grid.CellToXY(data.cell);
                var newPos=Grid.CellToXY(dest);
                data.cell=dest;
                manager.SetData(h,data);
                if(data.changeCallback==null)return;
                void Move(HandleVector<int>.Handle handle)
                {
                    if(!handle.IsValid())return;
                    if(GameScenePartitioner.Instance.Lookup(handle,out var entry)&&
                       entry!=null&&ReferenceEquals(entry.obj,go))
                        GameScenePartitioner.Instance.UpdatePosition(handle,entry.x+newPos.x-oldPos.x,entry.y+newPos.y-oldPos.y);
                }
                Move(data.partitionerEntry1);
                Move(data.partitionerEntry2);
            });
            validate.Add(()=>manager.GetData(h).changeCallback?.Invoke(h));
        }
        readonly List<System.Action> validate=new List<System.Action>();
        void PrepareBuilding(GameObject go,Building b)
        {
            MoveFoundation(go);
            var complete=go.GetComponent<BuildingComplete>();
            var def=b.Def;
            var from=b.PlacementCells.ToArray();
            var to=from.Select(cells.Map).ToArray();
            if(def.IsTilePiece)
            {
                var unregister=Method(typeof(Building),"UnregisterBlockTileRenderer");
                var register=Method(typeof(Building),"RegisterBlockTileRenderer");
                detach.Add(()=>unregister.Invoke(b,null));
                attach.Add(()=>{
                    register.Invoke(b,null);
                    foreach(int c in from)TileVisualizer.RefreshCell(c,def.TileLayer,def.ReplacementLayer);
                    foreach(int c in to)TileVisualizer.RefreshCell(c,def.TileLayer,def.ReplacementLayer);
                });
            }
            if(complete!=null)
            {
                // ONI only updates the overlay's thermal tint when a pipe
                // spawns or is removed. Remove all old tints before adding
                // any destination, including adjacent unlike pipe segments.
                if(def.ThermalConductivity!=1f&&go.GetComponent<Conduit>() is Conduit pipe)
                {
                    int src=b.GetCell(),dst=cells.Map(src);
                    var view=pipe.type==ConduitType.Gas?Game.Instance.gasFlowVisualizer:
                        pipe.type==ConduitType.Liquid?Game.Instance.liquidFlowVisualizer:null;
                    if(view!=null&&src!=dst)
                    {
                        float conductivity=def.ThermalConductivity;
                        detach.Add(()=>view.RemoveThermalConductivity(src,conductivity));
                        attach.Add(()=>view.AddThermalConductivity(dst,conductivity));
                    }
                }
                if(def.IsFoundation)
                {
                    detach.Add(()=>{
                        foreach(int c in from)
                        {
                            // The copy pass may already have installed a deck
                            // where a live mesh/airflow tile is leaving.
                            var other=Grid.Objects[c,(int)ObjectLayer.FoundationTile];
                            Grid.Foundation[c]=other!=null&&other!=go&&
                                other.GetComponent<BuildingComplete>()?.Def.IsFoundation==true;
                        }
                    });
                    attach.Add(()=>{foreach(int c in to)Grid.Foundation[c]=true;});
                }
                if(def.PreventIdleTraversalPastBuilding)
                {
                    detach.Add(()=>{foreach(int c in from)Grid.PreventIdleTraversal[c]=false;});
                    attach.Add(()=>{foreach(int c in to)Grid.PreventIdleTraversal[c]=true;});
                }
                var temp=GameComps.StructureTemperatures;
                var handle=temp.GetHandle(go);
                // Recalculate the native heat-exchange extents without removing
                // the component or sending duplicate structure registration events.
                if(handle.IsValid())attach.Add(()=>{
                    if(go==null||!handle.Equals(temp.GetHandle(go)))return;
                    // The turbine skirt and other custom exchange regions use
                    // absolute coordinates. Read the latest payload on attach.
                    var payload=temp.GetPayload(handle);
                    if(payload.overrideExtents)
                    {
                        var box=payload.overriddenExtents;
                        box.x+=dx;box.y+=cells.Rise;
                        payload.OverrideExtents(box);
                        temp.SetPayload(handle,ref payload);
                    }
                    if(temp.IsEnabled(handle))temp.Enable(handle);
                });
            }
            // The meeting spots around the pod are loose markers in the world.
            var social=go.GetComponent<SocialGatheringPoint>();
            if(social!=null&&social.isSpawned)attach.Add(()=>{
                if(!(ArkNetworks.Required(typeof(SocialGatheringPoint),"workables").GetValue(social) is
                    SocialGatheringPointWorkable[] spots))return;
                foreach(var spot in spots)if(spot!=null)
                    spot.transform.SetPosition(spot.transform.GetPosition()+new Vector3(dx,cells.Rise,0));
            });
            var structure=go.GetComponent<Structure>();
            if(structure!=null)index.Add(()=>structure.UpdatePosition());
            var access=go.GetComponent<AccessControl>();
            if(access!=null){detach.Add(()=>access.SetRegistered(false));attach.Add(()=>access.SetRegistered(true));}
            var floor=go.GetComponent<FakeFloorAdder>();
            if(floor!=null){detach.Add(()=>floor.SetFloor(false));attach.Add(()=>floor.SetFloor(true));}
            var ladder=go.GetComponent<Ladder>();
            if(ladder!=null)
            {
                var old=ladder.offsets.Select(o=>Grid.OffsetCell(b.GetCell(),b.GetRotatedOffset(o))).ToArray();
                detach.Add(()=>{foreach(int c in old){Grid.HasLadder[c]=false;Grid.HasPole[c]=false;Dirty(c);}});
                attach.Add(()=>{foreach(int c in old){
                    int k=cells.Map(c);Grid.HasLadder[k]=!ladder.isPole;Grid.HasPole[k]=ladder.isPole;Dirty(k);
                }});
            }
            var door=go.GetComponent<Door>();
            if(door!=null)DoorCells(door,b,from,to);
            var occupier=go.GetComponent<SimCellOccupier>();
            if(occupier!=null&&door==null)SolidCells(occupier,from,to);
            var light=go.GetComponent<Light2D>();
            if(light!=null)attach.Add(()=>light.FullRefresh());
            foreach(var consumer in go.GetComponents<ElementConsumer>())
            {
                var refresh=Method(typeof(ElementConsumer),"UpdateSimData");
                attach.Add(()=>{if(consumer.IsSimActive)refresh.Invoke(consumer,null);});
            }
            foreach(var emitter in go.GetComponents<ElementEmitter>())
            {
                var refresh=Method(typeof(ElementEmitter),"OnSimActivate");
                attach.Add(()=>{if(emitter.IsSimActive)refresh.Invoke(emitter,null);});
            }
        }
        static void Dirty(int c)=>Pathfinding.Instance.AddDirtyNavGridCell(c);
        void DoorCells(Door door,Building b,int[] from,int[] to)
        {
            var set=Method(typeof(Door),"SetWorldState",typeof(bool));
            int high=from.Max(c=>Grid.CellToXY(c).y);
            detach.Add(()=>{
                foreach(int c in from)
                {
                    if(Grid.CellToXY(c).y==high)Grid.FakeFloor.Remove(c);
                    Grid.HasDoor[c]=false;Grid.CritterImpassable[c]=false;Grid.DupeImpassable[c]=false;
                    Game.Instance.SetDupePassableSolid(c,false,false);
                    SimMessages.SetInsulation(c,1f);
                    SimMessages.ClearCellProperties(c,12,-1);
                    var replacement=Grid.Objects[c,(int)ObjectLayer.FoundationTile];
                    if(replacement==null||replacement==door.gameObject)
                    {
                        if(Grid.Element[c].IsSolid)Vacuum(c);
                        if(door.doorType!=Door.DoorType.Internal)
                        {
                            Grid.SetSolid(c,false,CellEventLogger.Instance.SimCellOccupierForceSolid);
                            Grid.RenderedByWorld[c]=true;
                        }
                    }
                    Dirty(c);
                }
            });
            attach.Add(()=>{
                foreach(int c in to)
                {
                    if(Grid.CellToXY(c).y==high+cells.Rise)Grid.FakeFloor.Add(c);
                    Grid.HasDoor[c]=true;SimMessages.SetCellProperties(c,8,-1);
                    if(door.doorType!=Door.DoorType.Internal)Grid.RenderedByWorld[c]=false;
                    Dirty(c);
                }
                set.Invoke(door,new object[]{true});
                // ONI processes the element replacement asynchronously. Keep
                // the front-end solid mask consistent before the next sim tick.
                if(door.doorType!=Door.DoorType.Internal)
                    foreach(int c in to)
                        Grid.SetSolid(c,!door.IsOpen(),CellEventLogger.Instance.SimCellOccupierForceSolid);
            });
        }
        static void Vacuum(int c)=>SimMessages.ReplaceElement(c,SimHashes.Vacuum,
            CellEventLogger.Instance.TemplateLoader,0,295.15f,255,0,-1);
        void SolidCells(SimCellOccupier occ,int[] from,int[] to)
        {
            var primary=occ.GetComponent<PrimaryElement>();
            byte props=Convert.ToByte(Method(typeof(SimCellOccupier),"GetSimCellProperties").Invoke(occ,null));
            detach.Add(()=>{
                foreach(int c in from)
                {
                    Game.Instance.RemoveSolidChangedFilter(c);
                    SimMessages.ClearCellProperties(c,props,-1);
                    if(occ.doReplaceElement)Vacuum(c);
                    Grid.SetSolid(c,false,CellEventLogger.Instance.SimCellOccupierDestroy);
                    SimMessages.SetStrength(c,1,1f);Dirty(c);
                }
            });
            attach.Add(()=>{
                foreach(int c in to)
                {
                    if(occ.doReplaceElement)
                    {
                        SimMessages.ReplaceElement(c,primary.ElementID,CellEventLogger.Instance.SimCellOccupierOnSpawn,
                            primary.Mass/to.Length,primary.Temperature,primary.DiseaseIdx,primary.DiseaseCount/to.Length,-1);
                        SimMessages.SetStrength(c,1,occ.strengthMultiplier);
                    }
                    else Game.Instance.AddSolidChangedFilter(c);
                    SimMessages.SetCellProperties(c,props,-1);
                    Grid.SetSolid(c,true,CellEventLogger.Instance.SimCellOccupierForceSolid);
                    Grid.RenderedByWorld[c]=false;Dirty(c);
                }
            });
        }
        // After hull placement, a failing optional callback must not leave
        // the following devices registered at the old world position.
        static readonly HashSet<string> warned=new HashSet<string>();
        internal static void Run(string stage,System.Action action)
        {
            try{action();}
            catch(Exception e)
            {
                var cause=e.GetBaseException();
                if(warned.Add(stage+cause.TargetSite))Debug.LogWarning("[ONI_ARK] LiveMove "+stage+" "+cause);
            }
        }
        internal void Detach(){foreach(var work in detach)Run("detach",work);}
        internal void Index(){foreach(var work in index)Run("index",work);}
        internal void Attach()
        {
            foreach(var work in attach)Run("attach",work);
            foreach(var work in validate)Run("validation",work);
        }
    }
}
