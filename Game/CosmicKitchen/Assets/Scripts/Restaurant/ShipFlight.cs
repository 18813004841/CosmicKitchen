using System;
#if ORBIT_DESKTOP
using System.Drawing;
using System.Drawing.Drawing2D;
#else
using UnityEngine;
#endif

namespace CosmicKitchen
{
    public sealed partial class RestaurantMainScene
    {
        const float HullScale=MiniRoom.HullScale, SkyPeriod=1200, FirstDeckSky=715;
        float flightSeconds, skyTop;
        bool framingShip;
        float ShipX(float x)=>framingShip?360+(x-360)*HullScale:x;
        float ShipWidth(float w)=>framingShip?w*HullScale:w;
        void Fly(float dt)=>flightSeconds=(flightSeconds+dt)%120;
        float Drift=>flightSeconds*(SkyPeriod/120);
        float Hover=>5*(float)Math.Sin(flightSeconds*Math.PI/4);

        void BeginShip(float y,float ground,float crown)
        {
            skyTop=FirstDeckSky-ground+Hover;
            DrawSpace();
            framingShip=true;
#if ORBIT_DESKTOP
            hullState=canvas.Save();
            canvas.TranslateTransform(360*(1-HullScale),0);
            canvas.ScaleTransform(HullScale,1);
            Region("ShipCrown",-15,y,750,crown+2,0,0,1,1);
#else
            RestaurantFloor.Fit(roof,360,y,750,crown+2);
#endif
        }
        // Draw above the scrolling hull so hidden floors cannot peek out over the HUD.
        void OverviewTop()
        {
            if(topInset<=0)return;
#if ORBIT_DESKTOP
            PaintSpace(0,-topInset,720,topInset,1,skyTop-topInset);
#else
            var uv=new Rect(Drift/SkyPeriod,1-skyTop/SkyPeriod,720/SkyPeriod,topInset/SkyPeriod);
            ui.Picture(Texture("FlightSky"),uv,0,-topInset,720,topInset,clipToSafeArea:false);
#endif
        }
        void EndShip(float y,float keel)
        {
            // Keep both jets attached to the scaled nozzle lips.
            float sy=(keel+2)/164;
            for(int i=0;i<2;i++){
                int frame=((int)(flightSeconds*32)+i*13)%32;
                float cx=i==0?139:611,top=y-2+68*sy;
#if ORBIT_DESKTOP
                Region("ShipJets",cx-90,top,180,102*sy,(frame%8)/8f,(frame/8)/4f,1f/8,1f/4);
#else
                engines[i].sprite=exhaust[frame];
                RestaurantFloor.Fit(engines[i],cx,top,180,102*sy);
#endif
            }
#if ORBIT_DESKTOP
            Region("ShipKeel",-15,y-2,750,keel+2,0,0,1,1);
            canvas.Restore(hullState);
#else
            RestaurantFloor.Fit(keelArt,360,y-2,750,keel+2);
#endif
            framingShip=false;
        }
        void HullEdge(int floor,float y,float h)
        {
#if ORBIT_DESKTOP
            Region("ShipRails",-15,y,750,h,0,0,1,1);
#else
            if(!rails[floor-1])rails[floor-1]=HullSprite("ShipRails",floors[floor-1].transform,100);
            rails[floor-1].enabled=true;
            RestaurantFloor.Fit(rails[floor-1],360,0,750,h);
#endif
        }

        // All decks look through transparent glass at one world-space sky.
        // Keep the same latitude when switching between the ship and a room.
        void DetailSky(RoomFrame frame)
        {
            float row=DeckHeight(bottom-150);
            float wall=focus==1?MiniRoom.StoolDeck(row)*MiniRoom.Bar:row*.86f;
            float latitude=FirstDeckSky+Hover+roomStyle.DeckGlassY(wall,focus==1)-row*(.185f+focus-1);
            skyTop=latitude-DetailGlassY(frame,focus==1);
            DrawSpace();
        }

        void DrawSpace()
        {
#if ORBIT_DESKTOP
            PaintSpace(0,0,720,height,1,skyTop);
#else
            sky.transform.localPosition=new Vector3(0,0,0);
            sky.transform.localScale=new Vector3(7.2f,height*.01f,1);
            SkyUV(0,0,0);SkyUV(1,720,0);SkyUV(2,720,height);SkyUV(3,0,height);
            skyMesh.uv=skyUV;
#endif
        }

#if ORBIT_DESKTOP
        GraphicsState hullState;
        TextureBrush spaceBrush;
        void PaintSpace(float x,float y,float w,float h,float scale,float top)
        {
            var texture=Picture("FlightSky");
            if(spaceBrush==null)spaceBrush=new TextureBrush(texture,WrapMode.Tile);
            spaceBrush.ResetTransform();
            spaceBrush.TranslateTransform(x-Drift*scale,y-top*scale);
            spaceBrush.ScaleTransform(scale*SkyPeriod/texture.Width,scale*SkyPeriod/texture.Height);
            canvas.FillRectangle(spaceBrush,x,y,w,h);
        }
#else
        MeshRenderer sky;
        Mesh skyMesh;
        readonly Vector2[] skyUV=new Vector2[4];
        void SkyUV(int index,float x,float y)
            =>skyUV[index]=new Vector2((Drift+x)/SkyPeriod,1-(skyTop+y)/SkyPeriod);

        readonly SpriteRenderer[] rails=new SpriteRenderer[10];
        SpriteRenderer keelArt;
        readonly SpriteRenderer[] engines=new SpriteRenderer[2];
        readonly Sprite[] exhaust=new Sprite[32];
        Material skyMaterial;
        SpriteRenderer HullSprite(string asset,Transform parent,int order)
        {
            var sr=new GameObject(asset).AddComponent<SpriteRenderer>();
            sr.transform.SetParent(parent,false);
            sr.sortingOrder=order;
            sr.sprite=DishSprite(asset);
            return sr;
        }
        void InitSky()
        {
            var skyTexture=Texture("FlightSky");
            skyTexture.wrapMode=TextureWrapMode.Repeat;
            skyMaterial=new Material(roof.sharedMaterial){mainTexture=skyTexture};
            var space=new GameObject("Space",typeof(MeshFilter),typeof(MeshRenderer));
            space.transform.SetParent(restaurant.parent,false);
            sky=space.GetComponent<MeshRenderer>();
            sky.sortingOrder=-2000;
            sky.sharedMaterial=skyMaterial;
            skyMesh=new Mesh{name="Space"};
            skyMesh.MarkDynamic();
            skyMesh.vertices=new[]{Vector3.zero,Vector3.right,new Vector3(1,-1,0),Vector3.down};
            skyMesh.colors32=new Color32[]{Color.white,Color.white,Color.white,Color.white};
            skyMesh.triangles=new[]{0,1,2,0,2,3};
            space.GetComponent<MeshFilter>().sharedMesh=skyMesh;
        }
        void InitHull()
        {
            roof.sprite=DishSprite("ShipCrown");
            roof.sortingOrder=102;
            keelArt=HullSprite("ShipKeel",restaurant,102);
            var jets=Texture("ShipJets");
            float w=jets.width/8f,h=jets.height/4f;
            for(int i=0;i<exhaust.Length;i++){
                var tile=new Rect(i%8*w,(3-i/8)*h,w,h);
                exhaust[i]=Sprite.Create(jets,tile,Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
            }
            for(int i=0;i<2;i++)engines[i]=HullSprite("ShipJets",restaurant,101);
        }
        void ResetFlightView()
        {
            bool overview=focus==0;
            restaurant.localScale=new Vector3(overview?HullScale:1,1,1);
            restaurant.localPosition=new Vector3(overview?3.6f*(1-HullScale):0,0,0);
            roof.enabled=keelArt.enabled=overview;
            foreach(var engine in engines)engine.enabled=overview;
            foreach(var side in rails)if(side)side.enabled=false;
        }
#endif
    }
}
