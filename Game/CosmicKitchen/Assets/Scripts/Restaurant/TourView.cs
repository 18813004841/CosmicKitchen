using System;
using System.Collections.Generic;
#if ORBIT_DESKTOP
using Color=System.Drawing.Color;
#else
using UnityEngine;
#endif

namespace CosmicKitchen
{
    public sealed partial class RestaurantMainScene
    {
        const int TourPage=6;
        const int AlbumPage=7, PhotosPerPage=6, StagesPerPhoto=5;
        // The launch collection is complimentary. Later destinations follow saved progress.
        const int GiftPhotos=30;
        static readonly string[] Destinations={
            "赤砂双月","珊瑚浅湾","风龙群岛","星灯菇林","极光雪原",
            "鲸歌深渊","蜂蜜云海","镜湖花雨","熔糖火山","水母夜航",
            "琥珀沙丘","翡翠雨谷","贝壳剧场","流星营地","汽泡海岸",
            "赤枫天桥","紫晶洞窟","浮莲水乡","月面球场","彩虹瀑布",
            "星轨列车","薄荷冰宫","向日葵星田","遗迹绿洲","霓虹夜市",
            "绯红潮汐","蒲公英山丘","星环滑道","烟火港湾","银河野餐"
        };
        int VisitedStops=>Math.Min(Destinations.Length,game.tourCleared/StagesPerPhoto);
        int PhotoCount=>Math.Min(Destinations.Length,Math.Max(GiftPhotos,VisitedStops));
        static bool IsPhotoStop(int stage)=>stage>0&&stage%StagesPerPhoto==0&&stage/StagesPerPhoto<=Destinations.Length;
        int albumSheet,photo=-1;
        const float ShutterAt=.62f, StampAt=1.55f, SnapshotEnd=2.12f;
        float snapshotTime=SnapshotEnd;
        static string PhotoKey(int index,bool thumb=false)
            =>"TourAlbum/"+(thumb?"Thumb":"")+(index+1).ToString("00");

        void SelectPhoto(int index)
        {
            if(index>=PhotoCount)return;
            if(photo==index)return;
            // Only retain the current full-resolution print while paging.
            if(photo>=0)
            {
                string key=PhotoKey(photo);
#if ORBIT_DESKTOP
                if(images.TryGetValue(key,out var bitmap)){images.Remove(key);bitmap.Dispose();}
#else
                if(art.TryGetValue(key,out var texture)){art.Remove(key);if(texture)Resources.UnloadAsset(texture);}
#endif
            }
            photo=index;
            snapshotTime=SnapshotEnd;
            if(index>=0)albumSheet=index/PhotosPerPage;
        }
        void OpenAlbum()
        {
            if(page!=0)return;
            page=AlbumPage;
            albumSheet=0;
            SelectPhoto(-1);
        }
        void AlbumBack()
        {
            if(photo>=0)SelectPhoto(-1);
            else page=0;
        }
        void JournalBackground()
        {
#if ORBIT_DESKTOP
            Region("TravelJournal",0,-topInset,720,height+topInset,0,0,1,1);
#else
            ui.Picture(Texture("TravelJournal"),new Rect(0,0,1,1),0,-topInset,720,height+topInset+BottomInset,clipToSafeArea:false);
#endif
        }
        void AlbumPanel()
        {
            JournalBackground();
            if(photo>=0){PhotoPanel();return;}
            int count=PhotoCount,pages=Math.Max(1,(count+PhotosPerPage-1)/PhotosPerPage);
            float pitch=Math.Min(305,(height-238)/3),top=(height-3*pitch)/2+14;
            Button(25,top-117,126,62,"回店",Mint,AlbumBack,24);
            Text(158,top-130,404,64,"星际旅行相册",37,Ink);
            Badge(556,top-110,142,48,Ink);
            Text(556,top-110,142,48,count+" / "+Destinations.Length+" 张",22,Cream);
            Text(90,top-68,540,49,"一笔开席  ·  每 5 关打卡一站",22,Hex(0x774129));
            if(count==0)Text(0,height/2-30,720,60,"通过第 5 关，收下第一张合影",26,Ink);
            for(int slot=0;slot<PhotosPerPage;slot++)
            {
                int index=albumSheet*PhotosPerPage+slot;
                if(index>=count)break;
                float x=26+slot%2*342,y=top+slot/2*pitch;
                HitBox(x,y,326,254,()=>SelectPhoto(index));
                if(Holding(x,y,326,254))y+=4;
                Box(x,y+6,326,254,Tint(.38f,.16f,.04f,.31f),16);
                Box(x,y,326,254,Hex(0xfffcf3),16);
                Image(PhotoKey(index,true),x+163,y+10,306,204);
                Text(x+14,y+214,180,40,Destinations[index],22,Ink,true);
                Text(x+193,y+214,130,40,"第 "+((index+1)*StagesPerPhoto)+" 关",19,Sea);
            }
            float nav=top+pitch*3+7;
            Button(58,nav,189,65,"‹   上一页",Mint,albumSheet>0?(Action)(()=>albumSheet--):null,23);
            Text(247,nav,226,65,(albumSheet+1)+"  /  "+pages,25,Ink);
            Button(473,nav,189,65,"下一页   ›",Gold,albumSheet+1<pages?(Action)(()=>albumSheet++):null,23);
        }
        void PhotoPanel()
        {
            float y=height/2-230;
            int number=photo+1;
            Text(0,y-164,720,54,"星际旅行相册  ·  "+number+" / "+PhotoCount,25,Hex(0x774129));
            Text(0,y-111,720,84,Destinations[photo],46,Ink);
            Box(7,y-1,706,480,Tint(.38f,.16f,.04f,.31f),12);
            Box(7,y-9,706,480,Cream,12);
            Image(PhotoKey(photo),360,y,690,460);
            HitBox(15,y,690,460,()=>SelectPhoto(-1));
            Button(26,y+518,194,72,"‹   上一张",Mint,()=>SelectPhoto((photo+PhotoCount-1)%PhotoCount),24);
            Button(245,y+518,230,72,"返回相册",Cream,AlbumBack,25);
            Button(500,y+518,194,72,"下一张   ›",Gold,()=>SelectPhoto((photo+1)%PhotoCount),24);
        }
        void SnapshotPanel()
        {
            JournalBackground();
            float t=snapshotTime,mid=height/2;
            float Progress(float start,float duration)=>Mathf.Clamp((t-start)/duration,0,1);
            bool aiming=t<ShutterAt;
            if(t<SnapshotEnd)
            {
                HitBox(0,0,720,height,()=>snapshotTime=SnapshotEnd);
                Text(0,mid+394,720,52,"轻触跳过",21,Ink);
            }
            if(aiming)
            {
                float focusIn=Progress(0,.45f);
                float inset=10+35*(1-focusIn)*(1-focusIn);
                Badge(228,mid-365,264,68,Ink);
                Box(255,mid-341,20,20,Pink,10);
                Text(275,mid-365,198,68,"准备拍照",28,Cream);
                Box(0,mid-244,720,488,Ink);
                Color mark=focusIn<1?Cream:Mint;
                // Focus the camera first. The print is drawn only after the flash.
                float lift=mid+16*(1-focusIn)*(1-focusIn);
                Box(272,lift-109,57,34,Gold,10);
                Box(234,lift-88,252,182,Cream,29);
                Box(234,lift-31,252,92,Hex(0xf27454));
                Box(419,lift-69,45,23,Ink,7);
                Box(425,lift-64,33,13,mark,4);
                float radius=68+15*(1-focusIn);
                void Lens(float r,Color color)=>Box(360-r,lift+9-r,r*2,r*2,color,r);
                Lens(radius+7,Ink);
                Lens(radius,mark);
                Lens(radius-8,Hex(0x285075));
                Lens(radius-19,Ink);
                Lens(radius-33,Hex(0x157484));
                Lens(radius-41,Ink);
                Box(326,lift-28,26,26,Cream,13);
                Box(373,lift+22,12,12,Mint,6);
                for(int i=0;i<4;i++)
                {
                    bool right=i%2==1,lower=i>=2;
                    float x=right?720-inset:inset,edge=mid+(lower?1:-1)*(240-inset);
                    Box(x-(right?57:0),edge-(lower?7:0),57,7,mark,3);
                    Box(x-(right?7:0),edge-(lower?57:0),7,57,mark,3);
                }
                float close=244*Progress(ShutterAt-.09f,.09f);
                Box(0,mid-244,720,close,Ink);
                Box(0,mid+244-close,720,close,Ink);
                Text(0,mid+270,720,64,Destinations[photo],34,Ink);
                return;
            }

            // The print settles onto the paper while the exposure clears.
            float drop=Progress(ShutterAt,.78f);
            float y=mid-270-210*(float)(Math.Exp(-5*drop)*Math.Cos(8*drop))*(1-drop);
            Text(0,mid-386,720,78,t<StampAt?"照片显影中":"获得旅行合影",40,Ink);
            Box(24,y+10,672,536,Tint(.38f,.16f,.04f,.32f),14);
            Box(24,y,672,536,Hex(0xfffcf3),14);
            float haze=1-Progress(ShutterAt+.07f,.67f);
            if(haze<1)Image(PhotoKey(photo),360,y+15,642,428);
            if(haze>0)Box(39,y+15,642,428,Tint(1,.95f,.83f,haze));
            Text(53,y+449,345,78,Destinations[photo],34,Ink,true);
            if(t>=StampAt)
            {
                float scale=1+.34f*(float)Math.Pow(1-Progress(StampAt,.14f),2);
                Color stamp=Hex(0xc34331);
                Box(551-108*scale,y+488-29*scale,216*scale,58*scale,stamp,13);
                Box(551-104*scale,y+488-25*scale,208*scale,50*scale,Hex(0xfffcf3),10);
                Text(401,y+449,300,78,"第 "+((photo+1)*StagesPerPhoto)+" 关  ·  已打卡",(int)(22*scale),stamp);
                float burst=Progress(StampAt+.09f,.48f);
                if(!economyMode&&burst>0&&burst<1)
                    for(int i=0;i<10;i++)
                    {
                        double a=i*Math.PI/5;
                        float r=58+burst*113;
                        Icon(Symbol.Star,551+r*(float)Math.Cos(a),y+488+r*(float)Math.Sin(a),38*(float)Math.Sin(Math.PI*burst));
                    }
            }
            float flash=1-Progress(ShutterAt,.24f);
            if(flash>0)Box(0,0,720,height,Tint(1,.99f,.94f,.88f*flash*flash));
            if(t>=SnapshotEnd)
            {
                HitBox(24,y,672,536,()=>SelectPhoto(-1));
                Button(162,mid+290,396,77,"收下合影，查看结算",Gold,()=>SelectPhoto(-1),26);
            }
        }
        static readonly string[] Hosts={"Luma","Yan","Jinjin","Bobo","AuntGu"};
        static readonly string[] GuestLines={
            "露玛   能让我给开店第一份沙拉拍张照吗？",
            "阿焰   我看了露玛的照片，汉堡也来一份！",
            "金金   我抢到了最后一个座位！有披萨吗？",
            "露玛   下次波波也来，能给他留一把椅子吗？",
            "波波   我带了月薯！终于能一起吃饭了。"
        };
        static readonly int[] OpeningHost={0,1,2,0,3};
        static readonly int[] SkyIndex={0,1,3,2,4};
        static readonly uint[] Theme={0x11676b,0x5551a3,0x9c4036,0x2465a1,0x873f77};
        TourBoard table;
        TourReceipt receipt;
        bool tourPaused,tourMap,tourTouch;
        float tourX,tourY,flyTime,flyX,flyY;
        int lastTile,flyDish;
        int[] hintRoute;
        int hintDish=-1;
        string tourNote;
        float noteTime;

        // One logical coordinate system for rendering, taps, and interpolated drags.
        struct TableLayout
        {
            public float menuTop,row,gridTop,pitch,x,side;
            public int cols;
            public bool shortScreen;
            public TableLayout(float height,TourBoard b)
            {
                shortScreen=height<1150;
                menuTop=shortScreen?164:235+Math.Min(95,(height-1150)*.24f);
                row=shortScreen?91:111;
                cols=Math.Min(3,b.menu.Length==4?2:b.menu.Length);
                int rows=(b.menu.Length+cols-1)/cols;
                float minY=menuTop+row*rows+13;
                float space=height-171-minY;
                side=Math.Min(650,space);
                gridTop=minY+(space-side)*.48f;
                pitch=side/b.size;
                x=(720-side)/2;
            }
            public float X(int i,int n)=>x+(i%n+.5f)*pitch;
            public float Y(int i,int n)=>gridTop+(i/n+.5f)*pitch;
            public int Pick(float px,float py,int n,bool first)
            {
                if(px<x||px>=x+side||py<gridTop||py>=gridTop+side)return -1;
                int i=(int)((py-gridTop)/pitch)*n+(int)((px-x)/pitch);
                if(i<0||i>=n*n)return -1;
                float dx=px-X(i,n),dy=py-Y(i,n);
                return first||dx*dx+dy*dy<pitch*pitch*.19f?i:-1;
            }
        }

        void ResetTourView()
        {
            SelectPhoto(-1);
            table=null;receipt=null;tourPaused=tourMap=tourTouch=false;
            flyTime=noteTime=0;lastTile=hintDish=-1;hintRoute=null;
        }
        void EnterTour()
        {
            if(page!=0&&page!=TourPage)return;
            ResetTourView();
            page=TourPage;
            table=game.OpenTour();
            tourPaused=table.started;
            if(!table.started&&table.stage==1)TourHint(0);
            Save();
        }
        void ExitTour()
        {
            if(game.tour!=null&&!game.tour.started)game.tour=null;
            ResetTourView();
            page=game.pendingCoins+game.pendingXp>0?4:0;
            Save();
        }
        void TourBack()
        {
            if(photo>=0){SelectPhoto(-1);return;}
            if(tourMap){tourMap=false;return;}
            if(receipt!=null||!table.started){ExitTour();return;}
            tourPaused=!tourPaused;
            tourTouch=false;
        }
        void SuspendTour()
        {
            tourTouch=false;
            if(page!=TourPage||receipt!=null||!table.started)return;
            tourPaused=true;
            Save();
        }
        void FinishTour()
        {
            if(receipt!=null)return;
            receipt=game.SettleTour(table);
            if(receipt!=null&&receipt.Won&&IsPhotoStop(table.stage))
            {
                SelectPhoto(table.stage/StagesPerPhoto-1);
                snapshotTime=0;
            }
            tourTouch=false;
            Sound(table.Full?3:0);
            Save();
        }
        void AdvanceTour(float delta)
        {
            if(page!=TourPage)return;
            if(snapshotTime<SnapshotEnd&&delta>flyTime)
            {
                float before=snapshotTime;
                snapshotTime=Math.Min(SnapshotEnd,before+(delta-flyTime));
                if(before<ShutterAt&&snapshotTime>=ShutterAt)Sound(4);
                if(before<StampAt&&snapshotTime>=StampAt)Sound(2);
            }
            flyTime=Math.Max(0,flyTime-delta);
            noteTime=Math.Max(0,noteTime-delta);
            if(receipt!=null||tourPaused||tourMap)return;
            table.Tick(delta);
            if(table.left<=0)FinishTour();
        }
        void Note(string s){tourNote=s;noteTime=1.5f;}
        void ClearHint(){hintDish=-1;hintRoute=null;noteTime=0;}
        void TourHint(int slot)
        {
            if(receipt!=null||tourMap||tourPaused)return;
            if(hintRoute!=null&&(slot==-1||hintDish==slot)){ClearHint();return;}
            if(slot<0)
            {
                for(int i=0;i<table.menu.Length;i++)if(!table.Done(i)){
                    if(slot<0)slot=i;
                    if(table.Hint(i,true)!=null){slot=i;break;}
                }
            }
            if(slot<0||table.Done(slot))return;
            var route=table.Hint(slot,true);
            if(route==null){table.Clear();route=table.Hint(slot,false);}
            table.usedHint=true;
            hintRoute=route;hintDish=slot;noteTime=0;
        }
        bool TourPointer(float x,float y,bool first)
        {
            if(page!=TourPage||table==null||tourPaused||tourMap||receipt!=null)return false;
            var layout=new TableLayout(height,table);
            if(first)
            {
                lastTile=-1;
                tourTouch=layout.Pick(x,y,table.size,true)>=0;
                tourX=x;tourY=y;
            }
            if(!tourTouch)return false;
            float dx=x-tourX,dy=y-tourY;
            int steps=Math.Max(1,Mathf.CeilToInt(Math.Max(Math.Abs(dx),Math.Abs(dy))/(layout.pitch*.24f)));
            for(int i=1;i<=steps&&tourTouch;i++)
            {
                int tile=layout.Pick(tourX+dx*i/steps,tourY+dy*i/steps,table.size,first);
                if(tile<0||tile==lastTile)continue;
                lastTile=tile;
                bool started=table.started;
                int slot=table.Pick(tile,!first);
                noteTime=0;
                if(slot>=0)
                {
                    ClearHint();
                    flyTime=.38f;flyDish=slot;
                    flyX=layout.X(tile,table.size);flyY=layout.Y(tile,table.size);
                    if(table.Full){FinishTour();break;}
                    Note(game.dishes[table.menu[slot]].label+" 上桌！"+(table.carry?"可从亮格接下一道":"换个起点继续"));
                    Sound(2);Save();
                }
                else
                {
                    if(hintRoute!=null){
                        for(int k=0;k<table.trail.Length;k++)
                            if(k>=hintRoute.Length||table.trail[k]!=hintRoute[k]){ClearHint();break;}
                    }
                    if(slot==-2)Note("这一步接不上 · 点菜牌看路线");
                    else if(first||!economyMode)Sound(1);
                    if(!started)Save();
                }
            }
            tourX=x;tourY=y;
            return true;
        }

        void TourPanel()
        {
            if(photo>=0&&flyTime<=0){SnapshotPanel();return;}
            var b=table;
            string sky="OrbitSky"+SkyIndex[b.World];
#if ORBIT_DESKTOP
            Region(sky,0,-topInset,720,height+topInset,0,0,1,1);
#else
            ui.Picture(Texture(sky),new Rect(0,0,1,1),0,-topInset,720,height+topInset+BottomInset,clipToSafeArea:false);
#endif
            Box(0,0,720,height,Tint(.035f,.06f,.19f,.55f));
            if(tourMap){TourAtlas();return;}
            if(receipt!=null&&flyTime<=0){TourSummary();return;}
            if(tourPaused){TourBreak();return;}
            var area=new TableLayout(height,b);
            bool live=receipt==null;
            Box(0,0,720,154,Ink);
            Region("CabinRim",0,0,720,82,0,0,1,1);
            Button(18,21,120,59,"回店",Mint,live?(Action)ExitTour:null,23);
            Text(149,6,365,41,b.Location,b.stage>100?21:24,Mint);
            Text(142,40,386,48,"第 "+b.stage+" 关 · "+b.Title,b.stage>999?23:28,Cream);
            Wallet(530,23,173,57);
            int time=Mathf.CeilToInt(b.left);
            Color timeColor=time<=10?Pink:Gold;
            Text(13,89,140,53,(time/60).ToString("00")+":"+(time%60).ToString("00"),34,timeColor);
            Text(146,89,156,53,$"出餐 {b.Count}/{b.menu.Length}",24,Cream);
            Text(309,89,195,53,b.combo>=2?b.combo+" 道连做！":game.tourStreak+" 连胜",24,Mint);
            Button(534,91,165,48,"巡演地图",Gold,live?(Action)(()=>{tourTouch=false;tourMap=true;}):null,21);
            Box(0,151,720,8,Navy);
            Box(0,151,720*b.left/b.seconds,8,timeColor);
            if(!area.shortScreen)
            {
                float h=area.menuTop-173;
                Box(16,166,688,h,Hex(Theme[b.World]),22);
                int who=b.stage<=5?OpeningHost[b.stage-1]:b.World;
                float s=Math.Min(h*1.4f,116);
                Image("Restaurant/Guests/Guest_"+Hosts[who]+"/South",65,166+(h-s)*.5f,s,s);
                string text=b.stage<=5?GuestLines[b.stage-1]:"加餐  ·  "+b.Goal+"    经验 +20%";
                Text(110,166,570,h,text,22,Cream,true);
            }
            for(int i=0;i<b.menu.Length;i++)TourTicket(area,i,live);
            TourGrid(area);
            float foot=height-152;
            Box(0,foot-5,720,158,Ink);
            string help=TourHelp();
            Text(9,foot,702,54,help,help.Length>25?19:22,Cream);
            Button(17,foot+63,155,66,hintRoute==null?"看提示":"收起提示",Mint,live?(Action)(()=>TourHint(-1)):null,23);
            Button(188,foot+63,163,66,"重新起笔",Cream,live&&b.trail.Length>0?(Action)(()=>{b.Clear();ClearHint();}):null,23);
            if(b.started)
            {
                Icon(Symbol.Coin,391,foot+95,47);
                Text(408,foot+64,128,63,"+"+b.price,25,Gold);
                Button(545,foot+63,156,66,"暂停",Gold,live?(Action)TourBack:null,24);
            }
            else Button(367,foot+63,334,66,"开席   +"+b.price+" 金币",Gold,StartTable,25,Symbol.Coin);
            if(flyTime>0&&!economyMode)
            {
                float t=1-flyTime/.38f;
                float tx=TicketX(area,flyDish),ty=area.menuTop+area.row*(flyDish/area.cols+.5f);
                float side=103-46*t;
                Image(game.dishes[b.menu[flyDish]].icon,flyX+(tx-flyX)*t,flyY+(ty-flyY)*t-90*t*(1-t)-side/2,side,side);
            }
        }
        void StartTable()
        {
            if(page!=TourPage||receipt!=null||table.started)return;
            table.started=true;Save();
        }
        string TourHelp()
        {
            if(noteTime>0)return tourNote;
            if(hintRoute!=null)return "按数字横竖连食材 · 可滑动或点选 · "+(table.started?"食材可复用":"起笔才计时");
            if(!table.started&&height<1150&&table.stage>5)return "加餐 · "+table.Goal+"   经验 +20%";
            if(!table.started)return table.stage==2?"试试用同一片生菜，先做沙拉再接汉堡":
                table.stage==5?"一颗番茄做三道菜，别忘了阿焰的汉堡":
                "巡演供料 · 食材可复用 · 点菜牌看路线"+(table.chefSeconds>0?" · 厨师 +"+table.chefSeconds+"秒":"");
            if(table.carry&&table.trail.Length==1)return "沿亮格连做，或重新起笔 · 食材不限量";
            if(table.trail.Length>0){
                int count=0,index=-1;
                for(int i=0;i<table.menu.Length;i++)if(table.Matches(i,table.trail)){count++;index=i;}
                if(count==1){
                    var dish=game.dishes[table.menu[index]];
                    var missing=new List<string>();
                    foreach(var p in dish.ingredients)if(!table.Contains(p.index))missing.Add(game.foods[p.index].label);
                    string msg=dish.label+" · 还差 "+string.Join("、",missing);
                    if(msg.Length<=30)return msg;
                }
                return "选中 "+table.trail.Length+" 种食材 · 可接 "+count+" 道菜";
            }
            return "横竖连相邻食材 · 顺序不限 · 点菜牌看路线";
        }
        float TicketX(TableLayout l,int order)
        {
            int slots=Math.Min(l.cols,table.menu.Length-order/l.cols*l.cols);
            return 360+(order%l.cols+.5f-slots*.5f)*(688f/l.cols);
        }
        void TourTicket(TableLayout area,int i,bool live)
        {
            var b=table;
            var dish=game.dishes[b.menu[i]];
            float w=688f/area.cols-9,cx=TicketX(area,i),x=cx-w/2,y=area.menuTop+area.row*(i/area.cols),h=area.row-10;
            bool done=b.Done(i);
            bool possible=b.trail.Length>0&&b.Matches(i,b.trail);
            Box(x-3,y-3,w+6,h+9,i==hintDish?Gold:Ink,22);
            Box(x,y,w,h,done?Mint:possible?Hex(0xffe79d):Paper,20);
            float side=area.shortScreen?39:48;
            int font=dish.label.Length>=7?18:21;
            float start=cx-(side+font*dish.label.Length)*.5f;
            Image(dish.icon,start+side/2,y+1,side,side);
            Text(start+side+1,y,font*dish.label.Length+12,side,dish.label,font,Ink,true);
            if(done){Text(x,y+side-1,w,h-side,"已上桌",21,Sea);return;}
            var parts=dish.ingredients;
            float size=Math.Min((w-8)/parts.Length,area.shortScreen?37:45);
            for(int j=0;j<parts.Length;j++)
            {
                int k=parts[j].index;
                float px=cx+size*(j+.5f-parts.Length*.5f);
                bool used=possible&&b.Contains(k);
                Box(px-size*.47f,y+side,size*.94f,size*.94f,used?Sea:Line,size*.47f);
                Image(game.foods[k].icon,px,y+side+2,size-6,size-6);
            }
            int ticket=i;
            if(live)HitBox(x,y,w,h,()=>TourHint(ticket));
        }
        void ConnectTiles(TableLayout area,int[] p,Color color,float width)
        {
            for(int k=1;k<p.Length;k++){
                float x=area.X(p[k-1],table.size),y=area.Y(p[k-1],table.size);
                float endX=area.X(p[k],table.size),endY=area.Y(p[k],table.size);
                Box(Math.Min(x,endX)-width/2,Math.Min(y,endY)-width/2,Math.Abs(endX-x)+width,Math.Abs(endY-y)+width,color,width/2);
            }
        }
        void TourGrid(TableLayout area)
        {
            var b=table;
            float left=area.x,top=area.gridTop,side=area.side,step=area.pitch;
            Box(left-12,top-12,side+24,side+24,Ink,36);
            Box(left-9,top-9,side+18,side+18,Gold,33);
            Box(left-6,top-6,side+12,side+12,Navy,30);
            for(int i=0;i<b.size;i++)
            {
                float a=step*(i+.5f);
                Box(left+a-2,top+step/2,4,side-step,Hex(0x406286));
                Box(left+step/2,top+a-2,side-step,4,Hex(0x406286));
            }
            if(hintRoute!=null)ConnectTiles(area,hintRoute,Mint,9);
            ConnectTiles(area,b.trail,Gold,14);
            float radius=Math.Min(70,step*.385f);
            for(int i=0;i<b.cells.Length;i++){
                float x=area.X(i,b.size),y=area.Y(i,b.size),r=radius;
                int guide=hintRoute==null?-1:Array.IndexOf(hintRoute,i);
                int picked=Array.IndexOf(b.trail,i);
                bool end=picked>=0&&picked==b.trail.Length-1;
                if(end)r*=1.09f;
                Box(x-r,y-r+4,2*r,2*r,Ink,r);
                Box(x-r,y-r,2*r,2*r,picked>=0?Gold:guide>=0?Mint:Hex(0x78a2cf),r);
                if(end||picked>=0)Box(x-r+4,y-r+4,r*2-8,r*2-8,end?Mint:Paper,r-4);
                else Image("CabinPlate",x,y-r+3,r*2-6,r*2-6);
                Image(game.foods[b.cells[i]].icon,x,y-r*.74f,r*1.48f,r*1.48f);
                if(guide>=0){
                    float u=x+r*.57f,v=y-r*.66f;
                    Box(u-16,v-16,32,32,Ink,16);
                    Box(u-14,v-14,28,28,picked>=0?Gold:Mint,14);
                    Text(u-15,v-16,30,32,(guide+1).ToString(),20,Ink);
                }
            }
        }
        void TourBreak()
        {
            float y=height/2-245;
            Box(42,y,636,490,Ink,38);
            Text(60,y+28,600,65,"一笔开席 · 已暂停",34,Gold);
            Text(60,y+105,600,53,"第 "+table.stage+" 关    剩余 "+Mathf.CeilToInt(table.left)+" 秒    已出餐 "+table.Count+"/"+table.menu.Length,24,Cream);
            Text(60,y+165,600,50,"回店保留本桌进度，计时暂停",22,Mint);
            Button(82,y+248,556,78,"继续开席",Gold,()=>tourPaused=false,30);
            Button(82,y+353,556,73,"暂存回店",Mint,ExitTour,25);
        }
        void TourPhoto(float y,int index,bool visited)
        {
            Box(70,y-4,580,156,Paper,20);
            if(index>=PhotoCount)
            {
                Text(70,y,580,148,"第 "+((index+1)*StagesPerPhoto)+" 关打卡，获得新合影",26,Ink);
                return;
            }
            Image(PhotoKey(index,true),186,y+6,204,136);
            string label=visited?"打卡留念":VisitedStops==Destinations.Length?"终点站":"下一站";
            Text(291,y+15,350,47,label+"  ·  第 "+((index+1)*StagesPerPhoto)+" 关",21,Sea);
            Text(291,y+60,350,69,Destinations[index],32,Ink);
            if(visited)HitBox(70,y-4,580,156,()=>SelectPhoto(index));
        }
        void TourAtlas()
        {
            float y=(height-1002)*.5f;
            Box(19,y,682,1002,Ink,34);
            Text(35,y+14,650,64,"星际美食巡演",36,Gold);
            Text(40,y+80,640,41,$"已完成 {game.tourCleared} 桌   ·   最高 {game.tourRecord} 连胜   ·   最长 {game.tourChain} 连做",22,Cream);
            for(int i=0;i<6;i++)
            {
                float top=y+138+i*75;
                int from=i*20+1;
                bool active=table.stage>=from&&(i==5||table.stage<from+20);
                bool passed=i<5&&table.stage>=from+20;
                Box(49,top,622,64,active?Gold:Navy,18);
                Icon(passed?Symbol.Star:active?Symbol.Rocket:Symbol.Dish,91,top+32,46);
                Text(132,top,300,64,i<5?TourBoard.Worlds[i]:"无限巡演",25,active?Ink:Cream,true);
                Text(402,top,246,64,active?"当前 · 第 "+table.stage+" 关":passed?"已完成":i==5?"第 101 关起":from+" – "+(from+19)+" 关",21,active?Ink:Muted);
            }
            int stops=VisitedStops;
            TourPhoto(y+610,Math.Min(stops,Destinations.Length-1),false);
            Text(39,y+771,642,46,$"旅行打卡   {stops} / {Destinations.Length}  站",24,Gold);
            Text(38,y+827,644,43,"每 5 关有盛宴宝箱 · 通关解锁下一桌 · 免费重试",20,Mint);
            Button(96,y+894,528,76,"回到第 "+table.stage+" 关",Gold,()=>tourMap=false,26);
        }
        void TourSummary()
        {
            var b=receipt.board;
            if(!receipt.Won)
            {
                float t=height/2-318;
                Box(43,t,634,636,Ink,37);
                Image("Restaurant/Guests/Guest_AuntGu/South",360,t+8,182,182);
                Text(56,t+186,608,61,"时间到 · 还差 "+(b.menu.Length-b.Count)+" 道菜",35,Gold);
                int k=0,count=b.menu.Length-b.Count;
                for(int i=0;i<b.menu.Length;i++)if(!b.Done(i)){
                    Image(game.dishes[b.menu[i]].icon,360+84*(k++-(count-1)*.5f),t+260,75,75);
                }
                Text(56,t+360,608,48,"连胜已重置，金币和已通关进度保留",22,Cream);
                Text(56,t+416,608,42,"点菜牌看路线 · 食材可以反复使用",21,Mint);
                Button(84,t+502,193,78,"返回餐厅",Mint,ExitTour,24);
                Button(297,t+502,340,78,"免费重试",Gold,EnterTour,28);
                return;
            }
            float y=(height-1000)*.5f;
            Box(23,y,674,1000,Ink,44);
            string title=b.longest==b.menu.Length&&b.menu.Length>1?"完美开席！":b.Slot==4?"盛宴圆满！":"全部上桌！";
            Text(37,y+18,646,66,title,43,Gold);
            Text(40,y+86,640,43,$"第 {b.stage} 关 · {b.Title}    {(b.seconds-b.left):0.0} 秒    {game.tourStreak} 连胜",23,Cream);
            if(IsPhotoStop(b.stage))
                TourPhoto(y+154,b.stage/StagesPerPhoto-1,true);
            else
            {
                int count=b.menu.Length;
                float size=Math.Min(135,573f/count);
                for(int i=0;i<count;i++)
                    Image(game.dishes[b.menu[i]].icon,360+size*(i-(count-1)*.5f),y+155,size-5,135);
            }
            Box(53,y+329,614,318,Paper,25);
            void LineItem(int row,string text,int amount){
                float top=y+341+row*47;
                Text(84,top,394,47,text,23,Slate,true);
                Text(459,top,163,47,"+"+amount.ToString("N0"),25,Ink);
            }
            LineItem(0,b.Slot==4?"盛宴佣金 · 双倍":"巡演佣金",b.price);
            LineItem(1,"连胜奖励",receipt.streakCoins);
            LineItem(2,"最佳连做 · "+b.longest+" 道",receipt.chainCoins);
            Box(80,y+492,560,3,Line);
            Icon(Symbol.Coin,130,y+543,65);
            Text(169,y+502,236,80,"+"+receipt.Gold.ToString("N0"),43,Sea);
            Text(401,y+506,238,77,"经验 +"+(b.experience+receipt.ExtraXP),26,Ink);
            Text(75,y+584,570,46,"同期餐厅营业额 "+b.counterSales+"   ·   余额 "+game.coins.ToString("N0"),22,Slate);
            string line=receipt.drop>=0?"宝箱 · "+game.dishes[receipt.drop].label+" 食材一份已入库":
                receipt.servedOpening?"露玛的沙拉已上桌，餐后另行结账":
                "再过 "+(5-b.stage%5)+" 关，领取盛宴宝箱";
            if(receipt.ExtraXP>0)line+="  ·  加餐经验 +"+receipt.ExtraXP;
            Text(44,y+660,632,46,line,line.Length>23?19:23,Gold);
            string next="Lv."+game.level+"    "+game.xp.ToString("N0")+" / "+game.Goal.ToString("N0")+" 餐厅经验";
            if(game.level>receipt.levelBefore)next="餐厅升级！   Lv."+receipt.levelBefore+" → Lv."+game.level;
            Box(85,y+764,550,13,Navy,6);
            Box(85,y+764,550f*game.xp/game.Goal,13,Mint,6);
            Text(45,y+711,630,46,next,22,Mint);
            TourUpgrade(y+796);
            Button(63,y+886,221,76,"返回餐厅",Mint,ExitTour,25);
            Button(304,y+886,352,76,"下一关   +"+TourPay.Price(b.stage+1,game.level),Gold,EnterTour,27,Symbol.Coin);
        }

        void TourUpgrade(float top)
        {
            string message=null;Action action=null;
            if(game.chefs==0||game.Floors>game.Open)
            {
                bool cook=game.chefs==0;
                bool hire=game.roster.Count==0||(!cook&&game.roster.Count==1);
                message=hire?"招募新员工 · "+game.rules.drawPrice+" 金币":"安排"+(cook?"厨师自动接单":"服务员开放楼上餐位");
                action=()=>OpenCrew(hire?1:0);
            }
            else
            {
                for(int i=0;i<game.menu.Length;i++)
                {
                    if(game.menu[i]||game.Requirement(i)!="")continue;
                    var dish=game.dishes[i];
                    int gap=dish.unlockPrice-game.coins;
                    int target=i/MenuRows;
                    message=gap>0?"再赚 "+gap+" 金币可上架"+dish.label:"可上架 "+dish.label+" · "+dish.unlockPrice+" 金币";
                    action=()=>{OpenList(2);listPage=target;};
                    break;
                }
            }
            if(game.pendingCoins+game.pendingXp>0){message="返回餐厅领取离线收益";action=null;}
            if(message==null)message="每位在岗厨师为下局多争取 2 秒";
            if(action==null)Text(42,top,636,57,message,21,Cream);
            else {
                var go=action;
                Button(72,top,576,55,message+"   ›",Cream,()=>{ExitTour();if(page==0)go();},21);
            }
        }
    }
}
