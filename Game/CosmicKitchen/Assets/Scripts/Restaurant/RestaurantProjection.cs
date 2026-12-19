using System;
using System.Collections.Generic;
using UnityEngine;

namespace CosmicKitchen
{
    public sealed partial class RestaurantMainScene
    {
        public Camera mainCamera;
        public Transform restaurant;
        public RestaurantFloor groundFloor;
        public RectTransform safeRoot;
        public RestaurantPanel servicePanel;
        RestaurantPanel ui;
        Sprite round,white;
        Texture2D mask, orderDivider;
        readonly Dictionary<string,Sprite> dishes=new Dictionary<string,Sprite>();
        float viewportHeight;
        float BottomInset { get; set; }

        void SetupView()
        {
            mainCamera.backgroundColor=Ink;
            SetupShapes();
            InitSky();
            ui=servicePanel;
        }
        void SetupShapes()
        {
            mask=new Texture2D(66,66,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
            for(int j=0;j<66;j++)
            for(int i=0;i<66;i++)
            {
                float a=Mathf.Max(0,Mathf.Abs(i-32.5f)-.5f),b=Mathf.Max(0,Mathf.Abs(j-32.5f)-.5f);
                mask.SetPixel(i,j,new Color(1,1,1,Mathf.Clamp01(32.5f-Mathf.Sqrt(a*a+b*b))));
            }
            mask.Apply(false,true);
            round=Sprite.Create(mask,new Rect(0,0,66,66),Vector2.one*.5f,100,0,SpriteMeshType.FullRect,new Vector4(32,32,32,32));
            white=Sprite.Create(mask,new Rect(32,32,2,2),Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
            // Repeat one dash and gap across each row instead of allocating dozens of Image widgets.
            orderDivider=new Texture2D(2,1,TextureFormat.RGBA32,false)
                {wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Point};
            orderDivider.SetPixels(new[]{Hex(0xe1be8a),Color.clear});
            orderDivider.Apply(false,true);
        }
        void OnDestroy()
        {
            StopFeedback();
            foreach(var s in dishes.Values)Destroy(s);
            ReleaseCrewFrames();
            foreach(var set in roomArt.Values)foreach(var sprite in set)Destroy(sprite);
            if(skyMaterial)Destroy(skyMaterial);
            if(skyMesh)Destroy(skyMesh);
            if(sky)Destroy(sky.gameObject);
            if(round)Destroy(round);
            if(white)Destroy(white);
            if(mask)Destroy(mask);
            if(orderDivider)Destroy(orderDivider);
            foreach(var sprite in lobbySprites)if(sprite)Destroy(sprite);
        }
        Texture2D Texture(string name)
        {
            if(!art.TryGetValue(name,out var tex))art[name]=tex=Resources.Load<Texture2D>(name);
            return tex;
        }
        Sprite DishSprite(string name)
        {
            if(name==null)return null;
            if(!dishes.TryGetValue(name,out var sprite))
            {
            var tex=Texture(name);
            dishes[name]=sprite=Sprite.Create(tex,new Rect(0,0,tex.width,tex.height),Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
            }
            return sprite;
        }
        void Box(float x,float y,float w,float h,Color c,float radius=0)
        {
            if(w>0&&h>0)ui.Box(x,y,w,h,c,radius,round);
        }
        void Text(float x,float y,float w,float h,string value,int size,Color c,bool start=false)
            =>ui.Label(x,y,w,h,value,size,c,start,font);
        bool Holding(float x,float y,float w,float h)=>pressed&&!dragged&&new Rect(x,y,w,h).Contains(down);
        void HitBox(float x,float y,float w,float h,Action action)
        {
            ui.Hit(x,y,w,h,()=>{if(!dragged){Sound(0);action();}});
        }
        void Image(string name,float x,float y,float w,float h,bool shadow=false)
        {
            var tex=Texture(name);
            if(!tex)return;
            float fit=Mathf.Min(w/tex.width,h/tex.height);
            ui.Picture(tex,new Rect(0,0,1,1),x-tex.width*fit/2,y+(h-tex.height*fit)/2,tex.width*fit,tex.height*fit,shadow);
        }
        void Region(string name,float x,float y,float w,float h,float u,float v,float sw,float sh)
            =>ui.Picture(Texture(name),new Rect(u,1-v-sh,sw,sh),x,y,w,h);

        void LateUpdate()
        {
            if(characterGallery||paused||scale<=0||game==null)return;
            // World y=0 is the safe top. Clear and draw the pixels above it too.
            float worldHeight=height+BottomInset;
            mainCamera.pixelRect=new Rect(left,0,720*scale,viewportHeight);
            mainCamera.orthographicSize=(worldHeight+topInset)*.005f;
            mainCamera.transform.position=new Vector3(3.6f,(topInset-worldHeight)*.005f,-10);
            safeRoot.anchoredPosition=new Vector2(left,BottomInset*scale);
            safeRoot.localScale=new Vector3(scale,scale,1);
            safeRoot.sizeDelta=new Vector2(720,height);
            float fullHeight=worldHeight+BarLayout.FooterHeight;
            groundFloor.SetStyle(game.floorStyles[0],this);
            groundFloor.Layout(fullHeight,-topInset);
            DrawDetailRoom(fullHeight,-topInset);
            RoomAmbience();
            if(lobbyObjects.activeSelf!=(service==null))lobbyObjects.SetActive(service==null);
            if(service==null) PlaceLobbyProps();
            FinishStarStaff();
            DrawDayGame();
            if(saveError)Text(0,0,720,40,"存档失败，请检查可用空间",22,Pink);
            ui.Finish();
        }
    }
}
