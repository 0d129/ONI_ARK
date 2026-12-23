using System;

namespace ONI_ARK
{
    // Positions are asteroid-local. The vessel must be here, not just a worker.
    internal static class ArkRoute
    {
        internal const int Count=8, Spacing=40, Radius=3, Lid=11;
        internal const int Full=(1<<Count)-1, SamplesRequired=3;
        internal const double Max=75, Dose=40, Required=300;
        internal const float Water=1000, Ore=200;
        internal static int Center(int index)=>Frontier.Home+index*Spacing;
        internal static int At(int x,int radius=Radius)
        {
            int k=(x-Frontier.Home+Spacing/2)/Spacing;
            return k>=0&&k<Count&&Math.Abs(x-Center(k))<=radius?k:-1;
        }
        internal static int Visited(int mask)
        {
            int n=0;
            for(int i=0;i<Count;i++)if((mask&(1<<i))!=0)n++;
            return n;
        }
        internal static int Next(int x,int used)
        {
            int target=-1,best=int.MaxValue;
            for(int i=0;i<Count;i++)
            {
                int d=Math.Abs(x-Center(i));
                if((used&(1<<i))==0&&d<best){target=i;best=d;}
            }
            return target;
        }
        internal static int Samples(int i,int opened,int credited,Func<int,int,bool> cleared)
        {
            if(i<0||i>=Count||(opened&(1<<i))==0)return 0;
            // A completed blend is permanent evidence of sampling. Floors built
            // over the excavated ore must not block the next circuit.
            if((credited&(1<<i))!=0)return SamplesRequired;
            int n=0;
            for(int x=Center(i)-1;x<=Center(i)+1;x++)for(int d=Lid+1;d<=14;d++)
                if(cleared(x,d))n++;
            return n;
        }
        internal static bool Ready(int i,int opened,int spent,int mined,float water,double reserve)=>
            i>=0&&i<Count&&(opened&(1<<i))!=0&&(spent&(1<<i))==0&&
            mined>=SamplesRequired&&water>=Water&&reserve<=Max-Dose;
        internal static void RecordBlend(int i,ref int credited,ref int spent)
        {
            int bit=1<<i;
            credited|=bit;
            spent|=bit;
            // Carry the last stop forward so a new circuit must start elsewhere.
            if(spent==Full)spent=bit;
        }
        internal static bool Complete(double eight,int credited)=>eight>=Required&&Visited(credited)>=7;
        internal static void Advance(double cycles,int crew,ref double reserve,ref double eight)
        {
            if(cycles<=0)return;
            reserve=Math.Max(0,reserve-cycles);
            eight=crew>=8?eight+cycles:0;
        }
    }
}
