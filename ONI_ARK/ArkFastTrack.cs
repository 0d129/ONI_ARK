using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace ONI_ARK
{
    // Fast Track is optional. Retry on the first ship if Db initialized before
    // the other mod loaded. Never load assemblies or touch the user's settings.
    [HarmonyPatch]
    internal static class ArkFastTrack
    {
        const string Root="PeterHan.FastTrack.";
        const BindingFlags Instance=BindingFlags.Public|BindingFlags.NonPublic|
            BindingFlags.Instance|BindingFlags.DeclaredOnly;
        const BindingFlags Static=BindingFlags.Public|BindingFlags.Static|BindingFlags.DeclaredOnly;
        static bool found,tiles,seenTile,seenConduit;
        static FieldInfo chunks,dirty;
        static readonly HashSet<object> drawn=new HashSet<object>();
        static System.Action finish;
        static PropertyInfo updater;
        static long timeout;

        static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(Db),nameof(Db.Initialize));
            yield return AccessTools.DeclaredMethod(typeof(Landship),"OnSpawn");
        }
        static void Postfix()
        {
            if(found)return;
            foreach(var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                if(assembly.IsDynamic||assembly.GetName().Name!="FastTrack")continue;
                found=true;
                try{BindConduits(assembly);}
                catch(Exception e){Debug.LogWarning("[ONI_ARK] Fast Track conduit API unavailable: "+e);}
                try{BindTiles(assembly);}
                catch(Exception e){DisableTiles(e);}
                return;
            }
        }

        static void BindConduits(Assembly assembly)
        {
            var type=assembly.GetType(Root+"ConduitPatches.BackgroundConduitUpdater",true);
            var method=type.GetMethod("FinishUpdateAll",Static,null,Type.EmptyTypes,null);
            updater=type.GetProperty("Instance",Static);
            if(method?.ReturnType!=typeof(void)||updater?.PropertyType!=type||!updater.CanRead)
                throw new MissingMethodException(type.FullName,"FinishUpdateAll / Instance");
            var limit=assembly.GetType(Root+"FastTrackMod",true).GetField("MAX_TIMEOUT",Static);
            if(limit==null||!limit.IsLiteral||!(limit.GetRawConstantValue() is int ms)||ms<=0)
                throw new MissingFieldException("FastTrackMod.MAX_TIMEOUT");
            timeout=ms*Stopwatch.Frequency/1000;
            finish=(System.Action)method.CreateDelegate(typeof(System.Action));
        }

        // With ConduitOpts on, Global.LateUpdate can have started a network
        // rebuild before this ship's LateUpdate. Drain it before reading the
        // grids. FinishUpdateAll is idempotent and delivers the native events.
        internal static void SyncConduits()
        {
            if(updater==null||!updater.CanRead||updater.GetValue(null)==null)return;
            // A live updater with a changed wait API must never race a shift.
            if(finish==null)throw new InvalidOperationException("Fast Track background conduits active without a compatible synchronization API");
            long start=Stopwatch.GetTimestamp();
            finish();
            // Fast Track reports its wait timeout by warning and returning.
            // Abort this step before any mutation if that limit was reached.
            if(Stopwatch.GetTimestamp()-start>=timeout)
                throw new TimeoutException("Fast Track conduit synchronization exceeded the wait limit");
            if(!seenConduit)
            {
                seenConduit=true;
                Debug.Log("[ONI_ARK] Fast Track threaded conduit synchronization active");
            }
        }

        static MethodInfo Method(Type type,string name,params Type[] parameters)
        {
            var method=type.GetMethod(name,Instance,null,parameters,null);
            if(method?.ReturnType!=typeof(void))throw new MissingMethodException(type.FullName,name);
            return method;
        }

        static void BindTiles(Assembly assembly)
        {
            var renderer=assembly.GetType(Root+"VisualPatches.TileMeshRenderer",true);
            var layer=assembly.GetType(renderer.FullName+"+LayerRenderInfo",true);
            var chunk=assembly.GetType(Root+"VisualPatches.MeshChunk",true);
            chunks=layer.GetField("renderChunks",Instance);
            dirty=chunk.GetField("dirty",Instance);
            if(!chunk.IsClass||chunks?.FieldType!=chunk.MakeArrayType(2)||dirty?.FieldType!=typeof(bool)||
               dirty.IsInitOnly||!Equals(renderer.GetField("CHUNK_SIZE",Static)?.GetRawConstantValue(),16))
                throw new MissingFieldException("Unexpected Fast Track mesh chunk layout");
            var rebuild=Method(layer,"Rebuild",renderer,typeof(int),typeof(int));
            var tile=Method(layer,"GenerateVertices",typeof(int),typeof(int),typeof(Color));
            var decor=Method(layer,"GenerateDecorVertices",typeof(int),typeof(int),typeof(Color));
            var harmony=new Harmony("ONI_ARK.FastTrack.Tiles");
            var begin=new HarmonyMethod(typeof(ArkFastTrack),nameof(BeginCell));
            var end=new HarmonyMethod(typeof(ArkFastTrack),nameof(EndCell));
            harmony.Patch(rebuild,prefix:new HarmonyMethod(typeof(ArkFastTrack),nameof(BeginChunk)));
            harmony.Patch(tile,prefix:begin,postfix:end);
            harmony.Patch(decor,prefix:begin,postfix:end);
            tiles=true;
            // Its seams are chosen the same way as the game's.
            if(renderer.GetField("SIMPLEX_SCALE",Static|BindingFlags.NonPublic)?.GetValue(null) is Vector2 scale)
            {
                seam=scale;
                harmony.Patch(decor,prefix:new HarmonyMethod(typeof(ArkFastTrack),nameof(BeginSeam)),
                    transpiler:new HarmonyMethod(typeof(ArkSeamChoice),nameof(ArkSeamChoice.Transpiler)));
            }
            Debug.Log("[ONI_ARK] Fast Track tile hooks installed for "+assembly.GetName().Version);
        }
        static Vector2 seam;
        static void BeginSeam(int __0,int __1)=>ArkGleam.Place(__0,__1,seam);
        static void DisableTiles(Exception e)
        {
            tiles=false;
            drawn.Clear();
            Debug.LogWarning("[ONI_ARK] Fast Track tile interpolation unavailable: "+e);
        }
        static void BeginChunk(object __instance,int __1,int __2)
        {
            var art=ArkScenery.Moving;
            if(!tiles||art==null||!art.Intersects(__1,__2))return;
            try
            {
                object chunk=((Array)chunks.GetValue(__instance)).GetValue(__1,__2);
                if(chunk!=null&&drawn.Add(chunk))dirty.SetValue(chunk,true);
            }
            catch(Exception e){DisableTiles(e);}
        }

        // Fast Track builds faces and decorative variants in a shared list.
        // A cell may append nothing; never assume a fixed number of vertices.
        static void BeginCell(int __0,int __1,out int __state)
        {
            var art=ArkScenery.Moving;
            __state=tiles&&art!=null&&art.Contains(__0,__1)?MeshUtil.vertices.Count:-1;
        }
        static void EndCell(int __state)
        {
            var art=ArkScenery.Moving;
            if(__state<0||!tiles||art==null||__state>=MeshUtil.vertices.Count)return;
            ArkTileMesh.Slide(MeshUtil.vertices,__state,art.Shift);
            if(!seenTile)
            {
                seenTile=true;
                Debug.Log("[ONI_ARK] Fast Track moving tile vertices active");
            }
        }

        // Mirror ArkScenery.Invalidate, including the final unshifted frame.
        // Invalidate may run during scene cleanup and must never block a move.
        internal static void Invalidate()
        {
            if(drawn.Count==0)return;
            try
            {
                foreach(var chunk in drawn)dirty.SetValue(chunk,true);
                drawn.Clear();
            }
            catch(Exception e){DisableTiles(e);}
        }
    }
}
