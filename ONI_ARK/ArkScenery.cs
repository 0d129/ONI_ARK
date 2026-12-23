using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace ONI_ARK
{
    // Own the shared textures for one colony. Mounts own their own renderers.
    internal sealed partial class ArkScenery
    {
        readonly List<UnityEngine.Object> resources=new List<UnityEngine.Object>();
        GameObject land,ship;
        int world;
        bool classic;
        internal bool Visible=>ClusterManager.Instance!=null&&ClusterManager.Instance.activeWorldId==world;
        const int Pixels=128;
        readonly Dictionary<(int,int),Sprite> fittings=new Dictionary<(int,int),Sprite>();

        internal Sprite Image(int x,int y)=>fittings.TryGetValue((x,y),out var sprite)?sprite:null;

        void ReadFittings(ArkPlan layout)
        {
            // These are coincident cuts through one registered drawing. Never
            // crop transparent margins or normalize an individual sprite's bounds.
            var tex=Read("fittings").texture;
            if(tex.width!=54*Pixels||tex.height!=31*Pixels)throw new InvalidDataException("Fitting sheet");
            Sprite Cut(Fitting f)
            {
                var rect=new Rect((27+f.X)*Pixels,(1+f.Y)*Pixels,f.W*Pixels,f.H*Pixels);
                var s=Sprite.Create(tex,rect,Vector2.zero,Pixels,0,SpriteMeshType.FullRect);
                resources.Add(s);return s;
            }
            foreach(var a in Fitting.All)fittings.Add((a.X,a.Y),Cut(a));
            // Only the permanent pressure frame owns trim. No plating is
            // rendered over doors, furnished cells or player-editable decks.
            foreach(var f in Fitting.Trim(layout))
                Exterior(Part(ship,Cut(f),f.X,f.Y,Grid.SceneLayer.TileFront,"pressure frame"),ExteriorLayer.Trim);
            InitDrive(tex);
            InitBalloon(tex);
        }
        Sprite Read(string name)
        {
#if ARK_ONLINE
            using(var input=WorkshopLoader.Data(0,name+".png"))
#else
            using(var input=typeof(ArkScenery).Assembly.GetManifestResourceStream("ONI_ARK.scenery."+name+".png"))
#endif
            using(var bytes=new MemoryStream())
            {
                input.CopyTo(bytes);
                var tex=new Texture2D(2,2,TextureFormat.RGBA32,true);
                resources.Add(tex);
                if(!ImageConversion.LoadImage(tex,bytes.ToArray(),false))throw new InvalidDataException(name);
                tex.wrapMode=TextureWrapMode.Clamp;
                var sprite=Sprite.Create(tex,new Rect(0,0,tex.width,tex.height),new Vector2(0,0),name=="cabins"?100:40,0,SpriteMeshType.FullRect);
                resources.Add(sprite);
                return sprite;
            }
        }
        SpriteRenderer Part(GameObject parent,Sprite sprite,float x,float y,Grid.SceneLayer layer,string name,float offset=0,float yScale=1)
        {
            var obj=new GameObject("Ark "+name);
            obj.transform.SetParent(parent.transform,false);
            obj.transform.localPosition=new Vector3(x,y,Grid.GetLayerZ(layer)+offset);
            obj.transform.localScale=new Vector3(1,yScale,1);
            var view=obj.AddComponent<SpriteRenderer>();
            view.sprite=sprite;
            return view;
        }
        static Vector3 Origin(int c)
        {
            var v=Grid.CellToPosLBC(c,Grid.SceneLayer.Background);
            return new Vector3(v.x,v.y,0);
        }
        internal void Init(int id,int first,int width,int roof,ArkPlan layout)
        {
            world=id;classic=layout.Classic;
            land=new GameObject("Ark desert");ship=new GameObject("Ark details");
            land.SetActive(false);ship.SetActive(false);
            land.transform.position=Origin(first);
            var sky=Read("desert");var clouds=Read("clouds");
            for(int x=0;x<width;x+=96)
            {
                Part(land,sky,x,0,Grid.SceneLayer.Backwall,"desert",.08f,roof/32f);
                Part(land,clouds,x,roof-2,Grid.SceneLayer.BuildingBack,"clouds");
                Wisp(clouds,x,roof);
            }
            cloudLine=roof-1;
            if(!classic)
            {
                Part(ship,Read("cabins"),-27,0,Grid.SceneLayer.Backwall,"wall finish",-.05f);
                ReadFittings(layout);
                // Create all meshes at full authored dimensions before changing residency.
                foreach(var obj in resources)if(obj is Texture2D tex)ArkTextures.Register("landship",tex,-.6f);
                ArkTextures.Sync();
            }
        }
        internal Transform Deck=>ship.transform;
        internal void Paint(int c)
        {
            ship.transform.position=Origin(c);
            if(classic)return;
            PaintBalloon(c);
            foreach(var a in Fitting.All)
            {
                var go=Grid.Objects[Grid.OffsetCell(c,a.X,a.Y),(int)a.Layer];
                if(go!=null)go.GetComponent<ArkMount>()?.Bind(this,a.X,a.Y);
            }
        }
        internal void Show(bool built)
        {
            UpdateDrive();
            bool visible=ClusterManager.Instance!=null&&ClusterManager.Instance.activeWorldId==world;
            if(land.activeSelf!=visible)land.SetActive(visible);
            bool show=visible&&built&&!classic;
            if(ship.activeSelf!=show)ship.SetActive(show);
            if(visible)UpdateSky();
        }
        internal void Dispose()
        {
            ClearVisuals();Unberth();
            if(ship!=null)UnityEngine.Object.Destroy(ship);
            if(land!=null)UnityEngine.Object.Destroy(land);
            foreach(var obj in resources)if(obj is Texture2D tex)ArkTextures.Forget(tex);
            for(int i=resources.Count-1;i>=0;i--)UnityEngine.Object.Destroy(resources[i]);
            resources.Clear();
        }
    }
}
