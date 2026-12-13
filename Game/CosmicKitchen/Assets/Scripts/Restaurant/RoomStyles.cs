#if !ORBIT_DESKTOP
using UnityEngine;
using System.Collections.Generic;
#endif
namespace CosmicKitchen
{
    public sealed partial class RestaurantMainScene
    {
        Diner.Style roomStyle=Diner.Styles[0];
        bool shoppingStyles;
        int styleFloor, selectedStyle;
#if !ORBIT_DESKTOP
        readonly Dictionary<int,Sprite[]> roomArt=new Dictionary<int,Sprite[]>();
        public Sprite[] RoomSprites(int id,bool kitchen)
        {
            int key=2*id+(kitchen?0:1);
            if(roomArt.TryGetValue(key,out var set))return set;
            var style=Diner.Styles[id];
            Sprite Slice(string file,float u,float v,float w,float h)
            {
                var t=Texture(file);
                var r=new Rect(u*t.width,Mathf.Max(0,1-v-h)*t.height,w*t.width,h*t.height);
                return Sprite.Create(t,r,Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
            }
            const float a=942f/1672,b=1072f/1672,c=1136f/1672;
            var mote=Slice(style.furniture,240/720f,26/540f,140/720f,140/540f);
            return roomArt[key]=kitchen?new[]{
                Slice(style.kitchen,0,0,1,a),Slice(style.kitchen,0,a,1,b-a),Slice(style.kitchen,0,b,1,c-b),
                Slice(style.kitchen,0,c,1/3f,1-c),Slice(style.kitchen,1/3f,c,1/3f,1-c),Slice(style.kitchen,2/3f,c,1/3f,1-c),
                Slice(style.mini,0,0,1,.5f),Slice(style.mini,0,MiniRoom.Bar*.5f,5/6f,(1-MiniRoom.Bar)*.5f),mote
            }:new[]{
                Slice(style.dining,0,0,1,1),Slice(style.furniture,.625f,.12f,.25f,.76f),
                Slice(style.furniture,.025f,.38f,.505f,.46f),Slice(style.mini,0,.5f,1,.5f),mote
            };
        }
#endif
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
            var art=RoomSprites(id,floor==1);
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

        // The themed atlases omit the unused lower half of the classic sheet.
        void Furniture(Diner.Style style,float x,float y,float w,float h,bool table)
        {
            float k=style.mini==null?1:2;
            if(table)Region(style.furniture,x,y,w,h,.025f,.19f*k,.505f,.23f*k);
            else Region(style.furniture,x,y,w,h,.625f,.06f*k,.25f,.38f*k);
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
        void PreviewStyle(float y,Diner.Style style)
        {
            const float x=60,w=276,h=460;
            Box(x-5,y-5,w+10,h+10,Ink,8);
            if(styleFloor==1)
            {
                Region(style.kitchen,x,y,w,h,0,0,1,1);
                return;
            }
            Region(style.dining,x,y,w,h,0,0,1,1);
            if(style.mini==null)
            {
                Box(x,y+h*.365f,w,h*.635f,Hex(style.trim));
                for(int row=0;row<8;row++)
                    for(int col=0;col<6;col++)
                        Box(x+col*46+1,y+h*.365f+row*36.5f+1,45,35,Hex((col+row)%2==0?style.tileA:style.tileB));
            }
            for(int i=0;i<4;i++)
            {
                float cx=x+74+(i%2)*128,cy=y+213+(i/2)*138;
                Furniture(style,cx-31,cy-63,62,98,false);
                Furniture(style,cx-52,cy-6,104,50,true);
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
            PreviewStyle(y+227,style);
            for(int i=0;i<Diner.Styles.Length;i++)
            {
                int id=i;
                var choice=Diner.Styles[i];
                float top=y+222+96*i;
                bool active=i==selectedStyle;
                Box(359,top,306,86,active?Ink:Line,19);
                Box(362,top+3,300,80,active?Mint:CardFace,16);
                if(choice.mini==null)Icon(Symbol.Diner,401,top+43,62);
                else Region(choice.furniture,365,top+7,72,72,30/720f,26/540f,140/720f,140/540f);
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
