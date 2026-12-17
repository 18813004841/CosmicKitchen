using System;
using System.Collections.Generic;
using UnityEngine;

namespace CosmicKitchen
{
    public sealed partial class RestaurantMainScene
    {
        public Camera mainCamera;
        public Transform restaurant;
        public RestaurantFloor groundFloor,diningPrefab;
        public SpriteRenderer roof;
        public StaffManager staffManager;
        public ElevatorManager elevatorManager;
        public RectTransform safeRoot;
        public RestaurantPanel[] panels;
        readonly RestaurantFloor[] floors=new RestaurantFloor[10];
        RestaurantFloor currentFloor;
        RestaurantPanel ui;
        Sprite round,white;
        Texture2D mask, orderDivider;
        readonly Dictionary<string,Sprite> dishes=new Dictionary<string,Sprite>();
        CanvasGroup hudGroup;
        SpriteRenderer floorExtension;
        float viewportHeight;
        float BottomInset { get; set; }

        void SetupView()
        {
            mainCamera.backgroundColor=Ink;
            SetupShapes();
            floors[0]=groundFloor;
            staffManager.Initialize(cooks[0]);
            InitSky();
            if(useDayService)
            {
                roof.enabled=false;
                groundFloor.doorOpen.enabled=false;
                for(int i=0;i<panels.Length;i++)panels[i].gameObject.SetActive(i==CookingPage);
                ui=panels[CookingPage];
                return;
            }
            InitHull();
            floorExtension=new GameObject("FloorExtension").AddComponent<SpriteRenderer>();
            floorExtension.transform.SetParent(restaurant,false);
            floorExtension.sortingOrder=34;
            hudGroup=panels[0].GetComponent<CanvasGroup>();
            panels[0].BindNavigation(font,()=>focus=focus==0?1:0,()=>OpenCrew(0),()=>OpenList(2),()=>OpenList(3));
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
            foreach(var s in walkFrames)if(s)Destroy(s);
            foreach(var s in guestRearParts)if(s)Destroy(s);
            foreach(var s in panelFrames)if(s)Destroy(s);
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
        void ShowFloor(int number,float y,float h,bool detail,float start=WallStart)
        {
            currentFloor=floors[number-1];
            currentFloor.SetStyle(Look(game.floorStyles[number-1]),this);
            currentFloor.Layout(y,h,detail,detail?start:0,ShowingPhotoWall);
        }
        void Box(float x,float y,float w,float h,Color c,float radius=0)
        {
            if(w>0&&h>0)ui.Box(ShipX(x),y,ShipWidth(w),h,c,radius,round);
        }
        void Text(float x,float y,float w,float h,string value,int size,Color c,bool start=false)
            =>ui.Label(ShipX(x),y,ShipWidth(w),h,value,size,c,start,font);
        bool Holding(float x,float y,float w,float h)=>pressed&&!dragged&&new Rect(x,y,w,h).Contains(down);
        void HitBox(float x,float y,float w,float h,Action action)
        {
            ui.Hit(ShipX(x),y,ShipWidth(w),h,()=>{if(!dragged){Sound(0);action();}});
        }
        void Image(string name,float x,float y,float w,float h,bool shadow=false)
        {
            var tex=Texture(name);
            if(!tex)return;
            float fit=Mathf.Min(w/tex.width,h/tex.height);
            ui.Picture(tex,new Rect(0,0,1,1),ShipX(x)-tex.width*fit/2,y+(h-tex.height*fit)/2,tex.width*fit,tex.height*fit,shadow);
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
            if(useDayService)
            {
                // Fill the space formerly reserved for the old header and navigation.
                float fullHeight=worldHeight+BarLayout.FooterHeight;
                ShowFloor(1,0,fullHeight,true,-topInset);
                DrawDetailRoom(fullHeight,-topInset);
                RoomAmbience(1);
                if(lobbyObjects.activeSelf!=(service==null))lobbyObjects.SetActive(service==null);
                if(service==null) PlaceLobbyProps();
                staffManager.Finish(game);
                FinishStarStaff();
                DrawDayGame();
                if(saveError)Text(0,0,720,40,"存档失败，请检查可用空间",22,Pink);
                ui.Finish();
                return;
            }
            floorExtension.enabled=BottomInset>0;
            if(floorExtension.enabled)
            {
                floorExtension.sprite=white;
                floorExtension.color=Paper;
                RestaurantFloor.Fit(floorExtension,360,height-1,720,BottomInset+1);
            }
            for(int i=0;i<game.Floors;i++)
            {
                if(!floors[i])
                {
                    floors[i]=Instantiate(diningPrefab,restaurant,false);
                    floors[i].name="Floor_"+(i+1).ToString("00");
                }
                if(focus!=0 && floors[i].gameObject.activeSelf!=(focus==i+1))floors[i].gameObject.SetActive(focus==i+1);
            }
            for(int i=game.Floors;i<floors.Length;i++)if(floors[i] && floors[i].gameObject.activeSelf)floors[i].gameObject.SetActive(false);
            ResetFlightView();
            hudGroup.blocksRaycasts=page==0;
            if(focus!=0)
            {
                ShowFloor(focus,0,height,true);
            }
            // Both kitchen modes share the existing modal canvas, never the hold target.
            int layer=page==TourPage||page==AlbumPage?CookingPage:page;
            if(page!=CookingPage&&holdTarget&&holdTarget.gameObject.activeSelf)holdTarget.gameObject.SetActive(false);
            for(int i=1;i<panels.Length;i++)
                if(panels[i].gameObject.activeSelf!=(layer==i))panels[i].gameObject.SetActive(layer==i);
            ui=panels[0];
            DrawRestaurant();
            elevatorManager.Sync(game.lift,floors,focus!=0);
            staffManager.Finish(game);
            FinishStarStaff();
            if(page>0){ui.Finish();ui=panels[layer];Panel();}
            if(saveError)Text(0,0,720,40,"存档失败，请检查可用空间",22,Pink);
            ui.Finish();
        }
    }
}
