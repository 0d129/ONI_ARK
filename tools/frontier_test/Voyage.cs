using UnityEngine;

// Run the same item, worker and packet identities through overlapping shifts.
sealed class Voyage
{
    readonly int origin;
    readonly Network[] networks;
    readonly Flow[] flows;
    readonly ObjectLayer[] layers={ObjectLayer.GasConduit,ObjectLayer.LiquidConduit,ObjectLayer.SolidConduit,
        ObjectLayer.Wire,ObjectLayer.LogicWire};
    readonly GameObject[,] pieces=new GameObject[5,3];
    readonly Packet[,] packets=new Packet[3,3];
    readonly GameObject site=new("Construction"),console;
    readonly BuildingUnderConstruction frame;
    readonly ScenePartitionerEntry entry=new();
    readonly Constructable build;
    readonly WorkerBase builder,scientist;
    readonly Navigator nav,walking;
    readonly LogicPorts ports;
    int uiCell;
    readonly ConduitConsumer consumer;
    readonly object material=new();
    readonly Storage delivery;
    readonly int outside=Grid.XYToCell(31,45);
    static void Expect(bool condition,string name){if(!condition)throw new Exception("Voyage "+name);}
    static void Place(GameObject go,int cell,Building b,int width)
    {
        var xy=Grid.CellToXY(cell);
        go.transform.position=new(xy.x,xy.y,0);b.last=cell;
        b.PlacementCells=Enumerable.Range(cell,width).ToArray();b.Def=new BuildingDef(go.name);
    }
    public Voyage(int center,GameObject station,Minion person)
    {
        origin=center;console=station;
        scientist=person.gameObject.AddComponent<WorkerBase>();
        nav=person.gameObject.AddComponent<Navigator>();
        scientist.task=console.GetComponent<Workable>();scientist.task.worker=scientist;
        var other=new Minion();Components.LiveMinionIdentities.Items.Add(other);
        var xy=Grid.CellToXY(center);
        other.gameObject.transform.position=new(xy.x-3.5f,xy.y,0);
        builder=other.gameObject.AddComponent<WorkerBase>();
        builder.task=site.AddComponent<Workable>();builder.task.worker=builder;
        // A third dupe is midway through a transition to the right.
        var third=new Minion();Components.LiveMinionIdentities.Items.Add(third);
        third.gameObject.transform.position=new(xy.x+1.5f,xy.y,0);
        walking=third.gameObject.AddComponent<Navigator>();
        walking.AnchorCell=walking.cachedCell=center+1;walking.reserved=center+3;
        walking.path.nodes.Add(new TestNode{cell=center+2});walking.path.nodes.Add(new TestNode{cell=center+3});
        walking.transitionDriver.targetPos=new(xy.x+2.5f,xy.y,0);
        frame=site.AddComponent<BuildingUnderConstruction>();Place(site,center-4,frame,2);frame.progress=.625f;
        frame.Def.IsTilePiece=true;
        foreach(int c in frame.PlacementCells)Grid.Objects[c,(int)ObjectLayer.ReplacementTile]=site;
        delivery=site.AddComponent<Storage>();delivery.items.Add(material);
        build=site.AddComponent<Constructable>();build.solidPartitionerEntry=new(1);
        build.ladderDetectionExtents.x=entry.x=xy.x-5;entry.y=xy.y;
        GameScenePartitioner.Instance.scenePartitionerEntries.entries[1]=entry;
        Grid.Objects[center+4,(int)ObjectLayer.Building].GetComponent<Deconstructable>().pending=true;
        var g=Game.Instance;
        networks=new[]{g.gasConduitSystem,g.liquidConduitSystem,g.solidConduitSystem,g.electricalConduitSystem,g.logicCircuitSystem};
        flows=new[]{g.gasConduitFlow,g.liquidConduitFlow,g.solidConduitFlow};
        for(int i=0;i<networks.Length;i++){
            var net=networks[i];
            net.items[outside]=net;net.physicalNodes.Add(outside);
            for(int k=0;k<3;k++){
                int c=center+5+k;
                var go=pieces[i,k]=new GameObject(layers[i].ToString());
                Place(go,c,go.AddComponent<BuildingComplete>(),1);
                go.AddComponent<Conduit>().cell=c;
                Grid.Objects[c,(int)layers[i]]=go;
                net.physicalNodes.Add(c);net.visualNodes.Add(c);net.items[c]=go;
                net.physicalGrid[c].connections=net.visualGrid[c].connections=
                    (k>0?UtilityConnections.Left:0)|(k<2?UtilityConnections.Right:0);
                if(i>=flows.Length)continue;
                var flow=flows[i];flow.soaInfo.cells.Add(c);
                flow.grid[c]=packets[i,k]=new Packet(3*i+k,0.5f+k,285.15f+i,19+k,new object());
            }
            net.endpoints[center+5]=pieces[i,0];net.semiVirtualLinks[center+7]=pieces[i,2];
            net.links[center+5]=center+7;net.links[center+7]=center+5;
            if(i<flows.Length)flows[i].replacements.Add(center+6);
        }
        ports=pieces[4,0].AddComponent<LogicPorts>();ports.cell=center+5;
        ports.inputPorts.Add(new(){cell=center+5});ports.outputPorts.Add(new(){cell=center+7,value=7});
        var manager=g.logicCircuitManager;
        manager.list.Add(ports.outputPorts[0]);
        uiCell=center+7;
        manager.onElemRemoved=e=>uiCell=uiCell==e.GetLogicUICell()?-1:-2;
        manager.onElemAdded=e=>uiCell=uiCell==-1?e.GetLogicUICell():-2;
        consumer=pieces[1,0].AddComponent<ConduitConsumer>();consumer.utilityCell=center+5;
    }
    public void Verify(int center,int count)
    {
        var x=Grid.CellToXY(center).x;
        Expect(scientist.task==console.GetComponent<Workable>()&&scientist.task.worker==scientist&&
            scientist.task.refreshed>=count&&nav.stopped==0,"research");
        Expect(builder.task==site.GetComponent<Workable>()&&builder.task.worker==builder&&frame.progress==.625f&&
            delivery.items.Single()==material&&delivery.cached==count,"construction state");
        Expect(frame.PlacementCells.SequenceEqual(new[]{center-4,center-3})&&
            frame.PlacementCells.All(c=>Grid.Objects[c,(int)ObjectLayer.ReplacementTile]==site)&&
            build.ladderDetectionExtents.x==x-5&&entry.x==x-5,"construction footprint");
        Expect(Grid.Objects[center+4,(int)ObjectLayer.Building].GetComponent<Deconstructable>().pending,"deconstruct order");
        Expect(walking.stopped==0&&walking.cachedCell==center+1&&walking.GetAnchorCell()==center+1&&
            walking.reserved==center+3&&walking.path.nodes[0].cell==center+2&&
            walking.transitionDriver.targetPos.x==x+2.5f,"walk");
        Expect(uiCell==center+7,"automation overlay index");
        Expect(ports.cell==center+5&&ports.inputPorts[0].cell==center+5&&ports.outputPorts[0].cell==center+7&&
            ports.outputPorts[0].value==7&&consumer.utilityCell==center+5,"signals");
        for(int i=0;i<networks.Length;i++){
            var n=networks[i];
            Expect(n.dirty==count&&n.physicalNodes.Count==4&&n.visualNodes.Count==3&&n.items[outside]==n&&
                n.links[center+5]==center+7&&n.links[center+7]==center+5&&n.endpoints[center+5]==pieces[i,0]&&
                n.semiVirtualLinks[center+7]==pieces[i,2],"network index");
            for(int k=0;k<3;k++){
                int c=center+5+k;
                var go=pieces[i,k];
                Expect(Grid.Objects[c,(int)layers[i]]==go&&Grid.PosToCell(go)==c&&
                    go.GetComponent<Conduit>().cell==c&&n.items[c]==go&&n.physicalNodes.Contains(c)&&
                    n.visualNodes.Contains(c)&&n.physicalGrid[c].connections==n.visualGrid[c].connections&&
                    n.physicalGrid[c].connections!=0,"devices");
                if(i>=flows.Length)continue;
                var flow=flows[i];
                Expect(flow.grid[c]==packets[i,k]&&flow.soaInfo.cells[k]==c&&
                    flow.replacements.Single()==center+6,"packet");
            }
            if(Math.Abs(center-origin)>3)Expect(Grid.Objects[origin+5,(int)layers[i]]==null&&
                n.physicalGrid[origin+5].connections==0&&(i>=flows.Length||flows[i].grid[origin+5]==default),"old cells");
        }
    }
}
