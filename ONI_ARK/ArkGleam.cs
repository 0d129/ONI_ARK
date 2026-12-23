using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace ONI_ARK
{
    // The tile and light shaders read everything from the world position:
    // seams from the cell number, shine and edge shading from maps laid over
    // the world, lamp shadows from one texel per cell. On a moving hull all of
    // that has to travel with the ship instead.
    internal sealed partial class ArkScenery
    {
        // The hull at anchor or under way. Moving is only set between cells.
        internal static ArkScenery Hull;
        ArkPlan frame;
        int hullCell=-1,keelX,keelY;
        double landed=double.NegativeInfinity;
        readonly HashSet<(bool[,] flags,int x,int y)> mended=new HashSet<(bool[,],int,int)>();

        void Berth(int cell,ArkPlan layout)
        {
            if(Hull==this&&hullCell==cell&&frame==layout)return;
            if(hullCell>=0&&hullCell!=cell)landed=Now;
            Hull=this;hullCell=cell;frame=layout;
            var xy=Grid.CellToXY(cell);keelX=xy.x;keelY=xy.y;
            mended.Clear();
            sampled=double.NegativeInfinity;
        }
        void Unberth()
        {
            if(Hull==this)Hull=null;
            mended.Clear();held=null;
        }
        internal bool Aboard(int x,int y)=>frame.Inside(x-keelX,y-keelY);
        internal int KeelX=>keelX;
        internal int KeelY=>keelY;
        // Chunks drawn before the hull was known lack the ship's own part.
        internal bool Mend(bool[,] flags,int x,int y)=>
            x*16<=keelX+frame.Half&&x*16+15>=keelX-frame.Half&&
            y*16<=keelY+frame.Top&&y*16+15>=keelY&&mended.Add((flags,x,y));

        // Solidity and light follow a step up to one simulation tick late. For
        // that long show what the hull looked like before it, cell for cell.
        const double Settle=.5,Every=.2;
        const int Reach=24;
        Texture2D cells;
        Color32[] held;
        double sampled=double.NegativeInfinity;
        internal bool Own=>Moving==this||Now-landed<Settle&&Now>=landed;
        internal Texture2D Cells()
        {
            double now=Now;
            if(cells!=null&&now>=sampled&&now-sampled<Every)return cells;
            sampled=now;
            int w=Grid.WidthInCells,h=Grid.HeightInCells;
            if(cells==null)
            {
                cells=new Texture2D(w,h,TextureFormat.RGBA32,false)
                    {name="Ark hull cells",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
                resources.Add(cells);
            }
            int side=frame.Half+1,wide=2*side+1,high=frame.Top+3;
            bool settled=now-landed>=Settle||now<landed||held==null;
            if(held==null||held.Length!=wide*high)held=new Color32[wide*high];
            var map=cells.GetRawTextureData<Color32>();
            for(int y=System.Math.Max(0,keelY-Reach);y<System.Math.Min(h,keelY+frame.Top+Reach);y++)
            for(int x=System.Math.Max(0,keelX-side-Reach);x<System.Math.Min(w,keelX+side+Reach);x++)
            {
                int c=y*w+x,i=x-keelX+side,j=y-keelY+1;
                bool own=i>=0&&i<wide&&j>=0&&j<high;
                if(own&&!settled){map[c]=held[j*wide+i];continue;}
                bool solid=Grid.Solid[c];
                var v=new Color32((byte)(solid?255:0),(byte)(solid?255*Mathf.Clamp01(Grid.Damage[c]):0),0,
                    (byte)(Grid.LightCount[c]>0?255:0));
                map[c]=v;
                if(own)held[j*wide+i]=v;
            }
            cells.Apply(false,false);
            return cells;
        }
    }

    internal static class ArkGleam
    {
        static class Id
        {
            internal static readonly int World=Shader.PropertyToID("_WorldSizeInfo"),
                Solids=Shader.PropertyToID("_SolidDigAmountTex"),
                Lit=Shader.PropertyToID("_PropertyWorldLight"),
                Normal=Shader.PropertyToID("_NormalTex_ST"),
                Frequency=Shader.PropertyToID("_Frequency"),
                Shine=Shader.PropertyToID("_ShineColour"),
                Eye=Shader.PropertyToID("_WorldCameraPos"),
                Drift=Shader.PropertyToID("_ShineParams2");
        }
        static MaterialPropertyBlock block;

        // The shaders multiply a world x by 1/width to find their cell. Scaling
        // that factor about one column is a shift of the lookup near it. Four
        // columns at a time keep the error below a twentieth of a cell.
        internal static Vector4 Lookup(float x,float shift,float w,float h)
        {
            float k=x>shift+1?(x-shift)/x:1;
            return new Vector4(w/k,h,k/w,1/h);
        }
        // Tiling of the shine map: xy per world unit (over 6.5), zw per unit of
        // camera travel. Use the camera term to take the ship's travel out.
        const float Weave=.15384616f;
        internal static Vector4 Weft(Vector4 st,float ship,float eye)
        {
            if(Mathf.Abs(eye)<1)return st;
            float turns=ship*st.x*Weave;
            turns-=Mathf.Floor(turns);
            st.z-=turns/eye;
            return st;
        }
        // Tiles aboard are extra parts of each chunk mesh, one per four columns.
        internal static void Draw(Mesh mesh,Vector3 at,Material material,int layer,int chunk)
        {
            var hull=ArkScenery.Hull;
            if(mesh==null||mesh.subMeshCount<2)return;
            if(block==null)block=new MaterialPropertyBlock();
            block.Clear();
            bool own=hull!=null&&hull.Own;
            float shift=hull!=null?hull.Shift:0;
            if(hull!=null)
            {
                if(own)block.SetTexture(Id.Solids,hull.Cells());
                var camera=Game.MainCamera;
                if(camera!=null&&material.HasProperty("_NormalTex"))
                {
                    var scale=material.GetTextureScale("_NormalTex");
                    var offset=material.GetTextureOffset("_NormalTex");
                    float eye=camera.transform.position.x+
                        Shader.GetGlobalVector(Id.Eye).w*Shader.GetGlobalVector(Id.Drift).x;
                    block.SetVector(Id.Normal,Weft(new Vector4(scale.x,scale.y,offset.x,offset.y),hull.KeelX+shift,eye));
                    // The light direction also depends on the place on screen.
                    // Fix it, at the average strength of the original.
                    if(material.HasProperty("_Frequency")&&material.HasProperty("_ShineColour"))
                    {
                        var c=material.GetColor("_ShineColour");
                        block.SetFloat(Id.Frequency,0);
                        block.SetColor(Id.Shine,new Color(c.r,c.g,c.b,c.a*.45f));
                    }
                }
            }
            for(int part=1;part<mesh.subMeshCount;part++)
            {
                if(mesh.GetIndexCount(part)==0)continue;
                if(own)block.SetVector(Id.World,Lookup(chunk*16+(part-1)*Columns+Columns/2f,shift,Grid.WidthInCells,Grid.HeightInCells));
                Graphics.DrawMesh(mesh,at,Quaternion.identity,material,layer,null,part,block);
            }
        }

        // ---- building the parts
        internal static bool Bound;
        internal const int Columns=4;
        static readonly List<byte> aboard=new List<byte>();
        static readonly List<int>[] parts=NewParts();
        static List<int>[] NewParts()
        {
            var made=new List<int>[1+16/Columns];
            for(int i=0;i<made.Length;i++)made[i]=new List<int>();
            return made;
        }
        internal static void Mark(int from,int to,int x)
        {
            if(!Bound)return;
            while(aboard.Count<from)aboard.Add(0);
            while(aboard.Count<to)aboard.Add((byte)(1+x%16/Columns));
        }
        internal static void Split(Mesh mesh,List<int> triangles,int part)
        {
            if(aboard.Count==0){mesh.SetTriangles(triangles,part);return;}
            foreach(var list in parts)list.Clear();
            for(int i=0;i+2<triangles.Count;i+=3)
            {
                int v=triangles[i];
                var list=parts[v<aboard.Count?aboard[v]:0];
                list.Add(v);list.Add(triangles[i+1]);list.Add(triangles[i+2]);
            }
            aboard.Clear();
            mesh.subMeshCount=parts.Length;
            for(int i=0;i<parts.Length;i++)mesh.SetTriangles(parts[i],i);
        }

        // ---- seams: which ornament a cell gets
        static bool sewn;
        static Vector2 stitch;
        internal static void Place(int x,int y,Vector2 scale)
        {
            var hull=ArkScenery.Hull;
            sewn=hull!=null&&hull.Aboard(x,y)&&scale.x!=0&&scale.y!=0;
            stitch=scale;
        }
        // Back to whole numbers first: subtracting scaled floats would let a
        // seam near a threshold flip now and then.
        internal static float Noise(float x,float y)
        {
            if(!sewn)return PerlinSimplexNoise.noise(x,y);
            var hull=ArkScenery.Hull;
            return PerlinSimplexNoise.noise(
                (Mathf.RoundToInt(x/stitch.x)-hull.KeelX)*stitch.x,
                (Mathf.RoundToInt(y/stitch.y)-hull.KeelY)*stitch.y);
        }

        // ---- lamps
        internal static Vector3 Lamp(Transform at)
        {
            var p=at.GetPosition();
            var art=ArkScenery.Moving;
            if(art!=null&&On(art,p))p.x+=art.Shift;
            return p;
        }
        static bool On(ArkScenery art,Vector3 p)
        {
            int c=Grid.PosToCell(p);
            if(!Grid.IsValidCell(c))return false;
            var xy=Grid.CellToXY(c);
            return art.Aboard(xy.x,xy.y);
        }
        internal static MaterialPropertyBlock Beam(Light2D light)
        {
            var b=light.materialPropertyBlock;
            var hull=ArkScenery.Hull;
            if(hull==null||b==null)return b;
            var p=light.transform.GetPosition();
            bool own=hull.Own&&On(hull,p);
            Texture map=own?hull.Cells():PropertyTextures.instance.GetTexture(PropertyTextures.Property.WorldLight);
            if(map!=null)b.SetTexture(Id.Lit,map);
            b.SetVector(Id.World,Lookup(p.x,own?hull.Shift:0,Grid.WidthInCells,Grid.HeightInCells));
            return b;
        }

        internal static IEnumerable<CodeInstruction> Swap(IEnumerable<CodeInstruction> code,string what,
            System.Predicate<CodeInstruction> old,MethodInfo now)
        {
            int n=0;
            foreach(var i in code)
            {
                if(old(i)){i.opcode=OpCodes.Call;i.operand=now;n++;}
                yield return i;
            }
            if(n!=1)Debug.LogWarning("[ONI_ARK] "+what+" hooks "+n);
        }
        internal static MethodInfo Own(string name)=>AccessTools.Method(typeof(ArkGleam),name);
    }

    [HarmonyPatch]
    static class ArkTileParts
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(ArkTileMesh.Info("RenderInfo"),"Rebuild");
            yield return AccessTools.Method(ArkTileMesh.Info("DecorRenderInfo"),"Rebuild");
        }
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code)
        {
            var set=AccessTools.Method(typeof(Mesh),"SetTriangles",new[]{typeof(List<int>),typeof(int)});
            ArkGleam.Bound=true;
            return ArkGleam.Swap(code,"tile mesh",i=>i.Calls(set),ArkGleam.Own("Split"));
        }
    }
    [HarmonyPatch]
    static class ArkTileDraw
    {
        static MethodBase TargetMethod()=>AccessTools.Method(ArkTileMesh.Info("RenderInfo"),"Render");
        static void Postfix(int __0,int __1,Mesh[,] ___meshChunks,Material ___material,Vector3 ___rootPosition,int ___renderLayer)=>
            ArkGleam.Draw(___meshChunks[__0,__1],___rootPosition,___material,___renderLayer,__0);
    }
    [HarmonyPatch]
    static class ArkSeamDraw
    {
        static MethodBase TargetMethod()=>AccessTools.Method(ArkTileMesh.Info("DecorRenderInfo"),"Render");
        static void Postfix(int __0,int __1,Vector3 __2,int __3,Mesh[,] ___meshChunks,Material ___material)=>
            ArkGleam.Draw(___meshChunks[__0,__1],__2,___material,__3,__0);
    }
    [HarmonyPatch]
    static class ArkSeamChoice
    {
        static MethodBase TargetMethod()=>AccessTools.Method(ArkTileMesh.Info("DecorRenderInfo"),"AddDecor");
        static void Prefix(int __0,int __1,Vector2 ___simplex_scale)=>ArkGleam.Place(__0,__1,___simplex_scale);
        internal static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code)
        {
            var noise=AccessTools.Method(typeof(PerlinSimplexNoise),"noise",new[]{typeof(float),typeof(float)});
            return ArkGleam.Swap(code,"seam",i=>i.Calls(noise),ArkGleam.Own("Noise"));
        }
    }
    [HarmonyPatch(typeof(LightBuffer),"LateUpdate")]
    static class ArkLamps
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code)
        {
            var at=AccessTools.Method(typeof(TransformExtensions),nameof(TransformExtensions.GetPosition));
            var beam=AccessTools.Field(typeof(Light2D),"materialPropertyBlock");
            return ArkGleam.Swap(ArkGleam.Swap(code,"lamp position",i=>i.Calls(at),ArkGleam.Own("Lamp")),
                "lamp shadow",i=>i.LoadsField(beam),ArkGleam.Own("Beam"));
        }
    }
}
