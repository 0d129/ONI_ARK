// Minimal deterministic fixtures for the real controller source, no Unity process.
using System.Reflection;
using UnityEngine;
using ProcGen;
using ProcGenGame;
namespace HarmonyLib {
class HarmonyPatch(params object[] args):Attribute {public object[] Targets=args;}
static class AccessTools{
 public static ConstructorInfo Constructor(Type t,Type[] args)=>t.GetConstructor(args);
 public static Type Inner(Type t,string name)=>t.GetNestedType(name);
 public static MethodInfo Method(Type t,string name,Type[] args=null)=>t.GetMethod(name,BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance,null,args,null);
 public static PropertyInfo Property(Type t,string s)=>t.GetProperty(s);
 public static FieldInfo Field(Type t,string s)=>t.GetField(s);
}}
namespace KSerialization {
public enum MemberSerialization {OptIn}
public class SerializationConfig(MemberSerialization m):Attribute {public MemberSerialization Mode=m;}
public class Serialize:Attribute{}
}
namespace UnityEngine {
public class Object {public static void Destroy(object o){}public static void DestroyImmediate(GameObject go){}}
public class GameObject(string n="") {
 public void SetActive(bool v)=>activeSelf=v;
 public Transform transform=new();public string name=n; public bool activeSelf=true;
 public List<GameObject> children=new();
 Dictionary<Type,object> data=new();
 public T AddOrGet<T>() where T:new()=>GetComponent<T>()??AddComponent<T>();
 public T AddComponent<T>() where T:new(){T c=new();data[typeof(T)]=c;if(c is KMonoBehaviour m)m.gameObject=this;return c;}
 public T GetComponent<T>()=>data.TryGetValue(typeof(T),out var v)?(T)v:data.Values.OfType<T>().FirstOrDefault();
 public void GetComponentsInChildren<T>(bool inactive,List<T> list){list.Clear();list.AddRange(GetComponents<T>());foreach(var c in children)list.AddRange(c.GetComponents<T>());}
 public T[] GetComponents<T>()=>data.Values.OfType<T>().ToArray();

 public void Trigger(int h,GameObject other){}
}
public class Mesh{public int subMeshCount=1;public Dictionary<int,List<int>> parts=new();public uint GetIndexCount(int part)=>(uint)parts[part].Count;public void SetTriangles(List<int> t,int part)=>parts[part]=new(t);}
public record struct Vector2(float x,float y);
public class Shader{static Dictionary<string,int> ids=new();public static int PropertyToID(string s)=>ids.TryGetValue(s,out int i)?i:ids[s]=ids.Count;public static Vector4 GetGlobalVector(int id)=>new(1.5f,0,0,12);public static Shader Find(string s)=>new();}
public class Material:Object{
 public string name;public int renderQueue=3000;
 public bool HasProperty(string s)=>true;public Vector2 GetTextureScale(string s)=>new(.5f,.5f);public Vector2 GetTextureOffset(string s)=>new(.05f,.05f);public Color GetColor(string s)=>new(1,1,1,1);
 public Material(Shader s){}
 public Material(Material src){renderQueue=src.renderQueue;}
}
public class SpriteRenderer{public Transform transform=new();public Material sharedMaterial;public int sortingOrder;}
public struct Quaternion {public static Quaternion identity=>default;public static Quaternion Euler(float x,float y,float z)=>default;}
public class Transform {
 public GameObject gameObject;
 public Quaternion localRotation;
 public Vector3 localPosition;
 public Vector3 position;
 public Vector3 GetPosition()=>position;
 public void SetPosition(Vector3 v)=>position=v;
}
public record struct Vector3(float x,float y,float z){
 public static Vector3 operator +(Vector3 a,Vector3 b)=>new(a.x+b.x,a.y+b.y,a.z+b.z);
}
public static class Debug{
 public static bool expectedFailure;
 public static void Log(string s)=>Console.WriteLine(s);
 public static void LogWarning(string s){
  if(!expectedFailure||!s.Contains("Cannot build ArkStack"))throw new Exception(s);
  expectedFailure=false;
 }}
}
namespace Rendering {public class BlockTileRenderer{}}
public class KAnimBatchManager{public void UpdateDirty(int frame){}}
public record struct HashedString(string name);
public struct Matrix2x3{
 public float m02;
 public static Matrix2x3 operator *(Matrix2x3 a,Matrix2x3 b)=>new(){m02=a.m02+b.m02};
}
public static class RenderQueues {public static int Gas=3500,WorldTransparent=3500,BlockTiles=4500;}
public class Vector2I(int a,int b){public int x=a,y=b;}
public record struct MinMax(float min,float max);
namespace Klei{
public class YamlIO{public class Error{}}
public class Data {public int globalTerrainSeed=4711;public GameSpawnData gameSpawnData=new();public Chunk world=new();}
public class Chunk {public int hiddenY;}
}
namespace ProcGen {
public class World {public string name,filePath,description; public Vector2I worldsize;public List<string> seasons;
 public MinMax startingBasePositionHorizontal,startingBasePositionVertical;public List<WeightedSubworldName> subworldFiles=new();}
public class WeightedSubworldName{public string name;public int minCount;}
public class WorldPlacement {public string world;public object worldMixing;}
public class ClusterLayout {public int startWorldIndex,menuOrder;public string name,description,filePath,coordinatePrefix,welcomeMessage;public List<WorldPlacement> worldPlacements;}
public class ClusterLayouts {public Dictionary<string,ClusterLayout> clusterCache=new();}
public class Worlds {public Dictionary<string,World> worldCache=new();}
public class WorldGenSettings {public World world;}
public static class SettingsCache {public static Worlds worlds=new();public static ClusterLayouts clusterLayouts=new();}
}
namespace TemplateClasses {public class Prefab{public string id {get;set;}public SimHashes element {get;set;}public int location_x {get;set;}public int location_y {get;set;}}public class Cell{}}
public class TemplateContainer {
 public List<TemplateClasses.Prefab> buildings=new(),otherEntities=new(),backwallEntities=new();
 public List<TemplateClasses.Cell> cells=new();
}
namespace ProcGenGame{
public class GameSpawnData{public Vector2I baseStartPos;}
public static class TemplateSpawning{
 public class TemplateSpawner{public TemplateContainer container=new();public Vector2I position=new(0,0);public UnityEngine.RectInt bounds;}
}
public class WorldgenSimData{
 public Sim.Cell[] cells=new Sim.Cell[Grid.N];public Sim.DiseaseCell[] diseaseCells=new Sim.DiseaseCell[Grid.N];
 public Sim.SimBackwall[] backwallCells=new Sim.SimBackwall[Grid.N];
}
public static class WorldGenSimUtil{public static void DoSettleSim(){}}
}
public static class Strings{public static void Add(params string[] values){}}
public class CustomGameSettings{public void LoadClusters(){}}
public static class Sim{
 public struct Cell{public ushort idx;public float mass,temperature;public ushort elementIdx=>idx;public void SetValues(ushort e,float t,float m){idx=e;mass=m;temperature=t;}}
 public struct DiseaseCell{public static DiseaseCell Invalid=>default;}
 public struct SimBackwall{public ushort elementIdx;public float temperature,mass;public void SetValues(ushort e,float m,float t)=>(elementIdx,mass,temperature)=(e,m,t);}
 public struct MassConsumedCallback{public ushort elemIdx; public float mass,temperature;public byte diseaseIdx;public int diseaseCount;}
}
public enum SimHashes{Vacuum,Glass,SandStone,Granite,Water,Oxygen,Cuprite,Algae,Carbon,IronOre,Dirt,GoldAmalgam,Unobtanium,Cloud,Diamond,Obsidian,Originium}
public enum ObjectLayer{Building,FoundationTile,LadderTile,Minion,Pickupables,Critter,Mover,Rover,Backwall,Wire,AttachableBuilding,LiquidConduit,GasConduit,SolidConduit,LogicWire,LogicGate,WireConnectors,ReplacementTile,DigPlacer,GasConduitTile,LiquidConduitTile,SolidConduitTile,WireTile,LogicWireTile,ReplacementGasConduit,ReplacementLiquidConduit,ReplacementSolidConduit,ReplacementWire,ReplacementLogicWire,NumLayers}
public class Substance{
 public object material,anim;
 public Color32 colour,uiColour;
 public bool renderedByWorld=true;
}
public class Element:Substance{
 public int idx;public byte hardness;public float lightAbsorptionFactor;
 public SimHashes id;public Tag tag=>new(name);
 public string name=>id.ToString();
 public bool IsLiquid=>id==SimHashes.Water;
 public bool IsSolid=>id is not (SimHashes.Water or SimHashes.Oxygen or SimHashes.Vacuum);
 public Element substance=>this;
 public static float dropped;
 public GameObject SpawnResource(Vector3 pos,float mass,float temp,byte disease,int count){dropped+=mass;return new();}
}
public static class ElementLoader{
 public static void CollectElementsFromYAML(){}
 public static void Load(){}
 public static Element[] elements=Enum.GetValues<SimHashes>().Select(s=>new Element{id=s}).ToArray();
 public static ushort GetElementIndex(SimHashes e)=>(ushort)e;
 public static Element FindElementByHash(SimHashes s)=>elements[(int)s];
}
public class FallingWater {
 struct ParticlePhysics {public Vector2 position; public float speed;}
 readonly List<ParticlePhysics> physics=new();
 public static FallingWater instance=new();
 public void Drop(float x,float y,float speed)=>physics.Add(new ParticlePhysics{position=new(x,y),speed=speed});
 public (float,float,float) Read(int i)=>(physics[i].position.x,physics[i].position.y,physics[i].speed);
}
public static partial class Grid{
 public const int WidthInCells=384,HeightInCells=256,N=WidthInCells*HeightInCells;
 public enum SceneLayer{GasFront=17,BuildingBack=18,BuildingUse=20,Ore=23,Move=25,TileFront=31,FXFront=32,SolidConduitContents=33}
 public static float LayerMultiplier=1f;
 public static float GetLayerZ(SceneLayer layer)=>-.5f-(float)layer*LayerMultiplier;
 public static int[] WorldIdx=new int[N];public static int pod;
 public static bool[] Solid=new bool[N],Foundation=new bool[N],Revealed=new bool[N];
 public static GameObject[,] Objects=new GameObject[N,(int)ObjectLayer.NumLayers];
 public static Element[] Element=new Element[N];public static float[] Mass=new float[N];
 public static void SetSolid(int cell,bool value,int ev)=>Solid[cell]=value;
 public static int XYToCell(int x,int y)=>x+y*WidthInCells;
 public static bool IsValidCell(int c)=>c>=0&&c<N;
 public static bool IsValidCellInWorld(int c,int world)=>IsValidCell(c)&&WorldIdx[c]==world;

 public static float[] Temperature=new float[N];
 public static byte[] DiseaseIdx=new byte[N];
 public static int[] DiseaseCount=new int[N];
 public static int PosToCell(GameObject go)=>go.transform.position.y==0?pod:XYToCell((int)go.transform.position.x,(int)go.transform.position.y);
 public static int PosToCell(Vector2 p)=>XYToCell((int)p.x,(int)p.y);
 public static Vector2I CellToXY(int c)=>new(c%WidthInCells,c/WidthInCells);
 public static int OffsetCell(int c,int dx,int dy)=>c+XYToCell(dx,dy);
 public static Vector3 CellToPosCCC(int c,SceneLayer l)=>l==SceneLayer.SolidConduitContents
    ?new(c%WidthInCells+.5f,c/WidthInCells+.5f,GetLayerZ(l)):new();
 public static Vector3 CellToPosCBC(int c,SceneLayer l)=>new();
 public static Vector3 CellToPos(int c)=>new();
 public static void Reveal(int c)=>Revealed[c]=true;
}
public class WorldContainer{
 public int HiddenYOffset;
 public bool IsStartWorld=true;public string worldName;
 public Vector2I WorldSize=new(384,256),WorldOffset=new(0,0);
}
public class ClusterManager{
 public List<WorldContainer> WorldContainers=>new(){activeWorld};
 public static ClusterManager Instance=new(); public WorldContainer activeWorld=new();
 public WorldContainer GetWorld(int i)=>activeWorld;
}
public class KMonoBehaviour{
 public void Spawn(){if(!isSpawned){isSpawned=true;OnSpawn();}}
 public bool isSpawned=true;
 public T GetComponent<T>()=>gameObject.GetComponent<T>();
 public GameObject gameObject=new();
 public virtual void Subscribe(int h,Action<object> a){}
 protected virtual void OnSpawn(){}
 protected virtual void OnCleanUp(){}
}
public interface ISim200ms{void Sim200ms(float dt);}
public enum GameHashes{RefreshUserMenu,CopySettings}
public enum Action{NumActions}
public record Tag(string key);
public class KPrefabID:KMonoBehaviour{public int InstanceID;HashSet<Tag> tags=new(); public void RemoveTag(Tag t)=>tags.Remove(t);public bool HasTag(Tag t)=>tags.Contains(t);public void AddTag(Tag t,bool b)=>tags.Add(t);}
public class MinionAssignablesProxy{public int TargetInstanceID;}
public class Assignable{
 public object assignee;
 public bool CanAssignTo(object p)=>true;
 public void Unassign()=>assignee=null;
 public void Assign(object p)=>assignee=p;
}

public class TransitionDriver{ public Vector3 targetPos; }
public struct TestNode{public int cell;}
public class MoveToLocationMonitor{
 public object moving=new();
 public class Instance{
  public MoveToLocationMonitor sm=new();public int targetCell=-1,orders;public bool moving;
  public bool IsInsideState(object value)=>moving&&value==sm.moving;
  public void MoveToLocation(int c){orders++;targetCell=c;moving=true;}
 }
}
public class ConduitDispenser:KMonoBehaviour{public bool isOn;public int utilityCell;}
public class SolidConduitConsumer:KMonoBehaviour{public float capacityKG;public int utilityCell;}
public class SolidConduitDispenser:KMonoBehaviour{public int utilityCell;}
public class Navigator{
 public MoveToLocationMonitor.Instance move=new();
 public T GetSMI<T>() where T:class=>move as T;
 public bool reachable=true;
 public bool CanReach(int c)=>reachable;

 public int cachedCell,AnchorCell,reserved;
 public KPrefabID targetLocator;public KMonoBehaviour target;
 public int GetAnchorCell()=>AnchorCell;
 public int GetReservedCell()=>reserved;
 void SetReservedCell(int cell)=>reserved=cell;
 public class Path{public List<TestNode> nodes=new();}
 public Path path=new();public TransitionDriver transitionDriver=new();
 public bool IsMoving()=>path.nodes.Count>0;
 public void UpdateTarget(int cell){}public int stopped;public void Stop(bool a,bool b){stopped++;}}
public class Minion:KMonoBehaviour{}
public static class Components{public static class LiveMinionIdentities{public static List<Minion> Items=new();}}
public class WorkerBase{public Workable task;public object GetWorkable()=>task;}
public class Workable:KMonoBehaviour{public object worker;public int refreshed; public void RefreshReachability()=>refreshed++;}
public static class Constants {public const float SECONDS_PER_CYCLE=600f;}
public class Storage {public int cached;public float capacityKg;
 public float MassStored()=>items.OfType<float>().Sum();
 public bool isSpawned=true;public int fills;
 public void AddOre(SimHashes ore,float kg,float temp,byte disease,int count,bool keep,bool transfer){
  if(ore!=SimHashes.Originium||kg<=0||fuel+kg>4500)throw new Exception("invalid start fuel");
  fills++;fuel+=kg;
 }
 public float fuel;
 public float GetMassAvailable(Tag t)=>t.key=="ONIArkOriginium"?fuel:0;
 public void ConsumeIgnoringDisease(Tag t,float kg){if(GetMassAvailable(t)<kg)throw new Exception("overdraw");fuel-=kg;}public void UpdateStoredItemCachedCells()=>cached++;
 public static int released;public void DropAll(){released+=items.Count;items.Clear();}
 public List<object> items=new();
 public void Transfer(Storage target,bool a,bool b){target.fuel+=fuel;fuel=0;target.items.AddRange(items);items.Clear();}
}
public class Door:KMonoBehaviour{
 public enum DoorType{Pressure,Internal}
 public DoorType doorType;
 void SetWorldState(bool update){} // queued sim message, does not update the current frame
 public enum ControlState{Auto,Locked}
 public ControlState CurrentState,RequestedState;public bool open;
 public bool IsOpen()=>open;
}
public class Deconstructable:KMonoBehaviour {
 public static int crushed;public void SpawnItemsFromConstruction(object o)=>crushed++;
 public bool allowDeconstruction=true,pending;
 public Tag[] constructionElements;
 public void SetAllowDeconstruction(bool val)=>allowDeconstruction=val;
 public void QueueDeconstruction(bool b){}
 public bool IsMarkedForDeconstruction()=>pending;
}
public class BuildingHP:KMonoBehaviour{
 public bool invincible;public int HitPoints=30;
 public void SetHitPoints(int v)=>HitPoints=v;
 public void DoDamage(int n){}
}
public class BuildingUnderConstruction:Building {public float progress;}
public class BuildingComplete:Building{}
public class Building:KMonoBehaviour{
 public int last;
 public void UpdatePosition(){
 int dx=GetCell()-last;last=GetCell();
 PlacementCells=PlacementCells.Select(c=>c+dx).ToArray();}
 public int GetRotatedOffset(int offset)=>offset;
 public void RefreshCells()=>UpdatePosition();
 public void RegisterBlockTileRenderer(){}public void UnregisterBlockTileRenderer(){}
 public BuildingDef Def;public int Orientation;public int[] PlacementCells;public float creationTime;
 public int GetCell()=>Grid.PosToCell(gameObject);
}
public class BuildingFacade{public string CurrentFacade;}
public class OccupyArea{public void UpdateOccupiedArea(){}}
public class PrimaryElement{public float Units;public byte DiseaseIdx;public int DiseaseCount;public float Mass=100;public SimHashes ElementID=>Element.id;public float Temperature=295;public Element Element;}
public class Prioritizable{public int GetMasterPriority()=>1;public void SetMasterPriority(int i){}}
public class Wire{public int GetWireConnections()=>0;}
public class Battery:KMonoBehaviour{public float JoulesAvailable;public void AddEnergy(float j)=>JoulesAvailable+=j;}
public class Pickupable:KMonoBehaviour{
 public Storage storage;public Node objectLayerListItem;
 public int cachedCell=-1,cacheUpdates;
 public void UpdateCachedCell(int c){cachedCell=c;cacheUpdates++;}
 public class Node{public GameObject gameObject;public Node nextItem;public void Refresh(int c){}}
}
public class SelectTool{public static SelectTool Instance=new();public KMonoBehaviour selected;public void Select(KMonoBehaviour k,bool b)=>selected=k;}
public class HeadquartersConfig {public const string ID="Headquarters";public void DoPostConfigureComplete(){}}
public class ResearchCenterConfig {public void DoPostConfigureComplete(){}}
public static class TileConfig{public const string ID="Tile";}
public static class OuthouseConfig{public const string ID="Outhouse";}
public static class Assets{public static BuildingDef GetBuildingDef(string id)=>new(id);}
public static class BasicSingleHarvestPlantConfig{public const string SEED_ID="BasicSingleHarvestPlantSeed";}
public static class FieldRationConfig{public const string ID="FieldRation";}
public static class Scenario{
 public static List<GameObject> supplies=new();
 public static GameObject SpawnPrefab(int cell,int x,int y,string id,Grid.SceneLayer layer){
  var item=new GameObject(id);item.AddComponent<PrimaryElement>();supplies.Add(item);return item;
 }
 public static GameObject PlaceBuilding(int c,int x,int y,string id,SimHashes s)=>
  new BuildingDef(id).Build(Grid.OffsetCell(c,x,y),0,null,new[]{new Tag(s.ToString())},295,null,false,0);
}
public class BuildingDef(string id){
 public float ThermalConductivity=1f;
 public bool IsTilePiece,IsFoundation,PreventIdleTraversalPastBuilding;public ObjectLayer ObjectLayer=ObjectLayer.Building;public ObjectLayer TileLayer,ReplacementLayer;
 public string PrefabID=>id;
 public static string Fail;public static int builds;public static bool Pod4x4;
 public static List<SimCellOccupier> stagedFloors;
 public bool CanReplace(GameObject go)=>true;
 public List<Tag> DefaultElementsWithPrimary(Tag tag)=>new(){tag};
 public GameObject Build(int c,int orientation,object storage,IList<Tag> materials,float t,string skin,bool play,float time){
  builds++;if(id==Fail)return null;
  var layer=id switch{
   "ExteriorWall"=>ObjectLayer.Backwall,"Ladder"=>ObjectLayer.LadderTile,"Wire"=>ObjectLayer.Wire,
   "ManualPressureDoor" or "GasPermeableMembrane"=>ObjectLayer.FoundationTile,_ when id.EndsWith("Tile")=>ObjectLayer.FoundationTile,_=>ObjectLayer.Building};
  int w=id is "Bed" or "ResearchCenter"?2:1;
  int h=id switch{"ManualPressureDoor" or "Bed" or "ResearchCenter" or "StorageLocker"=>2,_=>1};
  if(id=="ArkCore")w=h=3;
  if(ONI_ARK.ArkDock.Capacity(id)>0)h=2;
  if(ONI_ARK.Fitting.Types.TryGetValue(id,out var a)){w=a.W;h=a.H;layer=a.Layer;}
  int west=0;if(Pod4x4&&id=="Headquarters"){w=h=4;west=-1;}if(Pod4x4&&id=="RationBox")w=h=2;
  var cells=(from x in Enumerable.Range(west,w) from y in Enumerable.Range(0,h) select Grid.OffsetCell(c,x,y)).ToArray();
  // The native MarkArea overwrites, UnmarkArea checks object identity.
  var go=new GameObject(id);var p=Grid.CellToXY(c);go.transform.position=new(p.x,p.y,0);
  go.AddComponent<KPrefabID>();go.AddComponent<Workable>();
  if(id is "MeshTile" or "GasPermeableMembrane")go.AddComponent<SimCellOccupier>().doReplaceElement=false;
  if(stagedFloors!=null && (id=="MetalTile"||id=="Tile")){
   IsFoundation=true;TileLayer=ObjectLayer.FoundationTile;
   var pending=go.AddComponent<SimCellOccupier>();pending.doReplaceElement=true;pending.isSpawned=false;
   stagedFloors.Add(pending);
  }
  var b=go.AddComponent<BuildingComplete>();b.Def=this;b.gameObject=go;b.PlacementCells=cells;b.Orientation=orientation;b.last=c;
  var hp=go.AddComponent<BuildingHP>(); hp.gameObject=go;
  var d=go.AddComponent<Deconstructable>();d.constructionElements=materials.ToArray();d.gameObject=go;
  var e=go.AddComponent<PrimaryElement>();e.Temperature=t;e.Element=ElementLoader.FindElementByHash(Enum.Parse<SimHashes>(materials[0].key));
  if(id=="ManualPressureDoor"){go.AddComponent<Door>();foreach(int i in cells)Grid.Objects[i,(int)ObjectLayer.Building]=go;}if(id=="Ladder")go.AddComponent<Ladder>();
  if(id=="StorageLocker"||ONI_ARK.ArkDock.Live(id))go.AddComponent<Storage>();
  if(ONI_ARK.ArkDock.Capacity(id)>0){
   go.GetComponent<Storage>().capacityKg=ONI_ARK.ArkDock.Capacity(id);
   go.AddComponent<ONI_ARK.ArkHold>();
   if(id==ONI_ARK.ArkDock.Solid){
    go.AddComponent<SolidConduitConsumer>().utilityCell=c;
    go.AddComponent<SolidConduitDispenser>().utilityCell=c+Grid.WidthInCells;
   }else{
    go.AddComponent<ConduitConsumer>().utilityCell=c;
    go.AddComponent<ConduitDispenser>().utilityCell=c+Grid.WidthInCells;
   }
  }
  if(id=="Bed")go.AddComponent<Assignable>();
  if(id=="Battery")go.AddComponent<Battery>();
  foreach(int i in cells){Grid.Objects[i,(int)layer]=go;if(layer==ObjectLayer.FoundationTile)Grid.Solid[i]=true;}
  return go;
 }
}
public static class Util{
 public static void KDestroyGameObject(GameObject go){
 foreach(int c in go.GetComponent<Building>()?.PlacementCells??Array.Empty<int>())for(int i=0;i<(int)ObjectLayer.NumLayers;i++)
  if(Grid.Objects[c,i]==go){Grid.Objects[c,i]=null;if(i==(int)ObjectLayer.FoundationTile)Grid.Solid[c]=false;}}
}
public class CameraController{public static CameraController Instance=new();public void SetTargetPos(Vector3 v,float size,bool s){}}
public class CellEventLogger{public static CellEventLogger Instance=new();public int TemplateLoader,SimCellOccupierForceSolid,SimCellOccupierOnSpawn,SimCellOccupierDestroy;}
public class KIconButtonMenu{public class ButtonInfo{public string Label;public System.Action Click;public ButtonInfo(string a,string b,System.Action c,Action d,object e,object f,object g,string h,bool i){Label=b;Click=c;}}}
public class UserMenu{public List<KIconButtonMenu.ButtonInfo> buttons=new();public void Refresh(GameObject go)=>buttons.Clear();public void AddButton(GameObject go,KIconButtonMenu.ButtonInfo b,float i)=>buttons.Add(b);}
public class Game{
 public static Camera MainCamera=new();
 public static int gridDrains;
 void UnsafeSim200ms(float dt){if(dt!=0)throw new System.Exception("must not simulate extra time");gridDrains++;}
 public ConduitFlowVisualizer gasFlowVisualizer=new(),liquidFlowVisualizer=new();
 public LogicCircuitManager logicCircuitManager=new();
 public static Game Instance=new();public UserMenu userMenu=new();
 public Network electricalConduitSystem=new(),gasConduitSystem=new(),liquidConduitSystem=new(),solidConduitSystem=new(),logicCircuitSystem=new();
 public Flow gasConduitFlow=new(),liquidConduitFlow=new(),solidConduitFlow=new();
 public void SetDupePassableSolid(int c,bool p,bool s){}public void AddSolidChangedFilter(int c){} public void RemoveSolidChangedFilter(int c){}
}
public static class BackwallManager{
 public static Dictionary<int,(Element Element,float Mass)> data=new();
 public static bool HasBackwall(int c)=>data.ContainsKey(c);
 public static (Element Element,float Mass) At(int c)=>data[c];
}
public static partial class SimMessages{
 public static int filled;
 public static void SetBackwallData(int c,ushort e,float m,float t){if(e!=(ushort)SimHashes.Vacuum||m!=0)throw new Exception("unexpected natural wall");BackwallManager.data.Remove(c);filled++;}
 public static void ReplaceElement(int c,SimHashes s,int k,float m,float t,byte d,int count,int callback){
 Grid.Element[c]=ElementLoader.FindElementByHash(s);Grid.Mass[c]=m;Grid.Temperature[c]=t;Grid.DiseaseIdx[c]=d;Grid.DiseaseCount[c]=count;Grid.Solid[c]=s==SimHashes.Cloud||Grid.Objects[c,(int)ObjectLayer.FoundationTile]!=null;}
}

public class KSelectable:KMonoBehaviour{}
namespace ONI_ARK{
 partial class ArkScenery {
 public List<UnityEngine.Object> resources=new();
 public static double Now;
 public static float offset=>Moving?.Shift??0;
 public bool Visible=true;
 public GameObject ship=new();
 float lastAngle=float.NaN;
 readonly List<(Transform rotor,float ratio)> rotors=new();
 static Vector3 Origin(int cell){var p=Grid.CellToXY(cell);return new Vector3(p.x,p.y,0);}
 int world;
 public void Show(bool ok){} public void Init(int w,int cell,int width,int roof,ArkPlan p){world=w;}
 public void Drive(int dir){} public void Paint(int c){ship.transform.position=Origin(c);}public void Dispose(){ClearVisuals();Unberth();}
 }

}

namespace UnityEngine {public record struct Color32(byte r,byte g,byte b,byte a);}
public static class Hash {public static int SDBMLower(string name)=>name=="ONIArkCloud"?(int)SimHashes.Cloud:name=="ONIArkOriginium"?(int)SimHashes.Originium:throw new Exception(name);}
namespace ElementData{
 public class ElementEntry {
 public string elementId,description,localizationID,highTempTransitionTarget,state;
 public byte hardness;public float lightAbsorptionFactor,radiationAbsorptionFactor,radiationPer1000Mass;public string materialCategory;public string[] tags;
 }
}

namespace UnityEngine {public record struct Rect(int x,int y,int w,int h);
public struct RectInt(int x,int y,int w,int h){public int x=x,y=y,width=w,height=h;public int xMin=>x;public int yMin=>y;public int xMax=>x+width;public int yMax=>y+height;}}
namespace Delaunay.Geo {public record Polygon(Rect area);}
namespace ProcGen {public class SubWorld{public enum ZoneType{Other,Wasteland,Space}}}
public static partial class Grid{public static bool IsCellOpenToSpace(int cell)=>true;public static byte[] Properties=new byte[N];}
public class SocialGatheringPointWorkable:Workable{public Transform transform=>gameObject.transform;}
public class SocialGatheringPoint:KMonoBehaviour{SocialGatheringPointWorkable[] workables;public void Seat(params SocialGatheringPointWorkable[] w)=>workables=w;}
namespace ONI_ARK{static class ArkCrystal{public static void Dress(Substance s){}}}
public class TagSet{}
public class WorldDetailSave{
 public List<OverworldCell> overworldCells=new();
 public class OverworldCell{public Delaunay.Geo.Polygon poly;public SubWorld.ZoneType zoneType;public TagSet tags;}
}
public class SaveLoader{public static SaveLoader Instance=new();public WorldDetailSave clusterDetailSave=new();}
public class SubworldZoneRenderData{
 public SubWorld.ZoneType[] worldZoneTypes=new SubWorld.ZoneType[Grid.N];
 public SubWorld.ZoneType GetSubWorldZoneType(int c)=>worldZoneTypes[c];
}

public class PortFixture:KMonoBehaviour{
 public int PowerCell {get;private set;}
 public void Init(int cell)=>PowerCell=cell;
}
public class ReactorFixture:PortFixture{}
public class LocText:KMonoBehaviour{}
public class HarvestDesignatable:KMonoBehaviour{}
public class BatteryUI:KMonoBehaviour{}
public interface ILogicUIElement{int GetLogicUICell();}
public class LogicCircuitManager{
 public List<ILogicUIElement> list=new();
 public List<ILogicUIElement> GetVisElements()=>list;
 public Action<ILogicUIElement> onElemAdded,onElemRemoved;
}
public class LogicModeUI{}
public class OverlayModes{public class Logic{}public class Power{} public class Crop{}}
public class EntityCellVisualizer{}
namespace UnityEngine{public class Sprite{}}
public class StatusItemRenderer{public struct Entry{public bool isBuilding; public Transform transform; public Vector3 buildingPos;}}
