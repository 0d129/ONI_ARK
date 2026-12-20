using System;
using System.IO;

namespace ONI_ARK
{
    // Same pure solver for the local review tool and the in-game controller.
    // Coordinates use KAnim's downward-positive Y before shader conversion.
    internal struct Pose2
    {
        internal float A,B,C,D,X,Y;
        internal Pose2(float a,float b,float c,float d,float x,float y)
        { A=a; B=b; C=c; D=d; X=x; Y=y; }
        internal float Det => A*D-B*C;
        internal Pose2 Inverse() => new Pose2(D/Det,-B/Det,-C/Det,A/Det,
                                              (C*Y-D*X)/Det,(B*X-A*Y)/Det);
        internal Pose2 Map(Pose2 p) => new Pose2(A*p.A+C*p.B,B*p.A+D*p.B,
            A*p.C+C*p.D,B*p.C+D*p.D,Px(p.X,p.Y),Py(p.X,p.Y));
        internal float Px(float x,float y) => A*x+C*y+X;
        internal float Py(float x,float y) => B*x+D*y+Y;
    }

    internal sealed class LegRig
    {
        internal sealed class Layer
        {
            internal int Bone,X,Y,W,H;
            internal byte[] Rgba;
        }
        internal readonly float[] Bind = new float[8];
        internal readonly int[] Sole = new int[2];
        internal readonly Layer[] Layers;

        internal LegRig(BinaryReader r)
        {
            for (int i=0;i<8;i++) Bind[i]=r.ReadSingle();
            Layers=new Layer[r.ReadInt32()];
            for (int i=0;i<Layers.Length;i++)
            {
                var p=Layers[i]=new Layer {Bone=r.ReadInt32(),X=r.ReadInt32(),Y=r.ReadInt32(),
                                            W=r.ReadInt32(),H=r.ReadInt32()};
                p.Rgba=r.ReadBytes(p.W*p.H*4);
                // The boot may be split over multiple attachments. Measure
                // from the ankle to the bottom of the complete visible boot.
                if (p.Bone==3 || p.Bone==6)
                {
                    int side=p.Bone/3-1;
                    Sole[side]=Math.Max(Sole[side],p.Y+p.H);
                }
                if (p.Rgba.Length!=p.W*p.H*4) throw new EndOfStreamException();
                // Premultiply before filtering to avoid dark fringes on the shoes.
                for (int j=0;j<p.Rgba.Length;j+=4)
                    for (int k=j;k<j+3;k++) p.Rgba[k]=(byte)((p.Rgba[k]*p.Rgba[j+3]+127)/255);
            }
        }
        internal static LegRig[] Read(Stream file)
        {
            using (var r=new BinaryReader(file))
            {
                if (r.ReadInt32()!=0x3147454c) throw new InvalidDataException();
                return new[]{new LegRig(r),new LegRig(r)};
            }
        }
    }

    internal sealed class LegSolver
    {
        private static readonly int[] SoleX={7,6,8,2}, SoleY={63,48,39,64};
        private readonly LegRig[] rigs;
        internal readonly Pose2[] Bones=new Pose2[7];
        internal LegRig Rig {get; private set;}
        internal LegSolver(LegRig[] rigs) { this.rigs=rigs; }
        private static float Length(float x,float y) => (float)Math.Sqrt(x*x+y*y);
        private static Pose2 Segment(float x,float y,float dx,float dy,float length)
        {
            float w=.775f/Math.Max(.01f,Length(dx,dy));
            return new Pose2(dy*w,-dx*w,dx/length,dy/length,x,y);
        }

        // ONI stores near and far occurrences in draw order, even when both
        // have the same ordinal. Never sort by X: the legs cross in motion.
        internal bool Solve(bool rear,Pose2 parent,int near,Pose2 first,int far,Pose2 second)
        {
            if (Math.Abs(parent.Det)<.0001f || near<0 || near>3 || far>3) return false;
            Rig=rigs[rear?1:0];
            Bones[0]=rear ? new Pose2(.8512f,0,0,.6764f,0,-84) :
                            new Pose2(.775f,0,0,.775f,0,-100);
            var inv=parent.Inverse();
            if (!Chain(0,rear,near,first,parent,inv)) return false;
            if (far>=0) return Chain(1,rear,far,second,parent,inv);
            Bones[4]=Bones[5]=Bones[6]=default;
            return true;
        }

        private bool Chain(int side,bool rear,int index,Pose2 foot,Pose2 parent,Pose2 inv)
        {
            int j=side*4, k=1+side*3;
            var bind=Rig.Bind;
            var outfit=parent.Map(Bones[0]);
            float hx=outfit.Px(bind[j],bind[j+1]),hy=outfit.Py(bind[j],bind[j+1]);
            float sx=foot.Px(SoleX[index],SoleY[index]),sy=foot.Py(SoleX[index],SoleY[index]);
            float magnitude=Length(foot.C,foot.D);
            if (!(magnitude>.001f)) return false;
            // Ease to a level sole only within a narrow support band. A
            // horizontal sleeping pose and raised ladder feet keep their tilt.
            float u=foot.C/magnitude,v=foot.D/magnitude;
            float support=Math.Clamp((16-Math.Abs(sy))/10,0,1)*Math.Clamp((v-.6f)*5,0,1);
            sy*=1-support;
            u*=1-support;
            v+=(1-v)*support;
            magnitude=Length(u,v);
            u/=magnitude; v/=magnitude;
            float offset=Rig.Sole[side];
            if (offset<=0) return false;
            float ax=sx-.725f*offset*u,ay=sy-.725f*offset*v;
            float dx=ax-hx,dy=ay-hy,d=Length(dx,dy);
            if (!(d<1024)) return false;
            float nx=d<1?1:dy/d,ny=d<1?0:-dx/d;
            float reach=rear?85:92;
            float gap=reach*reach-d*d;
            float flex=.5f*(float)Math.Sqrt(.5f*(gap+Length(gap,500)));
            float bend=Math.Min(34,flex)*(.27f+.73f*Math.Clamp((reach-d)/32,0,1))*(1-.73f*support);
            if (parent.Det<0) bend=-bend;
            if (rear && side==1) bend=-bend;
            float kx=(hx+ax)*.5f+nx*bend,ky=(hy+ay)*.5f+ny*bend;
            float sign=parent.Det<0?-1:1;
            var thigh=Segment(hx,hy,kx-hx,ky-hy,bind[j+2]);
            var shin=Segment(kx,ky,ax-kx,ay-ky,bind[j+3]);
            thigh.A*=sign; thigh.B*=sign; shin.A*=sign; shin.B*=sign;
            Bones[k]=inv.Map(thigh);
            Bones[k+1]=inv.Map(shin);
            Bones[k+2]=inv.Map(new Pose2(sign*.725f*v,-sign*.725f*u,.725f*u,.725f*v,ax,ay));
            return true;
        }
    }
}
