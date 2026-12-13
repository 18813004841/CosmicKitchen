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
        const float HullScale=.92f, SkyPeriod=1440;
        float flightSeconds, skyTop;
        bool framingShip;
        float ShipX(float x)=>framingShip?360+(x-360)*HullScale:x;
        float ShipWidth(float w)=>framingShip?w*HullScale:w;
        void Fly(float dt)=>flightSeconds=(flightSeconds+dt)%120;
        float Drift=>flightSeconds*12;
        float Hover=>5*(float)Math.Sin(flightSeconds*Math.PI/4);

        void BeginShip(float y,float ground,float crown)
        {
            skyTop=739-ground+Hover;
            Sky(0,0,0,720,height,0,0,Drift,skyTop,1,1);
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
            Sky(0,0,-topInset,720,topInset,0,0,Drift,skyTop-topInset,1,1);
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

        // The window aperture is measured in the original wall painting. Only
        // its interior samples the panorama. Frames and furniture stay put.
        void Porthole(int floor,float top,float h,bool detail)
        {
            bool galley=floor==1;
            float left=galley?51:22,right=galley?663:698;
            float upper=galley?149:178,lower=galley?345:350;
            float radius=galley?97:61;
            float sx,sy,x,y;
            if(detail)
            {
                sx=1;
                sy=galley?(CounterY+1+topInset)*941/(942*720f):(h+topInset)/1080;
                x=left;y=upper*sy-topInset;
            }
            else
            {
                var piece=galley?MiniRoom.Kitchen[1]:MiniRoom.Dining[1];
                float sourceHeight=galley?720*1672f/941:1080;
                sx=piece.w/720;
                sy=(piece.h*h+1)/(sourceHeight*piece.sh);
                x=piece.x+left*sx;
                y=top+piece.y*h+(upper-sourceHeight*piece.v)*sy;
            }
            float w=(right-left)*sx,span=(lower-upper)*sy;
            float zoom=galley?2.4f:1.4f;
            float u=detail?305-w/(2*zoom):ShipX(x);
            // Level one's window is the origin. The upper windows sit higher
            // in the same sky even after scrolling the whole ship off screen.
            float v=detail?739+Hover-(floor-1)*360+(galley?0:84)-span/(2*zoom):skyTop+y;
            Sky(floor,x,y,w,span,radius*sx,radius*sy,u+Drift,v,detail?1/zoom:HullScale,detail?1/zoom:1);
        }

#if ORBIT_DESKTOP
        GraphicsState hullState;
        TextureBrush spaceBrush;
        void Sky(int id,float x,float y,float w,float h,float rx,float ry,float u,float v,float sx,float sy)
        {
            var state=canvas.Save();
            var texture=Picture("FlightSky");
            if(spaceBrush==null)spaceBrush=new TextureBrush(texture,WrapMode.Tile);
            var brush=spaceBrush;
            brush.ResetTransform();
            using(var shape=new GraphicsPath())
            {
                if(rx<=0)shape.AddRectangle(new RectangleF(x,y,w,h));
                else
                {
                    shape.AddArc(x,y,2*rx,2*ry,180,90);
                    shape.AddArc(x+w-2*rx,y,2*rx,2*ry,270,90);
                    shape.AddArc(x+w-2*rx,y+h-2*ry,2*rx,2*ry,0,90);
                    shape.AddArc(x,y+h-2*ry,2*rx,2*ry,90,90);
                    shape.CloseFigure();
                }
                brush.TranslateTransform(x-u/sx,y-v/sy);
                brush.ScaleTransform(SkyPeriod/texture.Width/sx,SkyPeriod/texture.Height/sy);
                canvas.FillPath(brush,shape);
            }
            canvas.Restore(state);
        }
#else
        // A fan mesh clips the scrolling texture behind the actors, above the
        // baked glass. Keep one mesh per visible floor and reuse its buffers.
        sealed class Pane
        {
            const int Steps=16, Count=4*(Steps+1);
            public readonly MeshRenderer renderer;
            public readonly Mesh mesh;
            readonly Vector3[] points=new Vector3[Count+1];
            readonly Vector2[] uv=new Vector2[Count+1];
            public Pane(Transform parent,Material skyMaterial,bool exterior)
            {
                var go=new GameObject(exterior?"Space":"Window",typeof(MeshFilter),typeof(MeshRenderer));
                go.transform.SetParent(parent,false);
                renderer=go.GetComponent<MeshRenderer>();
                renderer.sharedMaterial=skyMaterial;
                renderer.sortingOrder=exterior?-2000:-1030;
                mesh=new Mesh{name=go.name};
                mesh.MarkDynamic();
                go.GetComponent<MeshFilter>().sharedMesh=mesh;
                var triangles=new int[Count*3];
                var colors=new Color32[Count+1];
                for(int i=0;i<Count;i++)
                {
                    triangles[i*3+1]=1+i;
                    triangles[i*3+2]=1+(i+1)%Count;
                    colors[i]=Color.white;
                }
                colors[Count]=Color.white;
                mesh.vertices=points;
                mesh.triangles=triangles;
                mesh.colors32=colors;
            }
            public void Project(float x,float y,float w,float h,float rx,float ry,float u,float v,float sx,float sy)
            {
                renderer.enabled=true;
                renderer.transform.localPosition=new Vector3(x,-y,0)*.01f;
                points[0]=new Vector3(w,-h,0)*.005f;
                for(int i=0;i<Count;i++)
                {
                    int corner=i/(Steps+1);
                    float angle=(2+corner+(i%(Steps+1))/(float)Steps)*Mathf.PI*.5f;
                    float cx=corner==0||corner==3?rx:w-rx,cy=corner<2?ry:h-ry;
                    points[i+1]=new Vector3(cx+rx*Mathf.Cos(angle),-cy-ry*Mathf.Sin(angle),0)*.01f;
                }
                for(int i=0;i<points.Length;i++)
                    uv[i]=new Vector2((u+points[i].x*100*sx)/SkyPeriod,1-(v-points[i].y*100*sy)/SkyPeriod);
                mesh.vertices=points;
                mesh.uv=uv;
                mesh.RecalculateBounds();
            }
        }
        readonly Pane[] panes=new Pane[11];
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
        void InitFlight()
        {
            var skyTexture=Texture("FlightSky");
            skyTexture.wrapMode=TextureWrapMode.Repeat;
            skyMaterial=new Material(roof.sharedMaterial){mainTexture=skyTexture};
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
            foreach(var p in panes)if(p!=null)p.renderer.enabled=false;
            foreach(var side in rails)if(side)side.enabled=false;
        }
        void Sky(int id,float x,float y,float w,float h,float rx,float ry,float u,float v,float sx,float sy)
        {
            if(panes[id]==null)panes[id]=new Pane(id==0?restaurant.parent:floors[id-1].transform,skyMaterial,id==0);
            panes[id].Project(x,id==0?y:y-floors[id-1].top,w,h,rx,ry,u,v,sx,sy);
        }
#endif
    }
}
