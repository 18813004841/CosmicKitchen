using UnityEngine;
using System.Collections.Generic;
namespace CosmicKitchen
{
    public sealed partial class RestaurantMainScene
    {
        readonly struct Suite
        {
            public readonly string kitchen,furniture;
            public readonly bool highBack;
            readonly int index;
            public float GlassOffset=>index==3?404:393;
            public Suite(int id)
            {
                index=id;
                kitchen="Suite"+id+"DayKitchen";
                furniture="Suite"+id+"Furniture";
                highBack=id==3||id==4;
            }
        }
        static readonly Suite[] suites=CreateSuites();
        static Suite[] CreateSuites()
        {
            int count=Diner.StyleCount;
            var result=new Suite[count];
            for(int i=0;i<result.Length;i++)result[i]=new Suite(i);
            return result;
        }
        Suite roomStyle;
        public bool HasBackrest(int id)=>suites[id].highBack;
        readonly Dictionary<int,Sprite[]> roomArt=new Dictionary<int,Sprite[]>();
        public Sprite[] RoomSprites(int id)
        {
            int key=id;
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
            return roomArt[key]=new[]{
                Slice(style.kitchen,0,0,1,a),Slice(style.kitchen,0,a,1,b-a),Slice(style.kitchen,0,b,1,1-b),
                Slice("CabinStools",id*.2f,0,.2f,.5f),mote
            };
        }
        const int MoteCount=13;
        readonly SpriteRenderer[] motes=new SpriteRenderer[MoteCount];
        // Stay behind the furniture and actors. Integer cycle counts keep the
        // trajectories seamless when the shared two-minute flight clock wraps.
        void RoomAmbience()
        {
            int id=game.floorStyles[0];
            if(id==0)
            {
                if(motes[0] && motes[0].enabled)
                    foreach(var sr in motes)sr.enabled=false;
                return;
            }
            var art=RoomSprites(id);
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
            float start=CounterY*.49f;
            float end=CounterY*.98f;
            for(int i=0;i<MoteCount;i++)
            {
                if(economyMode && i>=5){
                    motes[i].enabled=false;
                    continue;
                }
                float t=(flightSeconds*((id==4?22:10)+i%5)/120f+i*.618034f)%1;
                float phase=t*6.2831853f;
                float swell=(float)System.Math.Sin(phase*.5f);
                float x=52+(i*137)%616+(float)System.Math.Sin(phase*2+i)*25;
                float y=start+(end-start)*(id==2?1-t:id==4?(i*.275f)%1:t);
                float size=(id==1?34:id==2?47:id==3?25:36)*(.72f+i%3*.17f)*swell;
                float w=size*(id==1?.66f+.31f*(float)System.Math.Cos(phase*3+i):1);
                var sr=motes[i];
                sr.sprite=art[art.Length-1];
                sr.enabled=true;
                RestaurantFloor.Fit(sr,x,y-size*.5f,w,size);
                float spin=id==1?80*(float)System.Math.Sin(phase+i):id==3?t*120:0;
                sr.transform.localRotation=Quaternion.Euler(0,0,spin);
            }
        }
    }
}
