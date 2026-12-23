using UnityEngine;

[Flags] public enum UtilityConnections{Left=1,Right=2,Up=4,Down=8}
public struct UtilityNetworkGridNode {public UtilityConnections connections;public int networkIdx;}
public interface IUtilityNetworkMgr{void ForceRebuildNetworks();}
public class Network:IUtilityNetworkMgr{
 public HashSet<int> physicalNodes=new(),visualNodes=new();
 public Dictionary<int,object> items=new(),endpoints=new(),semiVirtualLinks=new();
 public Dictionary<int,int> links=new();
 public UtilityNetworkGridNode[] physicalGrid=new UtilityNetworkGridNode[Grid.N],visualGrid=new UtilityNetworkGridNode[Grid.N];
 public int dirty; public void ForceRebuildNetworks()=>dirty++;
}
public record struct Packet(int handle,float mass,float temperature,int germs,object cargo){
 public HandleVector<int>.Handle pickupableHandle=>new(handle);
}
public class Flow {
 public Packet[] grid=new Packet[Grid.N];public HashSet<int> replacements=new();public Info soaInfo=new();
 public Dictionary<int,Pickupable> payloads=new();
 public Packet GetContents(int cell)=>grid[cell];
 public Pickupable GetPickupable(HandleVector<int>.Handle h)=>payloads.GetValueOrDefault(h.id);
 public class Info{public List<int> cells=new();}
}
public class HandleVector<T>{public record struct Handle(int id){public bool IsValid()=>id>0;}}
public class KCompactedVector<T>{public Dictionary<int,T> entries=new();public T GetData(HandleVector<int>.Handle h)=>entries[h.id];}
public struct Extents{ public int x,y,width,height;}
public class ScenePartitionerEntry{public object obj;public int x,y;}
public class GameScenePartitioner{
 public static GameScenePartitioner Instance=new();
 public KCompactedVector<ScenePartitionerEntry> scenePartitionerEntries=new();
 public bool Lookup(HandleVector<int>.Handle h,out ScenePartitionerEntry value)=>scenePartitionerEntries.entries.TryGetValue(h.id,out value);
 public void UpdatePosition(HandleVector<int>.Handle h,int x,int y){
  var entry=scenePartitionerEntries.GetData(h);entry.x=x;entry.y=y;
 }
}
// Same arithmetic as the game: end caps and exhaust heat read a footprint cached at spawn.
public class AnimTileable:KMonoBehaviour{
 public Extents extents;public HandleVector<int>.Handle partitionerEntry;public bool left,right;public int refreshed;
 void UpdateEndCaps(){
  refreshed++;
  int cell=Grid.PosToCell(gameObject);var at=Grid.CellToXY(cell);
  bool Same(int c)=>Grid.Objects[c,(int)ObjectLayer.Building]?.GetComponent<AnimTileable>()!=null;
  left=!Same(Grid.OffsetCell(cell,extents.x-at.x-1,0));right=!Same(Grid.OffsetCell(cell,extents.x-at.x+extents.width,0));
 }
 public void Spawned()=>UpdateEndCaps();
}
public class SpaceHeater:KMonoBehaviour{public Extents extents;}
public class LogicEventSender:ILogicUIElement{public int GetLogicUICell()=>cell;public int cell;public int value;}
public class LogicPorts:KMonoBehaviour{public int cell;public List<LogicEventSender> inputPorts=new(),outputPorts=new();}
public class Constructable:KMonoBehaviour{public HandleVector<int>.Handle solidPartitionerEntry;public Extents ladderDetectionExtents;}
public enum ConduitType {None,Gas,Liquid}
public class Conduit:KMonoBehaviour{public int cell;public ConduitType type;}
public class RequireOutputs:KMonoBehaviour{
 public int utilityCell,checks;
 public int pipeAt=-1;public bool connected,hasRoom,empty;
 void UpdateConnectionState(bool force_update){
  if(force_update)throw new Exception("do not force the status");
  connected=utilityCell==pipeAt;checks++;
 }
 void UpdatePipeRoomState(bool force_update)=>hasRoom=!connected||empty;
}
public class ElementFilter:KMonoBehaviour{
 public int filteredCell,observed=-1;
 void UpdateConduitExistsStatus()=>observed=filteredCell;
}
public class RequireInputs:KMonoBehaviour{
 public bool RequiresInputConduit=true;
 public int observed=-1;
 public void Sim200ms(float dt)=>observed=GetComponent<ConduitConsumer>().utilityCell;
}
public class ConduitFlowVisualizer{
 public HashSet<int> insulatedCells=new(),radiantCells=new();
 public void AddThermalConductivity(int cell,float k){if(k<1)insulatedCells.Add(cell);if(k>1)radiantCells.Add(cell);}
 public void RemoveThermalConductivity(int cell,float k){if(k<1)insulatedCells.Remove(cell);if(k>1)radiantCells.Remove(cell);}
}
public class LogicUtilityNetworkLink:KMonoBehaviour{public int cell_one,cell_two;}
public class LogicHammer:KMonoBehaviour{public int resonator_cell;}
public class LogicDuplicantSensor:KMonoBehaviour{
 public bool pickupablesDirty;
 public Extents pickupableExtents;
 public int refreshes;
 void RefreshReachableCells()=>refreshes++;
}
public class LogicGateVisualizer:KMonoBehaviour{
 readonly List<IOVisualizer> visChildren=new();
 sealed class IOVisualizer(int start):ILogicUIElement{
  int cell=start;
  public int GetLogicUICell()=>cell;
 }
 public ILogicUIElement Add(int cell){var port=new IOVisualizer(cell);visChildren.Add(port);return port;}
}
public class ConduitConsumer:KMonoBehaviour{public bool isOn;public int utilityCell;}
public class KBatchedAnimInstanceData{
 public Matrix2x3 matrix;
 public void SetOverrideTransformMatrix(Matrix2x3 m)=>matrix=m;
}
public class KBatchedAnimTracker:KMonoBehaviour{
 public KBatchedAnimController controller;
 public bool useTargetPoint;
 public HashedString symbol=new("meter_target");
}
public class KBatchedAnimController:KMonoBehaviour{
 public float animWidth=1,animHeight=1,animScale=1;
 public bool symbolAvailable=true;
 public KBatchedAnimInstanceData upload=new();
 public KBatchedAnimInstanceData GetBatchInstanceData()=>upload;
 public Matrix2x3 GetTransformMatrix(Vector2 scale)=>new(){m02=gameObject.transform.position.x};
 public Matrix2x3 GetSymbolLocalTransform(HashedString symbol,out bool visible){
  visible=symbolAvailable;return new Matrix2x3{m02=.375f};
 }
 public bool enabled=true;public int dirty,registered,visibility;
 void ValidateRegistration()=>registered++;
 void RefreshVisibilityListener()=>visibility++;
 public void SetDirty()=>dirty++;
 public Matrix2x3 GetTransformMatrix()=>default;
}
public class Structure:KMonoBehaviour{public void UpdatePosition(){}}
public class AccessControl:KMonoBehaviour{public void SetRegistered(bool value){}}
public class FakeFloorAdder:KMonoBehaviour{public void SetFloor(bool value){}}
public class Ladder:KMonoBehaviour{public bool isPole;public int[] offsets={0};}
public class Light2D:KMonoBehaviour{public MaterialPropertyBlock materialPropertyBlock=new();public Transform transform=>gameObject.transform;public void FullRefresh(){}}
public class ElementConsumer:KMonoBehaviour{public bool IsSimActive;public void UpdateSimData(){}}
public class ElementEmitter:KMonoBehaviour{public bool IsSimActive;public void OnSimActivate(){}}
public class SimCellOccupier:KMonoBehaviour {
 public bool doReplaceElement;public float strengthMultiplier;public byte GetSimCellProperties()=>12;
 public bool ready;
 public bool IsReady()=>ready;
}
public class Pathfinding{
 public static Pathfinding Instance=new();
 public HashSet<int> observed;
 public void AddDirtyNavGridCell(int c)=>observed?.Add(c);
}
public static class TileVisualizer{public static void RefreshCell(int c,ObjectLayer a,ObjectLayer b){}}
namespace ONI_ARK { internal static class ArkFastTrack { internal static void SyncConduits(){} internal static void Invalidate(){} } }
public class SteamTurbine:KMonoBehaviour { public int[] srcCells; }
public class AirConditioner:KMonoBehaviour { public int cooledAirOutputCell; }
public struct TestThermalPayload {
 public bool overrideExtents;
 public Extents overriddenExtents;
 public void OverrideExtents(Extents box){overrideExtents=true;overriddenExtents=box;}
}
public static class GameComps{
 public static Temp StructureTemperatures=new();
 public static Foundations RequiresFoundations=new();
 public class Foundations {
  public GameObject owner;
  public struct Data {
   public int cell;
   public HandleVector<int>.Handle partitionerEntry1,partitionerEntry2;
   public System.Action<object> changeCallback;
  }
  public Data data;
  public HandleVector<int>.Handle GetHandle(GameObject go)=>new(go==owner?1:0);
  public Data GetData(HandleVector<int>.Handle h)=>data;
  public void SetData(HandleVector<int>.Handle h,Data state)=>data=state;
 }
 public class Temp{
  public GameObject owner;
  public TestThermalPayload data;
  public TestThermalPayload GetPayload(HandleVector<int>.Handle h)=>data;
  public void SetPayload(HandleVector<int>.Handle h,ref TestThermalPayload value)=>data=value;
  public HandleVector<int>.Handle GetHandle(GameObject go)=>new(go==owner?1:0);
  public bool IsEnabled(HandleVector<int>.Handle h)=>true;
  public void Enable(HandleVector<int>.Handle h){}
 }
}
public static partial class Grid{
 public static bool[] DupePassable=new bool[N];
 public static bool[] HasDoor=new bool[N],HasLadder=new bool[N],HasPole=new bool[N],CritterImpassable=new bool[N],
  DupeImpassable=new bool[N],RenderedByWorld=new bool[N],PreventIdleTraversal=new bool[N];
 public static HashSet<int> FakeFloor=new(); public static int OffsetCell(int c,int offset)=>c+offset;
}
public static partial class SimMessages{
 public static void SetInsulation(int c,float v){} 
 static readonly System.Reflection.MethodInfo guard=typeof(ONI_ARK.ArkVeilGuard).GetMethod("Prefix",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic);
 public static void ClearCellProperties(int c,byte v,int i){var a=new object[]{c,v};guard.Invoke(null,a);Grid.Properties[c]&=(byte)~(byte)a[1];}
 public static void SetCellProperties(int c,byte v,int i)=>Grid.Properties[c]|=v; public static void SetStrength(int c,int i,float v){}
}

// Run in isolation: no test grid slots or live voyage managers are replaced.
internal static class AutomationChecks{
 // Between a cell commit and ONI's next 200ms sim step the FoundationTile
 // objects have changed but the old solids can still be present in Grid.
 static void ShaftRoundTrip(){
  const int layer=(int)ObjectLayer.FoundationTile;
  const int home=61,shaft=-4;
  int Cell(int x,int y)=>Grid.XYToCell(home+x,20+y);
  var saved=(from y in Enumerable.Range(13,4) from x in Enumerable.Range(-7,8)
             let c=Cell(x,y) select (c,go:Grid.Objects[c,layer],solid:Grid.Solid[c],door:Grid.HasDoor[c],
                 passable:Grid.DupePassable[c],ladder:Grid.HasLadder[c])).ToArray();
  var path=Pathfinding.Instance;
  try{
   var dirty=new HashSet<int>();Pathfinding.Instance=new Pathfinding{observed=dirty};
   var def=new BuildingDef("Tile"){IsFoundation=true,TileLayer=ObjectLayer.FoundationTile};
   GameObject Deck(int c,bool replace=true){
    var go=new GameObject("Tile");var xy=Grid.CellToXY(c);go.transform.position=new(xy.x,xy.y,0);
    var b=go.AddComponent<BuildingComplete>();b.Def=def;b.last=c;b.PlacementCells=new[]{c};
    go.AddComponent<SimCellOccupier>().doReplaceElement=replace;
    return go;
   }
   var door=new GameObject("Door");door.AddComponent<Door>().doorType=Door.DoorType.Internal;
   void Layout(int center,bool initial){
    for(int y=13;y<=16;y++)for(int x=-7;x<=0;x++){
     int c=Cell(x,y);
     bool tile=y>=15&&Math.Abs(x-center)<=2&&x!=center;
     bool doorway=y<=14&&x==center-1;
     Grid.Objects[c,layer]=tile?Deck(c):doorway?door:null;
     Grid.HasDoor[c]=doorway;Grid.HasLadder[c]=x==center;Grid.DupePassable[c]=false;
     // Keep the previous solid bit inside the overlap, as in DestroySelf.
     if(initial||Math.Abs(x-center)>2)Grid.Solid[c]=tile;
    }
   }
   int at=shaft;
   Layout(at,true);
   foreach(int dx in new[]{1,-1}){
    dirty.Clear();
    var map=new ONI_ARK.ShipCells();
    for(int y=13;y<=16;y++)map.Row(Cell(at-2,y),Cell(at+2,y),dx);
    var systems=new ONI_ARK.ArkSystems(Array.Empty<GameObject>(),map,dx);
    systems.Detach();Layout(at+dx,false);systems.Index();
    for(int y=15;y<=16;y++)
     if(Grid.Solid[Cell(at,y)]||!Grid.Solid[Cell(at+dx,y)])throw new Exception("missing stale shaft fixture");
    systems.Attach();
    for(int y=15;y<=16;y++){
     int closed=Cell(at,y),opened=Cell(at+dx,y);
     if(!Grid.Solid[closed]||Grid.Solid[opened]||!Grid.HasLadder[opened]||
        !dirty.Contains(closed)||!dirty.Contains(opened))throw new Exception($"shaft dx={dx} y={y} solids or nav dirtiness");
    }
    at+=dx;
    if(!Grid.HasDoor[Cell(at-1,13)]||!Grid.HasDoor[Cell(at-1,14)]||
       !Grid.Solid[Cell(at-1,15)])throw new Exception("door lintel lost");
   }
   // A gap in the foundation layer alone is insufficient evidence for clearing.
   int src=Cell(-2,13),dst=src+1;
   foreach(string mode in new[]{"replacement","sourceDoor","oldDoor","newDoor","passable","mesh","natural"}){
    dirty.Clear();
    Grid.HasDoor[src]=mode=="sourceDoor";Grid.HasDoor[dst]=mode=="oldDoor";
    Grid.Solid[src]=false;Grid.Solid[dst]=true;Grid.DupePassable[dst]=mode=="passable";
    Grid.Objects[dst,layer]=mode=="natural"?null:Deck(dst,mode!="mesh");
    var map=new ONI_ARK.ShipCells();map.Row(src,dst,1);
    var systems=new ONI_ARK.ArkSystems(Array.Empty<GameObject>(),map,1);
    systems.Detach();
    Grid.Objects[dst,layer]=mode=="replacement"?Deck(dst):null;
    Grid.HasDoor[dst]=mode=="newDoor";
    systems.Index();systems.Attach();
    if(!Grid.Solid[dst]||dirty.Contains(dst))throw new Exception("incorrectly cleared "+mode);
   }
   Console.WriteLine("East/west two-cell shaft, door lintel, nav invalidation and protected solids OK");
  }finally{
   Pathfinding.Instance=path;
   foreach(var s in saved){
    Grid.Objects[s.c,layer]=s.go;Grid.Solid[s.c]=s.solid;Grid.HasDoor[s.c]=s.door;
    Grid.DupePassable[s.c]=s.passable;Grid.HasLadder[s.c]=s.ladder;
   }
  }
 }
 static void BlockedRail(){
  var g=Game.Instance;
  var oldNet=g.solidConduitSystem;var oldFlow=g.solidConduitFlow;
  try{
   var net=g.solidConduitSystem=new Network();
   var flow=g.solidConduitFlow=new Flow();
   int start=Grid.XYToCell(32,26),shore=start-8;
   Pickupable Load(int cell,int handle){
    var item=new GameObject("blocked").AddComponent<Pickupable>();
    item.gameObject.transform.position=Grid.CellToPosCCC(cell,Grid.SceneLayer.SolidConduitContents);
    item.cachedCell=cell;
    flow.payloads[handle]=item;net.physicalNodes.Add(cell);flow.soaInfo.cells.Add(cell);
    flow.grid[cell]=new Packet(handle,handle,285,handle,item);
    return item;
   }
   var left=Load(start,10);var right=Load(start+1,20);var fixedItem=Load(shore,12);
   int steps=0;
   void Check(int cell,Pickupable item,int count){
    var packet=flow.grid[cell];
    if(packet.cargo!=item||flow.GetPickupable(packet.pickupableHandle)!=item||
       Grid.PosToCell(item.gameObject)!=cell||item.cachedCell!=cell||item.cacheUpdates!=count)
     throw new Exception("rail packet identity, transform or cached cell");
   }
   foreach(int dx in new[]{1,1,-1,0,-1}){
    var map=new ONI_ARK.ShipCells();
    if(dx==0){map.Column(start,start);map.Column(start+1,start+1);}
    else map.Row(start,start+1,dx);
    new ONI_ARK.ArkNetworks(map).Apply();
    start=map.Map(start);steps++;
    Check(start,left,steps);Check(start+1,right,steps);Check(shore,fixedItem,0);
    if(flow.grid.Count(p=>p.pickupableHandle.IsValid())!=3||
       !flow.soaInfo.cells.SequenceEqual(new[]{start,start+1,shore}))
     throw new Exception("rail packet count or SOA cells");
   }
   Console.WriteLine("Blocked rail packets remain attached during overlapping shifts and lift; shore unchanged");
  }finally{g.solidConduitSystem=oldNet;g.solidConduitFlow=oldFlow;}
 }
 static void CopiedFloor(int dx,bool permeable){
  const int layer=(int)ObjectLayer.FoundationTile;
  int src=Grid.XYToCell(65,35),dst=src+dx;
  var original=GameComps.RequiresFoundations;
  var path=Pathfinding.Instance;
  var oldSource=Grid.Objects[src,layer];var oldDest=Grid.Objects[dst,layer];
  bool oldSolid=Grid.Solid[src],newSolid=Grid.Solid[dst],passable=Grid.DupePassable[dst],door=Grid.HasDoor[dst];
  var atmosphere=(Grid.Element[dst],Grid.Mass[dst],Grid.Temperature[dst],Grid.DiseaseIdx[dst],Grid.DiseaseCount[dst]);
  try{
   var dirty=new HashSet<int>();Pathfinding.Instance=new Pathfinding{observed=dirty};
   var air=ElementLoader.FindElementByHash(SimHashes.Oxygen);
   Grid.Element[dst]=air;Grid.Mass[dst]=1.7f;Grid.Temperature[dst]=293;Grid.DiseaseIdx[dst]=2;Grid.DiseaseCount[dst]=47;
   var def=new BuildingDef("Tile"){IsFoundation=true,TileLayer=ObjectLayer.FoundationTile};
   GameObject Floor(int x,bool replace){
    var tile=new GameObject("deck");tile.transform.position=new(x,35,0);
    tile.AddComponent<BuildingComplete>().Def=def;
    tile.AddComponent<SimCellOccupier>().doReplaceElement=replace;
    return tile;
   }
   foreach(string mode in new[]{"deck","gap","mesh","passable","door","blueprint","ready","unrelated","oldDoor","oldPassable","natural","other"}){
    if(!permeable && mode is "oldDoor" or "oldPassable" or "natural" or "other")continue;
    dirty.Clear();
    Grid.Solid[src]=true;Grid.Solid[dst]=permeable;
    Grid.DupePassable[dst]=mode=="oldPassable";Grid.HasDoor[dst]=mode=="oldDoor";
    Grid.Objects[src,layer]=Floor(65,mode!="mesh");
    Grid.Objects[dst,layer]=permeable&&mode!="natural"?Floor(65+dx,mode=="other"):null;
    if(permeable&&mode!="natural")Grid.Objects[dst,layer].GetComponent<BuildingComplete>().Def=
      new BuildingDef("vented floor"){IsFoundation=true,TileLayer=ObjectLayer.FoundationTile};
    var bed=new GameObject("bed");bed.transform.position=new(65,36,0);
    var b=bed.AddComponent<BuildingComplete>();b.Def=new BuildingDef("bed");
    b.last=src+Grid.WidthInCells;b.PlacementCells=new[]{b.last};
    var manager=GameComps.RequiresFoundations=new GameComps.Foundations{owner=bed};
    manager.data.cell=b.last;
    bool? valid=null;
    manager.data.changeCallback=_=>valid=Grid.Solid[manager.data.cell-Grid.WidthInCells];
    var map=new ONI_ARK.ShipCells();map.Row(Math.Min(src,dst),Math.Max(src,dst),dx);map.Row(b.last,b.last,dx);
    var systems=new ONI_ARK.ArkSystems(new[]{bed},map,dx);
    Grid.Objects[src,layer]=null;
    Grid.Objects[dst,layer]=null;
    if(mode!="gap"){
     var incoming=Floor(65+dx,mode!="mesh");
     if(mode=="unrelated")incoming.GetComponent<BuildingComplete>().Def=new BuildingDef("another tile");
     if(mode=="ready")incoming.GetComponent<SimCellOccupier>().ready=true;
     if(mode=="blueprint"){incoming=new GameObject();incoming.AddComponent<BuildingUnderConstruction>().Def=def;}
     Grid.Objects[dst,layer]=incoming;
    }
    // Build has marked the new tile. DestroySelf on the old airflow/mesh
    // tile immediately clears the bit, before OnModifyComplete can run.
    Grid.Solid[dst]=false;
    Grid.DupePassable[dst]=mode=="passable";Grid.HasDoor[dst]=mode=="door";
    systems.Detach();bed.transform.position=new(65+dx,36,0);b.UpdatePosition();
    systems.Index();systems.Attach();
    bool expected=mode=="deck";
    if(valid!=expected||Grid.Solid[dst]!=expected||dirty.Contains(dst)!=expected)
     throw new Exception($"copied floor {mode} dx={dx} permeable={permeable}: support={valid} solid={Grid.Solid[dst]} dirty={dirty.Contains(dst)}");
    if(Grid.Element[dst]!=air||Grid.Mass[dst]!=1.7f||Grid.Temperature[dst]!=293||
       Grid.DiseaseIdx[dst]!=2||Grid.DiseaseCount[dst]!=47)throw new Exception("support wrote into simulation");
   }
  }finally{
   GameComps.RequiresFoundations=original;Pathfinding.Instance=path;
   (Grid.Element[dst],Grid.Mass[dst],Grid.Temperature[dst],Grid.DiseaseIdx[dst],Grid.DiseaseCount[dst])=atmosphere;
   Grid.Objects[src,layer]=oldSource;Grid.Objects[dst,layer]=oldDest;
   Grid.Solid[src]=oldSolid;Grid.Solid[dst]=newSolid;Grid.DupePassable[dst]=passable;Grid.HasDoor[dst]=door;
  }
 }
 static void EndCaps(){
  const int layer=(int)ObjectLayer.Building;
  // Tables at 3, 5 and 7 as on the mess deck, then a joined pair and a heater.
  int[] seats={0,2,4,7,8};int y=30,at=50,first=0;
  var partition=GameScenePartitioner.Instance.scenePartitionerEntries.entries;
  var tables=new List<AnimTileable>();var live=new HashSet<GameObject>();
  GameObject Place(int x,string id){
   var go=new GameObject(id);go.transform.position=new(at+x,y,0);
   var b=go.AddComponent<BuildingComplete>();b.Def=new BuildingDef(id);b.last=Grid.XYToCell(at+x,y);b.PlacementCells=new[]{b.last};
   Grid.Objects[b.last,layer]=go;live.Add(go);return go;
  }
  foreach(int x in seats){
   var table=Place(x,"DiningTable").AddComponent<AnimTileable>();tables.Add(table);
   table.extents=new Extents{x=at+x,y=y,width=1,height=1};
   table.partitionerEntry=new(9000+x);partition[9000+x]=new ScenePartitionerEntry{obj=table.gameObject,x=at+x-1,y=y-1};
  }
  var heater=Place(11,"SpaceHeater").AddComponent<SpaceHeater>();heater.extents=new Extents{x=at+11,y=y,width=2,height=2};
  foreach(var t in tables)t.Spawned();
  void Check(string step){
   for(int i=0;i<seats.Length;i++){
    var t=tables[i];
    if(t.left!=(seats[i]!=8)||t.right!=(seats[i]!=7))throw new Exception($"table {seats[i]} lost a side after {step}: {t.left} {t.right}");
    var entry=partition[t.partitionerEntry.id];
    if(entry.x!=at+seats[i]-1||entry.y!=y-1)throw new Exception("table subscription after "+step);
   }
   if(step!="placement"&&tables[0].refreshed<1)throw new Exception("caps not refreshed");
   if(heater.extents.x!=at+11||heater.extents.y!=y||heater.extents.width!=2)throw new Exception("heater warms the old spot after "+step);
  }
  Check("placement");
  foreach(int dx in new[]{1,1,1,-1,-1,0,-1,1}){
   first=Grid.XYToCell(at,y);
   var map=new ONI_ARK.ShipCells();
   if(dx==0)for(int i=0;i<12;i++)map.Column(first+i,first+i);else map.Row(first,first+11,dx);
   var slots=live.Select(go=>(Grid.PosToCell(go),layer,go,false)).ToList();
   var motion=new ONI_ARK.ArkMotion(dx,map,live,slots);
   // The game reports every changed slot to its neighbours, once while the
   // hull is half moved and again whenever something nearby is built.
   foreach(var t in tables)t.Spawned();
   motion.Move();foreach(var t in tables){t.left=t.right=false;t.Spawned();t.refreshed=0;}motion.Finish();
   at+=dx;if(dx==0)y++;
   Check("step "+dx);
   foreach(var t in tables)t.Spawned();
   Check("neighbour change at "+at);
  }
  foreach(var go in live)Grid.Objects[Grid.PosToCell(go),layer]=null;
  foreach(var t in tables)partition.Remove(t.partitionerEntry.id);
  Console.WriteLine("Dining table end caps, joined pair, subscriptions and heater area follow the ship OK");
 }
 public static void Verify(){
  EndCaps();
  ShaftRoundTrip();
  BlockedRail();
  foreach(int dx in new[]{1,-1}){
   CopiedFloor(dx,false);CopiedFloor(dx,true);
  }
  Console.WriteLine("East/west copied deck over gap and released permeable tile: support, navigation, door and gas guards OK");
  var g=Game.Instance;
  var oldLogic=g.logicCircuitManager;var oldGas=g.gasFlowVisualizer;var oldLiquid=g.liquidFlowVisualizer;
  try{
   var logic=g.logicCircuitManager=new LogicCircuitManager();
   var gas=g.gasFlowVisualizer=new ConduitFlowVisualizer();
   var liquid=g.liquidFlowVisualizer=new ConduitFlowVisualizer();
   int start=Grid.XYToCell(42,32),shore=start-10;
   var ship=new GameObject("test controls");
   ship.transform.position=new(42,32,0);
   var bridge=ship.AddComponent<LogicUtilityNetworkLink>();bridge.cell_one=start;bridge.cell_two=start+2;
   var hammer=ship.AddComponent<LogicHammer>();hammer.resonator_cell=start+4;
   var sensor=ship.AddComponent<LogicDuplicantSensor>();
   sensor.pickupableExtents=new Extents{x=41,y=31,width=5,height=5};
   var underConstruction=ship.AddComponent<LogicGateVisualizer>().Add(start+1);
   var ports=ship.AddComponent<LogicPorts>();ports.cell=start;
   var output=ship.AddComponent<RequireOutputs>();output.utilityCell=start+1;
   var filter=ship.AddComponent<ElementFilter>();filter.filteredCell=start+2;
   var input=ship.AddComponent<RequireInputs>();ship.AddComponent<ConduitConsumer>().utilityCell=start;
   var sender=new LogicEventSender{cell=start+2,value=3};
   ports.inputPorts.Add(sender);ports.outputPorts.Add(sender);
   var preview=new LogicEventSender{cell=start+1};
   var stationary=new LogicEventSender{cell=shore};
   logic.list.AddRange(new ILogicUIElement[]{underConstruction,sender,sender,preview,stationary});
   var movers=new List<GameObject>{ship};
   void Pipe(int offset,ConduitType type,float conductivity){
    var obj=new GameObject("test pipe");movers.Add(obj);
    obj.transform.position=new(42+offset,32,0);
    var b=obj.AddComponent<BuildingComplete>();b.last=start+offset;b.PlacementCells=new[]{b.last};
    b.Def=new BuildingDef("test"){ThermalConductivity=conductivity};
    var pipe=obj.AddComponent<Conduit>();pipe.cell=b.last;pipe.type=type;
    (type==ConduitType.Gas?gas:liquid).AddThermalConductivity(b.last,conductivity);
   }
   Pipe(0,ConduitType.Gas,.1f);Pipe(1,ConduitType.Gas,.1f);Pipe(2,ConduitType.Gas,2);
   Pipe(0,ConduitType.Liquid,2);Pipe(1,ConduitType.Liquid,.1f);Pipe(2,ConduitType.Liquid,1);
   gas.insulatedCells.Add(shore);liquid.radiantCells.Add(shore);
   void Require(bool ok,string message){if(!ok)throw new Exception(message);}
   int cur=start,steps=0;
   void Step(int dx,bool visible){
    int dy=dx==0?1:0,delta=dx+dy*Grid.WidthInCells;
    var map=new ONI_ARK.ShipCells();
    if(dy!=0){for(int i=cur;i<=cur+3;i++)map.Column(i,i);}
    else map.Row(cur,cur+3,dx);
    int adds=0,removes=0;
    logic.onElemAdded=null;logic.onElemRemoved=null;
    if(visible){
     logic.onElemRemoved=e=>{Require(e.GetLogicUICell()==cur+(e==sender?2:1),"detach position");removes++;};
     logic.onElemAdded=e=>{Require(e.GetLogicUICell()==cur+delta+(e==sender?2:1),"attach position");adds++;};
    }
    sensor.pickupablesDirty=false;
    var systems=new ONI_ARK.ArkSystems(movers.ToArray(),map,dx);
    systems.Detach();
    // The old listener observes removal but misses the destination's add event.
    output.connected=false;output.hasRoom=true;output.empty=steps==1;
    output.pipeAt=steps==2?-1:cur+delta+1;
    foreach(var obj in movers){obj.transform.position+=new Vector3(dx,dy,0);obj.GetComponent<Building>()?.UpdatePosition();}
    systems.Index();systems.Attach();cur+=delta;steps++;
    Require(output.checks==steps&&output.connected==(steps!=3)&&output.hasRoom==(steps==2||steps==3),
       "connected, blocked and missing outlets must be sampled after the move");
    Require(input.observed==cur&&filter.observed==cur+2,"consumer and separate filter outlets");
    var pos=Grid.CellToXY(cur);
    Require(bridge.cell_one==cur&&bridge.cell_two==cur+2&&hammer.resonator_cell==cur+4,"bridge and hammer");
    Require(sensor.pickupableExtents.x==pos.x-1&&sensor.pickupableExtents.y==pos.y-1&&
      sensor.pickupablesDirty&&sensor.refreshes==steps,"duplicant sensor");
    Require(underConstruction.GetLogicUICell()==cur+1&&sender.cell==cur+2&&sender.value==3,"gate and shared port");
    Require(preview.cell==start+1&&stationary.cell==shore&&removes==adds&&adds==(visible?2:0),"preview/shore isolation");
    Require(gas.insulatedCells.SetEquals(new[]{shore,cur,cur+1})&&gas.radiantCells.SetEquals(new[]{cur+2}),"gas pipe tint");
    Require(liquid.radiantCells.SetEquals(new[]{shore,cur})&&liquid.insulatedCells.SetEquals(new[]{cur+1}),"liquid pipe tint");
   }
   Step(1,false);Step(-1,true);Step(1,true);Step(-1,false);Step(0,true);
   Console.WriteLine("Gate previews, bridge, hammer, sensor and insulated/radiant pipe overlays OK");
  }finally{g.logicCircuitManager=oldLogic;g.gasFlowVisualizer=oldGas;g.liquidFlowVisualizer=oldLiquid;}
 }
}
