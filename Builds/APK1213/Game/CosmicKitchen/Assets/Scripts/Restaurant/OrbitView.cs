using System;
#if ORBIT_DESKTOP
using Color = System.Drawing.Color;
#else
using UnityEngine;
#endif

namespace CosmicKitchen
{
    // Both renderers sample the full-size room paintings. Vertical coordinates
    // are fractions of one overview floor, horizontal ones use the 720-wide HUD.
    static class MiniRoom
    {
        public const float Wall=.68f, TableY=.735f, Bar=.51f, Seats=.615f, SeatWidth=106, TableScale=.54f;
        public readonly struct Slice
        {
            public readonly float x,y,w,h,u,v,sw,sh;
            public Slice(float x,float y,float w,float h,float u,float v,float sw,float sh)
            {
                this.x=x;this.y=y;this.w=w;this.h=h;
                this.u=u;this.v=v;this.sw=sw;this.sh=sh;
            }
        }
        public static readonly Slice[] Dining={
            new Slice(0,0,600,.195f,0,0,1,.142f),
            new Slice(0,.195f,600,Wall-.195f,0,.142f,1,.223f)
        };
        public static readonly Slice[] Wood={
            new Slice(600,.80f,120,.2f,.4f,.93f,.2f,.07f),
            new Slice(0,.914f,720,.086f,0,.93f,1,.07f)
        };
        public static readonly Slice[] Kitchen={
            // Blank wall, window, hanging pans, spice shelf.
            new Slice(0,0,600,Bar,0,.307f,1,.056f),
            new Slice(137,.022f,326,.322f,0,.088f,1,.208f),
            new Slice(5,.192f,127,.261f,0,.372f,.28f,.119f),
            new Slice(464,.196f,134,.19f,.696f,.372f,.304f,.09f),
            // Continue the panel and wood between the three uncompressed stools.
            new Slice(0,Seats,71,1-Seats,.009f,1136f/1672,.031f,536f/1672),
            new Slice(175,Seats,76,1-Seats,.326f,1136f/1672,.028f,536f/1672),
            new Slice(355,Seats,76,1-Seats,.646f,1136f/1672,.028f,536f/1672),
            new Slice(535,Seats,65,1-Seats,.96f,1136f/1672,.031f,536f/1672)
        };
    }

    public sealed partial class RestaurantMainScene
    {
        // The standing sprites share a 512px canvas. Measure the same landmark
        // on both poses (fins, brim, antennae, eye stalks or bell) to convert
        // to the seated atlas without treating the chair as part of the body.
        readonly struct GuestFit
        {
            public readonly float Scale, SeatRatio;
            public GuestFit(float scale, int standingSpan, int seatedSpan)
            {
                Scale = scale;
                SeatRatio = (float)standingSpan / (512 * seatedSpan);
            }
        }
        static readonly GuestFit[] guestFits =
        {
            new GuestFit(1.00f, 292, 390), // Luma
            new GuestFit(1.05f, 297, 406), // Yan
            new GuestFit(1.21f, 170, 327), // Jinjin
            new GuestFit(1.06f, 141, 202), // Bobo
            new GuestFit( .95f, 321, 402), // AuntGu
        };
        // All in-world actors use the same 512px canvas and camera scale.
        // Cast slots belong to the artwork. Identical suffixes across jobs can depict different people.
        readonly struct HeroArt
        {
            public readonly string portrait;
            public readonly int cookRig, serverRig;
            public readonly float scale;
            public HeroArt(string asset,float scale,int cookRig=-1,int serverRig=-1)
            {
                portrait="KitchenRigs/"+asset+"Idle";
                this.scale=scale;
                this.cookRig=cookRig;
                this.serverRig=serverRig;
            }
        }
        static readonly HeroArt[] heroArt = {
            new HeroArt("ChefLuma",1.12f,cookRig:10),
            new HeroArt("ChefYan",1.03f,cookRig:11),
            new HeroArt("ChefJinjin",1.18f,cookRig:12),
            new HeroArt("WaiterYan",1.04f,serverRig:6),
            new HeroArt("WaiterBobo",1.08f,serverRig:8)
        };
        static string Portrait(int skin)=>skin<heroArt.Length?heroArt[skin].portrait:"Stars/Unit"+skin;
        static string Portrait(UnitSpec unit)=>Portrait(unit.skin);
        float ActorBasis => focus==0 ? 140 : focus==1 ? Mathf.Min(310,CounterHeight*.64f) : 250*Zoom;
        float GuestSize(int skin) => ActorBasis*guestFits[skin].Scale;
        float StaffSize(int skin) => ActorBasis*(skin<heroArt.Length?heroArt[skin].scale:1.1f);
        static readonly Color Ink = Hex(0x101432), Navy = Hex(0x16445a), Gold = Hex(0xffd34a),
            Pink = Hex(0xff8191), Mint = Hex(0x66efda), Cream = Hex(0xfff4db), Muted = Hex(0xc0d9e6);
        void Badge(float x, float y, float w, float h, Color color)
        {
            Box(x-3,y-3,w+6,h+9,Ink,h*.48f);
            Box(x,y,w,h,color,h*.45f);
            Box(x+w*.15f,y+4,w*.27f,3,Tint(1,1,1,.48f),2);
            Box(x+w*.44f,y+4,w*.04f,3,Tint(1,1,1,.48f),2);
        }
        enum Symbol { Diner, Hat, Book, Crate, Coin, Star, Dish, Rocket, Chest }
        void Icon(Symbol symbol,float cx,float cy,float side)
        {
            int i=(int)symbol;
            // The comet tail crosses the mathematical middle/right cell boundary.
            float u=i%3==2?.657f:(i%3)/3f;
            float width=i%3==1?.322f:i%3==2?.343f:1/3f;
            Region("DinerIcons",cx-side/2,cy-side/2,side,side,u,(i/3)/3f,width,1/3f);
        }
        void Button(float x,float y,float w,float h,string label,Color bg,Action action,int size=24,Symbol? icon=null)
        {
            bool enabled=action!=null;
            if(enabled) HitBox(x,y,w,h,action);
            bool down=enabled && Holding(x,y,w,h);
            float r=Mathf.Min(24,h*.42f);
            Box(x-3,y-3,w+6,h+11,Ink,r+3);
            if(down) y+=5;
            Box(x,y,w,h+(down?0:5),enabled?bg:Hex(0xd7d9dc),r);
            if(!down) Box(x,y+5,w,h,Tint(.13f,.06f,.2f,.23f),r);
            Box(x,y,w,h,enabled?bg:Hex(0xd7d9dc),r);
            if(enabled) Box(x+r*.8f,y+4,w-r*1.6f,4,Tint(1,1,1,.56f),2);
            float offset=icon.HasValue?h*.75f:0;
            if(icon.HasValue) Icon(icon.Value,x+offset*.63f,y+h*.5f,offset);
            Text(x+offset,y,w-offset,h,label,size,enabled?Ink:Hex(0x555b70));
        }
        void Wallet(float x,float y,float w,float h)
        {
            Box(x,y,w,h,Ink,h/2);
            Icon(Symbol.Coin,x+h*.48f,y+h*.5f,h*.88f);
            string balance=game.coins.ToString("N0");
            int fontSize=balance.Length>10?15:balance.Length>8?19:24;
            Text(x+h*.85f,y,w-h,h,balance,fontSize,Gold);
        }
        int page, listPage;
        int focus { get => game.viewFloor; set => game.viewFloor = value; }
        float scroll { get => game.viewScroll; set => game.viewScroll = value; }
        void DrawRestaurant()
        {
            if (focus == 0)
            {
                RoomAmbience(0);
                Restaurant();
                Header();
                Footer();
                return;
            }
            roomStyle=Diner.Styles[game.floorStyles[focus-1]];
            if (focus == 1) CloseKitchen();
            else
            {
#if ORBIT_DESKTOP
                Region(roomStyle.dining,0,0,720,height,0,0,1,1);
#endif
                Porthole(focus,0,height,true);
                Deck(height*.365f,height+BottomInset,6);
                RoomAmbience(focus);
                CloseDining();
            }
            CloseTraffic();
            CloseControls();
            if(focus==1)OrderList();
            if (focus > game.Open)
            {
                Box(0,95,720,height-207,Tint(.04f,.03f,.18f,.55f));
                Button(119,height*.49f,482,76,"上阵首名服务员，开放此层",Gold,()=>OpenCrew(0));
            }
        }

        // Cover the baked perspective floor. Both axes have constant pitch
        // throughout a room, independent of a character's position.
        void Deck(float top,float end,int columns,bool overview=false)
        {
#if !ORBIT_DESKTOP
            BeginDecor();
#endif
            // The illustrated floors include their own paving and shadows.
            if(roomStyle.mini!=null)
            {
#if !ORBIT_DESKTOP
                if(!overview && BottomInset>0)Box(0,height-.5f,720,BottomInset+1,Hex(roomStyle.trim));
                EndDecor();
#endif
                return;
            }
            float width=overview?600:720;
            float tile=720f/columns;
            int rows=overview?3:Math.Max(1,Mathf.CeilToInt((end-top)/(tile*.8f)));
            float step=(end-top)/rows;
            Box(0,top,width,end-top,Hex(roomStyle.trim));
            if(overview)Box(width,top+step,720-width,2*step,Hex(roomStyle.trim));
            for(int row=0;row<rows;row++)
            {
                float y=top+row*step;
                for(int col=0;col<columns;col++)
                {
                    if(overview && row==0 && col>=10)continue;
                    float x=col*tile;
                    bool light=(row+col)%2==0;
                    Box(x+1,y+1,tile-2,step-2,Hex(light?roomStyle.tileA:roomStyle.tileB),3);
                    Box(x+3,y+2,tile-6,3,Tint(1,1,1,.65f),1);
                    Box(x+3,y+step-5,tile-6,3,Tint(.88f,.4f,.12f,.14f),1);
                    if(row>0 && col>0)
                    {
                        Box(x-6,y-6,12,12,Hex(0xc78544),6);
                        Box(x-4,y-4,8,8,Gold,4);
                        Box(x-2,y-3,4,3,Cream,1);
                    }
                }
            }
            Box(0,top,width,3,Hex(0x6f352c));
            Box(0,top+3,width,6,Tint(.49f,.21f,.08f,.19f));
#if !ORBIT_DESKTOP
            EndDecor();
#endif
        }

        float Zoom => Mathf.Clamp(height/1280f,.81f,1.14f);
        float SeatX(int seat) => focus==1 ? 134+seat*226 : 174+(seat%2)*324;
        float SeatY(int seat) => focus==1 ? CounterY+CounterHeight*.90f : height*(seat<2 ? .455f : .763f);
        Customer Seated(int seat)
        {
            foreach(var g in game.guests)
                if(g.level==focus && g.seat==seat && g.phase!=Phase.Arriving && g.phase!=Phase.Leaving) return g;
            return null;
        }

        void CloseControls()
        {
            int occupied=0, capacity=focus==1?3:4;
            for(int i=0;i<capacity;i++) if(Seated(i)!=null) occupied++;
            PlayerBar();
            Badge(175,16,252,64,Ink);
            if(focus>1) Button(175,16,53,59,"‹",Gold,()=>focus=Math.Max(1,focus-1),35);
            if(focus<game.Floors) Button(374,16,53,59,"›",Gold,()=>focus=Math.Min(game.Floors,focus+1),35);
            Text(228,15,146,36,focus+"F  "+(focus==1?"厨房":"餐厅"),23,Cream);
            Text(228,48,146,29,$"入座 {occupied}/{capacity}",17,Mint);

            Navigation();
        }

        void OrderBubble(Customer g,float x,float y,float width)
        {
            bool call=g.phase==Phase.Calling;
            string state=call?"待点餐":g.phase==Phase.Queue?"待制作":g.phase==Phase.Cooking?"制作中":g.phase==Phase.Ready?"待取餐":"配送中";
            if(!call && g.phase==Phase.Cooking && g.patience>22 && focus==1)return;
            float ratio=g.patience/(call?Diner.CallTime:Diner.MealTime);
            float left=x-width/2;
            Badge(left,y,width,75,Cream);
            if(!call) Image(game.dishes[g.dish].icon,left+37,y+10,55,46);
            float pad=call?0:59;
            Text(left+pad,y+4,width-pad-6,30,state,20,Ink);
            Text(left+pad,y+31,width-pad-6,25,$"耐心 {Mathf.CeilToInt(g.patience)} 秒",16,ratio<.3f?Hex(0xc62c4e):Hex(0x645674));
            Box(left+20,y+59,width-40,8,Hex(0xd7c7bf),4);
            Box(left+20,y+59,(width-40)*ratio,8,ratio<.3f?Pink:Hex(0x0ea58e),4);
        }

        void ServedMeal(Customer guest,float x,float y,float width,float height)
        {
#if !ORBIT_DESKTOP
            var offset=currentFloor.SeatOffset(guest.seat);
            x+=100*offset.x;
            y-=100*offset.y;
            if(currentFloor.kitchen){
                // Place the meal between the countertop (31) and the seated guest (40).
                string icon=game.dishes[guest.dish].icon;
                var tex=Texture(icon);
                if(!tex)return;
                float fit=Mathf.Min(width/tex.width,height/tex.height);
                StarPart(icon,x,y+height*.5f,fit*Mathf.Max(tex.width,tex.height),0,false,true,15);
                return;
            }
#endif
            Image(game.dishes[guest.dish].icon,x,y,width,height);
        }

        void CloseDining()
        {
            for(int i=0;i<4;i++)
            {
                float x=SeatX(i), y=SeatY(i);
                float s=Zoom;
                var g=Seated(i);
#if ORBIT_DESKTOP
                if(roomStyle.mini==null)Box(x-114,y+85*s,228,27*s,Tint(.24f,.1f,.08f,.24f),14);
                Furniture(roomStyle,x-79*s,y-156*s,158*s,248*s,false);
#endif
                if(g!=null)
                {
                    float size=GuestSize(g.skin);
                    float feet=y+Mathf.Max(size*.30f,size*.86f-172*s);
                    SeatedMotion(g,x,feet,size,false);
                }
#if ORBIT_DESKTOP
                Furniture(roomStyle,x-128*s,y-14*s,256*s,122*s,true);
#endif
                Badge(x-103*s,y+30*s,52*s,37*s,Ink);
                Text(x-103*s,y+30*s,52*s,37*s,"0"+(i+1),18,Gold);
                if(g==null) continue;
                if(g.phase==Phase.Eating)
                    ServedMeal(g,x,y-52*s,91*s,68*s);
                else OrderBubble(g,x,y-265*s,215);
            }
        }

        // Rear rigs use hip anchors measured on the original 2172 x 724 painting.
        void BarGuest(Customer guest,float x,float cushion)
        {
            int skin=guest.skin;
            float scale=GuestSize(skin)*guestFits[skin].SeatRatio;
#if ORBIT_DESKTOP
            if(focus!=0)Box(x-69,cushion-13,138,20,Tint(.22f,.03f,.08f,.32f),10);
#endif
            cushion-=scale*45*(1-Mathf.Clamp(guest.seatedFor/.4f,0,1));
            // Leave a clear sightline over the diners to the pan and the serving pass.
            RearAction(guest,x,cushion,scale*580*(focus==1?.73f:.84f));
        }

        // Split the painting at its cream lip so cooks stay behind the counter.
        // Continue the clean wood grain below the stool feet, keeping the seats
        // and character anchors at their original height.
        const float WoodFraction=.076f;
#if ORBIT_DESKTOP
        const float BottomInset=0;
#endif
        float WoodTop=>height-112-CounterHeight*.734f*WoodFraction/(1-1136f/1672);
        float CounterY => height-112-CounterHeight;
        float CounterHeight => Mathf.Min((height-112)*.43f,515);
        void CloseKitchen()
        {
            float bar=CounterY;
#if ORBIT_DESKTOP
            const float lip=942f/1672;
            Region(roomStyle.kitchen,0,0,720,bar+1,0,0,1,lip);
#endif
            Porthole(1,0,height,true);
            RoomAmbience(1);
            for(int i=0;i<game.chefs;i++)
            {
                float x=360+(i-(game.chefs-1)*.5f)*(game.chefs==2?292:229);
                float size=StaffSize(game.CookSkin(i));
                float feet=bar+size*.23f;
                ChefMotion(i,x,bar,size);
                foreach(var g in game.guests)
                {
                    if(g.chef!=i) continue;
                    var dish=game.dishes[g.dish];
                    float y=feet-size*.86f-90;
                    Badge(x-86,y,172,75,Ink);
                    Image(dish.icon,x-53,y+8,49,46);
                    Text(x-28,y+3,105,26,$"{g.level}F · {g.seat+1}号桌",16,Gold);
                    Text(x-28,y+26,105,26,$"出餐 {Mathf.CeilToInt(g.time/(game.CookRate(g.chef)))} 秒",16,Cream);
                    Box(x-66,y+55,132,8,Navy,4);
                    Box(x-66,y+55,132*(1-g.time/(dish.cookSeconds*Diner.CookScale)),8,Mint,4);
                }
            }
#if ORBIT_DESKTOP
            // Give the worktop more depth without moving the stools or floor.
            const float rim=1072f/1672, stools=1136f/1672;
            float edge=CounterHeight*.235f, seatTop=CounterHeight*.266f;
            Region(roomStyle.kitchen,0,bar,720,edge+1,0,lip,1,rim-lip);
            Region(roomStyle.kitchen,0,bar+edge,720,seatTop-edge+1,0,rim,1,stools-rim);
            Region(roomStyle.kitchen,0,bar+seatTop,720,CounterHeight-seatTop+1,0,stools,1,1-stools);
            Region(roomStyle.kitchen,0,WoodTop,720,height-WoodTop+1,0,1-WoodFraction,1,WoodFraction);
#endif
            for(int i=0;i<3;i++)
            {
                var g=Seated(i);
                if(g==null) continue;
                float x=SeatX(i);
                if(g.phase==Phase.Eating)
                    ServedMeal(g,x,bar+CounterHeight*.04f-31,68,62);
                BarGuest(g,x,CounterY+CounterHeight*.325f);
                if(g.phase!=Phase.Eating) OrderBubble(g,x,bar+CounterHeight*.61f-37,188);
            }
        }

        // Map the simulation's horizontal aisle onto the two rows in this view.
        void CloseTraffic()
        {
            foreach(var g in game.guests)
            {
                if(g.floor!=focus || g.ride==Ride.Inside || (g.phase!=Phase.Arriving && g.phase!=Phase.Leaving)) continue;
                WalkInRoom(g,g.level==focus?g:null,false);
            }
            foreach(var w in game.staff)
            {
                if(w.floor!=focus || w.ride==Ride.Inside) continue;
                Customer job=null;
                foreach(var g in game.guests) if(g.id==w.job) {job=g;break;}
                WalkInRoom(w,job,true);
            }
        }

        // Map the saved door-to-table distance onto the right aisle, then the
        // lane in front of the row. Departures retrace the same two segments.
        void DiningGuestPosition(Customer guest,float progress,out float x,out float feet)
        {
            float rightEdge=SeatX(1)+128*Zoom;
            float aisle=rightEdge+26;
            float doorY=height*.39f;
            float lane=Mathf.Min(SeatY(guest.seat)+190*Zoom,height-122);
            float vertical=lane-doorY;
            float horizontal=aisle-SeatX(guest.seat);
            float distance=Mathf.Clamp(progress,0,1)*(vertical+horizontal);
            x=aisle-Mathf.Max(0,distance-vertical);
            feet=doorY+Mathf.Min(distance,vertical);
        }

        void WalkInRoom(Person p,Customer job,bool server)
        {
            float size=server?StaffSize(p.skin):GuestSize(p.skin);
            float margin=size*.31f;
            float x=server?720-margin:(focus==1?740:660), feet=focus==1?SeatY(0):height*.39f;
            if(server && focus>1)
            {
                var waiter=(Server)p;
                x=waiter.RoomX;
                feet=height*(.404f+.13f*Math.Min(1,waiter.row)+.304f*Math.Max(0,waiter.row-1));
            }
            else if(server)
            {
                // Use a monotone path all the way to the door, including the last step.
                x+=(p.x-Diner.Door)*7.2f;
            }
            else if(focus>1 && job!=null)
            {
                float progress=(Diner.Door-p.x)/(Diner.Door-job.Table);
                DiningGuestPosition(job,progress,out x,out feet);
            }
            else if(p.x>Diner.Door) x+=(p.x-Diner.Door)*10;
            else if(job!=null && job.level==focus)
            {
                float end=job.Table;
                float t=Mathf.Clamp((Diner.Door-p.x)/(Diner.Door-end),0,1);
                x+=(SeatX(job.seat)-x)*t;
            }
            else
            {
                float away=Mathf.Clamp((Diner.Door-p.x)/10f,0,1);
                x+=(p.x*7.2f-x)*away;
                if(focus!=1) feet+=height*.14f*away;
            }
            if(focus==1 || server) feet+=size*.055f;
            if(server && p.x<=Diner.Door) x=Mathf.Clamp(x,margin,720-margin);
            if(server) ServerMotion((Server)p,job,x,feet,size);
            else GuestTravel((Customer)p,x,feet,size);
        }

        void PlayerBar()
        {
            Badge(14,16,148,64,Ink);
            Box(16,17,62,62,Mint,31);
            Region("Restaurant/Guests/Guest_Luma/South",14,20,66,52,.19f,.14f,.62f,.49f);
            Text(75,16,86,64,$"Lv.{game.level}",22,Gold);
            Wallet(440,16,184,64);
            Button(639,16,64,59,"",Mint,()=>OpenCrew(2));
            for(int i=0;i<8;i++)
            {
                double a=i*Math.PI/4;
                Box(666+16*(float)Math.Cos(a),41+16*(float)Math.Sin(a),10,10,Ink,3);
            }
            Box(654,29,34,34,Ink,17);
            Box(663,38,16,16,Mint,8);
        }

        void Header()
        {
            Box(0,0,720,150,Ink);
            PlayerBar();
            Text(176,7,248,43,$"{game.xp:N0} / {game.Goal:N0}  EXP",19,Cream);
            Box(182,53,236,13,Navy,6);
            Box(182,53,236f*game.xp/game.Goal,13,Mint,6);
            Box(15,86,690,52,Navy,22);
            Text(25,94,210,41,$"繁荣度  {game.Prosperity}",22,Mint,true);
            Text(196,94,205,41,$"已接待  {game.completed:N0}",22,Cream);
            Text(401,94,144,41,$"超时 {game.missed:N0}",18,Pink);
            Box(0,146,720,4,Hex(0x393b6a));
        }

        void Restaurant()
        {
            int count = game.Floors;
            float available = bottom-150;
            bool detail = count == 1;
            float row=detail?Mathf.Min(410,available*.52f):360;
            float crown=detail?Mathf.Min(201,available*.247f):185;
            float keel=detail?Mathf.Min(159,available*.19f):142;
            float total=row*count+crown+keel+24;
            scroll=Mathf.Clamp(scroll,0,Mathf.Max(0,total-available));
            float y=162+Mathf.Max(0,(available-total)*.48f)-Mathf.Max(0,total-available)+scroll+Hover;
            BeginShip(y,y+crown+(count-1)*row+row*.185f,crown);
            if(detail && y>226)
            {
                float title=150+(y-150)*.5f;
                Badge(232,title-30,256,60,Ink);
                Text(232,title-30,256,60,"宇 宙 厨 房",30,Cream);
            }
            y+=crown;
            for (int i=count; i>=1; i--)
            {
                int f = i;
#if !ORBIT_DESKTOP
                bool visible=y+row>150 && y<bottom;
                if(floors[f-1].gameObject.activeSelf!=visible)floors[f-1].gameObject.SetActive(visible);
#endif
                if (y+row>150 && y<bottom)
                {
                    DrawFloor(f,y,row);
                    HullEdge(f,y,row);
                    int captured=f;
                    float top=Mathf.Max(150,y);
                    HitBox(0,top,720,Mathf.Min(y+row,bottom)-top,()=>focus=captured);
                }
                y+=row;
            }
            EndShip(y,keel);
            y+=keel;
            if (detail && bottom-y>65)
            {
                string info=game.chefs==0?"进入一楼亲自接单，或到员工界面抽卡上阵" : game.Floors>game.Open ? "上阵首名服务员，即可开放楼上餐位" :
                    game.Floors==10 ? "十层全部开放   ·   共 39 个餐位" :
                    $"Lv.{game.Floors*5} 解锁 {game.Floors+1}F    ·    已营业 {game.Open} 层";
                float cy=(bottom+y)/2;
                Badge(100,cy-26,520,52,Ink);
                Text(100,cy-26,520,52,info,22,Gold);
            }
            if (!detail && total>available)
                Box(711,150+(available-72)*(1-scroll/(total-available)),6,72,Mint,3);
        }

        void DrawFloor(int f,float y,float h)
        {
            roomStyle=Diner.Styles[game.floorStyles[f-1]];
            bool kitchen=f==1;
#if ORBIT_DESKTOP
            if(roomStyle.mini!=null)Region(roomStyle.mini,0,y,720,h,0,kitchen?0:.5f,1,.5f);
            else
            {
                foreach(var part in kitchen?MiniRoom.Kitchen:MiniRoom.Dining)
                    Region(kitchen?roomStyle.kitchen:roomStyle.dining,part.x,y+h*part.y,part.w,h*part.h+1,
                        part.u,part.v,part.sw,part.sh);
                Region("Orbital",600,y,120,h,5/6f,kitchen?.647f:.337f,1/6f,kitchen?.353f:.31f);
            }
#else
            ShowFloor(f,y,h,false);
#endif
            Porthole(f,y,h,false);
            if(!kitchen)Deck(y+h*MiniRoom.Wall,y+h,12,true);
            Box(0,y,720,4,Ink);
            Badge(14,y+14,74,43,Gold);
            Text(14,y+14,74,43,f+"F",25,Ink);
            var lift=game.lift;
            bool here=lift.floor==f && lift.next==0;
            Badge(594,y+18,111,45,here?Mint:Gold);
            string arrow=lift.next==0 ? "" : lift.direction>0 ? " ↑" : " ↓";
            Text(594,y+18,111,45,lift.floor+"F"+arrow,22,Ink);
#if ORBIT_DESKTOP
            if (here && lift.stop>0)
                Box(633,y+h*.40f,36,h*.35f,Ink,12);
#endif
            if(kitchen)
            {
                for(int i=0;i<game.chefs;i++)
                {
                    float x=302+(i-(game.chefs-1)*.5f)*163;
                    float size=StaffSize(game.CookSkin(i));
                    ChefMotion(i,x,y+h*MiniRoom.Bar,size);
                    foreach (var g in game.guests)
                    {
                        if(g.chef!=i) continue;
                        var d=game.dishes[g.dish];
                        Badge(x-63,y+12,126,46,Ink);
                        Image(d.icon,x-36,y+15,43,39);
                        Text(x-11,y+12,69,46,Mathf.CeilToInt(g.time)+"s",21,Cream);
                    }
                }
#if ORBIT_DESKTOP
                if(roomStyle.mini!=null)
                    Region(roomStyle.mini,0,y+h*MiniRoom.Bar,600,h*(1-MiniRoom.Bar),
                        0,MiniRoom.Bar*.5f,5/6f,(1-MiniRoom.Bar)*.5f);
                else
                {
                    Region(roomStyle.kitchen,0,y+h*MiniRoom.Bar,600,h*(.59f-MiniRoom.Bar)+1,0,942f/1672,1,130f/1672);
                    Region(roomStyle.kitchen,0,y+h*.59f,600,h*(MiniRoom.Seats-.59f)+1,0,1072f/1672,1,64f/1672);
                    for(int i=0;i<3;i++)
                        Region(roomStyle.kitchen,123+i*180-MiniRoom.SeatWidth/2,y+h*MiniRoom.Seats,
                            MiniRoom.SeatWidth,h*(1-MiniRoom.Seats),i/3f,1136f/1672,1/3f,536f/1672);
                    foreach(var part in MiniRoom.Wood)
                        Region(roomStyle.kitchen,part.x,y+h*part.y,part.w,h*part.h,part.u,part.v,part.sw,part.sh);
                }
            }
            else
            {
                const float s=MiniRoom.TableScale;
                for(int i=0;i<4;i++)
                    Furniture(roomStyle,86+144*i-79*s,y+h*MiniRoom.TableY-156*s,158*s,248*s,false);
            }
#else
            }
#endif
            foreach(var g in game.guests)
            {
                if(g.floor!=f || g.ride==Ride.Inside || g.phase==Phase.Arriving || g.phase==Phase.Leaving) continue;
                float x=g.Table*7.2f;
                if(kitchen){
                    if(g.phase==Phase.Eating)ServedMeal(g,x,y+h*(MiniRoom.Bar+.025f)-26,68,52);
                    BarGuest(g,x,y+h*.677f);
                }
                else SeatedMotion(g,x,y+h*MiniRoom.TableY+40,GuestSize(g.skin),false);
            }
#if ORBIT_DESKTOP
            if(!kitchen)
                for(int i=0;i<4;i++)
                {
                    float x=86+i*144, table=y+h*MiniRoom.TableY;
                    const float s=MiniRoom.TableScale;
                    Furniture(roomStyle,x-128*s,table-14*s,256*s,122*s,true);
                }
#endif
            if(!kitchen)
            {
                for(int i=0;i<4;i++)
                {
                    float plaqueX=31+i*144,plaqueY=y+h*MiniRoom.TableY+16;
                    Badge(plaqueX,plaqueY,31,23,Ink);
                    Text(plaqueX,plaqueY,31,23,"0"+(i+1),14,Gold);
                }
            }
            foreach(var g in game.guests)
            {
                if(g.floor!=f || g.ride==Ride.Inside) continue;
                float x=g.x*7.2f;
                if(g.phase==Phase.Arriving || g.phase==Phase.Leaving)
                {
                    GuestTravel(g,x,y+h*.95f,GuestSize(g.skin));
                    continue;
                }
                if(g.phase==Phase.Eating)
                {
                    if(!kitchen)ServedMeal(g,g.Table*7.2f,y+h*(MiniRoom.TableY-.106f),68,52);
                    continue;
                }
                float by=y+h*(kitchen?.45f:.12f);
                if(kitchen) x+=60;
                else if(g.seat==0) x+=38;
                Badge(x-36,by,72,57,Cream);
                if(g.phase==Phase.Calling) Text(x-40,by,80,55,"点餐",21,Ink);
                else Image(game.dishes[g.dish].icon,x,by+3,51,40);
                float ratio=g.patience/(g.phase==Phase.Calling?Diner.CallTime:Diner.MealTime);
                Box(x-27,by+46,54,7,Ink,3);
                Box(x-27,by+46,54*ratio,7,ratio<.3f?Pink:Hex(0x19af99),3);
            }
            foreach(var w in game.staff)
            {
                if(w.floor!=f || w.ride==Ride.Inside) continue;
                float x=w.x*7.2f;
                float size=StaffSize(w.skin);
                float feet=y+h*.96f;
                Customer job=null;
                if(w.job!=0)
                    foreach(var g in game.guests)
                        if(g.id==w.job) { job=g; break; }
                ServerMotion(w,job,x,feet,size);
            }
            Box(0,y+h-5,720,5,Ink);
            if(f>game.Open)
            {
                Box(0,y,720,h,Tint(.04f,.04f,.15f,.68f));
                Text(0,y,720,h,$"{f}F  ·  上阵服务员后开放",28,Cream);
            }
        }

        void Footer()
        {
            Box(0,bottom,720,56,Navy);
            Box(0,height-112,720,112,Hex(0x238883));
            Box(0,height-112,720,3,Hex(0x79e4cb));
            Box(0,bottom,720,3,Hex(0x474877));
            Text(18,bottom+7,348,52,"总览   ·   点击楼层查看",21,Muted,true);
            var lift=game.lift;
            Text(323,bottom+5,380,40,"电梯  "+lift.trip+"    "+lift.last,19,Mint);
            Box(392,bottom+47,286,6,Navy,3);
            Box(392+276*(lift.Position-1)/Mathf.Max(1,game.Floors-1),bottom+43,12,14,Gold,5);
            Navigation();
        }

        void Navigation()
        {
            Button(focus==0?548:18,focus==0?95:107,153,47,"副本",Gold,OpenStars,21,Symbol.Rocket);
#if ORBIT_DESKTOP
            float y=height-98;
            Button(14,y,164,78,focus==0?"单层":"总览",Mint,()=>focus=focus==0?1:0,25,focus==0?Symbol.Dish:Symbol.Diner);
            Button(190,y,164,78,"员工",Gold,()=>OpenCrew(0),25,Symbol.Hat);
            Button(366,y,164,78,"菜谱",Pink,()=>OpenList(2),25,Symbol.Book);
            Button(542,y,164,78,"商店",Hex(0xb7eb87),()=>OpenList(3),25,Symbol.Crate);
#else
            panels[0].ShowNavigation(focus==0);
#endif
        }
    }
}

