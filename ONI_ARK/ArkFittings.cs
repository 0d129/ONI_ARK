using System.Collections.Generic;
using System.Linq;

namespace ONI_ARK
{
    // Lower left corner relative to the keel. Tracks are mounted on the
    // attachment layer one cell below the pressure floor.
    internal sealed class Fitting
    {
        internal readonly string Id,Label;
        internal readonly int X,Y,W,H;
        internal bool Track=>Id=="ArkTrack";
        internal ObjectLayer Layer=>Track?ObjectLayer.AttachableBuilding:ObjectLayer.Building;
        internal Fitting(string id,string label,int x,int y,int w,int h)
        {Id=id;Label=label;X=x;Y=y;W=w;H=h;}
        internal static readonly Fitting[] All={
            new Fitting("ArkCap","舰桥顶檐",-20,20,1,1),
            new Fitting("ArkCap","舰桥底托",-20,16,1,1),
            new Fitting("ArkToe","破障铲侧翼",-23,-1,2,1),
            new Fitting("ArkSpine","舰首立柱",-23,5,1,3),
            new Fitting("ArkBrow","舰首斜撑",-20,12,3,1),
            new Fitting("ArkCanopy","前甲板护栏",-23,13,6,3),
            new Fitting("ArkWeb","舰桥支架",-17,13,1,3),
            new Fitting("ArkRib","舰尾拉杆",24,4,1,4),
            new Fitting("ArkJoint","舰首连接梁",-27,4,5,1),
            new Fitting("ArkSill","前支承梁",-23,0,6,1),
            new Fitting("ArkFrame","后支承梁",9,0,5,1),
            new Fitting("ArkFrame","后支承梁",14,0,5,1),
            new Fitting("ArkFrame","后支承梁",19,0,5,1),
            new Fitting("ArkStack","主烟囱",-27,5,4,17),
            new Fitting("ArkPlough","破障铲",-27,-1,4,5),
            new Fitting("ArkBrace","前悬架",-23,1,6,3),
            new Fitting("ArkRamp","斜面装甲",-23,11,3,2),
            new Fitting("ArkWindow","斜面风挡",-20,17,1,3),
            new Fitting("ArkPole","前桅杆",-17,21,3,7),
            new Fitting("ArkCrane","甲板吊机",-13,21,5,4),
            new Fitting("ArkCrane","甲板吊机",-7,21,5,4),
            new Fitting("ArkExhaust","排气歧管",18,18,2,3),
            new Fitting("ArkBalloon","系留气球",8,21,3,8),
            new Fitting("ArkRadio","通信塔",20,17,3,7),
            new Fitting("ArkTail","尾部装甲",25,7,2,8),
            new Fitting("ArkSkirt","后部悬挂",15,1,9,7),
            new Fitting("ArkGear","传动箱",9,1,6,3),
            new Fitting("ArkTrack","履带组",-20,-1,5,1),
            new Fitting("ArkTrack","履带组",-14,-1,5,1),
            new Fitting("ArkTrack","履带组",-8,-1,5,1),
            new Fitting("ArkTrack","履带组",1,-1,5,1),
            new Fitting("ArkTrack","履带组",10,-1,5,1),
            new Fitting("ArkTrack","履带组",16,-1,5,1)
        };
        // Trim is a facing applied only to existing indestructible rim cells.
        internal static IEnumerable<Fitting> Trim(ArkPlan layout)
        {
            for(int y=0;y<=layout.Top;y++)
            {
                bool SolidRim(int x)=>layout.Rim(x,y)&&!layout.Hatch(x,y);
                var row=layout.Row(y);
                for(int x=row.left;x<=row.right;x++)
                {
                    if(!SolidRim(x))continue;
                    int start=x;
                    while(x<row.right&&SolidRim(x+1))x++;
                    yield return new Fitting("Rim","",start,y,x-start+1,1);
                }
            }
        }
        // Still register legacy definitions so ONI can read an old save.
        internal static readonly Fitting[] Retired={
            new Fitting("ArkDish","定向天线",-2,21,4,3),
            new Fitting("ArkDome","雷达罩",2,21,5,5),
            new Fitting("ArkSolar","光伏阵列",11,21,6,2),
        };
        internal static readonly Dictionary<string,Fitting> Types=All.Concat(Retired).GroupBy(a=>a.Id).ToDictionary(g=>g.Key,g=>g.First());
        internal IEnumerable<(int x,int y)> Cells()
        {
            for(int i=0;i<W;i++)for(int j=0;j<H;j++)yield return (X+i,Y+j);
        }
    }
}
