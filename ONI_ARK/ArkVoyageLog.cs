using UnityEngine;

namespace ONI_ARK
{
    public sealed partial class Landship
    {
        // Read current colony state only when a player opens the bridge.
        // No mission flag or reward is written to old saves.
        partial void VoyageLog(GameObject go)
        {
            if(GameClock.Instance==null||ClusterManager.Instance==null)return;
            int plots=0,planted=0,wilted=0,beds=0,toilets=0,air=0;
            bool powered=false,pantry=false;
            for(int y=1;y<shape.Top;y++)
            {
                var span=shape.Row(y);
                for(int x=span.left+1;x<span.right;x++)
                {
                    int c=Cell(position+x,y);
                    var b=Layer(c,ObjectLayer.Building)?.GetComponent<BuildingComplete>();
                    if(b==null||b.GetCell()!=c)continue;
                    string id=b.Def.PrefabID;
                    if(id=="ResearchCenter"){
                        var power=b.GetComponent<EnergyConsumer>();
                        powered=power!=null&&power.IsConnected;
                    }
                    if(id=="RationBox"||id=="Refrigerator")pantry=true;
                    if(id=="Bed"||id=="LuxuryBed")beds++;
                    if(id=="Outhouse"||id=="FlushToilet"||id=="WallToilet")toilets++;
                    if(id=="MineralDeoxidizer"||id=="Electrolyzer"||id=="RustDeoxidizer")air++;
                    var plot=b.GetComponent<PlantablePlot>();
                    if(plot==null)continue;
                    plots++;
                    if(plot.Occupant==null)continue;
                    planted++;
                    var plant=plot.Occupant.GetComponent<Growing>();
                    if(plant!=null&&plant.isSpawned&&!plant.IsGrown()&&!plant.IsGrowing())wilted++;
                }
            }
            int crew=CrewHere();
            RouteMenu(go);
            int days=Mathf.Max(0,Mathf.FloorToInt(GameClock.Instance.GetTimeInCycles()-1f/12f));
            var inv=ClusterManager.Instance.GetWorld(world).worldInventory;
            string hint;
            float dirt=inv.GetAmount(new Tag("Dirt"),false);
            float algae=inv.GetAmount(new Tag("Algae"),false);
            if(!powered&&planted==0&&days<6)
                hint=(openField?"从底舱气闸出舰，在平原向下挖，浅层有铜矿，":"在舰尾下方的砂岩口向下挖铜，")+"留出梯子。把底舱右门旁的电源接到舰桥研究站。";
            else if(planted==0)
                hint="先研究基础农业，在中层建种植箱，选择米虱木。"+(openField?"土壤在平原表层，":"土壤在打印舱下方，")+"种子已运到舰内。";
            else if(wilted>0)
                hint=wilted+" 株暂时停长。检查土壤、气压、地板和温度。米虱木适宜 10 至 30℃，制氧设备要与它隔开。";
            else if(toilets==0)
                hint="在舰内增设户外厕所，预留清理和洗手的位置。";
            else if(air==0)
                hint=(openField?"出生地层里有藻类。":"东侧下一处砂岩口下有藻类。")+"接线建造氧气扩散器，注意下层的二氧化碳。";
            else if(Available<600)
                hint=(openField?"源石储量偏低。向地层深处勘探，寻找透着橙光的黑色晶体，":"源石储量偏低。沿途寻找透着橙光的黑色晶体，")+"别让发电耗尽最后的行驶燃料。";
            else if(dirt<1500)
                hint=(openField?"土壤告急。平原表层还有泥土，":"土壤告急。找下一处砂岩口下井，")+"保持竖梯畅通。用堆肥回收污染土，远离农田散热。";
            else if(expedition&&coolant<=15)
                hint="冷却液不足，请尽快停靠本轮尚未调配的"+(openField?"矿区，备好 200 kg 源石，":"深井，")+"在液仓备好 1 吨清水。";
            else if(algae<500)
                hint=(openField?"藻类储备偏低。探查周边地层，":"藻类储备偏低。向东探查绿色矿层，")+"给氧气扩散器留出补给。";
            else if(!expedition&&days>=150)
                hint="罗德岛已在荒原度过 150 个周期。博士，干员们正在等你下达下一道指令。";
            else if(planted<5*crew)
                hint="靠米虱木供应主食时，每人至少需要 5 株。给施肥、收获和食物变质留些余量。";
            else if(!pantry)
                hint="在舰内建口粮箱，勾选可食用物，优先级调高。"+(Carried?"":"打印舱旁的食物不会随舰移动。");
            else if(position==Frontier.Home)
                hint="用水泵把水经底板接入液仓下口。岸线会在出发时断开。先全员归舰，再向东选下一处矿点。";
            else hint="停靠后手动切到卸货。把液仓上口接到液体灌装器，干员就能就近取水。";
            string title=expedition?(expeditionWon?"航行日志 · 远征完成":"八人远征 · "+(int)eightDays+" / 300"):
                days>=150?"航行日志 · 已满 150 周期":"航行日志 · "+days+" / 150 周期";
            string goal=expedition?
                "维持本星球至少 8 人连续 300 周期。已调配冷却液的不同矿区 "+ArkRoute.Visited(credited)+" / 7。":
                "博士，请以罗德岛为基地生存 150 周期。";
            Button(go,title,Refresh,8,goal+"\n本星球 "+crew+" 人　舰内床位 "+beds+"　厕所 "+toilets+
                "\n已种植 "+planted+" / "+plots+"　制氧设备 "+air+
                "\n本星球泥土 "+dirt.ToString("0")+" kg　藻类 "+algae.ToString("0")+" kg\n"+hint+"\n点击刷新。");
        }
    }
}
