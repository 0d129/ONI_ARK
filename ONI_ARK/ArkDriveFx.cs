using System;
using System.Collections.Generic;
using UnityEngine;

namespace ONI_ARK
{
    // Drive effects are clocked by simulation time. A blocked step emits nothing.
    internal sealed partial class ArkScenery
    {
        readonly List<(Transform rotor,float ratio)> rotors=new List<(Transform,float)>();
        readonly List<(SpriteRenderer sprite,Vector3 origin,float vx,float vy,float size,bool smoke)> clouds=
            new List<(SpriteRenderer,Vector3,float,float,float,bool)>();
        readonly System.Random rng=new System.Random(541);
        Sprite haze;
        double started=-100;
        float lastAngle=float.NaN;
        int sign;
        internal static double Now=>GameClock.Instance==null?0:GameClock.Instance.GetTimeAsDouble();
        float Range(float a,float b)=>a+(b-a)*(float)rng.NextDouble();

        Sprite Disc(Texture2D atlas,int cx,int cy,int radius)
        {
            int size=2*radius;
            var sprite=Sprite.Create(atlas,new Rect(cx-radius,atlas.height-cy-radius,size,size),
                new Vector2(.5f,.5f),1,0,SpriteMeshType.FullRect);
            var verts=new Vector2[33];var tris=new ushort[96];
            verts[0]=new Vector2(radius,radius);
            for(int i=0;i<32;i++)
            {
                double angle=i*Math.PI/16;
                verts[i+1]=new Vector2(radius*(1+(float)Math.Cos(angle)),radius*(1+(float)Math.Sin(angle)));
                tris[i*3]=0;tris[i*3+1]=(ushort)(1+(i+1)%32);tris[i*3+2]=(ushort)(i+1);
            }
            sprite.OverrideGeometry(verts,tris);resources.Add(sprite);return sprite;
        }
        void Rotor(Sprite disc,float x,float y,float radius,float ratio)
        {
            var hub=new GameObject("Ark drive rotor");
            hub.transform.SetParent(ship.transform,false);
            hub.transform.localPosition=new Vector3(x,y,0);
            float s=radius/disc.bounds.extents.x;
            hub.transform.localScale=new Vector3(s,s,1);
            var view=hub.AddComponent<SpriteRenderer>();
            view.sprite=disc;
            Exterior(view,ExteriorLayer.Rotor);
            rotors.Add((hub.transform,ratio));
        }
        void InitDrive(Texture2D atlas)
        {
            // Register each rotating part against the centre of the
            // original hub. At rest its pixels match the underlying housing.
            void Wheel(float x,float y,float radius,float ratio)
            {
                int cx=Mathf.RoundToInt((x+27)*Pixels),cy=Mathf.RoundToInt((30-y)*Pixels);
                int r=Mathf.RoundToInt(radius*Pixels);
                Rotor(Disc(atlas,cx,cy,r),cx/(float)Pixels-27,30-cy/(float)Pixels,r/(float)Pixels,ratio);
            }
            foreach(var a in Fitting.All)if(a.Track)
            {
                Wheel(a.X+.64f,-.48f,.205f,1);
                Wheel(a.X+4.34f,-.48f,.205f,1);
            }
            Wheel(10.24f,1.58f,.72f,.24f);
            Wheel(13.42f,1.58f,1.22f,-.19f);
            // The gear shaft cover stays fixed while the exposed teeth turn.
            var guard=Sprite.Create(atlas,new Rect(36*Pixels,2.14f*Pixels,6*Pixels,.48f*Pixels),
                Vector2.zero,Pixels,0,SpriteMeshType.FullRect);
            resources.Add(guard);
            Exterior(Part(ship,guard,9,1.14f,Grid.SceneLayer.GasFront,"shaft cover"),ExteriorLayer.Cover);
            // One shared soft noise kernel for all dust and exhaust particles.
            var texture=new Texture2D(64,64,TextureFormat.RGBA32,true);
            resources.Add(texture);
            for(int y=0;y<64;y++)for(int x=0;x<64;x++)
            {
                float u=(x-31.5f)/32,v=(y-31.5f)/32;
                float falloff=Mathf.Clamp01(1-u*u-v*v);
                float density=.46f+.54f*Mathf.PerlinNoise(x/10f,y/10f);
                texture.SetPixel(x,y,new Color(1,1,1,falloff*falloff*density));
            }
            texture.Apply(true,false);
            haze=Sprite.Create(texture,new Rect(0,0,64,64),new Vector2(.5f,.5f),64);
            resources.Add(haze);
        }
        void Burst(int index,float x,float y,bool smoke)
        {
            SpriteRenderer renderer;
            if(index==clouds.Count)
            {
                var emitter=new GameObject("Ark wake");
                emitter.transform.SetParent(land.transform,false);
                renderer=emitter.AddComponent<SpriteRenderer>();renderer.sprite=haze;
                Exterior(renderer,ExteriorLayer.Haze);
                clouds.Add(default);
            }
            else renderer=clouds[index].sprite;
            var origin=ship.transform.position-land.transform.position+
                new Vector3(x,y,renderer.transform.localPosition.z);
            renderer.enabled=true;
            renderer.transform.localRotation=Quaternion.Euler(0,0,Range(-25,25));
            clouds[index]=(renderer,origin,-sign*Range(.8f,2.6f),Range(.75f,2.1f),Range(.7f,1.7f),smoke);
        }
        internal void Drive(int direction)
        {
            if(classic||haze==null)return;
            sign=direction;started=Now;
            int i=0;
            foreach(var a in Fitting.All)if(a.Track)
            {
                for(int j=0;j<7;j++)
                    Burst(i++,a.X+Range(.3f,4.7f),-.92f+Range(0,.16f),false);
            }
            for(int j=0;j<7;j++)Burst(i++,-24.35f+Range(-.32f,.32f),20.3f+Range(0,.4f),true);
            for(int j=0;j<5;j++)Burst(i++,19+Range(-.5f,.5f),20.85f,true);
            UpdateDrive();
        }
        void UpdateDrive()
        {
            if(sign==0)return;
            float t=Mathf.Clamp01((float)(Now-started)/1.75f);
            float travelled=t*(2-t);
            foreach(var p in clouds)
            {
                if(t>=1){p.sprite.enabled=false;continue;}
                float height=p.smoke?t*p.vy*1.7f:travelled*p.vy*.74f;
                p.sprite.transform.localPosition=p.origin+new Vector3(travelled*p.vx,height,0);
                float size=p.size*(.5f+t*1.85f);
                p.sprite.transform.localScale=new Vector3(size*(p.smoke?1:1.55f),size,1);
                float opacity=Mathf.Min(1,t*12+.18f)*(1-t)*(1-t);
                p.sprite.color=p.smoke?new Color(.28f,.24f,.23f,opacity*.7f):new Color(.93f,.69f,.41f,opacity);
            }
            if(t>=1)sign=0;
        }
    }
}
