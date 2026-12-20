using System;

namespace ONI_ARK
{
    // Positions are asteroid-local. The vessel must be here, not just a worker.
    internal static class ArkRoute
    {
        internal const int Count=8, Spacing=40, Radius=3, Lid=11, Bottom=34;
        internal const int Full=(1<<Count)-1, SamplesRequired=3;
        internal const double Max=75, Dose=40, Required=300;
        internal const float Water=1000;
        internal static bool Displaced(string id,int height)=>height>=-Bottom-2&&
            (id=="Mole"||id=="MoleBaby"||id=="MoleEgg"||id=="MoleDelicacy"||id=="MoleDelicacyBaby"||id=="MoleDelicacyEgg");
        internal static int Center(int index)=>Frontier.Home+index*Spacing;
        // Only inspect untouched terrain at first deployment. A loaded expedition
        // can legitimately have no caps or ore left at any of these positions.
        internal static bool HasWells(Func<int,bool> reachable,Func<int,int,SimHashes?> element)
        {
            for(int i=0;i<Count;i++)
            {
                int x=Center(i);
                if(!reachable(x))return false;
                for(int dx=-1;dx<=1;dx++)
                    if(element(x+dx,Lid)!=SimHashes.Unobtanium||element(x+dx,Lid+1)!=Originium.Id)return false;
            }
            return true;
        }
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

        // A pressure shell with three removable cap cells. Normal digging and
        // plumbing are required below it. Mining losses apply to every solid.
        internal static bool Deposit(int x,int depth,out SimHashes type,out float kg)
        {
            type=SimHashes.SandStone;kg=900;
            if(depth<Lid||depth>Bottom)return false;
            int i=At(x,7);
            if(i<0)return false;
            int dx=x-Center(i);
            if(Math.Abs(dx)==7||depth==Lid||depth==Bottom){type=SimHashes.Unobtanium;kg=20000;}
            else if(depth<=14&&Math.Abs(dx)<=1){type=Originium.Id;kg=700;}
            else if(depth<=21)
            {
                if(dx==0)return true;
                bool soil=dx<0;
                type=soil?SimHashes.Dirt:SimHashes.Algae;
                kg=soil?(i%3==1?1450:1150):(i%3==2?560:320);
            }
            else if(depth<=25)
            {
                type=depth==22?SimHashes.Cuprite:depth==23?SimHashes.Carbon:
                     depth==24?SimHashes.IronOre:SimHashes.GoldAmalgam;
                kg=depth==22?650:400;
            }
            else {type=SimHashes.Water;kg=960;}
            return true;
        }
    }
}
