using System.Collections.Generic;
namespace ONI_ARK
{
    // Each row is a single sealed interval. This also specifies the boundary for
    // moving the surrounding air from the leading edge to the trailing edge.
    internal sealed class ArkPlan
    {
        internal const float Seconds=2f;
        // The printing pod stands on the third deck at the stern, 4 x 4 cells,
        // with the ration box on its port side. The deck above is open there.
        internal const int PodX=20,PodY=9,BerthLeft=17,BerthRight=23;
        internal const string Plate="MetalTile";
        internal bool Berth(int x,int y)=>!Classic&&y>=PodY&&y<PodY+4&&x>=PodX-1&&x<=PodX+2;
        internal readonly bool Classic;
        internal int Half=>Classic?15:24;
        internal int Top=>Classic?12:20;
        internal int Home=>Classic?48:Frontier.Home;
        internal int Shaft=>Classic?-2:-4;
        internal readonly HashSet<(int x,int y)> Footprint=new HashSet<(int,int)>();
        internal readonly HashSet<(int x,int y)> Mounts=new HashSet<(int,int)>();
        internal ArkPlan(bool classic=false)
        {
            Classic=classic;
            for(int y=0;y<=Top;y++)for(int x=-Half;x<=Half;x++)
                if(Inside(x,y))Footprint.Add((x,y));
            if(!classic)foreach(var part in Fitting.All)foreach(var k in part.Cells())
            {
                if(!Mounts.Add(k)||Inside(k.x,k.y))
                    throw new System.InvalidOperationException("Mount overlap "+part.Id);
                Footprint.Add(k);
            }
        }
        internal (int left,int right) Row(int y)
        {
            if(Classic)return y<=4?(-15,15):y<=8?(-12,14):(-5,8);
            if(y<4)return (-17,8);
            if(y<8)return (-22,14);
            if(y<11)return (-23,24);
            if(y==11)return (-20,24);
            if(y==12)return (-17,24);
            if(y<16)return (-16,23);
            if(y==16)return (-19,23);
            return (-19,17);
        }
        internal bool Inside(int x,int y)
        {
            var span=Row(y);
            return y>=0&&y<=Top&&x>=span.left&&x<=span.right;
        }
        internal bool Rim(int x,int y) => Inside(x,y) &&
            (!Inside(x-1,y)||!Inside(x+1,y)||!Inside(x,y-1)||!Inside(x,y+1));
        internal bool Hatch(int x,int y) => (x==Row(0).left||x==Row(0).right)&&(y==1||y==2);
        internal bool Deck(int x,int y) => y>0&&y%4==0&&Inside(x,y)&&!Rim(x,y)&&x!=Shaft&&!Berth(x,y);
        internal struct Part
        {
            internal int X,Y;
            internal string Id;
            internal SimHashes Material;
            internal bool Fixed;
            internal Part(int x,int y,string id,SimHashes material,bool locked=false)
            {X=x;Y=y;Id=id;Material=material;Fixed=locked;}
        }
        internal IEnumerable<Part> Blueprint()
        {
            for(int y=0;y<=Top;y++)
            for(int x=-Half;x<=Half;x++)
            {
                if(!Inside(x,y))continue;
                if(Hatch(x,y))
                {
                    if(y==1)yield return new Part(x,y,"ManualPressureDoor",SimHashes.Cuprite,true);
                }
                else if(Rim(x,y))
                {
                    bool window=Classic?(y==10||y==11):(x==-19&&y>=17&&y<20)||(x< -16&&y>=9&&y<=11);
                    string id=window?"GlassTile":y==0&&x>=-8&&x<=8?"Tile":"MetalTile";
                    yield return new Part(x,y,id,SimHashes.Unobtanium,true);
                }
                else
                {
                    yield return new Part(x,y,"ExteriorWall",SimHashes.Unobtanium,true);
                    if(Deck(x,y))yield return new Part(x,y,"Tile",SimHashes.SandStone);
                    if(x==Shaft&&y<=Top-3)yield return new Part(x,y,"Ladder",SimHashes.SandStone);
                }
            }
            foreach(var part in ArkDock.Layout(Classic))yield return part;
            int level=Classic?1:13;
            foreach(int x in new[]{-12,-9,-6})yield return new Part(x,level,"Bed",SimHashes.SandStone);
            foreach(int x in new[]{3,5,7})yield return new Part(x,level,"DiningTable",SimHashes.Cuprite);
            yield return new Part(11,level,"StorageLocker",SimHashes.SandStone);
            yield return new Part(Classic?2:-11,Top-3,"ResearchCenter",SimHashes.Cuprite);
            if(!Classic)foreach(var a in Fitting.All)
                yield return new Part(a.X,a.Y,a.Id,SimHashes.Unobtanium,true);
        }
    }
}
