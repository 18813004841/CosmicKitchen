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
        public const float TableY=.806f, Bar=.608f, TableScale=.447f;
        public const float HullScale=1, LiftU=.2f, LiftV=.25f;
        public const float DesignRow=350, KitchenRatio=1.115f;
        public static float TableX(int index)=>98+134*index;
        public static float Anchor(float h)=>Math.Min(h*TableY,h-56);
        public static float StoolDeck(float row)=>row*KitchenRatio;
    }

    // Register the threshold to the landing. The extra strip on 1F is foreground.
    readonly struct LiftFrame
    {
        public readonly float x,y,w,h,level;
        public const float Center=657;
        // Approach the same threshold on every deck. The kitchen has more
        // foreground tiles, so using a fraction of its full height is too low.
        public float Threshold=>y+h-5;
        public float InsideFeet=>y+h*318/344;
        // Front and rear artwork share a canvas, but the silhouettes have
        // different widths. Bound only the pose inside the arch, never the aisle.
        static readonly float[] guestFit={1.52f,1.55f,1.7f,1.58f,1.44f};
        public float CabinSize(Person person,float normal)
        {
            float fit=person is Customer?guestFit[person.skin]:person.skin>=5?1f:1.7f;
            return Math.Min(normal*.90f,w*fit);
        }
        public float OutsideX(Person person,float size,float actorX)
        {
            // Leave room for wide headgear at the right edge without shrinking it.
            return person is Server && person.skin>=5?Math.Min(actorX,718-size*.5f):actorX;
        }
        public void Place(Person person,float lane,float normal,float tick,ref float actorX,out float size,out float feet)
        {
            if(person.ride==Ride.Waiting)
            {
                actorX=OutsideX(person,normal,Center);
                size=normal;
                feet=Threshold;
                return;
            }
            float t=Mathf.Clamp(1-Math.Abs(actorX-Diner.Door*7.2f)/85,0,1);
            t=t*t*(3-2*t);
            actorX=OutsideX(person,normal,actorX+(Center-Diner.Door*7.2f)*t);
            // Proximity affects only the path to the sill. A passer-by or a
            // person waiting for the doors never enters the resize transition.
            float depth=person.ride==Ride.Walking?Mathf.Clamp((person.exitLeft-tick)/Lift.ExitTime,0,1):0;
            depth=depth*depth*(3-2*depth);
            actorX+=(Center-actorX)*depth;
            size=depth>0?normal+(CabinSize(person,normal)-normal)*depth:normal;
            float offset=person is Server && person.skin<3?.118f:person is Server && person.skin>=5?.085f:.06f;
            feet=lane+(Threshold-lane)*t;
            feet+=(InsideFeet-feet)*depth+size*offset*t;
        }
        public LiftFrame(float row,bool kitchen)
        {
            level=kitchen?row/MiniRoom.KitchenRatio:row;
            float sill=level*.89f;
            h=Math.Min(258,level*.76f);
            w=h*144/344;
            x=Center-w*.5f;
            y=sill-h;
        }
    }

    // 220 x 330 stool cells share the same cushion centre and foot line,
    // including those with transparent space instead of a backrest.
    readonly struct BarLayout
    {
        public const float FooterHeight=112;
        public const float WallPixels=977, SheetHeight=1536;
        public const float WallUV=WallPixels/SheetHeight, TrimUV=(WallPixels+125)/SheetHeight;
        public readonly float bar,depth,scale,width,horizontal;
        public readonly bool deck;
        public BarLayout(float h,bool deck)
        {
            this.deck=deck;
            width=deck?600:720;
            bar=deck?h*MiniRoom.Bar:149+(h-317)*.653f;
            depth=h-bar-(deck?0:FooterHeight);
            scale=deck?Math.Min(.448f,h/856):Math.Min(.83f,(h-317)/1130);
            horizontal=deck?scale/MiniRoom.HullScale:scale;
        }
        public float Edge=>76*scale;
        // ChefMotion places the feet 19% below this line. Keep the lower
        // legs behind the counter in both cameras, with the pan just above it.
        public float PrepLine(float size)=>bar-size*.035f;
        public float ChefX(int slot,int count)
        {
            // Stagger the full team behind the stools so hats don't hide faces.
            if(count==3)return deck?194+150*slot:207+195*slot;
            return (deck?305:363)+(slot-(count-1)*.5f)*(deck?153:292);
        }
        public float Hip=>bar+(deck?82:112)*scale;
        public float X(int seat)=>(deck?305:362)+(seat-1)*(deck?163:235);
    }

    // The deck sheet contains two independent 600 x 360 wall paintings,
    // a shaft and two foreground strips for the tiled floor and short bar.
    readonly struct RoomFrame
    {
        public const float HallUV=600/1080f, MiniHeight=1080;
        public readonly float top,wall,width,u,v,sw,sh,trimBelow;
        public RoomFrame(bool kitchen,bool detail,float h,float start,bool photoWall=false)
        {
            top=start;
            width=detail?720:600;
            wall=kitchen?new BarLayout(h,!detail).bar-start:detail?(h-start)*.4f:h*.86f;
            // Raise the window above the front chairs without moving any seat anchors.
            if(photoWall&&detail&&!kitchen)
                wall=Math.Max(230,h*.455f-145*Mathf.Clamp(h/1280,.81f,1.14f)-start);
            // A short viewport may crop the plain panel below the glass too.
            // Keep the window and lamp geometry at exactly one uniform scale.
            trimBelow=detail?Math.Max(0,((kitchen?712:290)-wall)*.5f):0;
            if(detail)
            {
                float pixels=kitchen?BarLayout.WallPixels:600,texHeight=kitchen?BarLayout.SheetHeight:1080;
                sw=Math.Min(1,pixels/wall);
                u=(1-sw)*.5f;
                sh=Math.Min(wall,pixels)/texHeight;
                v=(pixels-trimBelow)/texHeight-sh;
            }
            else
            {
                u=0;sw=5/6f;
                sh=wall/(MiniHeight*MiniRoom.HullScale);
                v=kitchen?880/MiniHeight-sh*.5f:360/MiniHeight-sh;
            }
        }
    }

    // The top third of the table sprite is clear except for the vase.
    // Keep the feet on the existing floor mark, and seat guests behind the rim.
    static class DiningLayout
    {
        public const float ChairWidth=248*350f/403;
        public const float DeskHeight=204, DeskTop=108-DeskHeight;
        public const float Surface=DeskTop+DeskHeight*.41f;
        public const float NumberY=Surface+30;
        public static float SeatedFeet(float anchor,float size,float scale)
            =>anchor+Math.Max(size*.30f,size*.86f-172*scale)-16*scale;
    }

    public sealed partial class RestaurantMainScene
    {
        // The standing sprites share a 512px canvas. Measure the same landmark
        // on both poses (fins, brim, antennae, eye stalks or bell) to convert
        // to the seated atlas without treating the chair as part of the body.
        readonly struct GuestFit
        {
            public readonly string rig,south,north;
            public readonly float SeatRatio;
            public GuestFit(string name, int standingSpan, int seatedSpan)
            {
                rig="Guest"+name;
                south="Restaurant/Guests/Guest_"+name+"/South";
                north="Restaurant/Guests/Guest_"+name+"/North";
                SeatRatio = (float)standingSpan / (512 * seatedSpan);
            }
        }
        static readonly GuestFit[] guestFits =
        {
            new GuestFit("Luma", 292, 390),
            new GuestFit("Yan", 297, 406),
            new GuestFit("Jinjin", 170, 327),
            new GuestFit("Bobo", 141, 202),
            new GuestFit("AuntGu", 321, 402),
        };
        // All in-world actors use the same 512px canvas and camera scale.
        // Cast slots belong to the artwork. Identical suffixes across jobs can depict different people.
        readonly struct HeroArt
        {
            public readonly string portrait,rear;
            public readonly int cookRig, serverRig;
            public readonly bool hatBehindEyes;
            public HeroArt(string asset,int cookRig=-1,int serverRig=-1,bool hatBehindEyes=false)
            {
                portrait="KitchenRigs/"+asset+"Idle";
                rear=serverRig<0?null:"Restaurant/Staff/Waiter_"+asset.Substring("Waiter".Length)+"/North";
                this.cookRig=cookRig;
                this.serverRig=serverRig;
                this.hatBehindEyes=hatBehindEyes;
            }
        }
        static readonly System.Collections.Generic.Dictionary<int,HeroArt> heroArt = new System.Collections.Generic.Dictionary<int,HeroArt> {
            [0]=new HeroArt("ChefLuma",cookRig:10),
            [1]=new HeroArt("ChefYan",cookRig:11),
            [2]=new HeroArt("ChefJinjin",cookRig:12),
            [3]=new HeroArt("WaiterYan",serverRig:6),
            [4]=new HeroArt("WaiterBobo",serverRig:8),
            [24]=new HeroArt("WaiterAuntGu",serverRig:9),
            [25]=new HeroArt("WaiterJinjin",serverRig:7),
            [26]=new HeroArt("WaiterLuma",serverRig:5,hatBehindEyes:true)
        };
        public static string Portrait(int skin)=>heroArt.TryGetValue(skin,out var art)?art.portrait:"Stars/Unit"+skin;
        public static string Portrait(UnitSpec unit)=>string.IsNullOrEmpty(unit.portrait)?Portrait(unit.skin):unit.portrait;
        float ActorBasis => focus==0 ? 160 : focus==1 ? Mathf.Min(352,Kitchen.scale*423) : 250*Zoom;
        float GuestSize(int skin) => ActorBasis*game.rules.RigScale(guestFits[skin].rig);
        // Fit the camera to the tallest employee once so the ceiling never
        // flattens the height difference between two people on the same deck.
        float StaffSize(int skin,float lens=1,float limit=float.MaxValue)
        {
            float basis=Math.Min(ActorBasis*1.06f*lens,limit/game.rules.tallestStaff);
            return basis*game.rules.units[skin].BodyScale;
        }
        float DeckSize(Person p,LiftFrame gate)=>p is Server
            ?StaffSize(p.skin,1.18f,gate.level*.6f):GuestSize(p.skin);
        // Preserve the same ink, action and warning semantics between rooms.
        // Secondary surfaces pick up the current room, or the kitchen on overview.
        static readonly Color[] enamel = { Hex(0x164157), Hex(0x783c58), Hex(0x145343), Hex(0x2a5387), Hex(0x513771) };
        static readonly Color[] porcelain = { Hex(0xfff4df), Hex(0xffefe9), Hex(0xf6f8df), Hex(0xeff9ff), Hex(0xf9f0ff) };
        int ThemeId=>game.floorStyles[Math.Max(0,focus-1)];
        Color Navy=>enamel[ThemeId];
        Color Paper=>porcelain[ThemeId];
        static readonly Color Ink = Hex(0x10233e), Gold = Hex(0xffcf55),
            Pink = Hex(0xff8191), Mint = Hex(0x79ebcf), Cream = Hex(0xfff4db), Muted = Hex(0xc0d9e6);
        void Badge(float x, float y, float w, float h, Color color)
        {
            Box(x,y+3,w,h,Tint(.03f,.07f,.15f,.31f),h*.48f);
            Box(x,y,w,h,color,h*.48f);
        }
        enum Symbol { Diner, Hat, Book, Crate, Coin, Star, Dish, Rocket, Chest, Sun, Moon, Settings }
        void Icon(Symbol symbol,float cx,float cy,float side)
        {
            int i=(int)symbol;
            Region("CabinIcons",cx-side/2,cy-side/2,side,side,(i%4)*.25f,(i/4)/3f,.25f,1/3f);
        }
        void Button(float x,float y,float w,float h,string label,Color bg,Action action,int size=24,Symbol? icon=null)
        {
            bool enabled=action!=null;
            if(enabled) HitBox(x,y,w,h,action);
            bool down=enabled && Holding(x,y,w,h);
            float r=Mathf.Min(25,h*.48f);
            if(down)y+=3;
            else Box(x,y+4,w,h,Tint(.04f,.09f,.19f,.26f),r);
            Box(x,y,w,h,enabled?bg:Hex(0xdde2e6),r);
            if(enabled&&!down&&w>1.5f*h)Region("ButtonGlass",x,y,w,h,0,0,1,1);
            float offset=icon.HasValue?h*.75f:0;
            if(icon.HasValue) Icon(icon.Value,x+offset*.63f,y+h*.5f,offset);
            Text(x+offset,y,w-offset,h,label,size,enabled?Ink:Hex(0x555b70));
        }
        void Wallet(float x,float y,float w,float h,bool pill=true)
        {
            if(pill)Box(x,y,w,h,Ink,h/2);
            Icon(Symbol.Coin,x+h*.48f,y+h*.5f,h*.88f);
            string balance=game.coins.ToString("N0");
            int fontSize=Math.Min(24,(int)((w-h)*1.6f/balance.Length));
            Text(x+h*.85f,y,w-h,h,balance,fontSize,Gold);
        }
        float topInset;
        int page, listPage;
        int focus { get => game.viewFloor; set => game.viewFloor = value; }
        float scroll { get => game.viewScroll; set => game.viewScroll = value; }
        RoomFrame DrawDetailRoom(float h,float start)
        {
            roomStyle=suites[Look(game.floorStyles[focus-1])];
            var frame=new RoomFrame(focus==1,true,h,start,ShowingPhotoWall);
            DetailSky(frame);
#if ORBIT_DESKTOP
            Region(focus==1?roomStyle.kitchen:roomStyle.dining,0,start,720,frame.wall,frame.u,frame.v,frame.sw,frame.sh);
#endif
            return frame;
        }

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
            var frame=DrawDetailRoom(height,WallStart);
            if (focus == 1) CloseKitchen();
            else
            {
#if ORBIT_DESKTOP
                Region(roomStyle.dining,0,WallStart+frame.wall,720,height-WallStart-frame.wall,0,RoomFrame.HallUV,1,1-RoomFrame.HallUV);
#endif
                if(focus==2)PhotoWall(frame,true);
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

        float Zoom => Mathf.Clamp(height/1280f,.81f,1.14f);
        BarLayout Kitchen=>new BarLayout(height,false);
        float SeatX(int seat) => focus==1 ? Kitchen.X(seat) : 174+(seat%2)*324;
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
            Box(174,20,2,51,Navy);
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
                Region(roomStyle.furniture,x-160*s,y+78*s,320*s,48*s,20/720f,472/540f,320/720f,48/540f);
                Furniture(roomStyle,x-DiningLayout.ChairWidth*s/2,y-156*s,DiningLayout.ChairWidth*s,248*s,false);
#endif
                if(g!=null)
                {
                    float size=GuestSize(g.skin);
                    float feet=DiningLayout.SeatedFeet(y,size,s);
                    SeatedMotion(g,x,feet,size);
                }
#if ORBIT_DESKTOP
                Furniture(roomStyle,x-128*s,y+DiningLayout.DeskTop*s,256*s,DiningLayout.DeskHeight*s,true);
#endif
                Badge(x-103*s,y+DiningLayout.NumberY*s,52*s,37*s,Ink);
                Text(x-103*s,y+DiningLayout.NumberY*s,52*s,37*s,"0"+(i+1),18,Gold);
                if(g==null) continue;
                if(g.phase==Phase.Eating)
                    ServedMeal(g,x,y+(DiningLayout.Surface-41)*s,74*s,52*s);
                else OrderBubble(g,x,y+(ShowingPhotoWall?54:-265)*s,215);
            }
        }

        // Rear rigs use hip anchors measured on the original 2172 x 724 painting.
        void BarGuest(Customer guest,BarLayout layout,float y)
        {
            float x=layout.X(guest.seat),cushion=y+layout.Hip;
            if(guest.phase==Phase.Eating)
            {
                float mealScale=layout.scale*(layout.deck?1.42f:1);
                float reach=layout.deck?69:Math.Min(114,layout.scale*140);
                float plateX=Math.Min(x+reach,layout.width-36*mealScale);
                ServedMeal(guest,plateX,y+layout.bar+(layout.deck?35:42)*layout.scale-30*mealScale,
                    64*mealScale,60*mealScale);
            }
            int skin=guest.skin;
            // Match the standing landmark in this camera. Stool scale only sets the hip position.
            const float seatedFit=.94f;
            float scale=GuestSize(skin)*guestFits[skin].SeatRatio*seatedFit;
            cushion-=scale*45*(1-Mathf.Clamp(guest.seatedFor/.4f,0,1));
            AtTable(guest,x,cushion,scale*2.172f,true);
        }

        // Split the painting at its cream lip so cooks stay behind the counter.
#if ORBIT_DESKTOP
        const float BottomInset=0;
        void BarPainting(BarLayout layout,float y,bool foreground)
        {
            if(!foreground && layout.deck)
                Region(roomStyle.mini,0,y+layout.bar,600,layout.depth,0,486/1080f,5/6f,234/1080f);
            else if(!foreground)
            {
                Region(roomStyle.kitchen,0,y+layout.bar,layout.width,layout.Edge+1,0,BarLayout.WallUV,1,BarLayout.TrimUV-BarLayout.WallUV);
                Region(roomStyle.kitchen,0,y+layout.bar+layout.Edge,layout.width,layout.depth-layout.Edge+1,0,BarLayout.TrimUV,1,1-BarLayout.TrimUV);
            }
            if(foreground!=roomStyle.highBack)return;
            for(int i=0;i<3;i++)
                DrawStool(roomStyle,layout.X(i),y+layout.Hip,layout.horizontal,layout.scale);
        }
#endif
        float CounterY => Kitchen.bar;
        float CounterHeight => Kitchen.depth;
        void CloseKitchen()
        {
            RoomAmbience(1);
            for(int i=0;i<game.chefs;i++)
            {
                float x=Kitchen.ChefX(i,game.chefs);
                float size=StaffSize(game.CookSkin(i));
                float bar=Kitchen.PrepLine(size);
                float feet=bar+size*.23f;
                ChefMotion(i,x,bar,size);
                foreach(var g in game.guests)
                {
                    if(g.chef!=i) continue;
                    var dish=game.dishes[g.dish];
                    float y=Mathf.Max(297,feet-size*.86f-90);
                    Badge(x-86,y,172,75,Ink);
                    Image(dish.icon,x-53,y+8,49,46);
                    Text(x-28,y+3,105,26,$"{g.level}F · {g.seat+1}号桌",16,Gold);
                    Text(x-28,y+26,105,26,$"出餐 {Mathf.CeilToInt(g.time/(game.CookRate(g.chef)))} 秒",16,Cream);
                    Box(x-66,y+55,132,8,Navy,4);
                    Box(x-66,y+55,132*(1-g.time/(dish.cookSeconds*Diner.CookScale)),8,Mint,4);
                }
            }
#if ORBIT_DESKTOP
            BarPainting(Kitchen,0,false);
#endif
            for(int i=0;i<3;i++)
            {
                var g=Seated(i);
                if(g==null) continue;
                BarGuest(g,Kitchen,0);
                if(g.phase!=Phase.Eating) OrderBubble(g,SeatX(i),Math.Min(height-199,Kitchen.Hip+169*Kitchen.scale),188);
            }
#if ORBIT_DESKTOP
            BarPainting(Kitchen,0,true);
#endif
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
            // Leave room for the rear silhouette when waiting on the kitchen's right edge.
            float x=server || (focus==1 && job==null)?720-margin:(focus==1?740:660), feet=focus==1?SeatY(0):height*.39f;
            if(server && focus>1)
            {
                var waiter=(Server)p;
                x=waiter.RoomX;
                feet=height*waiter.RoomY;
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
            if(p.ride==Ride.Waiting) feet-=size*.06f;
            if(server && p.x<=Diner.Door) x=Mathf.Clamp(x,margin,720-margin);
            if(server) ServerMotion((Server)p,job,x,feet,size);
            else GuestTravel((Customer)p,x,feet,size);
        }

        void PlayerBar()
        {
            Box(0,-topInset,720,150+topInset,Ink);
            Box(0,82,720,68,ThemeId==0?Ink:Navy);
            if(ThemeId!=0){
                Box(0,82,720,68,Tint(.02f,.08f,.17f,night?.61f:.39f));
                Region("CabinRim",0,82,720,68,0,0,1,1);
            }
            Box(16,17,62,62,Mint,31);
            Region("Restaurant/Guests/Guest_Luma/South",14,20,66,52,.19f,.14f,.62f,.49f);
            Text(75,16,86,64,$"Lv.{game.level}",22,Gold);
            Box(439,20,2,51,Navy);
            Wallet(445,21,141,43,false);
            Icon(night?Symbol.Sun:Symbol.Moon,616,42,Holding(585,6,62,72)?43:51);
            HitBox(585,6,62,72,ToggleLight);
            Icon(Symbol.Settings,678,42,Holding(647,6,62,72)?39:46);
            HitBox(647,6,62,72,()=>OpenCrew(2));
        }

        void ToggleLight()
        {
            night=!night;
#if !ORBIT_DESKTOP
            PlayerPrefs.SetInt("ck.night",night?1:0);
            PlayerPrefs.Save();
#endif
        }

        void Header()
        {
            OverviewTop();
            PlayerBar();
            Text(176,7,248,43,$"{game.xp:N0} / {game.Goal:N0}  EXP",19,Cream);
            Box(182,53,236,13,Navy,6);
            Box(182,53,236f*Mathf.Clamp(game.xp/(float)game.Goal,0,1),13,Mint,6);
            Text(356,94,90,44,$"繁荣 {game.Prosperity}",16,Mint);
            Text(444,91,104,25,$"接待 {game.completed:N0}",15,Cream);
            Text(444,114,104,26,$"超时 {game.missed:N0}",15,Pink);
        }

        float DeckHeight(float available)=>game.Floors<3?Mathf.Min(350,available*.46f):
            Mathf.Clamp(available/(2+MiniRoom.KitchenRatio),276,400);

        void Restaurant()
        {
            int count = game.Floors;
            float available = bottom-150;
            bool detail = count == 1;
            float row=DeckHeight(available);
            float crown=detail?Mathf.Min(201,available*.247f):185;
            float keel=detail?Mathf.Min(159,available*.19f):142;
            bool stack=count>=3;
            float first=MiniRoom.StoolDeck(row);
            float rooms=row*(count-1)+first;
            float total=stack?rooms:rooms+crown+keel+24;
            scroll=Mathf.Clamp(scroll,0,Mathf.Max(0,total-available));
            float y=stack?150+Mathf.Min(0,available-rooms)+scroll-crown:
                162+Mathf.Max(0,(available-total)*.48f)-Mathf.Max(0,total-available)+scroll+Hover;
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
                if(f==1)row=first;
#if !ORBIT_DESKTOP
                bool visible=y+row>150 && y<bottom;
                if(floors[f-1].gameObject.activeSelf!=visible)floors[f-1].gameObject.SetActive(visible);
#endif
                if (y+row>150 && y<bottom)
                {
                    DrawFloor(f,y,row);
                    if(!stack)HullEdge(f,y,row);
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

        // The car sits behind the sliding leaves. Riders in the car are
        // occluded as the leaves close, while waiting actors stay in front.
        void LiftLayer(int floor,float top,LiftFrame gate,int frame)
        {
            // The final slot contains just the moulding, with a transparent opening.
            bool rim=frame==16;
            int style=Look(game.floorStyles[floor-1]);
            float y=gate.y+(rim?0:gate.h*93/344);
            float w=rim?gate.w:gate.w*112/144,h=rim?gate.h:gate.h*234/344;
            string asset=rim?"LiftRim":"LiftPanels";
            float u=rim?roomStyle.liftU:(frame*100+2)/1600f;
            float v=rim?roomStyle.liftV:(style*204+2)/2040f;
            float sw=rim?.2f:96/1600f,sh=rim?.5f:200/2040f;
#if ORBIT_DESKTOP
            Region(asset,LiftFrame.Center-w/2,top+y,w,h,u,v,sw,sh);
#else
            if(!panelFrames[style,frame])
            {
                var tex=Texture(asset);
                var rect=new Rect(u*tex.width,(1-v-sh)*tex.height,sw*tex.width,sh*tex.height);
                panelFrames[style,frame]=Sprite.Create(tex,rect,Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
            }
            if(activeSprites==starSprites.Count)starSprites.Add(new GameObject("LiftPanels").AddComponent<SpriteRenderer>());
            var sr=starSprites[activeSprites++];
            sr.enabled=true;
            sr.sprite=panelFrames[style,frame];
            sr.transform.SetParent(currentFloor.doorOpen.transform.parent,false);
            sr.transform.localRotation=Quaternion.identity;
            sr.flipX=false;
            sr.sortingOrder=rim?69:68;
            RestaurantFloor.Fit(sr,LiftFrame.Center,y,w,h);
#endif
        }
#if !ORBIT_DESKTOP
        readonly Sprite[,] panelFrames=new Sprite[10,17];
#endif
        void DrawFloor(int f,float y,float h)
        {
            roomStyle=suites[Look(game.floorStyles[f-1])];
            bool kitchen=f==1;
            var layout=new BarLayout(h,true);
            var frame=new RoomFrame(kitchen,false,h,0);
            var gate=new LiftFrame(h,kitchen);
#if ORBIT_DESKTOP
            Region(roomStyle.mini,0,y,600,frame.wall,frame.u,frame.v,frame.sw,frame.sh);
            Region(roomStyle.mini,600,y,120,h,5/6f,kitchen?1/3f:0,1/6f,1/3f);
            if(!kitchen)Region(roomStyle.mini,0,y+frame.wall,600,h-frame.wall,0,1/3f,5/6f,126/1080f);
            bool open=game.lift.IsOpen(f);
            Region(roomStyle.door,gate.x,y+gate.y,gate.w,gate.h,roomStyle.liftU,roomStyle.DoorV(open),roomStyle.DoorW,roomStyle.DoorH);
#else
            ShowFloor(f,y,h,false);
#endif
            if(f==2)PhotoWall(frame,false,y);
            Box(0,y,720,4,Hex(0xe3ceaa));
            Badge(7,y+19,80,52,Cream);
            Text(7,y+19,80,52,f+"F",30,Ink);
            var lift=game.lift;
            if(lift.IsOpen(f))
            {
                bool inside=BoardLift(f,y,gate);
                int slide=(int)(lift.DoorFraction(tick)*16+.5f);
                if(slide<16)LiftLayer(f,y,gate,slide);
                if(inside)LiftLayer(f,y,gate,16);
            }
            bool here=lift.LitFloor==f;
            float lampY=y+gate.y+gate.w*.34f;
            if(here)
            {
                Box(LiftFrame.Center-32,lampY-17,64,34,Tint(1,.77f,.21f,.34f),17);
                Box(LiftFrame.Center-28,lampY-14,56,28,Hex(0xffe26c),14);
            }
            Text(LiftFrame.Center-36,lampY-19,72,38,f+"F",here?23:21,here?Ink:Hex(0xb9c9db));
            if(kitchen)
            {
                for(int i=0;i<game.chefs;i++)
                {
                    float x=layout.ChefX(i,game.chefs);
                    float size=StaffSize(game.CookSkin(i),1.36f,h*.602f);
                    ChefMotion(i,x,y+layout.PrepLine(size),size);
                    foreach (var g in game.guests)
                    {
                        if(g.chef!=i) continue;
                        var d=game.dishes[g.dish];
                        Badge(x-58,y+10,116,41,Ink);
                        Image(d.icon,x-32,y+12,41,36);
                        Text(x-11,y+10,65,41,Mathf.CeilToInt(g.time/game.CookRate(i))+"s",20,Cream);
                    }
                }
#if ORBIT_DESKTOP
                BarPainting(layout,y,false);
            }
            else
            {
                const float s=MiniRoom.TableScale;
                const float chair=DiningLayout.ChairWidth*s/MiniRoom.HullScale;
                for(int i=0;i<4;i++)
                {
                    Region(roomStyle.furniture,MiniRoom.TableX(i)-160*s,y+MiniRoom.Anchor(h)+78*s,320*s,48*s,20/720f,472/540f,320/720f,48/540f);
                    Furniture(roomStyle,MiniRoom.TableX(i)-chair/2,y+MiniRoom.Anchor(h)-156*s,chair,248*s,false);
                }
            }
#else
            }
#endif
            foreach(var g in game.guests)
            {
                if(g.floor!=f || g.ride==Ride.Inside || g.phase==Phase.Arriving || g.phase==Phase.Leaving) continue;
                float x=MiniRoom.TableX(g.seat);
                if(kitchen)BarGuest(g,layout,y);
                else
                {
                    float size=GuestSize(g.skin);
                    SeatedMotion(g,x,DiningLayout.SeatedFeet(y+MiniRoom.Anchor(h),size,MiniRoom.TableScale),size);
                }
            }
#if ORBIT_DESKTOP
            if(kitchen)BarPainting(layout,y,true);
            else
                for(int i=0;i<4;i++)
                {
                    float x=MiniRoom.TableX(i), table=y+MiniRoom.Anchor(h);
                    const float s=MiniRoom.TableScale;
                    const float desk=256*s/MiniRoom.HullScale;
                    Furniture(roomStyle,x-desk/2,table+DiningLayout.DeskTop*s,desk,DiningLayout.DeskHeight*s,true);
                }
#endif
            if(!kitchen)
            {
                for(int i=0;i<4;i++)
                {
                    float plaqueX=MiniRoom.TableX(i)-24,plaqueY=y+MiniRoom.Anchor(h)+DiningLayout.NumberY*MiniRoom.TableScale;
                    Box(plaqueX-2,plaqueY-2,52,31,Gold,12);
                    Box(plaqueX,plaqueY,48,27,Ink,10);
                    Text(plaqueX,plaqueY,48,27,"0"+(i+1),19,Hex(0xffe5a2));
                }
            }
            foreach(var g in game.guests)
            {
                if(g.floor!=f || g.ride==Ride.Inside) continue;
                float x=g.x*7.2f;
                if(g.phase==Phase.Arriving || g.phase==Phase.Leaving)
                {
                    if(g.level==f)
                    {
                        // Blend from the lift to the painted seat without changing simulation distances.
                        float approach=Mathf.Clamp((Diner.Door-g.x)/(Diner.Door-g.Table),0,1);
                        x+=((kitchen?layout.X(g.seat):MiniRoom.TableX(g.seat))-g.Table*7.2f)*approach;
                    }
                    gate.Place(g,h*.95f,DeckSize(g,gate),tick,ref x,out float walkingSize,out float feet);
                    GuestTravel(g,x,y+feet,walkingSize);
                    continue;
                }
                if(g.phase==Phase.Eating)
                {
                    if(!kitchen)ServedMeal(g,MiniRoom.TableX(g.seat),y+MiniRoom.Anchor(h)+DiningLayout.Surface*MiniRoom.TableScale-26,44,34);
                    continue;
                }
                float by=y+h*(kitchen?.45f:.12f);
                if(kitchen) x=layout.X(g.seat)+67;
                else x=MiniRoom.TableX(g.seat)+(g.seat==0?32:0);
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

                Customer job=null;
                if(w.job!=0)
                    foreach(var g in game.guests)
                        if(g.id==w.job) { job=g; break; }
                if(job!=null && job.level==f && !kitchen){
                    float remaining=Math.Abs(w.x-job.Table-8);
                    x+=(MiniRoom.TableX(job.seat)-job.Table*7.2f)*Mathf.Clamp(1-remaining/16,0,1);
                }
                gate.Place(w,h*(kitchen?.864f:.96f),DeckSize(w,gate),tick,ref x,out float size,out float feet);
                ServerMotion(w,job,x,y+feet,size);
            }
            Box(0,y+h-9,720,9,Hex(0xf2e1bf));
            Box(0,y+h-11,720,2,Hex(0xfff8db));
            if(f>game.Open)
            {
                Box(0,y,720,h,Tint(.04f,.04f,.15f,.68f));
                Text(0,y,720,h,$"{f}F  ·  上阵服务员后开放",28,Cream);
            }
        }

        void Footer()
        {
            Box(0,bottom,720,56,Paper);
            Box(0,bottom,720,2,Line);
            Text(18,bottom+3,327,52,"总览   ·   点击楼层查看",21,Ink,true);
            Box(318,bottom+14,2,27,Line);
            var lift=game.lift;
            Text(324,bottom+4,390,42,"电梯  "+lift.trip+"    "+lift.last,19,Sea);
            Box(392,bottom+46,286,4,Line,2);
            Box(392+276*(lift.Position-1)/Mathf.Max(1,game.Floors-1),bottom+42,12,12,Sea,6);
            Navigation();
        }

        void Navigation()
        {
            Button(focus==0?548:16,94,153,44,"副本",Mint,OpenStars,21,Symbol.Rocket);
            bool resume=game.tour!=null&&game.tour.started;
            string tourTitle=(resume?"继续开席":"一笔开席")+" "+(game.tourCleared+1);
            Button(focus==0?16:188,94,focus==0?228:246,44,tourTitle,Gold,EnterTour,tourTitle.Length>10?18:22,Symbol.Dish);
            Button(focus==0?251:450,94,focus==0?101:143,44,"相册",Cream,OpenAlbum,21,Symbol.Book);
            float y=height-112;
            Box(0,y,720,112+BottomInset,Paper);
            Box(0,y,720,3,Line);
            Box(21,y+9,138,95,Mint,26);
#if ORBIT_DESKTOP
            void Tab(int index,string title,Symbol icon,Action action)
            {
                float x=index*180;
                HitBox(x,y,180,112,action);
                float dy=Holding(x,y,180,112)?3:0;
                Icon(icon,x+90,y+38+dy,62);
                Text(x,y+64+dy,180,36,title,23,Ink);
            }
            Tab(0,focus==0?"单层":"总览",focus==0?Symbol.Dish:Symbol.Diner,()=>focus=focus==0?1:0);
            Tab(1,"员工",Symbol.Hat,()=>OpenCrew(0));
            Tab(2,"菜谱",Symbol.Book,()=>OpenList(2));
            Tab(3,"商店",Symbol.Crate,()=>OpenList(3));
#else
            panels[0].ShowNavigation(focus==0);
#endif
        }
    }
}

