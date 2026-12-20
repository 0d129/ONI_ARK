using System;
namespace ONI_ARK
{
    // Dynamic legs are redrawn every pose. Encode the tiny surface directly
    // instead of running the Unity texture compressor every simulation tick.
    internal sealed class BlockMip
    {
        internal static int Bytes(int w,int h)=>((w+3)/4)*((h+3)/4)*16;
        internal static int Count(int w,int h)
        {
            int count=1;
            for(int n=Math.Max(w,h);n>1;n>>=1)count++;
            return count;
        }
        internal static int Total(int w,int h,bool compressed)
        {
            int bytes=0;
            for(;;)
            {
                bytes+=compressed?Bytes(w,h):w*h*4;
                if(w==1&&h==1)return bytes;
                w=Math.Max(1,w/2); h=Math.Max(1,h/2);
            }
        }
        byte[] work,packed;
        static int Color(byte[] p,int i)=>(p[i]>>3)<<11|(p[i+1]>>2)<<5|(p[i+2]>>3);
        static int Value(byte[] p,int i)=>p[i]*3+p[i+1]*6+p[i+2];
        static void Encode(byte[] p,int n,int x,int y,byte[] dst,int pos)
        {
            int amin=255,amax=0,lo=2600,hi=-1,li=0,ri=0;
            for(int j=0;j<4;j++)
            for(int k=0;k<4;k++)
            {
                int i=4*(Math.Min(y+j,n-1)*n+Math.Min(x+k,n-1));
                int a=p[i+3];
                amin=Math.Min(amin,a);amax=Math.Max(amax,a);
                if(a==0)continue;
                int v=Value(p,i);
                if(v<lo){lo=v;li=i;}
                if(v>hi){hi=v;ri=i;}
            }
            if(amax==0){Array.Clear(dst,pos,16);return;}
            int c0=Color(p,ri),c1=Color(p,li);
            dst[pos]=(byte)amax;dst[pos+1]=(byte)amin;
            dst[pos+8]=(byte)c0;dst[pos+9]=(byte)(c0>>8);
            dst[pos+10]=(byte)c1;dst[pos+11]=(byte)(c1>>8);
            ulong alpha=0;
            uint color=0;
            for(int j=0;j<4;j++)
            for(int k=0;k<4;k++)
            {
                int i=4*(Math.Min(y+j,n-1)*n+Math.Min(x+k,n-1));
                int a=amax==amin?0:((amax-p[i+3])*7+(amax-amin)/2)/(amax-amin);
                int v=hi==lo?0:Math.Min(3,Math.Max(0,((hi-Value(p,i))*3+(hi-lo)/2)/(hi-lo)));
                alpha|=(ulong)(a==0?0:a==7?1:a+1)<<(3*(4*j+k));
                color|=(uint)(v==0?0:v==3?1:v+1)<<(2*(4*j+k));
            }
            for(int i=0;i<6;i++)dst[pos+2+i]=(byte)(alpha>>(i*8));
            for(int i=0;i<4;i++)dst[pos+12+i]=(byte)(color>>(i*8));
        }
        void Reduce(byte[] p,int n)
        {
            int d=n/2;
            for(int y=0;y<d;y++)
            for(int x=0;x<d;x++)
            {
                int r=0,g=0,b=0,a=0;
                int size=n==3?3:2;
                for(int j=0;j<size;j++)
                for(int k=0;k<size;k++)
                {
                    int i=4*((2*y+j)*n+2*x+k);
                    int t=p[i+3];
                    r+=p[i]*t;g+=p[i+1]*t;b+=p[i+2]*t;a+=t;
                }
                int m=4*(y*d+x);
                work[m+3]=(byte)((a+size*size/2)/(size*size));
                a=Math.Max(1,a);
                work[m]=(byte)(r/a);work[m+1]=(byte)(g/a);work[m+2]=(byte)(b/a);
            }
        }
        internal byte[] Draw(byte[] source,int n,bool low,bool compressed)
        {
            if(work==null||work.Length<n*n)work=new byte[n*n];
            byte[] p=source;
            if(low){Reduce(p,n);p=work;n/=2;}
            int length=Total(n,n,compressed),pos=0;
            if(packed==null||packed.Length!=length)packed=new byte[length];
            for(;;)
            {
                if(compressed)
                {
                    for(int y=0;y<n;y+=4)
                    for(int x=0;x<n;x+=4)
                    {
                        Encode(p,n,x,y,packed,pos);
                        pos+=16;
                    }
                }
                else
                {
                    Buffer.BlockCopy(p,0,packed,pos,n*n*4);pos+=n*n*4;
                }
                if(n==1)return packed;
                Reduce(p,n);p=work;n/=2;
            }
        }
    }
}