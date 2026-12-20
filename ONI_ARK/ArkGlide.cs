using System;

namespace ONI_ARK
{
    // World-space visual centre. The grid commit must never restart the clock.
    internal sealed class ArkGlide
    {
        double last=double.NaN,centre;
        internal float Sample(double now,int cell,int direction,float remaining)
        {
            double progress=1-Math.Min(1,Math.Max(0,remaining/ArkPlan.Seconds));
            if(double.IsNaN(last)||now<last)
                centre=cell+direction*progress; // resume a saved course
            else if(now>last)
            {
                // One simulation callback of lookahead, bounded by the next cell.
                // A cancelled or rejected step glides back without touching the sim.
                double target=cell+direction*Math.Min(1,progress+.2/ArkPlan.Seconds);
                double gap=target-centre;
                double speed=1.0/ArkPlan.Seconds;
                if(direction==0||gap*direction<0)speed=1.5;
                else if(Math.Abs(gap)>.22)speed=1.0;
                double distance=Math.Min(Math.Abs(gap),speed*Math.Min(.25,now-last));
                centre+=Math.Sign(gap)*distance;
            }
            last=now;
            return (float)(centre-cell);
        }
    }
}
