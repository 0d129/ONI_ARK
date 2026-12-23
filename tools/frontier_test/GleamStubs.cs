// Only what ArkGleam.cs touches. The shader arithmetic is repeated in Program.cs.
using System.Reflection;
using System.Reflection.Emit;
using UnityEngine;
namespace HarmonyLib{
public class CodeInstruction{public OpCode opcode;public object operand;public bool Calls(MethodInfo m)=>false;public bool LoadsField(FieldInfo f,bool byAddress=false)=>false;}
}
namespace UnityEngine{
public record struct Color(float r,float g,float b,float a);
public record struct Vector4(float x,float y,float z,float w);
public static class Mathf{
 public static float Abs(float v)=>System.Math.Abs(v);public static float Floor(float v)=>(float)System.Math.Floor(v);
 public static float Clamp01(float v)=>System.Math.Clamp(v,0,1);public static int RoundToInt(float v)=>(int)System.Math.Round(v);
}
public enum TextureFormat{RGBA32}
public enum FilterMode{Bilinear}
public enum TextureWrapMode{Clamp}
public class Texture:Object{public string name;public FilterMode filterMode;public TextureWrapMode wrapMode;}
public class Texture2D(int w,int h,TextureFormat f,bool mips):Texture{
 public Color32[] data=new Color32[w*h];public int uploads;
 public T[] GetRawTextureData<T>()=>(T[])(object)data;
 public void Apply(bool a,bool b)=>uploads++;
}
public class MaterialPropertyBlock{
 public Dictionary<int,object> values=new();
 public void Clear()=>values.Clear();
 public void SetTexture(int k,Texture v)=>values[k]=v;public void SetVector(int k,Vector4 v)=>values[k]=v;
 public void SetFloat(int k,float v)=>values[k]=v;public void SetColor(int k,Color v)=>values[k]=v;
}
public class Camera{public Transform transform=new(){position=new(150,170,0)};}
public static class Graphics{
 public static List<(Mesh mesh,int part,Dictionary<int,object> with)> drawn=new();
 public static void DrawMesh(Mesh m,Vector3 at,Quaternion q,Material mat,int layer,object camera,int part,MaterialPropertyBlock b)=>
  drawn.Add((m,part,new(b.values)));
}
}
public static class TransformExtensions{public static Vector3 GetPosition(Transform t)=>t.position;}
public class LightBuffer{public void LateUpdate(){}}
public class PropertyTextures{
 public enum Property{WorldLight}
 public static PropertyTextures instance=new();
 public Texture native=new();public Texture GetTexture(Property p)=>native;
}
public static class PerlinSimplexNoise{public static float noise(float x,float y)=>(float)System.Math.Sin(x*12.9898+y*78.233);}
public static partial class Grid{public static float[] Damage=new float[N];public static int[] LightCount=new int[N];}
public static partial class Grid{public static int PosToCell(Vector3 p)=>XYToCell((int)Math.Floor(p.x),(int)Math.Floor(p.y));}
