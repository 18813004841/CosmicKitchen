#if !ORBIT_DESKTOP
using UnityEngine;
using System.Collections.Generic;
#endif
namespace CosmicKitchen
{
    public sealed partial class RestaurantMainScene
    {
        // Art variants never enter the save file. The same floor id and unlock
        // select either lighting pass without touching a running order.
        readonly struct Suite
        {
            public readonly string kitchen,dining,mini,furniture;
            public readonly float liftU,liftV;
            public readonly bool highBack;
            readonly int index;
            public string door=>"CabinLift";
            public float DoorW=>MiniRoom.LiftU;
            public float DoorH=>MiniRoom.LiftV;
            public float DoorV(bool open)=>liftV+(open?MiniRoom.LiftV:0);
            // The wall sheets share a sill and centre. The ice kitchen has a
            // slightly taller gap between the bottom of its pane and worktop.
            public float DeckGlassY(float wall,bool bar)=>bar?wall*.5f-20:wall-134;
            public float GlassOffset(bool bar)=>bar?(index==3?404:393):161;
            public Suite(int id,bool night)
            {
                index=id;
                string prefix="Suite"+id+(night?"Night":"Day");
                kitchen=prefix+"Kitchen";
                dining=prefix+"Dining";
                mini=prefix+"Mini";
                furniture="Suite"+id+"Furniture";
                liftU=id*MiniRoom.LiftU;
                liftV=night?.5f:0;
                highBack=id==3||id==4;
            }
        }
        static readonly Suite[] suites=CreateSuites();
        static Suite[] CreateSuites()
        {
            int count=Diner.Styles.Length;
            var result=new Suite[2*count];
            for(int i=0;i<result.Length;i++)result[i]=new Suite(i%count,i>=count);
            return result;
        }
        int Look(int id)=>id+(night?Diner.Styles.Length:0);
        Suite roomStyle;
        bool ShowingPhotoWall=>focus==2&&VisitedStops>0;
        // The detail floor starts at y=0, but its wall starts below the HUD.
        float DetailGlassY(RoomFrame frame,bool kitchen)
            =>WallStart+frame.wall-(roomStyle.GlassOffset(kitchen)-frame.trimBelow)/frame.sw;

        // Each souvenir keeps its own angle when the deck, lighting or save changes.
        static readonly sbyte[] printAngles={
            -12,8,15,-6,4,-15,-9,13,6,-4,11,-14,-7,3,16,
            -10,7,12,-5,-16,9,-8,5,14,-13,6,-3,-11,15,-6
        };
        static readonly float[] printStagger={-.02f,.06f,.075f,-.09f,-.03f,.07f,-.07f,.07f,.04f,-.04f};
        // The album includes gifts. The window records only stops reached in play.
        void PhotoWall(RoomFrame frame,bool detail,float floorTop=0)
        {
            int count=VisitedStops;
#if !ORBIT_DESKTOP
            for(int i=count;i<wallPrints.Count;i++)wallPrints[i].gameObject.SetActive(false);
#endif
            if(count==0)return;
            // Two loose groups leave the moving sky visible down the middle.
            float scale=detail?System.Math.Min(1.25f,1/frame.sw):MiniRoom.HullScale*600/720;
            // Keep y floor-local for both renderers. In overview the floor transform
            // already supplies floorTop, so only the desktop canvas needs to add it.
            float centerY=detail?DetailGlassY(frame,false):roomStyle.DeckGlassY(frame.wall,false)-7;
            // Keep the outer corners inside the narrowest rounded frame.
            const float span=.9f;
            int half=(count+1)/2;
            int columns=half==1?1:half<=4?2:half<=6?3:half<=12?4:5;
            int lines=(half+columns-1)/columns;
            float pitch=System.Math.Min(150,200f/columns)*scale;
            float step=System.Math.Min(108,150f/lines)*scale;
            float size=System.Math.Min(pitch*.74f,step*.9f)*.97f;
#if !ORBIT_DESKTOP
            if(!wallGallery)
            {
                wallGallery=new GameObject("WindowPhotos").transform;
                wallGallery.SetParent(currentFloor.detailWall.transform.parent,false);
            }
            wallGallery.localScale=new Vector3(detail?1:1/MiniRoom.HullScale,1,1);
#endif
            for(int i=0;i<count;i++)
            {
                int side=i%2,slot=i/2,row=slot/columns;
                int items=System.Math.Min(columns,(count+1-side)/2-row*columns);
                float tilt=printAngles[i%printAngles.Length];
                float dx=((i*17+row*5)%13-6)*.011f;
                float dy=((i*7+row*9)%17-8)*.012f;
                if(lines==3)dy+=printStagger[i%printStagger.Length];
                float x=(detail?360:300*MiniRoom.HullScale)+span*((side==0?-136:136)*scale+(slot%columns-(items-1)*.5f+dx)*pitch);
                float y=centerY+(row-(lines-1)*.5f+dy)*step*.94f;
                float w=size*(1+(i*11%7-3)*.014f);
                var tape=i%3==0?Gold:i%3==1?Mint:Pink;
#if ORBIT_DESKTOP
                var state=canvas.Save();
                if(!detail)canvas.ScaleTransform(1/MiniRoom.HullScale,1);
                canvas.TranslateTransform(x,floorTop+y);
                canvas.RotateTransform(tilt);
                Box(-w*.5f,-w*.37f,w,w*.76f,Cream);
                Image(PhotoKey(i,true),0,-w*.33f,w*.92f,w*.92f*2/3);
                Box(-w*.13f,-w*.405f,w*.26f,w*.075f,tape);
                canvas.Restore(state);
#else
                if(i==wallPrints.Count)wallPrints.Add(CreateWallPrint(i,tape));
                var print=wallPrints[i];
                if(!print.gameObject.activeSelf)print.gameObject.SetActive(true);
                print.localPosition=new Vector3(x,-y,0)*.01f;
                print.localRotation=Quaternion.Euler(0,0,-tilt);
                print.localScale=Vector3.one*(w/100);
#endif
                if(detail&&game.Open>=2&&page==0)
                {
                    int index=i;
                    float hitW=System.Math.Min(pitch*span,w*1.28f),hitH=System.Math.Min(step*.94f,w*1.15f);
                    HitBox(x-hitW/2,y-hitH/2,hitW,hitH,()=>{OpenAlbum();SelectPhoto(index);});
                }
            }
        }
#if !ORBIT_DESKTOP
        // Keep prints in the room's world layer, behind the seats and diners.
        Transform wallGallery;
        readonly List<Transform> wallPrints=new List<Transform>();
        Transform CreateWallPrint(int index,Color tape)
        {
            var root=new GameObject("TravelPrint"+index).transform;
            root.SetParent(wallGallery,false);
            void Part(string name,Sprite art,Color tint,int order,float y,float w,float h)
            {
                var sr=new GameObject(name).AddComponent<SpriteRenderer>();
                sr.transform.SetParent(root,false);
                sr.sortingOrder=currentFloor.detailWall.sortingOrder+order;
                sr.sprite=art;
                sr.color=tint;
                RestaurantFloor.Fit(sr,0,y,w,h);
            }
            Part("Paper",white,Cream,2,-37,100,76);
            Part("Photo",DishSprite(PhotoKey(index,true)),Color.white,3,-33,92,92f*2/3);
            Part("Tape",white,tape,4,-40.5f,26,7.5f);
            return root;
        }
#endif
        bool shoppingStyles;
        int styleFloor, selectedStyle;
#if !ORBIT_DESKTOP
        readonly Dictionary<int,Sprite[]> roomArt=new Dictionary<int,Sprite[]>();
        public Sprite[] RoomSprites(int id,bool kitchen)
        {
            int key=2*id+(kitchen?0:1);
            if(roomArt.TryGetValue(key,out var set))return set;
            var style=suites[id];
            Sprite Slice(string file,float u,float v,float w,float h)
            {
                var t=Texture(file);
                var r=new Rect(u*t.width,Mathf.Max(0,1-v-h)*t.height,w*t.width,h*t.height);
                return Sprite.Create(t,r,Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
            }
            const float a=BarLayout.WallUV,b=BarLayout.TrimUV;
            var mote=Slice(style.furniture,240/720f,26/540f,140/720f,140/540f);
            Sprite Door(bool open)=>Slice(style.door,style.liftU,style.DoorV(open),style.DoorW,style.DoorH);
            var closed=Door(false);
            var open=Door(true);
            return roomArt[key]=kitchen?new[]{
                Slice(style.kitchen,0,0,1,a),Slice(style.kitchen,0,a,1,b-a),Slice(style.kitchen,0,b,1,1-b),
                Slice("CabinStools",style.liftU,style.liftV,.2f,.5f),
                Slice(style.mini,5/6f,1/3f,1/6f,1/3f),Slice(style.mini,0,486/1080f,5/6f,234/1080f),closed,open,mote
            }:new[]{
                Slice(style.dining,0,0,1,1),Slice(style.furniture,.625f,65/540f,.25f,274/540f),
                Slice(style.furniture,.025f,.38f,.505f,.46f),Slice(style.mini,5/6f,0,1/6f,1/3f),
                Slice(style.furniture,20/720f,472/540f,320/720f,48/540f),
                Slice(style.dining,0,RoomFrame.HallUV,1,1-RoomFrame.HallUV),
                Slice(style.mini,0,1/3f,5/6f,126/1080f),closed,open,mote
            };
        }
#endif
        void DrawStool(Suite style,float x,float hip,float sx,float sy)
            =>Region("CabinStools",x-110*sx,hip-110*sy,220*sx,330*sy,style.liftU,style.liftV,.2f,.5f);
        public bool HasBackrest(int id)=>suites[id].highBack;
        bool night;
        const float WallStart=149;
        const int MoteCount=13;
#if !ORBIT_DESKTOP
        readonly SpriteRenderer[] motes=new SpriteRenderer[MoteCount];
#endif
        // Stay behind the furniture and actors. Integer cycle counts keep the
        // trajectories seamless when the shared two-minute flight clock wraps.
        void RoomAmbience(int floor)
        {
            int id=floor==0?0:game.floorStyles[floor-1];
#if !ORBIT_DESKTOP
            if(id==0)
            {
                if(motes[0] && motes[0].enabled)
                    foreach(var sr in motes)sr.enabled=false;
                return;
            }
            var art=RoomSprites(Look(id),floor==1);
            if(!motes[0])
            {
                var root=new GameObject("RoomAmbience").transform;
                root.SetParent(restaurant,false);
                for(int i=0;i<MoteCount;i++)
                {
                    var sr=new GameObject("Spark").AddComponent<SpriteRenderer>();
                    sr.transform.SetParent(root,false);
                    sr.sortingOrder=-910;
                    motes[i]=sr;
                }
            }
#else
            if(id==0)return;
#endif
            float start=floor==1?CounterY*.49f:height*.342f;
            float end=floor==1?CounterY*.98f:height*.9f;
            for(int i=0;i<MoteCount;i++)
            {
                if(economyMode && i>=5){
#if !ORBIT_DESKTOP
                    motes[i].enabled=false;
#endif
                    continue;
                }
                float t=(flightSeconds*((id==4?22:10)+i%5)/120f+i*.618034f)%1;
                float phase=t*6.2831853f;
                float swell=(float)System.Math.Sin(phase*.5f);
                float x=52+(i*137)%616+(float)System.Math.Sin(phase*2+i)*25;
                float y=start+(end-start)*(id==2?1-t:id==4?(i*.275f)%1:t);
                float size=(id==1?34:id==2?47:id==3?25:36)*(.72f+i%3*.17f)*swell;
                float w=size*(id==1?.66f+.31f*(float)System.Math.Cos(phase*3+i):1);
#if ORBIT_DESKTOP
                if(w>1)Region(roomStyle.furniture,x-w*.5f,y-size*.5f,w,size,240/720f,26/540f,140/720f,140/540f);
#else
                var sr=motes[i];
                sr.sprite=art[art.Length-1];
                sr.enabled=true;
                RestaurantFloor.Fit(sr,x,y-size*.5f,w,size);
                float spin=id==1?80*(float)System.Math.Sin(phase+i):id==3?t*120:0;
                sr.transform.localRotation=Quaternion.Euler(0,0,spin);
#endif
            }
        }

        void Furniture(Suite style,float x,float y,float w,float h,bool table)
        {
            if(table)Region(style.furniture,x,y,w,h,.025f,.38f,.505f,.46f);
            else Region(style.furniture,x,y,w,h,.625f,65/540f,.25f,274/540f);
        }

        void SelectRoom(int floor)
        {
            styleFloor=floor;
            selectedStyle=game.floorStyles[floor-1];
        }
        void ShopTabs(float y)
        {
            Button(50,y+23,148,58,"食材",shoppingStyles?Paper:Mint,()=>shoppingStyles=false,24);
            Button(212,y+23,148,58,"皮肤",shoppingStyles?Gold:Paper,()=>{
                shoppingStyles=true;
                SelectRoom(focus>0?focus:1);
            },24);
        }
        void PreviewStyle(float y,Suite style)
        {
            const float x=60,w=276,h=460;
            Box(x-5,y-5,w+10,h+10,Ink,8);
            const float previewScale=w/720;
            // Preview the same play area cropped between navigation and the footer.
            float fullHeight=h/previewScale+WallStart+112;
            var frame=new RoomFrame(styleFloor==1,true,fullHeight,WallStart);
            float wall=frame.wall*previewScale;
#if ORBIT_DESKTOP
            PaintSpace(x,y,w,wall,previewScale,400);
#else
            ui.Picture(Texture("FlightSky"),new Rect(Drift/SkyPeriod,1-(400+frame.wall)/SkyPeriod,
                720/SkyPeriod,frame.wall/SkyPeriod),x,y,w,wall);
#endif
            Region(styleFloor==1?style.kitchen:style.dining,x,y,w,wall,frame.u,frame.v,frame.sw,frame.sh);
            if(styleFloor==1)
            {
                var layout=new BarLayout(fullHeight,false);
                float edge=layout.Edge*previewScale,scale=layout.scale*previewScale;
                Region(style.kitchen,x,y+wall,w,edge+1,0,BarLayout.WallUV,1,BarLayout.TrimUV-BarLayout.WallUV);
                Region(style.kitchen,x,y+wall+edge,w,h-wall-edge,0,BarLayout.TrimUV,1,1-BarLayout.TrimUV);
                for(int i=0;i<3;i++)
                    DrawStool(style,x+layout.X(i)*previewScale,y+(layout.Hip-WallStart)*previewScale,scale,scale);
                return;
            }
            Region(style.dining,x,y+wall,w,h-wall,0,RoomFrame.HallUV,1,1-RoomFrame.HallUV);
            for(int i=0;i<4;i++)
            {
                float cx=x+74+(i%2)*128,cy=y+213+(i/2)*138;
                Furniture(style,cx-43,cy-63,86,99,false);
                Furniture(style,cx-52,cy-39,104,83,true);
            }
        }
        void StylesPanel(float y)
        {
            int current=game.floorStyles[styleFloor-1];
            var style=Diner.Styles[selectedStyle];
            bool equipped=selectedStyle==current, owned=game.ownedStyles[selectedStyle];
            Button(56,y+132,79,59,"‹",Mint,styleFloor>1?()=>SelectRoom(styleFloor-1):(System.Action)null,34);
            Text(138,y+127,444,70,styleFloor+"F  ·  "+(styleFloor==1?"厨房":"餐厅")+"   ·   "+style.name,26,Ink);
            Button(585,y+132,79,59,"›",Mint,styleFloor<game.Floors?()=>SelectRoom(styleFloor+1):(System.Action)null,34);
            PreviewStyle(y+227,suites[Look(selectedStyle)]);
            for(int i=0;i<Diner.Styles.Length;i++)
            {
                int id=i;
                var choice=Diner.Styles[i];
                float top=y+222+96*i;
                bool active=i==selectedStyle;
                Box(359,top,306,86,active?Ink:Line,19);
                Box(362,top+3,300,80,active?Mint:CardFace,16);
                Furniture(suites[Look(i)],371,top+16,60,69,false);
                Text(442,top+6,209,40,choice.name,23,Ink,true);
                string tag=i==current?"使用中":game.ownedStyles[i]?"已拥有":choice.price.ToString("N0")+" 金币";
                Text(442,top+44,208,34,tag+"   +"+choice.prosperity,18,Slate,true);
                HitBox(359,top,306,86,()=>selectedStyle=id);
            }
            Card(55,y+714,610,78);
            int projected=game.Prosperity-Diner.Styles[current].prosperity+style.prosperity;
            Text(66,y+724,280,56,"本层繁荣度  +"+style.prosperity,22,Sea);
            Text(348,y+724,301,56,"全店  "+game.Prosperity+" → "+projected,23,Ink);
            string title=equipped?"正在使用":owned?"免费换装":game.coins<style.price?
                $"还差 {style.price-game.coins:N0} 金币":$"{style.price:N0} 金币  购买并使用";
            Button(79,y+819,562,74,title,Gold,equipped||(!owned&&game.coins<style.price)?(System.Action)null:()=>{
                if(game.EquipStyle(styleFloor,selectedStyle))Save();
            },25);
            float arrivals=Diner.Traffic(projected);
            string limit=arrivals>=.13f?"已达客流上限":arrivals>game.KitchenCapacity()?"厨房产能偏低":"一次购买，全楼通用";
            Text(38,y+911,644,49,$"预计每分钟 {game.ArrivalRate*60:F1} → {arrivals*60:F1} 人  ·  {limit}",19,Slate);
        }
    }
}
