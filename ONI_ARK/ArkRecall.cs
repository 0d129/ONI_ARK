using KSerialization;
using UnityEngine;

namespace ONI_ARK
{
    public sealed partial class Landship
    {
        [Serialize] bool recalling;
        float nextRollCall;
        bool InsideCabin(int cell)
        {
            if(!Aboard(cell))return false;
            var p=LocalMount(cell);
            return !shape.Rim(p.x,p.y);
        }
        void ToggleRecall()
        {
            if(!Docked)return;
            recalling=!recalling;
            if(recalling)RollCall();
            else state="已解除归舰要求";
            Refresh();
        }
        // Use the same native MoveTo chore as an individual player order.
        // Leave ongoing orders alone, including those restored from a save.
        bool CallHome(Navigator nav,int slot)
        {
            if(nav==null)return false;
            var order=nav.GetSMI<MoveToLocationMonitor.Instance>();
            if(order==null)return false;
            if(order.IsInsideState(order.sm.moving)&&InsideCabin(order.targetCell)&&nav.CanReach(order.targetCell))
                return true;
            var span=shape.Row(1);
            int count=span.right-span.left-3;
            for(int i=0;i<count;i++)
            {
                int x=span.left+2+(slot+i+count/2)%count;
                int c=Cell(position+x,1);
                if(Grid.Solid[c]||Grid.Solid[Cell(position+x,2)]||!Grid.Solid[Cell(position+x,0)]||
                   Grid.Element[c].IsLiquid||!nav.CanReach(c))continue;
                order.MoveToLocation(c);
                return true;
            }
            return false;
        }
        bool RollCall()
        {
            int total=0,aboard=0,blocked=0;
            foreach(var crew in Components.LiveMinionIdentities.Items)
            {
                if(crew==null)continue;
                int c=Grid.PosToCell(crew.gameObject);
                if(!Grid.IsValidCellInWorld(c,world))continue;
                if(InsideCabin(c))aboard++;
                else if(!CallHome(crew.GetComponent<Navigator>(),total))blocked++;
                total++;
            }
            string message="归舰 "+aboard+"/"+total+(blocked>0?" · "+blocked+" 人无法到达":aboard==total?" · 可以出发":" · 等待登舰");
            nextRollCall=1f;
            if(state!=message){state=message;Refresh();}
            return total==aboard;
        }
    }
}
