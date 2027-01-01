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
        float viewportHeight;
        float BottomInset { get; set; }

        void SetupView()
        {
            mainCamera.backgroundColor=Ink;
            SetupShapes();
            if (loadingAtlas) { art[FestivalAtlas] = loadingAtlas; loadingAtlas = null; }
            groundFloor.Setup(Texture("Suite0DayKitchen"), Texture("CabinStools"));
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
            CloseFriends();
            HideAwardRanks();
#if CK_PACKED_ART
            foreach(var texture in art.Values) if(texture) Destroy(texture);
#endif
            StopFeedback();
            if(recruitRoom) Destroy(recruitRoom);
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
            if(!art.TryGetValue(name,out var tex))art[name]=tex=LoadArt(name);
            return tex;
        }
        public static Texture2D LoadArt(string name)
        {
#if CK_PACKED_ART
            var data=Resources.Load<TextAsset>(name+".png");
#if CK_WX_PACKS
            if(!data) data=DeferredArt(name);
#endif
            if(!data) throw new InvalidOperationException("Missing packed texture "+name);
            bool portraitArt=SpringFestival && (name==GuestAtlas || name==DukePortrait || name==CoupletAtlas ||
                name==StaffAtlasA || name==StaffAtlasB || name==SpringCardsA || name==SpringCardsB || name==RecruitCardBack);
            var texture=new Texture2D(2,2,TextureFormat.RGBA32,portraitArt) { name=name };
            if(portraitArt) texture.filterMode=FilterMode.Trilinear;
            try
            {
                if(!texture.LoadImage(data.bytes,true))
                    throw new InvalidOperationException("Invalid packed texture "+name);
                texture.wrapMode=name=="FlightSky" || name=="PaperFold" ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                return texture;
            }
            finally {
#if CK_WX_PACKS && UNITY_EDITOR
                if(!UnityEditor.AssetDatabase.GetAssetPath(data).StartsWith("Assets/CKDeferred/"))
#endif
                Resources.UnloadAsset(data);
            }
#else
            return Resources.Load<Texture2D>(name);
#endif
        }
        void Box(float x,float y,float w,float h,Color c,float radius=0)
        {
            if(w>0&&h>0)ui.Box(x,y,w,h,c,radius,round);
        }
        void Text(float x,float y,float w,float h,string value,int size,Color c,bool start=false)
            =>ui.Label(x,y,w,h,value,size,c,start,font);
        bool Holding(float x,float y,float w,float h)=>pressed&&!dragged&&new Rect(x,y,w,h).Contains(down);
        // The safe root's origin is below the notch and may be inset horizontally.
        Rect ScreenBounds => new Rect(-left/scale,-topInset,Screen.width/scale,viewportHeight/scale);
        void DrawScrim(Color color) => ui.Backdrop(Texture2D.whiteTexture,ScreenBounds,color);

        void HitBox(float x,float y,float w,float h,Action action)
        {
            if (Unlocking || friendsOpen) return;
            ui.Hit(x,y,w,h,()=>{
                if(dragged || Unlocking)return;
                int before=soundSequence;
                action();
                if(before==soundSequence)PlayCue(Cue.ButtonTap);
            });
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
            UpdateStationAudio();
            if(paused||scale<=0||game==null)return;
            // World y=0 is the safe top. Clear and draw the pixels above it too.
            float worldHeight=height+BottomInset;
            mainCamera.pixelRect=new Rect(left,0,720*scale,viewportHeight);
            mainCamera.orthographicSize=(worldHeight+topInset)*.005f;
            mainCamera.transform.position=new Vector3(3.6f,(topInset-worldHeight)*.005f,-10);
            safeRoot.anchoredPosition=new Vector2(left,BottomInset*scale);
            safeRoot.localScale=new Vector3(scale,scale,1);
            safeRoot.sizeDelta=new Vector2(720,height);
            float fullHeight=worldHeight+BarLayout.FooterHeight;
            groundFloor.Layout(fullHeight,-topInset);
            DetailSky(new RoomFrame(fullHeight,-topInset));
#if CK_WX_PACKS && !UNITY_EDITOR
            // A UI click or a shift ending can change the page after Update.
            if(PreparingView()) { DrawPackWait(); ui.Finish(); return; }
#endif
            if(lobbyObjects && lobbyObjects.activeSelf!=(service==null))lobbyObjects.SetActive(service==null);
            if(service==null) PlaceLobbyProps();
#if CK_PACKED_ART && !UNITY_EDITOR
            UpdateHonorShelf();
#endif
            DrawDayGame();
            if(friendsOpen)DrawFriends();
            if (Unlocking && !servicePaused) DrawUnlock();
            if(loadError)Text(0,0,720,40,"读档失败，本次进度不会保存，请重启小游戏",22,Pink);
            else if(saveError)Text(0,0,720,40,"存档失败，请检查可用空间",22,Pink);
            ui.Finish();
        }
    }
}
