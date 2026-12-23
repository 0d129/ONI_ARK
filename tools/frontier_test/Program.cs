using ONI_ARK;
using System.Reflection;
using ProcGen;
using ProcGenGame;
using UnityEngine;
using TemplateClasses;
static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
AutomationChecks.Verify();
foreach(int sign in new[]{1,-1}){
 var glide=new ArkGlide();
 double prev=100;
 for(int frame=0;frame<=3600;frame++){
    int cell=100+sign*(frame/120);
    double now=frame/60.0;
    float remaining=2-(frame%120/12)*.2f;
    double x=cell+glide.Sample(now,cell,sign,remaining);
    Check(Math.Abs(x-(100+sign*now/2))<.001&&Math.Abs(x-prev)<.009,"subcell movement across commits");
    Check(x==cell+glide.Sample(now,cell,sign,remaining),"paused drift");
    prev=x;
 }
 var resume=new ArkGlide();
 Check(Math.Abs(resume.Sample(123,80,sign,1)-sign*.5)<.001,"load halfway");
 float last=sign*.5f;
 for(int i=1;i<=60;i++){
    float dx=resume.Sample(123+i/60.0,80,0,0);
    Check(Math.Abs(dx-last)<.026&&Math.Abs(dx)<=Math.Abs(last),"braking");
    last=dx;
 }
 Check(last==0,"return after cancellation");
}
Console.WriteLine("Smooth travel, 60 cell crossings, pause, saved phase and cancellation OK");
const BindingFlags F=BindingFlags.NonPublic|BindingFlags.Instance;
var natural=new ElementData.ElementEntry{elementId="Unobtanium",hardness=255,lightAbsorptionFactor=1,state="Solid"};
var defs=new List<ElementData.ElementEntry>{natural,new(){elementId="Granite",state="Solid"}};
const BindingFlags P=BindingFlags.Static|BindingFlags.NonPublic;
for(int i=0;i<2;i++)typeof(ArkCloud).GetMethod("Postfix",P).Invoke(null,new object[]{defs});
Check(defs.Count==4&&natural.lightAbsorptionFactor==1&&defs[3].elementId=="ONIArkCloud","isolated cloud element");
var cloud=defs[3];Check(defs[2].elementId==Originium.Name&&defs[2].radiationPer1000Mass>0&&defs[2].hardness<=10,"ore");
Check(cloud.state=="Solid"&&cloud.hardness==255&&cloud.lightAbsorptionFactor==0&&cloud.highTempTransitionTarget==cloud.elementId,"cloud seal");
var actual=ElementLoader.FindElementByHash(ArkCloud.Id);
actual.hardness=cloud.hardness;actual.lightAbsorptionFactor=cloud.lightAbsorptionFactor;
typeof(CloudMaterial).GetMethod("Postfix",P).Invoke(null,null);
Check(!actual.renderedByWorld&&actual.colour.a>0&&actual.colour.a<255&&ElementLoader.FindElementByHash(SimHashes.Diamond).renderedByWorld,"cloud visual isolation");
var worlds=SettingsCache.worlds.worldCache;
var clusters=SettingsCache.clusterLayouts.clusterCache;
foreach(var prefix in new[]{"","expansion1::"}){
 var name=prefix+"worlds/Terra";
 worlds[name]=new World{filePath=name,worldsize=new(256,384),subworldFiles=new(){
  new(){name=prefix+"subworlds/sandstone/SandstoneMiniWater",minCount=2},new(){name=prefix+"subworlds/marsh/HotMarsh",minCount=3}}};
 clusters[prefix+"clusters/"+(prefix==""?"SandstoneDefault":"VanillaSandstoneCluster")]=new ClusterLayout{
    worldPlacements=new(){new WorldPlacement{world=name}}};
}
Frontier.Register();Frontier.Register();
Check(clusters.Count==4 && worlds.Count==4,"registration");
Check(clusters["clusters/SandstoneDefault"].worldPlacements[0].world=="worlds/Terra" &&
      worlds["worlds/Terra"].worldsize.x==256,"vanilla mutated");
var world=worlds[Frontier.WorldKey];
Check(world.worldsize.x==384&&world.worldsize.y==256,"dimensions");
Check(world.subworldFiles[0].minCount==1&&world.subworldFiles[1].minCount==3&&worlds["worlds/Terra"].subworldFiles[0].minCount==2,"private biome counts");
Check(world.startingBasePositionHorizontal.max<.5f&&worlds["worlds/Terra"].startingBasePositionHorizontal.max==0,"start biome under harbour");
var home=new TemplateContainer{buildings=new(){new Prefab{id="Headquarters"},new Prefab{id="Tile"},new Prefab{id="RationBox"}}};
// Two ruins that end up in the sky share a column, one geyser is too tall to sink.
var geyser=new TemplateSpawning.TemplateSpawner{position=new(202,215),bounds=new(200,210,10,20)};
var gate=new TemplateSpawning.TemplateSpawner{position=new(205,185),bounds=new(203,180,6,8)};
var deep=new TemplateSpawning.TemplateSpawner{position=new(205,145),bounds=new(203,140,8,10)};
var tower=new TemplateSpawning.TemplateSpawner{position=new(90,150),bounds=new(90,60,8,190)};
var templates=new List<TemplateSpawning.TemplateSpawner>{new(){container=home},geyser,gate,deep,tower};
var sim=new WorldgenSimData();
ElementLoader.FindElementByHash(SimHashes.Unobtanium).hardness=255;
void Native(){
 for(int i=0;i<Grid.N;i++){
  int row=i/Grid.WidthInCells,col=i%Grid.WidthInCells;
  bool border=col<3||row<3||col%64==0,hot=row<20;
  sim.cells[i].SetValues((ushort)(border?SimHashes.Unobtanium:SimHashes.Granite),hot?1500:300,1000);
 }}
Native();
var data=new Klei.Data();
void Generate(World w)=>typeof(FrontierTerrain).GetMethod("Prefix",BindingFlags.Static|BindingFlags.NonPublic)
  .Invoke(null,new object[]{new WorldGenSettings{world=w},sim,data,templates});
Generate(worlds["worlds/Terra"]);
Check(templates.Count==5 && sim.cells.All(x=>x.mass==1000),"ordinary game changed");
Generate(world);
Check(templates.Count==4 && !templates.Contains(tower) && templates[0].container.buildings.Count==9 && home.buildings.Count==3,"template isolation");
int y=Frontier.Surface(Grid.HeightInCells);
Grid.pod=Grid.XYToCell(data.gameSpawnData.baseStartPos.x,data.gameSpawnData.baseStartPos.y-1);
Check(Grid.pod==Grid.XYToCell(Frontier.Home+ArkPlan.PodX,y+2+ArkPlan.PodY),"arrival aboard");
{
 var decks=templates[0].container.buildings.Where(b=>b.id=="MetalTile").ToList();
 Check(decks.Count==7&&decks.All(b=>b.element==SimHashes.Unobtanium&&b.location_y==-2)&&
  decks.Select(b=>b.location_x).Order().SequenceEqual(Enumerable.Range(-3,7))&&home.buildings[1].id=="Tile","arrival deck");
}
// Most of this suite drives the older layout, with the pod left on the shore.
Grid.pod=Grid.XYToCell(24,y+1);
for(int i=0;i<Grid.N;i++){
 var cell=sim.cells[i];
 Grid.Element[i]=ElementLoader.elements[cell.idx]; Grid.Mass[i]=cell.mass;
 Grid.Solid[i]=Grid.Element[i].id is not (SimHashes.Water or SimHashes.Oxygen or SimHashes.Vacuum);
}
for(int x=6;x<378;x++){
 int top=y+Frontier.Rise(x,4711);
 for(int j=y;j<=top;j++)Check(Grid.Solid[Grid.XYToCell(x,j)],"road and hills");
 Check(Math.Abs(x-Frontier.Home)>Frontier.Flat||top==y,"level berth");
 Check(Grid.Element[Grid.XYToCell(x,y+Frontier.Roof)].id==ArkCloud.Id && Grid.Solid[Grid.XYToCell(x,y+Frontier.Roof)],"cloud");
 Check(Grid.Element[Grid.XYToCell(x,y+Frontier.Roof+1)].id==SimHashes.Vacuum,"space");
 for(int j=top-y+1;j<Frontier.Roof;j++)Check(Grid.Element[Grid.XYToCell(x,y+j)].id==SimHashes.Oxygen,"atmosphere");
}
// Displaced structures keep their own offset, clear the topsoil and never overlap.
foreach(var t in new[]{geyser,gate,deep}){
 Check(t.bounds.yMax<y-Frontier.Soil&&t.bounds.yMin>Frontier.Bedrock,"structure sunk");
 foreach(var o in new[]{geyser,gate,deep})Check(o==t||t.bounds.xMin>o.bounds.xMax||t.bounds.xMax<o.bounds.xMin||
   t.bounds.yMin>o.bounds.yMax||t.bounds.yMax<o.bounds.yMin,"structures overlap");
}
Check(deep.bounds.yMin==140&&geyser.position.y-geyser.bounds.yMin==5&&gate.position.y-gate.bounds.yMin==5,"template registration");
Check(Grid.Element[Grid.XYToCell(ArkVeil.Marker,y+Frontier.Roof)].id==ArkCloud.Id,"cloud marker in the wall");
for(int seed=0;seed<1024;seed+=7)for(int x=6;x<378;x++)
 Check(Frontier.Rise(x,seed) is >=0 and <=4&&Math.Abs(Frontier.Rise(x,seed)-Frontier.Rise(x-1,seed))<=1,"gentle hills");
Check(Enumerable.Range(100,270).Select(x=>Frontier.Rise(x,4711)).Distinct().Count()>=3,"relief");
int veins=0,thick=0,thin=99;
for(int x=0;x<Grid.WidthInCells;x++){
 thick=Math.Max(thick,Frontier.SoilDepth(x,4711));thin=Math.Min(thin,Frontier.SoilDepth(x,4711));
 for(int h=0;h<Grid.HeightInCells;h++){
  int c=Grid.XYToCell(x,h);var id=Grid.Element[c].id;
  if(h<y-Frontier.Soil){
   if(id==Originium.Id){
    veins++;
    Check(h<=y-Originium.Shallowest&&h>=20&&x%64!=0&&Grid.Mass[c]==Originium.CellKg,"vein placement");
    foreach(var t in new[]{geyser,gate,deep})Check(x<t.bounds.xMin-2||x>t.bounds.xMax+2||h<t.bounds.yMin-2||h>t.bounds.yMax+2,"vein in a ruin");
   }else Check(id==(x<3||h<3||x%64==0?SimHashes.Unobtanium:SimHashes.Granite)&&Grid.Mass[c]==1000,"native strata replaced");
  }else if(h>y+Frontier.Roof)Check(id==SimHashes.Vacuum&&Grid.Mass[c]==0,"open space");
 }}
Check(thin>=2&&thick<=Frontier.Soil&&thick>thin,"uneven topsoil");
Check(veins>300,"originium in the depths "+veins);
List<(int,int)> Veins(int seed){
 var list=new List<(int,int)>();
 Originium.Scatter(seed,384,144,(px,py)=>py>=20,(px,py)=>list.Add((px,py)));return list;
}
var sample=Veins(7);
Check(sample.SequenceEqual(Veins(7))&&!sample.SequenceEqual(Veins(8)),"seeded veins");
Check(sample.Count(p=>p.Item2<82)>sample.Count(p=>p.Item2>=82),"denser with depth");
Check(sample.GroupBy(p=>p.Item1/48).Count()==8,"veins across the whole map");
foreach(int i in Enumerable.Range(0,8)){
 int stop=ArkRoute.Center(i);
 Check(ArkRoute.At(stop-3)==i&&ArkRoute.At(stop+3)==i&&ArkRoute.At(stop+4)==-1,"berth tolerance");
}
static void CheckExpedition()
{
 Check(ArkRoute.Samples(0,0,0,(_,_)=>true)==0&&ArkRoute.Samples(-1,255,255,(_,_)=>true)==0,"no samples before opening or away");
 Check(ArkRoute.Samples(0,1,0,(_,_)=>false)==0,"uncredited well needs physical samples");
 int credited=0,spent=0;
 double reserve=ArkRoute.Max,eight=0;
 // Work east once, then return west over paved shafts after cycle 300.
 for(int stop=0;stop<15;stop++){
    int i=stop<8?stop:14-stop;
    ArkRoute.Advance(40,8,ref reserve,ref eight);
    int samples=ArkRoute.Samples(i,ArkRoute.Full,credited,(x,d)=>stop<8&&x==ArkRoute.Center(i)&&d>=12&&d<=14);
    Check(samples==3&&ArkRoute.Ready(i,ArkRoute.Full,spent,samples,1000,reserve),"eligible stop "+stop);
    Check(!ArkRoute.Ready(i,ArkRoute.Full,spent,samples,999,reserve)&&
          !ArkRoute.Ready(i,ArkRoute.Full,spent,samples,1000,36),"return still costs water and needs cooldown");
    ArkRoute.RecordBlend(i,ref credited,ref spent);
    reserve+=ArkRoute.Dose;
    Check(!ArkRoute.Ready(i,ArkRoute.Full,spent,samples,1000,35),"no repeat at same stop "+stop);
    if(stop==6)Check(spent==0x7f&&credited==0x7f,"seven distinct wells");
    if(stop==7)Check(spent==0x80&&credited==0xff&&ArkRoute.Complete(eight,credited),"first circuit rolls over");
    if(stop==8)Check(spent==0xc0,"return to paved seventh well");
 }
 Check(spent==1&&credited==0xff&&eight==600&&reserve==75,"second rollover preserves credit and coolant");
}
CheckExpedition();
double chill=75,clock8=0;
ArkRoute.Advance(40,7,ref chill,ref clock8);
Check(chill==35&&clock8==0&&ArkRoute.Next(61,1)==1&&ArkRoute.Next(260,63)==6,"site selection");
Check(ArkRoute.Ready(0,1,0,3,1000,35)&&!ArkRoute.Ready(0,1,1,9,1000,35)&&!ArkRoute.Ready(0,1,0,2,1000,35)
 &&!ArkRoute.Ready(0,1,0,3,999,35)&&!ArkRoute.Ready(0,1,0,3,1000,36)&&!ArkRoute.Ready(0,0,0,3,1000,0),"mining and blending");
ArkRoute.Advance(300,8,ref chill,ref clock8);
Check(chill==0&&ArkRoute.Complete(clock8,127)&&!ArkRoute.Complete(clock8,63)&&!ArkRoute.Complete(299.99,255),"campaign");
ArkRoute.Advance(.2/600,7,ref chill,ref clock8);
Check(clock8==0,"continuous eight");
Console.WriteLine("Layers, sunk structures, scattered originium, docking, samples, cooldown, distinct regions, 300 cycles OK");
// A stationary cable outside a hull row must lose only its cross-hull link.
foreach(var dir in new[]{-1,1}){
 var section=new ShipCells();section.Row(10,12,dir);
 var nodes=new HashSet<int>{9,10,11,12,13};
 var edges=new UtilityNetworkGridNode[Grid.N];
 // Leave the entering cell empty as after impact cleanup.
 nodes.Remove(dir==1?13:9);
 edges[10].connections=edges[11].connections=edges[12].connections=UtilityConnections.Left|UtilityConnections.Right;
 int shore=dir==1?9:13;
 edges[shore].connections=UtilityConnections.Up|(dir==1?UtilityConnections.Right:UtilityConnections.Left);
 section.Nodes(nodes,edges);
 Check(nodes.SetEquals(new[]{shore,10+dir,11+dir,12+dir})&&edges[shore].connections==UtilityConnections.Up&&
       edges[10+dir].connections==UtilityConnections.Right&&edges[12+dir].connections==UtilityConnections.Left,
       "shore cable disconnect");
 // A vertical umbilical crosses from the mobile floor to the fixed track row.
 var bottom=new ShipCells();int floor=Grid.WidthInCells+10;
 bottom.Row(floor-1,floor+1,dir);
 int inlet=floor+Grid.WidthInCells;
 bottom.Row(inlet-1,inlet+1,dir);
 var line=new HashSet<int>{10,floor,inlet};
 var pipe=new UtilityNetworkGridNode[Grid.N];
 pipe[10].connections=pipe[floor].connections=UtilityConnections.Up|UtilityConnections.Down;
 pipe[inlet].connections=UtilityConnections.Down;
 bottom.Nodes(line,pipe);
 Check(line.SetEquals(new[]{10,floor+dir,inlet+dir})&&pipe[inlet+dir].connections==UtilityConnections.Down&&pipe[10].connections==UtilityConnections.Down&&
       pipe[floor+dir].connections==UtilityConnections.Up,"track disconnect both ends");
}
var ship=new Landship();
void Run(int steps){for(int j=0;j<steps;j++){ArkScenery.Now+=.2;ship.Sim200ms(.2f);Call("LateUpdate");}}
void Call(string fn,params object[] args)=>typeof(Landship).GetMethod(fn,F).Invoke(ship,args);
T Read<T>(string field)=>(T)typeof(Landship).GetField(field,F).GetValue(ship);
int Pos()=>Read<int>("position");
int lift=1;
int Cell(int x,int h=0)=>Grid.XYToCell(x,y+1+lift+h);
GameObject Get(int x,int h=1,ObjectLayer l=ObjectLayer.Building)=>Grid.Objects[Cell(x,h),(int)l];
void Trip(int dir=1){
    int prev=Read<int>("position"),calls=Game.gridDrains;
    Call("Single",dir);Run(12);
    if(prev!=Read<int>("position"))Check(Game.gridDrains==calls+4,"grid synchronization around live transfer");
}
Run(2);Check(!Read<bool>("active")&&SimMessages.filled==0,"normal save");
var zones=new SubworldZoneRenderData();
var bytes=Enumerable.Repeat((byte)255,Grid.N).ToArray();
var zoneHook=typeof(CoveredSimulation).GetMethod("Prefix",P);
zoneHook.Invoke(null,new object[]{zones,bytes});
Check(bytes.All(b=>b==255),"other world native zones");
ClusterManager.Instance.activeWorld.worldName=world.filePath;
void CheckZones(int ground,int roof,string label){
 // Alternate native space and biome zones everywhere, the hook must sort them out.
 for(int i=0;i<Grid.N;i++)bytes[i]=(byte)(i%3==0?255:4);
 zoneHook.Invoke(null,new object[]{zones,bytes});
 for(int i=0;i<Grid.N;i++)Check((bytes[i]==255)==(i/Grid.WidthInCells>ground+roof),label+" row "+i/Grid.WidthInCells);
 Check(bytes[Grid.XYToCell(4,ground)]==4&&zones.worldZoneTypes[Grid.XYToCell(3,ground)]==SubWorld.ZoneType.Wasteland&&
  zones.worldZoneTypes[Grid.XYToCell(7,ground+roof+1)]!=SubWorld.ZoneType.Wasteland,label+" zones");
}
Check(ArkSurface.Levels(ClusterManager.Instance.activeWorld)==(y,Frontier.Roof),"current map");
CheckZones(y,Frontier.Roof,"new map");
// Colonies from earlier releases keep their road and their own cloud or glass roof.
{
 int road=Frontier.OldSurface(Grid.HeightInCells),probe=Grid.XYToCell(6,y+Frontier.Roof),marker=Grid.XYToCell(ArkVeil.Marker,y+Frontier.Roof);
 var cap=Grid.Element[probe];Grid.Element[marker]=Grid.Element[probe]=ElementLoader.FindElementByHash(SimHashes.SandStone);
 foreach(var (roof,id) in new[]{(Frontier.Roof,ArkCloud.Id),(17,ArkCloud.Id),(17,SimHashes.Glass)}){
  int c=Grid.XYToCell(6,road+roof);var was=Grid.Element[c];
  Grid.Element[c]=ElementLoader.FindElementByHash(id);
  Check(ArkSurface.Levels(ClusterManager.Instance.activeWorld)==(road,roof),"old map "+roof+id);
  CheckZones(road,roof,"old map "+roof);
  Grid.Element[c]=was;
 }
 Grid.Element[marker]=Grid.Element[probe]=cap;
}
// The biome texture gets the two bands only for the duration of the pass.
{
 var map=SaveLoader.Instance.clusterDetailSave.overworldCells;map.Add(new());
 var state=new object[]{null};
 typeof(ArkSurface).GetMethod("Prefix",P).Invoke(null,state);
 Check(map.Count==3&&map[1].zoneType==SubWorld.ZoneType.Wasteland&&map[2].zoneType==SubWorld.ZoneType.Space&&
  map[1].poly.area==new Rect(0,y-Frontier.Soil,384,Frontier.Soil+Frontier.Roof+1)&&
  map[2].poly.area==new Rect(0,y+Frontier.Roof+1,384,255-y-Frontier.Roof),"zone bands");
 typeof(ArkSurface).GetMethod("Finalizer",P).Invoke(null,state);
 Check(map.Count==1,"zone bands removed");map.Clear();
}
Console.WriteLine("Space exposure only above the clouds, current and earlier maps OK");
var layout=new ArkPlan();
var plan=layout.Blueprint().ToList();
int walls=0,rim=0;
const int H=Frontier.Home;
void CheckHull(int center){
 walls=rim=0;
 foreach(var a in Fitting.All){
  Check(ship.LocalMount(Cell(center+a.X,a.Y))==(a.X,a.Y),"registered slice "+a.Id);
  var obj=Get(center+a.X,a.Y,a.Layer);
  Check(obj?.name==a.Id&&Landship.Locked(obj),"missing "+a.Id);
  foreach(var k in a.Cells())Check(Get(center+k.x,k.y,a.Layer)==obj&&ship.Reserved(Cell(center+k.x,k.y)),"mount "+a.Id);
 }
 for(int x=-layout.Half;x<=layout.Half;x++)
 for(int h=0;h<=layout.Top;h++){
 int c=Cell(center+x,h);
 Check(sim.backwallCells[c].elementIdx==(ushort)SimHashes.Vacuum && sim.backwallCells[c].mass==0,"no surface wall");
 if(!layout.Inside(x,h))continue;
 var edge=layout.Rim(x,h);
 var fixedPart=Get(center+x,h,edge?ObjectLayer.FoundationTile:ObjectLayer.Backwall);
 Check(Landship.Locked(fixedPart)&&fixedPart.GetComponent<BuildingHP>().invincible&&!fixedPart.GetComponent<Deconstructable>().allowDeconstruction,$"hull {x},{h}");
 if(edge){rim++;Check(Grid.Solid[c],$"hull leak {x},{h}");}else walls++;
 }
}
// A new colony: the dais, the ration box and the crew start aboard, and stay aboard.
{
 var saved=(solid:(bool[])Grid.Solid.Clone(),element:(Element[])Grid.Element.Clone(),mass:(float[])Grid.Mass.Clone());
 int shore=Grid.pod;BuildingDef.Pod4x4=true;
 var dais=Scenario.PlaceBuilding(Cell(H+ArkPlan.PodX,ArkPlan.PodY),0,0,"Headquarters",SimHashes.IronOre);
 var box=Scenario.PlaceBuilding(Cell(H+17,ArkPlan.PodY),0,0,"RationBox",SimHashes.SandStone);
 var meals=box.AddComponent<Storage>();meals.items.Add("ration");
 for(int x=17;x<=23;x++)Scenario.PlaceBuilding(Cell(H+x,8),0,0,"MetalTile",SimHashes.Unobtanium);
 var plate=Get(H+20,8,ObjectLayer.FoundationTile);
 var spot=new SocialGatheringPointWorkable();spot.gameObject.transform.position=new(H+18.5f,y+11,0);
 var social=dais.AddComponent<SocialGatheringPoint>();social.gameObject=dais;social.Seat(spot);
 var first=new Minion();first.gameObject.transform.position=new(H+21.5f,y+11,0);
 var nav=first.gameObject.AddComponent<Navigator>();
 Components.LiveMinionIdentities.Items.Add(first);
 ship=dais.AddComponent<Landship>();ship.gameObject=dais;
 // Before the first tick the solid stand-in is already due to open.
 typeof(Landship).GetMethod("OnSpawn",F).Invoke(ship,null);
 int row=y+Frontier.Roof;
 for(int x=5;x<379;x++){
  int c=Grid.XYToCell(x,row);
  Check(Grid.Element[c].id==SimHashes.Vacuum&&!Grid.Solid[c]&&Grid.Properties[c]==1,"open gas-tight cloud "+x);
 }
 Check(Grid.Element[Grid.XYToCell(ArkVeil.Marker,row)].id==ArkCloud.Id&&Grid.Properties[Grid.XYToCell(200,row+1)]==0&&
  Grid.Properties[Grid.XYToCell(200,row-1)]==0,"single row and marker");
 Check(ArkSurface.Levels(ClusterManager.Instance.activeWorld)==(y,Frontier.Roof),"marker identifies the opened map");
 Run(3);
 Check(Read<bool>("assembled")&&Pos()==H&&ship.Carried&&Read<int>("harbour")==Grid.XYToCell(24,y+1),"built around the pod");
 Check(Get(H+20,9)==dais&&Get(H+22,12)==dais&&Get(H+17,9)==box&&Get(H+20,8,ObjectLayer.FoundationTile)==plate&&Landship.Locked(plate),"crew deck reused");
 Check(!Landship.Locked(dais)&&!Landship.Locked(box),"pod and rations stay ordinary buildings");
 Check(Get(H-9,1)?.name=="Outhouse"&&Get(16,-1)==null,"latrine aboard");
 for(int x=19;x<=22;x++)Check(Get(H+x,12,ObjectLayer.FoundationTile)==null&&Get(H+x,8,ObjectLayer.FoundationTile)!=null,"pod headroom");
 Check(Get(H+18,12,ObjectLayer.FoundationTile)!=null&&ship.Aboard(Cell(H+20,9)),"deck around the pod");
 // A tile built in the cloud, then pulled down. The veil closes behind it.
 int nest=Grid.XYToCell(150,row);
 var tile=Scenario.PlaceBuilding(nest,0,0,"Tile",SimHashes.Granite);SimMessages.SetCellProperties(nest,7,-1);
 Run(1);Check(Grid.Objects[nest,(int)ObjectLayer.FoundationTile]==tile&&Grid.Solid[nest],"tile in the cloud");
 SimMessages.ClearCellProperties(nest,7,-1);Util.KDestroyGameObject(tile);
 Check(Grid.Properties[nest]==1,"cloud keeps its seal");
 SimMessages.SetCellProperties(nest-Grid.WidthInCells,7,-1);SimMessages.ClearCellProperties(nest-Grid.WidthInCells,7,-1);
 Check(Grid.Properties[nest-Grid.WidthInCells]==0,"other cells unaffected");
 Read<Storage>("bunker").fuel=400;
 foreach(int dir in new[]{1,-1}){
  Trip(dir);int at=dir==1?H+1:H;
  Check(Pos()==at&&Get(at+20,9)==dais&&Get(at+19,9)==dais&&Get(at+22,12)==dais&&Get(at+17,9)==box&&meals.items.Count==1,"pod travels "+dir);
  Check(Get(at+(dir==1?18:23),9)!=dais&&first.gameObject.transform.position.x==at+21.5f&&spot.gameObject.transform.position.x==at+18.5f,"crew and meeting spots follow "+dir);
 }
 // West over the old harbour, then far east through the hills.
 Call("Course",-1);Run(330);
 Check(Pos()==32&&Read<int>("direction")==0&&Get(52,9)==dais,"past the former dais to the western edge "+Pos());
 float rubble=Element.dropped;
 Call("Course",1);Run(1400);
 Check(Pos()==32+1400/10&&Read<int>("direction")==1&&Get(192,9)==dais,"through the hills "+Pos());
 Check(Element.dropped>rubble,"rubble");
 // Every row of a hill is gone up to the furthest cell the hull has covered there.
 for(int h=-1;h<=2;h++){
  int bow=layout.Footprint.Where(k=>k.y==h).Max(k=>k.x);
  for(int x=8;x<=Pos()+bow;x++)Check(!Grid.Solid[Cell(x,h)]||layout.Footprint.Contains((x-Pos(),h)),$"levelled hill {x} row {h}, bow {bow}");
 }
 Check(Enumerable.Range(Pos()+30,100).Any(x=>Grid.Solid[Cell(x,-1)]),"hills ahead are untouched");
 Call("RequestStop");Run(12);CheckHull(Pos());
 // The harbour, not the dais, anchors the hull after loading.
 var again=new Landship{gameObject=dais};
 foreach(string n in new[]{"harbour","initialized","assembled","version","position","surfaceCleared"})
  typeof(Landship).GetField(n,F).SetValue(again,typeof(Landship).GetField(n,F).GetValue(ship));
 var found=new object[]{false};
 Check((bool)typeof(Landship).GetMethod("LocatePort",F).Invoke(again,found)&&
  (int)typeof(Landship).GetField("origin",F).GetValue(again)==24,"reload far from the harbour");
 Console.WriteLine("Pod, rations, crew and meeting spots aboard. Cloud passes tiles, hills are rammed, reload OK");
 typeof(Landship).GetMethod("OnCleanUp",F).Invoke(ship,null);
 Components.LiveMinionIdentities.Items.Clear();Scenario.supplies.Clear();BuildingDef.Pod4x4=false;Grid.pod=shore;
 Array.Clear(Grid.Objects);Array.Clear(Grid.Properties);Game.Instance=new Game();Game.gridDrains=0;
 saved.solid.CopyTo(Grid.Solid,0);saved.element.CopyTo(Grid.Element,0);saved.mass.CopyTo(Grid.Mass,0);
 SimMessages.filled=0;Element.dropped=0;
}
ship=new Landship();
Run(5);
Check(Read<bool>("assembled")&&Get(16,-1)?.name=="Outhouse","deployment");
Check(SimMessages.filled==0,"no terrain wall");
CheckHull(H);
for(int x=6;x<240;x++)for(int d=2;d<=4;d++)
 Check(Grid.Element[Cell(x,-d)].id is SimHashes.SandStone or SimHashes.Dirt or SimHashes.Granite,"no staged ore under the road");
Check(Scenario.supplies.Count==2&&Scenario.supplies[0].GetComponent<PrimaryElement>().Units==24&&
 Scenario.supplies[1].GetComponent<PrimaryElement>().Units==6,"initial provisions");
foreach(var t in Fitting.Trim(layout))foreach(var k in t.Cells())
 Check(layout.Rim(k.x,k.y)&&!layout.Hatch(k.x,k.y),"armor outside frame "+k);
Check(ship.InAtmosphere(Cell(H))&&ship.InAtmosphere(Cell(H,29))&&!ship.InAtmosphere(Cell(H,32))&&ship.InAtmosphere(Cell(H,-2))&&ship.InAtmosphere(Cell(H,-150))&&ship.InAtmosphere(Cell(H,30))&&!ship.InAtmosphere(Cell(H,31)),"exposure bounds");
Check(Get(H-11,17).name=="ResearchCenter"&&Get(H-12,13).name=="Bed","furniture");
Check(!Landship.Locked(Get(H,4,ObjectLayer.FoundationTile))&&!Landship.Locked(Get(H-12,13)),"editable");
Check(Fitting.All.Where(a=>a.Track).All(a=>a.Y==-1)&&!Fitting.All.Any(a=>Fitting.Retired.Contains(a)),"ground clearance");
var core=Get(H+7,1);var store=core.GetComponent<Storage>();
Check(core.name==ArkDock.Power&&core.GetComponent<Building>().PlacementCells.Length==1&&Get(H-10,5)==null,"single power socket");
var ports=new[]{Get(H+3),Get(H+4),Get(H+5)};
void CheckCargo(int center){
 for(int i=0;i<3;i++){
  var panel=ports[i];int x=center+3+i;
  Check(panel==Get(x)&&panel==Get(x,2)&&Landship.Locked(panel),"hold identity "+i);
  var bin=panel.GetComponent<Storage>();
  Check(bin.items.Count==2&&bin.MassStored()==(i+1)*5.25f,"payload mass "+i);
  if(i==2){
   Check(panel.GetComponent<SolidConduitConsumer>().utilityCell==Cell(x,1)&&
         panel.GetComponent<SolidConduitDispenser>().utilityCell==Cell(x,2),"moving conveyor");
  }else{
   Check(panel.GetComponent<ConduitConsumer>().utilityCell==Cell(x,1)&&
         panel.GetComponent<ConduitDispenser>().utilityCell==Cell(x,2),"moving fluid ports");
  }
 }
}
for(int i=0;i<3;i++){
 var panel=ports[i];var hold=panel.GetComponent<ArkHold>();var bin=panel.GetComponent<Storage>();
 Check(bin.capacityKg==new[]{1000f,5000f,20000f}[i],"hold capacity");
 bin.items.Add(5f*(i+1));bin.items.Add(.25f*(i+1));
 foreach(int mode in new[]{ArkHold.Load,ArkHold.Seal,ArkHold.Unload}){
  hold.SetMode(mode);
  bool loading=mode==ArkHold.Load,unloading=mode==ArkHold.Unload;
  if(i==2){
   Check(panel.GetComponent<SolidConduitConsumer>().capacityKG==(loading?20000:0)&&
         ArkHold.RailGate.Prefix(panel.GetComponent<SolidConduitDispenser>())==unloading,"rail valve");
  }else Check(panel.GetComponent<ConduitConsumer>().isOn==loading&&
     panel.GetComponent<ConduitDispenser>().isOn==unloading,"fluid valve");
 }
}
Check(ArkHold.RailGate.Prefix(new GameObject().AddComponent<SolidConduitDispenser>()),"unrelated rail");
Call("Commission");
Check(ports.All(p=>p.GetComponent<ArkHold>().Exporting),"docked mode after rebind");
CheckCargo(H);
var shoreLines=new List<(int cell,ObjectLayer layer,GameObject go)>();
foreach(var layer in new[]{ObjectLayer.GasConduit,ObjectLayer.LiquidConduit,ObjectLayer.SolidConduit,ObjectLayer.Wire,ObjectLayer.LogicWire}){
 int c=Cell(H-10+shoreLines.Count/3,-1);var go=new GameObject("shore");
 var alias=Enum.Parse<ObjectLayer>(layer+"Tile");
 var replacement=Enum.Parse<ObjectLayer>("Replacement"+layer);
 var b=go.AddComponent<BuildingComplete>();b.Def=new BuildingDef(layer.ToString()){ObjectLayer=layer,TileLayer=alias};b.PlacementCells=new[]{c};
 var planGo=new GameObject("replacement");planGo.AddComponent<Building>().PlacementCells=new[]{c};
 foreach(var slot in new[]{layer,alias,replacement}){
  var item=slot==replacement?planGo:go;
  Grid.Objects[c,(int)slot]=item;shoreLines.Add((c,slot,item));
 }
}
core.transform.gameObject=core;
var portCache=core.AddComponent<ReactorFixture>();
portCache.Init(Cell(H+7,1));
var widget=new GameObject();
var icons=new[]{new StatusItemRenderer.Entry{isBuilding=true,transform=core.transform,buildingPos=core.transform.position}};
var follow=new ArkOverlays();
void OpenWatts(){
 widget.transform.position=new Vector3(core.transform.position.x+.25f,6,2);
 follow.Bind(core,widget);
}
OpenWatts();
void CheckOverlay(){
 Check(portCache.PowerCell==Cell(Pos()+7,1),"inherited PowerCell");
 foreach(float offset in new[]{.25f,-.75f,0f}){
  follow.Update(offset);follow.Update(offset);
  Check(widget.transform.position==new Vector3(core.transform.position.x+.25f+offset,6,2),"watts drift");
 }
 ArkStatus.Prefix(icons,1);
 Check(icons[0].buildingPos.x==core.transform.position.x+(ArkScenery.Moving?.Shift??0),"red icon drift");
}
var host=core.AddOrGet<KBatchedAnimController>();
var dialObj=new GameObject("fuel meter");core.children.Add(dialObj);
var dial=dialObj.AddComponent<KBatchedAnimController>();
var link=dialObj.AddComponent<KBatchedAnimTracker>();link.controller=host;
float DialX()=>core.transform.position.x+.375f;
dial.upload.matrix.m02=DialX();
var extraDials=new[]{"meter_clean_target","meter_dirty_target","logicmeter_target","custom_fill"}.Select(symbol=>{
 var g=new GameObject(symbol);core.children.Add(g);
 var v=g.AddComponent<KBatchedAnimController>();var t=g.AddComponent<KBatchedAnimTracker>();
 t.controller=host;t.symbol=new HashedString(symbol);
 Check(ArkMeter.Find(v)!=null,"missing "+symbol);t.useTargetPoint=true;
 Check(ArkMeter.Find(v)==null,"beam "+symbol);t.useTargetPoint=false;return v;
}).ToArray();
void ExtraMeters(float shift)=>Check(extraDials.All(v=>v.upload.matrix.m02==DialX()+shift),"multiple gauge drift");
var baseMaterial=new Material(Shader.Find("Sprites/Default"));
var art=new ArkScenery();
// Model ONI's orthographic transparency sort. Equal queue and order are
// essential for depth to participate, including on the second dust burst.
var trimView=new SpriteRenderer{sharedMaterial=baseMaterial};
art.Exterior(trimView,ArkScenery.ExteriorLayer.Trim);
Check(trimView.sharedMaterial.renderQueue>RenderQueues.BlockTiles&&
      trimView.transform.localPosition.z<Grid.GetLayerZ(Grid.SceneLayer.TileFront),"solid trim only");
foreach(float scale in new[]{1f,.1f,2f,1f}){
 Grid.LayerMultiplier=scale;
 float behind=Grid.GetLayerZ(Grid.SceneLayer.GasFront);
 foreach(var layer in new[]{ArkScenery.ExteriorLayer.Mount,ArkScenery.ExteriorLayer.Rotor,
                            ArkScenery.ExteriorLayer.Cover,ArkScenery.ExteriorLayer.Haze}){
  var view=new SpriteRenderer{sharedMaterial=baseMaterial,sortingOrder=4};
  view.transform.localPosition=new Vector3(7.125f,12f,Grid.GetLayerZ(Grid.SceneLayer.TileFront));
  art.Exterior(view,layer);
  var at=view.transform.localPosition;
  Check(view.sortingOrder==0&&view.sharedMaterial.renderQueue==RenderQueues.Gas&&
        view.sharedMaterial.renderQueue==RenderQueues.WorldTransparent,"same transparent sort "+layer);
  Check(at.x==7.125f&&at.y==12f&&at.z<behind&&at.z>Grid.GetLayerZ(Grid.SceneLayer.BuildingBack)&&
        at.z>Grid.GetLayerZ(Grid.SceneLayer.BuildingUse)&&at.z>Grid.GetLayerZ(Grid.SceneLayer.Move),"crew visibility "+layer);
  behind=at.z;
  art.Exterior(view,layer);
  Check(view.transform.localPosition==at&&view.sharedMaterial!=trimView.sharedMaterial&&
        view.sharedMaterial==art.resources.Last(),"repeatable depth and separate trim material");
 }
}
Check(art.resources.Count==2&&baseMaterial.renderQueue==3000,"colony-owned materials only");
Console.WriteLine("GasFront < mounts < rotors < covers < dust < working and moving crew; solid rim isolated OK");

Check(store.fuel==4500&&store.fills==1&&Originium.Capacity==4500,"initial full tank");
Call("Commission");Run(8);Check(store.fills==1&&store.fuel==4500,"no idle draw or second fill");
var otherStore=new Storage{fuel=4500};
float unmodified=Originium.PowerDraw;
Landship.MeterPower.Prefix(otherStore,Originium.Fuel,ref unmodified);
Check(unmodified==Originium.PowerDraw,"unrelated storage");
float drive=Originium.StepKg;Landship.MeterPower.Prefix(store,Originium.Fuel,ref drive);
Check(drive==1,"drive price");
for(int tick=1;tick<=225000;tick++){
 float amount=Originium.PowerDraw;
 Check(store.fuel>=amount,"early depletion "+tick);
 Landship.MeterPower.Prefix(store,Originium.Fuel,ref amount);
 store.ConsumeIgnoringDisease(Originium.Fuel,amount);
 if(tick%3000==0)Check(store.fuel==4500-60*(tick/3000),"cycle balance "+tick);
}
Run(4);Trip();Check(Pos()==H&&store.fuel==0&&store.fills==1,"empty stays empty");
Console.WriteLine("4500 kg startup, 225000 powered ticks, 75 cycles, idle and empty checks OK");
var falling=FallingWater.instance;
float dropY=y+lift+10.375f;
falling.Drop(H+16.625f,dropY,-1.75f);
falling.Drop(H+39.125f,dropY,-.25f);
store.fuel=1;Call("Course",1);
Check(ports.All(p=>!p.GetComponent<ArkHold>().Exporting),"closed before departure");
Run(35);CheckCargo(H+1);
Check(ports.All(p=>!p.GetComponent<ArkHold>().Exporting)&&ports[2].GetComponent<SolidConduitConsumer>().capacityKG==0&&
      !ports[0].GetComponent<ConduitConsumer>().isOn&&!ports[1].GetComponent<ConduitConsumer>().isOn,"no auto-release");
Check(shoreLines.All(s=>Grid.Objects[s.cell,(int)s.layer]==s.go),"pipes survive tracks");
Check(Pos()==H+1&&Read<int>("direction")==0&&store.fuel==0&&Get(H+8,1)==core,"one kg stop");
Check(falling.Read(0)==(H+17.625f,dropY,-1.75f)&&falling.Read(1)==(H+39.125f,dropY,-.25f),"falling water east and shore");
Check(dial.upload.matrix.m02==DialX(),"single-step meter");ExtraMeters(0);
store.fuel=200;Trip(-1);Check(store.fuel==199,"return cost");
Check(falling.Read(0)==(H+16.625f,dropY,-1.75f)&&falling.Read(1)==(H+39.125f,dropY,-.25f),"falling water west and shore");
Check(dial.upload.matrix.m02==DialX(),"west meter");ExtraMeters(0);

// Native recall should never teleport, spam chores, pull a different world or spend fuel early.
var people=Components.LiveMinionIdentities.Items;
Minion Person(int x,int h){
 var go=new GameObject("person");go.transform.position=new Vector3(x,y+1+lift+h,0);
 var person=go.AddComponent<Minion>();people.Add(person);return person;
}
var away=Person(H-32,-1);var atHome=Person(H,1);var far=Person(H+36,1);
var navAway=away.gameObject.AddComponent<Navigator>();navAway.reachable=false;
var navHome=atHome.gameObject.AddComponent<Navigator>();var navFar=far.gameObject.AddComponent<Navigator>();
int other=Grid.PosToCell(far.gameObject);Grid.WorldIdx[other]=1;
Call("ToggleRecall");Call("Course",1);Run(13);
Check(ship.Docked&&Read<string>("state").Contains("1/2")&&Read<string>("state").Contains("无法到达")&&
      navHome.move.orders==0&&navFar.move.orders==0&&store.fuel==199,"recall blocked and scoped");
navAway.reachable=true;Run(15);
Check(navAway.move.orders==1&&ship.Aboard(navAway.move.targetCell)&&!ship.Aboard(Grid.PosToCell(away.gameObject)),"native recall once");
var shorePos=away.gameObject.transform.position;
away.gameObject.transform.position=atHome.gameObject.transform.position;
Call("Single",1);Run(4);away.gameObject.transform.position=shorePos;Run(6);
Check(ship.Docked&&Read<bool>("recalling")&&Pos()==H&&store.fuel==199,"last moment exit");
Call("ToggleRecall");Check(!Read<bool>("recalling"),"release guard");
Call("ToggleRecall");away.gameObject.transform.position=atHome.gameObject.transform.position;
Trip();Check(!Read<bool>("recalling")&&Pos()==H+1&&ship.Aboard(Grid.PosToCell(away.gameObject)),"sail with crew");
people.Clear();Grid.WorldIdx[other]=0;Trip(-1);
CheckCargo(H);
Console.WriteLine("Cargo mode isolation, load conservation, 3 in/out pairs, shore lines and native crew recall OK");
ship.Menu(Get(H-11,17));
var buttons=Game.Instance.userMenu.buttons;
Check(buttons.Count==8,"menu");
var bedView=Get(H-12,13).AddOrGet<KBatchedAnimController>();
var shoreView=Get(16,-1).AddOrGet<KBatchedAnimController>();
buttons.Single(b=>b.Label=="向东行驶").Click();Run(5);
void Hook(Type t,string fn,params object[] args)=>t.GetMethod(fn,P).Invoke(null,args);
float Upload(KBatchedAnimController view){
 object[] args={view,new Matrix2x3{m02=11}};
 Hook(typeof(ArkActorMatrix),"Postfix",args);
 return ((Matrix2x3)args[1]).m02;
}
Check(Upload(bedView)==11,"matrix leaked to sim");
Hook(typeof(ArkUpload),"Prefix");
Check(dial.upload.matrix.m02==DialX()+.5f,"meter lags during glide");ExtraMeters(.5f);
Check(Upload(bedView)==11.5f&&Upload(shoreView)==11&&bedView.dirty>0,"actor render isolation");
Hook(typeof(ArkUpload),"Finalizer");
Check(Upload(bedView)==11&&dial.upload.matrix.m02==DialX(),"meter matrix not restored");ExtraMeters(0);
for(int i=0;i<20;i++){
 Hook(typeof(ArkUpload),"Prefix");
 Check(dial.upload.matrix.m02==DialX()+.5f,"meter accumulates");
 Hook(typeof(ArkUpload),"Finalizer");
}
host.symbolAvailable=false;Hook(typeof(ArkUpload),"Prefix");
Check(dial.upload.matrix.m02==DialX(),"missing symbol should leave meter alone");
Hook(typeof(ArkUpload),"Finalizer");host.symbolAvailable=true;
Console.WriteLine("Generator meter single step, reverse, fractional upload, pause, missing anchor and restore OK");

var centre=Grid.CellToXY(Cell(H));
var vertices=Enumerable.Repeat(new Vector3(1,2,3),8).ToList();
Hook(typeof(ArkTileFace),"Postfix",centre.x,centre.y,vertices);
Hook(typeof(ArkTileFace),"Postfix",centre.x-24,centre.y,vertices);
Check(vertices.Take(4).All(v=>v.x==1)&&vertices.Skip(4).All(v=>v.x==1.5f),"shore and ship in one mesh");
var flags=new bool[24,16];
var chunks=new Mesh[24,16];int cx=centre.x/16,cy=centre.y/16;
chunks[cx,cy]=new Mesh();
void Rebuild()=>Hook(typeof(ArkTileMesh),"Prefix",cx,cy,flags,chunks);
Rebuild();Check(flags[cx,cy],"first redraw");
flags[cx,cy]=false;Call("LateUpdate");Rebuild();Check(!flags[cx,cy],"paused redraw");
Run(4);Check(flags[cx,cy],"repaint on resume");
Console.WriteLine("Half-cell GPU matrix, shore isolation, mixed mesh, pause and redraw OK");
Check(Read<int>("direction")==1&&Pos()==H&&Math.Abs(ArkScenery.offset-.9)<.001,"smooth countdown");var beforeStop=store.fuel;Call("RequestStop");Call("RequestStop");Run(20);
Check(Pos()==H+1&&ArkScenery.offset==0&&Read<int>("direction")==0&&store.fuel==beforeStop-1,"stop commits once");
Call("Course",-1);Run(2);Call("RequestStop");Run(20);
Check(Pos()==H&&ArkScenery.offset==0&&Read<int>("direction")==0&&store.fuel==beforeStop-2,"early stop west");
Check(Fitting.All.Length==33&&Get(H+8,21)!=null,"balloon mount after stop");
{
 // Seams, shine and lamp shadows belong to the hull, not to the cell it is on.
 int Id(string s)=>Shader.PropertyToID(s);
 var scale=new Vector2(92.41f,87.16f);
 float Seam(int x,int y,int kind){ArkGleam.Place(x,y,scale);return ArkGleam.Noise((kind+x)*scale.x,(kind+y)*scale.y);}
 var fixedCells=layout.Footprint.Where(k=>layout.Inside(k.x,k.y)).ToList();
 var at=Grid.CellToXY(Cell(H));
 float[] Seams(int dx)=>fixedCells.SelectMany(k=>new[]{1,2,5}.Select(n=>Seam(at.x+dx+k.x,at.y+k.y,n))).ToArray();
 var sewn=Seams(0);
 Check(Seam(at.x-40,at.y,2)==PerlinSimplexNoise.noise((2+at.x-40)*scale.x,(2+at.y)*scale.y),"shore seams stay native");

 var part=new Mesh();ArkGleam.Bound=true;ArkGleam.Mark(4,8,17);ArkGleam.Mark(8,12,31);
 ArkGleam.Split(part,new(){0,1,2,4,5,6,2,3,0,6,7,4,8,9,10},0);
 Check(part.subMeshCount==5&&part.parts[4].SequenceEqual(new[]{8,9,10})&&part.parts[2].Count==0&&part.parts[0].SequenceEqual(new[]{0,1,2,2,3,0})&&part.parts[1].SequenceEqual(new[]{4,5,6,6,7,4}),"split mesh");
 var plain=new Mesh();ArkGleam.Split(plain,new(){0,1,2},0);
 Check(plain.subMeshCount==1&&plain.parts[0].Count==3,"shore mesh untouched");

 var lamp=new Light2D{gameObject=new GameObject("lamp")};
 void Light(int keel){Array.Clear(Grid.LightCount);for(int x=3;x<=7;x++)Grid.LightCount[Cell(keel+x,9)]=1;}
 Light(H);Run(1);
 float? weave=null;int frames=0,crossed=0;double lastGlow=double.NaN;int seat=Pos();
 Call("Course",1);
 for(int step=0;step<30;step++)
 {
  int keel=Pos();Run(1);
  if(Pos()!=keel){crossed++;if(crossed==2)Call("RequestStop");}   // light follows a tick later
  var hull=ArkScenery.Hull;float shift=ArkScenery.Moving?.Shift??0;
  lamp.gameObject.transform.position=new Vector3(hull.KeelX+5.5f,at.y+9.5f,0);
  double glow=ArkGleam.Lamp(lamp.gameObject.transform).x;
  Check(double.IsNaN(lastGlow)||glow>=lastGlow-1e-3&&glow-lastGlow<.3,"lamp jumps "+(glow-lastGlow));lastGlow=glow;
  Graphics.drawn.Clear();
  Dictionary<int,object> Tile(int x)
  {
   var one=new Mesh();ArkGleam.Mark(0,4,x);ArkGleam.Split(one,new(){0,1,2},0);
   Graphics.drawn.Clear();ArkGleam.Draw(one,default,new Material((Shader)null),0,x/16);
   return Graphics.drawn.Single().with;
  }
  var with=Tile(hull.KeelX+5);
  // Klei/TiledBlock: uv = world*st.xy*0.1538 + eye*st.zw
  var st=(Vector4)with[Id("_NormalTex_ST")];
  float uv=(hull.KeelX+shift+5.25f)*st.x*.15384616f+(150+12*1.5f)*st.z;uv-=MathF.Floor(uv);
  weave??=uv;float gap=MathF.Abs(uv-weave.Value);
  Check(Math.Min(gap,1-gap)<.002f&&(float)with[Id("_Frequency")]==0,"shine slides "+gap);
  if(hull.Own)
  {
   var map=((Texture2D)with[Id("_SolidDigAmountTex")]).data;
   for(int k=1;k<=9;k++)
   {
    var info=(Vector4)Tile(hull.KeelX+k)[Id("_WorldSizeInfo")];
    float spot=hull.KeelX+shift+k+.5f,seen=spot*info.z*Grid.WidthInCells;
    Check(Math.Abs(seen-(hull.KeelX+k+.5f))<.06f,"hull lookup "+(seen-hull.KeelX-k));
    Check(Math.Abs(spot*info.z*info.x-spot)<.01f,"screen light position");
    Check((map[(at.y+9)*Grid.WidthInCells+(int)seen].a==255)==(k>=3&&k<=7),"lamp shadow at "+k+" step "+step);
   }
   Check(ReferenceEquals(ArkGleam.Beam(lamp).values[Id("_PropertyWorldLight")],with[Id("_SolidDigAmountTex")]),"lamp map");
   frames++;
  }
  else Check(ReferenceEquals(ArkGleam.Beam(lamp).values[Id("_PropertyWorldLight")],PropertyTextures.instance.native),"native map at anchor");
  Light(Pos());
 }
 Check(crossed>=2&&frames>15&&ArkScenery.offset==0&&Read<int>("direction")==0,"voyage for shading "+crossed+" "+frames);
 Check(Seams(Pos()-seat).SequenceEqual(sewn),"seams changed under way");
 var shoreLamp=new Light2D{gameObject=new GameObject("shore")};shoreLamp.gameObject.transform.position=new Vector3(at.x-40,at.y,0);
 Check(ArkGleam.Lamp(shoreLamp.gameObject.transform).x==at.x-40,"shore lamp");
 Array.Clear(Grid.LightCount);
 while(Pos()!=H){int was=Pos();Trip(-1);Check(Pos()==was-1,"return after shading test");}
 Console.WriteLine($"Hull seams, shine, lamps and shadows steady over {crossed} cells, {frames} frames OK");
}
var bed=Get(H-12,13);var sleeper=new object();
bed.GetComponent<Workable>().worker=sleeper;Trip();
Check(Pos()==H+1&&Get(H-11,13)==bed&&bed.GetComponent<Workable>().worker==sleeper,"occupied bed");
Trip(-1);bed.GetComponent<Workable>().worker=null;
var hatch=Get(H-17,1,ObjectLayer.FoundationTile).GetComponent<Door>();
bool melt=true;
ArkHatchGuard.Prefix(hatch,ref melt);Check(!melt,"fixed hatch melt race");
melt=true;ArkHatchGuard.Prefix(new GameObject().AddComponent<Door>(),ref melt);
Check(melt,"ordinary door melt check preserved");
var damaged=Get(H+8,1,ObjectLayer.FoundationTile);
Util.KDestroyGameObject(damaged);
var obstruct=Scenario.PlaceBuilding(Cell(H+8),0,2,"Tile",SimHashes.Granite);
Call("EnsureHatches");
Check(Get(H+8,2,ObjectLayer.FoundationTile)==obstruct&&Get(H+8,1)==null,"protect foreign building in hatch");
Util.KDestroyGameObject(obstruct);
for(int i=1;i<=2;i++)Grid.Element[Cell(H+8,i)]=ElementLoader.FindElementByHash(SimHashes.Unobtanium);
Run(1);
Call("EnsureHatches");
var repaired=Get(H+8,1,ObjectLayer.FoundationTile);
Check(repaired!=damaged&&Landship.Locked(repaired)&&repaired.GetComponent<Door>()!=null&&
      Get(H+8,2)==repaired&&repaired.GetComponent<PrimaryElement>().ElementID==SimHashes.Cuprite,"old save recovery");
Grid.Objects[Cell(H+8,2),(int)ObjectLayer.FoundationTile]=null;
Call("EnsureHatches");
Check(Get(H+8,2,ObjectLayer.FoundationTile)==repaired,"upper slot rebound");
hatch.open=true;Trip();
Check(bedView.registered>0&&bedView.visibility>0,"live animation registration");
Check(!Grid.Solid[Cell(H-16,2)]&&Grid.Solid[Cell(H+9,2)],"asynchronous door solids");
Console.WriteLine("Hatch recovery, delayed solids, native melt isolation and batch rebinding OK");Check(Pos()==H+1&&Get(H-16,1,ObjectLayer.FoundationTile).GetComponent<Door>()==hatch&&hatch.open,"open door");Trip(-1);hatch.open=false;
Check(!ship.Reserved(Cell(H,6)),"free cabin");
Grid.Solid[Cell(H+25,-2)]=false;
Call("Course",1);Run(5);
var block=Scenario.PlaceBuilding(Cell(H),27,10,"Tile",SimHashes.Granite);
var pod=Scenario.PlaceBuilding(Cell(H),27,12,"Headquarters",SimHashes.Cuprite);
Run(10);
Check(Pos()==H&&Get(H+27,10,ObjectLayer.FoundationTile)==block,"pod prevents partial damage");
Util.KDestroyGameObject(pod);
int rock=Cell(H+27,14);
Grid.Element[rock]=ElementLoader.FindElementByHash(SimHashes.Granite);Grid.Solid[rock]=true;Grid.Mass[rock]=800;
var chest=Scenario.PlaceBuilding(Cell(H),24,14,"StorageLocker",SimHashes.SandStone);
chest.GetComponent<Storage>().items.Add("protected cargo");
var walker=new Minion();
walker.gameObject.transform.position=new(H+24.5f,y+1,0);
Components.LiveMinionIdentities.Items.Add(walker);
var outside=Scenario.PlaceBuilding(Cell(H),27,25,"Tile",SimHashes.Granite);
Trip();Check(Pos()==H+1&&Get(H+27,10,ObjectLayer.FoundationTile)==null&&!Grid.Solid[rock],"ram tile and rock across gap");
Check(Get(H+27,25,ObjectLayer.FoundationTile)==outside&&Storage.released==1&&Deconstructable.crushed==2,"exact impact footprint");
CheckHull(H+1);
Check(walker.gameObject.transform.position.x==H+26.5f,"walker cleared the track, avoiding gap");
Components.LiveMinionIdentities.Items.Remove(walker);
Trip(-1);CheckHull(H);Util.KDestroyGameObject(outside);
Grid.Solid[Cell(H+25,-2)]=true;
var unsafePart=Scenario.PlaceBuilding(Cell(H),4,5,"Pump",SimHashes.Cuprite);
Trip();Check(Pos()==H+1&&Get(H+5,5)==unsafePart,"unknown machines");Trip(-1);Util.KDestroyGameObject(unsafePart);
Util.KDestroyGameObject(Get(H-12,13));
var extra=Scenario.PlaceBuilding(Cell(H),4,5,"Battery",SimHashes.Cuprite);
extra.GetComponent<Battery>().JoulesAvailable=350;
var foundation=GameComps.RequiresFoundations;
foundation.owner=extra;
foundation.data.cell=Cell(H+4,5);
var listeners=GameScenePartitioner.Instance.scenePartitionerEntries.entries;
// A component can drop a spatial subscription when a network detaches.
var transient=new GameObject("unregistering listener");
var registration=transient.AddComponent<Constructable>();
registration.solidPartitionerEntry=new(903);
listeners[903]=new ScenePartitionerEntry{obj=registration,x=H,y=1};
{
    var machine=new GameObject("steam and conditioner addresses");
    int origin=Cell(H+2,6);
    var steam=machine.AddComponent<SteamTurbine>();
    var conditioner=machine.AddComponent<AirConditioner>();
    var intakes=steam.srcCells=new[]{origin-2,origin-1,origin,origin+1,origin+2,-1};
    conditioner.cooledAirOutputCell=origin;
    var temp=GameComps.StructureTemperatures;
    temp.owner=extra;
    temp.data.OverrideExtents(new Extents{x=H,y=4,width=5,height=4});
    foreach(int step in new[]{1,-1}){
        var map40=new ShipCells();
        map40.Row(origin,origin+1,step);
        var devices=new ArkSystems(new[]{machine,extra},map40,step);
        devices.Index();devices.Attach();
        int displacement=step>0?1:0;
        Check(steam.srcCells==intakes && intakes[5]==-1 && Enumerable.Range(0,5).All(i=>intakes[i]==origin+i-2+displacement),"turbine intake coordinates");
        Check(conditioner.cooledAirOutputCell==origin+displacement,"conditioner moves both directions");
        var box=temp.data.overriddenExtents;
        Check(box.x==H+displacement&&box.y==4&&box.height==4&&box.width==5,"custom thermal bounds");
    }
    temp.owner=null;
}
var pendingIndex=new ArkSystems(new[]{transient},new ShipCells(),1);
listeners[903]=new ScenePartitionerEntry{obj=new object(),x=H-7,y=1};
pendingIndex.Index();
Check(listeners[903].x==H-7,"do not move a reused spatial slot");
listeners.Remove(903);
pendingIndex.Index();
new ArkSystems(new[]{transient},new ShipCells(),1).Index();
listeners[903]=new ScenePartitionerEntry{obj=registration,x=H,y=1};
new ArkSystems(new[]{transient},new ShipCells(),1).Index();
Check(listeners[903].x==H+1,"move live spatial listeners");
listeners.Remove(903);
foreach(int n in new[]{901,902})
    listeners[n]=new ScenePartitionerEntry {obj=extra,x=H+4,y=Grid.CellToXY(Cell(H+4,4)).y};
foundation.data.partitionerEntry1=new(901);
foundation.data.partitionerEntry2=new(902);
int supportTicks=0;
foundation.data.changeCallback=_=>{
    if(foundation.data.cell==Grid.PosToCell(extra)&&listeners[901].x==Grid.CellToXY(foundation.data.cell).x&&
       listeners[902].x==listeners[901].x)supportTicks++;
};
var person=new Minion();
Components.LiveMinionIdentities.Items.Add(person);person.gameObject.transform.position=new(H+.5f,y+3,0);
Get(H-9,13).GetComponent<Assignable>().assignee=person;
Get(H+11,13).GetComponent<Storage>().items.Add("cargo");
Grid.Mass[Cell(H,1)]=3.5f;Grid.DiseaseCount[Cell(H,1)]=20;
var movingTiles=new Dictionary<string,GameObject>();
void Permeable(bool place) {
 foreach(var (offset,id,substance,kg) in new[]{(8,"MeshTile",SimHashes.Water,123f),(10,"GasPermeableMembrane",SimHashes.Oxygen,9f)}) {
  int loc=Cell(Pos()+offset,10);
  if(place){
   movingTiles[id]=Scenario.PlaceBuilding(Cell(Pos()),offset,10,id,SimHashes.Cuprite);
   Grid.Element[loc]=ElementLoader.FindElementByHash(substance);
   Grid.Mass[loc]=kg;Grid.DiseaseCount[loc]=1234;
  }
  Check(Grid.Solid[loc]&&Get(Pos()+offset,10,ObjectLayer.FoundationTile)==movingTiles[id]&&Grid.Element[loc].id==substance&&Grid.Mass[loc]==kg&&Grid.DiseaseCount[loc]==1234,"permeable cargo "+id);
 }
}
Permeable(true);
var survivor=Scenario.PlaceBuilding(Cell(H),27,9,"Tile",SimHashes.Granite);
var voyage=new Voyage(Cell(H,5),Get(H-11,17),person);
float fuelBefore=store.fuel;
Debug.expectedFailure=true;BuildingDef.Fail="ArkStack";Trip();
Check(store.fuel==fuelBefore&&!Debug.expectedFailure&&Get(H+27,9,ObjectLayer.FoundationTile)==survivor,"failure before crush");
Check(Pos()==H&&Get(H+11,13).GetComponent<Storage>().items.Count==1&&Get(H+9,0,ObjectLayer.FoundationTile)==null,"rollback");
BuildingDef.Fail=null;voyage.Verify(Cell(H,5),0);
CheckHull(H);
Call("Course",1);Run(5);
var old=ship;ship=new Landship();
foreach(var field in typeof(Landship).GetFields(F).Where(f=>f.GetCustomAttribute<KSerialization.Serialize>()!=null)){
 var val=field.GetValue(old);field.SetValue(ship,val is Array a?a.Clone():val);}

Landship.Active=null;
var previewCrew=Person(H,1);
var previewActor=previewCrew.gameObject.AddOrGet<KBatchedAnimController>();
var previewShore=Person(H+40,1);
var shoreActor=previewShore.gameObject.AddOrGet<KBatchedAnimController>();
var beforePreview=BuildingDef.builds;
float pausedRemaining=Read<float>("remaining");
Call("LateUpdate");var pausedArt=ship.Art;Call("LateUpdate");
Check(pausedArt!=null&&pausedArt==ship.Art&&!Read<bool>("ready")&&!Read<bool>("active")&&
      Pos()==H&&Read<float>("remaining")==pausedRemaining&&BuildingDef.builds==beforePreview&&
      store.fuel==fuelBefore&&store.fills==1,"paused preview without simulation");
Check(Landship.Active==null&&pausedArt.Rider(previewActor)&&!pausedArt.Rider(shoreActor),
      "paused visual uses its own bounds without an active simulation");
people.Remove(previewCrew);people.Remove(previewShore);
Run(5);Check(Pos()==H&&store.fuel==fuelBefore&&store.fills==1,"restore timing and no refill");
Check(ship.Art==pausedArt&&Read<bool>("active"),"same scenery after unpause");
Console.WriteLine("Paused reload keeps one scenery, course, buildings and fuel intact");
BuildingDef.stagedFloors=new();
BuildingDef.builds=0;Run(1);
Check(BuildingDef.stagedFloors.Count>0&&BuildingDef.stagedFloors.All(o=>o.isSpawned),"copied floor registered in same step");
BuildingDef.stagedFloors=null;
Check(Pos()==H+1,"first step");Permeable(false);CheckOverlay();
int cost=BuildingDef.builds;voyage.Verify(Cell(Pos(),5),1);
Check(cost<plan.Count/4,"too many rebuilds");CheckHull(H+1);
for(int i=2;i<=35;i++){Run(10);Check(Pos()==H+i&&dial.upload.matrix.m02==DialX(),"continuous step and meter "+i);ExtraMeters(0);CheckHull(Pos());CheckCargo(Pos());CheckOverlay();voyage.Verify(Cell(Pos(),5),i);}
Call("Halt","stop");Run(40);
Check(Pos()==H+35&&Get(Pos()-12,13)==null&&Get(Pos()-9,13).GetComponent<Assignable>().assignee==person,"edits");
Check(person.gameObject.transform.position.x==Pos()+.5f&&Get(Pos()+11,13).GetComponent<Storage>().items.Count==1,"riders");
Check(Grid.Mass[Cell(Pos(),1)]==3.5f&&Grid.DiseaseCount[Cell(Pos(),1)]==20,"air exchange");
Permeable(false);
Check(Get(Pos()+4,5).GetComponent<Battery>().JoulesAvailable==350,"power");
OpenWatts();Trip(-1);Run(40);CheckOverlay();Check(Pos()==H+34,"single step");
voyage.Verify(Cell(Pos(),5),36);
Call("Course",-1);
for(int i=37;i<=70;i++){Run(10);CheckOverlay();Check(dial.upload.matrix.m02==DialX(),"westbound meter "+i);ExtraMeters(0);voyage.Verify(Cell(Pos(),5),i);}
Call("Halt","stop");
Permeable(false);
Console.WriteLine("70 steps: live research, construction, delivery, reservation, route, five networks and nine packets OK.");
follow.Bind(null,widget);var onShore=widget.transform.position;follow.Update(.875f);
Check(widget.transform.position==onShore,"pooled land widget");
Console.WriteLine("Watts, status, PowerCell, reverse, reopen and UI reuse OK");
CheckCargo(H);Check(shoreLines.All(s=>Grid.Objects[s.cell,(int)s.layer]==s.go),"shore grid");
Check(supportTicks==70&&foundation.data.cell==Cell(H+4,5),"moving foundation and both listeners");
Check(store.fuel==fuelBefore-70&&Get(H+7,1)==core&&dial.upload.matrix.m02==DialX(),"fuel charges and meter");
Check(Pos()==H&&Get(H-12,13)==null&&Get(H+4,5).name=="Battery","return");CheckHull(H);
Console.WriteLine($"70 single steps, {cost} creations on first step, cloud/space and all hull rows verified.");
// Follow the hull all the way to the real port and verify the last legal step.
var portBuilding=Scenario.PlaceBuilding(Grid.pod,0,1,"Headquarters",SimHashes.Cuprite);
Call("Course",-1);Run(130);
Check(Pos()==52&&Read<int>("direction")==0&&Get(24,0)==portBuilding,"printing pod");
Check(!(bool)typeof(Landship).GetMethod("InRange",F).Invoke(ship,new object[]{353}),"eastern edge");
Check((bool)typeof(Landship).GetMethod("InRange",F).Invoke(ship,new object[]{352}),"last eastern column");
Console.WriteLine("Verified 33 native mounts, original hull occupancy, ram, rock drops, exact sweep, road gaps, pod and map edge.");
// A 1.2 save keeps its existing furniture. A second free berth is required.
Array.Clear(Grid.Objects);
for(int i=Cell(0);i<Grid.N;i++)Grid.Solid[i]=false;
lift=0;
var legacy=Scenario.PlaceBuilding(Cell(38),0,0,"Bed",SimHashes.SandStone);
legacy.GetComponent<KPrefabID>().AddTag(new Tag("ONI_ARK_MobileFixture"),true);
legacy.GetComponent<Deconstructable>().SetAllowDeconstruction(false);
ship=new Landship();
void Field(string name,object value)=>typeof(Landship).GetField(name,F).SetValue(ship,value);
Field("initialized",true);Field("cargo",new float[]{42});Field("energy",new float[]{42*295});
Grid.Element[Cell(68,16)]=ElementLoader.FindElementByHash(SimHashes.Glass);
Grid.Element[Cell(69,16)]=ElementLoader.FindElementByHash(SimHashes.Glass);Grid.Foundation[Cell(69,16)]=true;
Grid.Solid[Cell(68,16)]=Grid.Solid[Cell(69,16)]=true;
BackwallManager.data[Cell(78,4)]=(ElementLoader.FindElementByHash(SimHashes.SandStone),100);
BackwallManager.data[Cell(79,4)]=(ElementLoader.FindElementByHash(SimHashes.SandStone),75);
BackwallManager.data[Cell(80,4)]=(ElementLoader.FindElementByHash(SimHashes.Granite),100);
float before=Element.dropped;Run(5);
Check(!BackwallManager.HasBackwall(Cell(78,4))&&BackwallManager.data.Count==2,"old sand wall signature");
Check(Grid.Element[Cell(68,16)].id==SimHashes.Vacuum&&(Grid.Properties[Cell(68,16)]&1)==1&&Grid.Element[Cell(69,16)].id==SimHashes.Glass,"legacy ceiling and protected player tile");
Check(Pos()>48 && Get(38,0)==legacy && legacy.GetComponent<Deconstructable>().allowDeconstruction,"old berth");
Check(Element.dropped-before==42 && Read<float[]>("cargo")[0]==0,"legacy cargo");
Check(Read<Storage>("bunker").fills==0,"legacy fuel preserved");
int previous=Pos();Read<Storage>("bunker").fuel=5;Trip();Check(Pos()==previous+1&&Read<int>("version")==1,"classic layout");
// Construct a 1.6 save at its original height and verify the one-time lift.
Array.Clear(Grid.Objects);Game.Instance=new Game();
for(int i=Cell(0);i<Grid.N;i++)Grid.Solid[i]=false;
Components.LiveMinionIdentities.Items.Clear();
ship=new Landship();
Field("version",2);Field("initialized",true);Field("assembled",true);Field("position",H);
void OldPart(string name,int x,int h,SimHashes element,bool protect){
 var go=Scenario.PlaceBuilding(Cell(H),x,h,name,element);
 if(protect)typeof(Landship).GetMethod("Protect",P).Invoke(null,new object[]{go});
}
foreach(var part in plan)if(!ArkDock.Live(part.Id)&&part.Id is not ("ArkFrame" or "ArkSill" or "ArkJoint" or "ArkToe" or "ArkSpine" or "ArkBrow" or "ArkCanopy" or "ArkWeb" or "ArkRib" or "ArkCap"))
 OldPart(part.Id,part.X,Math.Max(0,part.Y),part.Material,part.Fixed);
OldPart(Originium.Engine,-10,5,SimHashes.Cuprite,true);
var oldTank=Get(H-10,5).GetComponent<Storage>();oldTank.fuel=318.75f;
var occupied=Scenario.PlaceBuilding(Cell(H),7,1,"Battery",SimHashes.Cuprite);
var plugged=Scenario.PlaceBuilding(Cell(H),3,2,"Battery",SimHashes.Cuprite);
foreach(var part in Fitting.Retired)OldPart(part.Id,part.X,part.Y,SimHashes.Unobtanium,true);
var lab=Get(H-11,17);
var pending=lab.GetComponent<Workable>();pending.worker=new object();
var oldCabin=Scenario.PlaceBuilding(Cell(H),2,5,"Wire",SimHashes.Cuprite);
var electric=Game.Instance.electricalConduitSystem;
electric.physicalNodes.Add(Cell(H+2,5));electric.items[Cell(H+2,5)]=oldCabin;
var roofBlock=Scenario.PlaceBuilding(Cell(H),-17,28,"Battery",SimHashes.Cuprite);
Run(2);
Check(Read<int>("version")==2&&Get(H-17,28)==roofBlock,"blocked lift is safe");
Util.KDestroyGameObject(roofBlock);
Call("Course",1);Run(3);lift=1;
Check(Read<int>("version")==3&&Get(H-11,17)==lab&&pending.worker!=null,"upgrade occupied station");
Check(Get(H+2,5,ObjectLayer.Wire)==oldCabin&&electric.items[Cell(H+2,5)]==oldCabin,"lift wire");
Check(Fitting.Retired.All(a=>Get(H+a.X,a.Y-1)==null),"obsolete fittings removed");
CheckHull(H);Check(Read<Storage>("bunker")!=null,"upgrade core");
Check(Read<Storage>("bunker")==oldTank&&Get(H+7)==occupied&&Get(H+3,2)==plugged&&Get(H+3)==null,"safe retrofit");
Util.KDestroyGameObject(occupied);Util.KDestroyGameObject(plugged);
Call("Commission");Call("Commission");
Check(Read<Storage>("bunker").fuel==318.75f&&oldTank.fuel==0&&Get(H-10,5)==null&&
 Get(H+7).name==ArkDock.Power&&Get(H+3).name==ArkDock.Gas,"retrofit once");
Read<Storage>("bunker").fuel=2;Trip();Check(Pos()==H+1,"upgrade drives");CheckHull(H+1);
Console.WriteLine("Fuel gate, underground coverage, 1.6 lift rollback, active lab, wire, core and retired deck modules OK");
Check(Scenario.supplies.Count==2,"no repeated or legacy starter crates");
var dest=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../local/recruit"));
Directory.CreateDirectory(dest);
File.WriteAllText(Path.Combine(dest,"habitat.json"),System.Text.Json.JsonSerializer.Serialize(new{
 trim=Fitting.Trim(layout).Select(a=>new{a.Id,a.X,a.Y,a.W,a.H}),mounts=Fitting.All.Select(a=>new{a.Id,a.Label,a.X,a.Y,a.W,a.H}),home=Frontier.Home,seconds=ArkPlan.Seconds,top=layout.Top,half=layout.Half,rim,walls,width=Frontier.Width,parts=plan.Select(p=>new{p.X,p.Y,p.Id,p.Fixed})}));
Console.WriteLine($"Frontier checks passed. {plan.Count} buildings, {rim} sealed cells, {walls} walls. Menu, obstacles, rollback, air, crew, storage, power, edits, return, field restore and migration OK.");
