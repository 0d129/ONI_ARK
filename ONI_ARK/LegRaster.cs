using System;

namespace ONI_ARK
{
    // A bounded per-actor surface, reused across frames, independent of
    // library size. Never touch a shared animation, atlas or batch group.
    internal sealed class LegRaster
    {
        internal const int Size=192;
        internal readonly byte[] Pixels=new byte[Size*Size*4];
        internal float X,Y,Extent;
        private struct Box
        {
            internal float Left,Top,Right,Bottom;
            internal void Include(float x,float y)
            {
                Left=Math.Min(Left,x); Top=Math.Min(Top,y);
                Right=Math.Max(Right,x); Bottom=Math.Max(Bottom,y);
            }
            internal static Box Empty => new Box {Left=1e6f,Top=1e6f,Right=-1e6f,Bottom=-1e6f};
        }

        private static Box Bounds(LegRig.Layer p,Pose2 m)
        {
            var b=Box.Empty;
            for (int i=0;i<4;i++)
            {
                int x=p.X+((i&1)==0?0:p.W),y=p.Y+((i&2)==0?0:p.H);
                b.Include(m.Px(x,y),m.Py(x,y));
            }
            return b;
        }

        internal void Draw(LegSolver pose)
        {
            var box=Box.Empty;
            foreach (var p in pose.Rig.Layers)
            {
                var m=pose.Bones[p.Bone];
                if (m.Det==0) continue;
                var b=Bounds(p,m);
                box.Include(b.Left,b.Top); box.Include(b.Right,b.Bottom);
            }
            float scale=Math.Min(1,(Size-4)/Math.Max(box.Right-box.Left,box.Bottom-box.Top));
            Extent=Size/scale;
            X=(float)Math.Floor((box.Left+box.Right-Extent)/2);
            Y=(float)Math.Floor((box.Top+box.Bottom-Extent)/2);
            var screen=new Pose2(scale,0,0,scale,-X*scale,-Y*scale);
            Array.Clear(Pixels,0,Pixels.Length);
            foreach (var p in pose.Rig.Layers)
            {
                var m=screen.Map(pose.Bones[p.Bone]);
                if (Math.Abs(m.Det)<.00001f) continue;
                var b=Bounds(p,m);
                var inv=m.Inverse();
                int right=Math.Min(Size,(int)b.Right+1),bottom=Math.Min(Size,(int)b.Bottom+1);
                for (int y=Math.Max(0,(int)b.Top);y<bottom;y++)
                    for (int x=Math.Max(0,(int)b.Left);x<right;x++)
                    {
                        float u=inv.Px(x+.5f,y+.5f)-p.X,v=inv.Py(x+.5f,y+.5f)-p.Y;
                        if (u<0 || v<0 || u>=p.W || v>=p.H) continue;
                        Sample(p,u-.5f,v-.5f,4*(y*Size+x));
                    }
            }
            for (int i=0;i<Pixels.Length;i+=4)
            {
                int a=Pixels[i+3];
                if (a==0 || a==255) continue;
                for (int c=i;c<i+3;c++) Pixels[c]=(byte)Math.Min(255,(Pixels[c]*255+a/2)/a);
            }
        }

        private void Sample(LegRig.Layer p,float u,float v,int dst)
        {
            u=Math.Max(0,u); v=Math.Max(0,v);
            int x=(int)u,y=(int)v;
            int tl=(x+y*p.W)*4,tr=x+1<p.W?tl+4:tl,down=y+1<p.H?p.W*4:0;
            int a=(int)((u-x)*256),b=(int)((v-y)*256);
            int w0=(256-a)*(256-b),w1=a*(256-b),w2=(256-a)*b,w3=a*b;
            var src=p.Rgba;
            int remain=255;
            for (int c=3;c>=0;c--)
            {
                int value=(src[tl+c]*w0+src[tr+c]*w1+src[tl+down+c]*w2+src[tr+down+c]*w3+32768)>>16;
                if (c==3)
                {
                    if (value==0) return;
                    remain=255-value;
                }
                Pixels[dst+c]=(byte)(value+(Pixels[dst+c]*remain+127)/255);
            }
        }
    }
}
