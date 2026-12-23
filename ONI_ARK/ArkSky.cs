using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace ONI_ARK
{
    // Everything that moves in the open air: the cloud bank in front of tiles
    // built inside it, rockets breaking through, and the tethered balloon.
    // Clocked by simulation time, so a paused game holds still.
    internal sealed partial class ArkScenery
    {
        struct Puff
        {
            internal SpriteRenderer View;
            internal Vector3 From;
            internal float Vx,Vy,Size,Life;
            internal double Born;
        }
        const int MostPuffs=80;
        Material veil;
        float cloudLine;
        readonly List<Transform> wisps=new List<Transform>();
        readonly List<Puff> puffs=new List<Puff>();
        readonly Dictionary<RocketModule,float> altitudes=new Dictionary<RocketModule,float>();
        double nextPuff;

        // Block tiles are drawn after the world sprites whatever their depth.
        // Only a later queue can lay mist over a tile built between the clouds.
        void Veil(SpriteRenderer view)
        {
            if(veil==null)
            {
                var source=view.sharedMaterial;
                veil=source!=null?new Material(source):new Material(Shader.Find("Sprites/Default"));
                veil.name="Ark cloud veil";
                veil.renderQueue=RenderQueues.BlockTiles+1;
                resources.Add(veil);
            }
            view.sharedMaterial=veil;
            view.sortingOrder=0;
        }
        void Wisp(Sprite clouds,int x,int roof)
        {
            var view=Part(land,clouds,x,roof-1.75f,Grid.SceneLayer.FXFront,"cloud veil",0,.85f);
            // Mirrored, so its shapes do not coincide with the bank behind.
            view.flipX=true;
            view.color=new Color(1,1,1,.5f);
            Veil(view);
            wisps.Add(view.transform);
        }
        void Emit(float x,float y,float vx,float vy)
        {
            SpriteRenderer view=null;int slot=-1;
            for(int i=0;i<puffs.Count&&slot<0;i++)if(!puffs[i].View.enabled)slot=i;
            if(slot>=0)view=puffs[slot].View;
            else
            {
                if(puffs.Count>=MostPuffs)return;
                view=Part(land,haze,0,0,Grid.SceneLayer.FXFront,"cloud puff");
                Veil(view);
                slot=puffs.Count;puffs.Add(default);
            }
            view.enabled=true;
            puffs[slot]=new Puff{View=view,Born=Now,From=new Vector3(x,y,Grid.GetLayerZ(Grid.SceneLayer.FXFront)-.02f),
                Vx=vx,Vy=vy,Size=Range(1.4f,3.1f),Life=Range(1.6f,3.4f)};
        }
        void UpdateSky()
        {
            double now=Now;
            float drift=.55f*(float)Math.Sin(now*.09);
            for(int i=0;i<wisps.Count;i++)
            {
                var p=wisps[i].localPosition;
                wisps[i].localPosition=new Vector3(i*96+drift,p.y,p.z);
            }
            SwayBalloon(now);
            if(haze==null)return;
            Pierce(now);
            for(int i=0;i<puffs.Count;i++)
            {
                var p=puffs[i];
                if(!p.View.enabled)continue;
                float t=(float)((now-p.Born)/p.Life);
                if(t<0||t>=1){p.View.enabled=false;continue;}
                float gone=p.Life*t*(1-.45f*t);
                p.View.transform.localPosition=p.From+new Vector3(p.Vx*gone,p.Vy*gone,0);
                float size=p.Size*(.6f+1.5f*t);
                p.View.transform.localScale=new Vector3(size*1.3f,size,1);
                p.View.color=new Color(.95f,.97f,1f,.85f*Mathf.Min(1,t*9)*(1-t)*(1-t));
            }
        }
        // The hull of a rocket pushes the mist aside for as long as any of its
        // modules is in the bank, then the exhaust stirs it a moment longer.
        void Pierce(double now)
        {
            if(ArkRockets.Modules.Count==0)return;
            ArkRockets.Modules.RemoveWhere(m=>m==null);
            bool due=now>=nextPuff;
            if(due)nextPuff=now+.09;
            foreach(var module in ArkRockets.Modules)
            {
                var anim=module.GetComponent<KBatchedAnimController>();
                var building=module.GetComponent<Building>();
                if(anim==null||building==null)continue;
                var at=anim.PositionIncludingOffset-land.transform.position;
                bool known=altitudes.TryGetValue(module,out float before);
                altitudes[module]=at.y;
                float climb=at.y-before;
                if(!known||Math.Abs(climb)<.0005f||!due)continue;
                int c=Grid.PosToCell(module.gameObject);
                if(!Grid.IsValidCell(c)||Grid.WorldIdx[c]!=world)continue;
                float tail=climb>0?5:1;
                if(at.y+building.Def.HeightInCells<cloudLine-.5f||at.y-tail>cloudLine+1.5f)continue;
                float half=building.Def.WidthInCells*.5f;
                foreach(int side in new[]{-1,1})
                    Emit(at.x+side*Range(half*.5f,half+.5f),cloudLine+Range(-.4f,1.3f),
                        side*Range(.5f,1.9f),Math.Sign(climb)*Range(.2f,1.3f));
            }
        }

        // The tether is anchored in the winch, 1.5 cells across and .35 up. The
        // atlas is cut above the winch housing, which stays bolted to the deck.
        const int WinchTop=82,Anchor=45;
        Transform balloon;
        float lean;
        double swayed;
        void InitBalloon(Texture2D atlas)
        {
            var f=Array.Find(Fitting.All,a=>a.Id=="ArkBalloon");
            float x=(27+f.X)*Pixels,y=(1+f.Y)*Pixels,w=f.W*Pixels,h=f.H*Pixels;
            var winch=Sprite.Create(atlas,new Rect(x,y,w,WinchTop),Vector2.zero,Pixels,0,SpriteMeshType.FullRect);
            var bag=Sprite.Create(atlas,new Rect(x,y+WinchTop,w,h-WinchTop),
                new Vector2(.5f,(Anchor-WinchTop)/(h-WinchTop)),Pixels,0,SpriteMeshType.FullRect);
            resources.Add(winch);resources.Add(bag);
            fittings[(f.X,f.Y)]=winch;
            var view=Part(ship,bag,f.X+f.W*.5f,f.Y+Anchor/(float)Pixels,Grid.SceneLayer.GasFront,"balloon");
            Exterior(view,ExteriorLayer.Mount);
            balloon=view.transform;
        }
        void PaintBalloon(int c)
        {
            if(balloon==null)return;
            var f=Array.Find(Fitting.All,a=>a.Id=="ArkBalloon");
            var go=Grid.Objects[Grid.OffsetCell(c,f.X,f.Y),(int)f.Layer];
            balloon.gameObject.SetActive(go!=null&&go.GetComponent<ArkMount>()!=null);
        }
        // Two slow swings that never line up. Degrees, positive to port.
        internal static float Sway(double t)=>(float)(4.2*Math.Sin(t*.55)+1.7*Math.Sin(t*1.27+.9));
        void SwayBalloon(double now)
        {
            if(balloon==null)return;
            // Trails behind the ship under way, and eases back when it stops.
            float step=Mathf.Clamp01((float)(now-swayed)*.8f);swayed=now;
            lean+=(sign*3.5f-lean)*step;
            balloon.localRotation=Quaternion.Euler(0,0,Sway(now)+lean);
        }
    }

    internal static class ArkRockets
    {
        internal static readonly HashSet<RocketModule> Modules=new HashSet<RocketModule>();
    }
    // Shared base of the modules of both the base game and Spaced Out.
    [HarmonyPatch(typeof(RocketModule),"OnSpawn")]
    internal static class ArkRocketWatch
    {
        static void Postfix(RocketModule __instance)=>ArkRockets.Modules.Add(__instance);
    }
}
