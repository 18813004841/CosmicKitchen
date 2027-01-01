using System;
using UnityEngine;

namespace CosmicKitchen
{
    public sealed partial class RestaurantMainScene
    {
        static readonly Color forest=Hex(0x204521), cocoa=Hex(0x75421e), paperWhite=Hex(0xfff9e6);
        enum CrewIcon { Horn, Check, Moon, Coin }

        // Pixel coordinates in the 1254-square controls atlas, measured from the top left.
        void CrewArt(float x,float y,float w,float h,float u,float v,float sw,float sh)
            => Region("CrewControls",x,y,w,h,u/1254,v/1254,sw/1254,sh/1254);

        void CrewMark(CrewIcon icon,float cx,float cy,float size)
        {
            float x=cx-size/2, y=cy-size/2;
            switch(icon)
            {
                case CrewIcon.Horn: CrewArt(x-size*.15f,y,size*1.3f,size,186,620,385,296); break;
                case CrewIcon.Check: CrewArt(x,y,size,size,735,624,278,278); break;
                case CrewIcon.Moon: CrewArt(x,y,size,size,229,929,282,282); break;
                case CrewIcon.Coin: CrewArt(x,y,size,size,727,929,278,278); break;
            }
        }

        void PaperTile(float x,float y,float w,float h,float radius)
        {
            Box(x,y+4,w,h,Tint(.49f,.25f,.04f,.22f),radius);
            Box(x,y,w,h,Hex(0xeac88b),radius);
            Box(x+1,y+1,w-2,h-3,Color.white,radius-1);
            Box(x+2,y+3,w-4,h-6,Hex(0xfff2d2),radius-2);
        }

        void CrewButton(float x,float y,float w,float h,string label,Action action,bool green=false,int size=28,CrewIcon? mark=null)
        {
            if(action!=null)
            {
                HitBox(x,y,w,h,action);
                if(Holding(x,y,w,h)) y+=4;
                Box(x+4,y+5,w-8,h-2,Tint(.38f,.18f,.03f,.24f),h/2);
                // Preserve round end caps on short controls such as page arrows.
                float v=green?343:70;
                if(w<3*h)
                {
                    float edge=h*.55f;
                    CrewArt(x,y,edge,h,26,v,135,247);
                    CrewArt(x+edge,y,w-2*edge,h,161,v,932,247);
                    CrewArt(x+w-edge,y,edge,h,1093,v,135,247);
                }
                else CrewArt(x,y,w,h,26,v,1202,247);
                if(mark.HasValue)
                {
                    float space=size*1.7f;
                    float units=0;
                    foreach(char c in label) units+=c==' ' ? .28f : c<128 ? .56f : 1;
                    CrewMark(mark.Value,x+(w-units*size)/2-size*.18f,y+h*.52f,size*1.24f);
                    x+=space;
                    w-=space;
                }
                Text(x,y,w,h,label,size,green?forest:cocoa);
                Text(x,y-2,w,h,label,size,paperWhite);
            }
            else
            {
                PaperTile(x,y,w,h,h/2);
                Text(x,y,w,h,label,size,Hex(0x896943));
            }
        }

        void CrewWallet(float x,float y)
        {
            PaperTile(x,y,182,52,26);
            CrewMark(CrewIcon.Coin,x+29,y+26,42);
            string value=game.coins.ToString("N0");
            Text(x+49,y,121,52,value,Math.Min(29,190/value.Length),cocoa);
        }

        float DrawCrewClipboard(string title,float h,CrewIcon icon,bool pause=false,bool wallet=false)
        {
            float y=(height-h)/2;
            if(pause)
            {
                DrawScrim(Tint(0,0,0,.88f));
            }
            else
            {
                DrawScrim(Tint(.12f,.07f,.04f,.65f));
                HitBox(0,0,720,y,LobbyBack);
                HitBox(0,y+h,720,y,LobbyBack);
            }
            // On short screens stretch the silk beside the lion, keeping its face round.
            string sheet=SeasonArt("CrewClipboard");
            float join=SpringFestival ? 53 : 62;
            float cap=Mathf.Min(SpringFestival ? 196 : 150,y+join);
            float cut=SpringFestival ? .18f : .132f;
            if (SpringFestival && cap<196)
            {
                float middle=cap*1.63f, side=(696-middle)/2;
                Region(sheet,12,y+join-cap,side,cap,0,0,.24f,cut);
                Region(sheet,360-middle/2,y+join-cap,middle,cap,.24f,0,.52f,cut);
                Region(sheet,360+middle/2,y+join-cap,side,cap,.76f,0,.24f,cut);
            }
            else Region(sheet,12,y+join-cap,696,cap,0,0,1,cut);
            Region(sheet,12,y+join,696,h-join-90,0,cut,1,.92f-cut);
            Region(sheet,12,y+h-90,696,90,0,.92f,1,.08f);
            bool dorm=wallet || icon==CrewIcon.Moon;
            int size=title.Length>6?36:46;
            float center=dorm?231:394;
            CrewMark(icon,center-title.Length*size*.5f-46,y+85,57);
            Text(center-200,y+46,400,70,title,size,Hex(0xe6bb79));
            Text(center-200,y+43,400,70,title,size,SpringFestival ? Hex(0x931b21) : forest);
            if(dorm) CrewWallet(382,y+58);
            else if(title.Length<=4)
            {
                Glint(132,y+67,30);
                Glint(545,y+80,26);
            }
            PaperTile(599,y+27,57,57,28);
            Text(599,y+25,57,57,"×",41,cocoa);
            HitBox(587,y+21,80,72,pause?(Action)ServiceBack:LobbyBack);
            return y;
        }

        void CrewBadge(Employee hero,float x,float y,bool dorm)
        {
            var skill=game.SkillFor(hero);
            int grade=game.DayGrade(hero);
            PaperTile(x,y,196,dorm?288:263,21);
            float cropTop=hero.id=="Bobo" || hero.id=="Taoyu" ? .095f : .117f;
            if(SpringFestival) SpringCardBust(hero.spec,x+7,y+7,182,158);
            else Region(hero.spec.card,x+7,y+7,182,158,.064f,cropTop,.872f,.54f);
            Box(x+57,y+144,82,32,Hex(0xb28b53),16);
            Box(x+57,y+142,82,32,RecruitColors[grade],16);
            Text(x+57,y+142,82,32,game.rules.qualityNames[grade],20,Ink);
            string name=hero.spec.name;
            Text(x,y+173,196,40,dorm?name:name+" · "+skill.name,25,forest);
            Box(x+9,y+215,178,34,Hex(0xede7b9),17);
            string line=dorm?skill.name+" · "+skill.summary.Replace(" · ",""):skill.summary;
            Text(x+6,y+214,184,35,line,dorm?18:22,forest);
            if(!dorm) return;
            bool active=OnDayTeam(hero), ready=game.CanUpgradeDayHero(hero);
            string progress=game.DayUpgradeCost(hero)==0?"已满级":ready?"可升级":$"{hero.dayPoints}/{game.RequiredShards(hero)}";
            Box(x+9,y+252,82,30,active?Hex(0x477326):Hex(0x91673e),15);
            Text(x+9,y+251,82,31,active?"上阵中":"已招募",18,paperWhite);
            if(ready) Box(x+96,y+252,90,30,Hex(0xffc044),15);
            Text(x+93,y+251,96,31,progress,18,ready?cocoa:forest);
        }

        const int RecruitHeight=940;
        void DormTabs(float y)
        {
            void Tab(int i,string label,NightPage page)
            {
                float x=55+i*206;
                if(nightPage==page) CrewButton(x,y,198,59,label,()=>crewPage=0,true,26);
                else
                {
                    PaperTile(x,y,198,59,29);
                    Text(x,y,198,59,label,26,forest);
                    HitBox(x,y,198,59,()=>{
                        if(page==NightPage.Pool) { OpenDayPool(); poolOrigin=NightPage.Lobby; }
                        else nightPage=page;
                    });
                }
            }
            Tab(0,"员工",NightPage.Pool);
            Tab(1,"排班",NightPage.Crew);
            Tab(2,"招募",NightPage.Recruit);
        }
        void DrawDayRecruit()
        {
            float y=DrawCrewClipboard("员工宿舍",RecruitHeight,CrewIcon.Moon);
            DormTabs(y+125);
            var back=Texture(RecruitCardBack);
            var uv=new Rect(0,0,1,1);
            // Card pivots are at the upper left. Fan the pair around the center card.
            ui.Picture(back,uv,146,y+263,160,225,angle:14);
            ui.Picture(back,uv,392,y+224,160,225,angle:-14);
            Image(RecruitCardBack,360,y+204,201,287);
            Glint(165,y+222,44);
            Glint(569,y+456,52);
            Glint(195,y+467,26);
            Text(50,y+505,620,40,"每次招募获得普通卡，重复时转为 1 枚专属碎片",23,forest);
            Text(50,y+548,620,34,"升级需金币和碎片，依次消耗 10、30、90、270 枚",20,cocoa);
            bool maxed=DayPoolMaxed();
            void DrawOffer(int count,float x,string title)
            {
                int cost=count*game.DrawPrice;
                bool enabled=!maxed && game.coins>=cost;
                Action buy=null;
                if(enabled) buy=()=>RecruitDayHelper(count);
                float top=y+610;
                CrewButton(x,top,288,112,"",buy,count==1);
                if(Holding(x,top,288,112) && enabled)top+=4;
                Color ink=enabled?paperWhite:cocoa;
                Text(x,top+12,288,45,title,32,ink);
                if(!maxed)
                {
                    CrewMark(CrewIcon.Coin,x+111,top+77,36);
                    Text(x+135,top+55,120,42,cost.ToString("N0"),27,ink,true);
                }
                else Text(x,top+55,288,42,"全部满级",23,ink);
                if(!enabled && !maxed)Text(x,top+114,288,38,$"还差 {cost-game.coins:N0} 金币",22,cocoa);
            }
            DrawOffer(1,62,"招募一次");
            DrawOffer(10,370,"十连招募");
            Box(76,y+779,568,2,Hex(0xe8c48b));
            CrewMark(CrewIcon.Moon,110,y+839,42);
            Text(136,y+803,209,70,$"员工宿舍  {Residents().Count}人",25,forest);
            HitBox(66,y+799,282,78,OpenDayPool);
            Box(359,y+816,2,44,Hex(0xe8c48b));
            Text(374,y+803,271,70,"查看阵容  ›",26,forest);
            HitBox(374,y+799,271,78,()=>nightPage=NightPage.Crew);
        }

        const int DormPageSize=6;

        void BrowseResident(int direction)
        {
            var residents=Residents();
            int current=residents.IndexOf(chosen);
            if(current<0 || residents.Count<2 || (zoomHero!=null && zoomClosing)) return;
            int next=(current+direction+residents.Count)%residents.Count;
            chosen=residents[next];
            if(zoomHero!=null) zoomHero=chosen;
            crewPage=next/DormPageSize;
        }

        void ResidentArrow(int direction,float cy,bool enabled)
        {
            float cx=360+direction*310;
            // A disabled arrow must still block taps from reaching the artwork behind it.
            HitBox(cx-45,cy-49,90,98,()=>BrowseResident(direction));
            if(enabled && Holding(cx-45,cy-49,90,98)) cy+=4;
            Color trim=enabled?nightGold:Hex(0x8795a3);
            Box(cx-36,cy-32,72,72,Tint(.02f,.04f,.09f,.56f),36);
            Box(cx-36,cy-36,72,72,nightInk,36);
            Box(cx-33,cy-33,66,66,trim,33);
            Box(cx-29,cy-29,58,58,Hex(0x13304a),29);
            Region("ButtonGlass",cx-29,cy-29,58,58,0,0,1,1);
            DayLine(cx-direction*6,cy-14,cx+direction*8,cy,7,trim);
            DayLine(cx-direction*6,cy+14,cx+direction*8,cy,7,trim);
        }

        void DrawDayPool()
        {
            var residents=Residents();
            if(chosen!=null && !residents.Contains(chosen)) chosen=null;
            if(chosen!=null)
            {
                float top=(height-980)/2;
                DrawDayHero(top);
                // Register above the banner and the full-screen tap-to-close surface.
                if(zoomHero==null || (!zoomClosing && zoomTime>=CardOpenTime))
                {
                    float cy=zoomHero==null?top+275:height/2-24;
                    ResidentArrow(-1,cy,residents.Count>1);
                    ResidentArrow(1,cy,residents.Count>1);
                }
                return;
            }
            int count=residents.Count;
            float h=count>0 && count<=3?684:980;
            float y=DrawCrewClipboard("员工宿舍",h,CrewIcon.Moon);
            DormTabs(y+128);
            int pages=Math.Max(1,(count+DormPageSize-1)/DormPageSize);
            crewPage=Mathf.Clamp(crewPage,0,pages-1);
            int start=crewPage*DormPageSize, visible=Math.Min(DormPageSize,count-start);
            for(int i=0;i<visible;i++)
            {
                var hero=residents[start+i];
                float x=55+i%3*207, top=y+206+i/3*296;
                if(visible<=3)
                {
                    x+=(3-visible)*103.5f;
                    top+=(h-684)/2;
                }
                CrewBadge(hero,x,top,true);
                HitBox(x,top,196,288,()=>chosen=hero);
            }
            if(count==0)
            {
                CrewMark(CrewIcon.Moon,360,y+400,182);
                Glint(404,y+333,68);
                Text(52,y+526,616,55,"还没有员工入住",33,forest);
                Text(52,y+587,616,46,"招募后，可以在这里查看员工技能和升级",23,cocoa);
            }
            else if(pages>1)
            {
                CrewButton(70,y+803,94,53,"‹",crewPage>0?()=>crewPage--:(Action)null,true,32);
                Text(174,y+803,372,52,$"第 {crewPage+1} / {pages} 页",23,forest);
                CrewButton(556,y+803,94,53,"›",crewPage+1<pages?()=>crewPage++:(Action)null,true,32);
            }
            else Text(52,y+h-170,616,52,"点选员工查看技能、升级或调整上阵位置",22,forest);
            CrewButton(98,y+h-111,524,77,"招募员工",()=>nightPage=NightPage.Recruit,false,34,CrewIcon.Horn);
        }

        void DrawDayTeam(bool placing)
        {
            bool reserves=game.roster.Exists(Reserve);
            int filled=0;
            foreach(var member in dayTeam) if(member!=null) filled++;
            float y=placing ? DrawCrewClipboard("选择上阵位置",794,CrewIcon.Check)
                : DrawCrewClipboard("员工宿舍",874,CrewIcon.Moon)+80;
            if(!placing) DormTabs(y+45);
            PaperTile(55,y+405,610,180,24);
            float firstRow=y+495-filled*27, row=firstRow;
            for(int i=0;i<dayTeam.Length;i++)
            {
                int slot=i;
                float x=55+207*i, top=y+126;
                var hero=dayTeam[slot];
                HitBox(x,top,196,263,()=>{
                    if(placing) EquipHelper(incomingHelper,slot);
                    else if(hero==null && !reserves) nightPage=NightPage.Recruit;
                    else { swapSlot=slot; reservePage=0; nightPage=NightPage.Swap; }
                });
                if(hero==null)
                {
                    PaperTile(x,top,196,263,21);
                    RecruitOpacity(.18f);
                    Image(RecruitCardBack,x+98,top+9,175,244);
                    RecruitOpacity(1);
                    Box(x+57,top+51,82,82,Hex(0x638641),41);
                    Box(x+76,top+88,44,8,paperWhite,4);
                    Box(x+94,top+70,8,44,paperWhite,4);
                    Text(x,top+146,196,42,$"空位 {slot+1}",26,forest);
                    Text(x,top+190,196,37,placing?"安排到这里":reserves?"选择助手":"去招募",22,cocoa);
                    continue;
                }
                CrewBadge(hero,x,top,false);
                var skill=game.SkillFor(hero);
                if(row>firstRow) Box(73,row,574,1,Hex(0xe6c38c));
                Text(65,row,70,54,skill.name,24,forest);
                Box(139,row+12,64,30,skill.timed?Hex(0xffdd85):Hex(0xdde8b2),15);
                Text(139,row+11,64,31,skill.timed?"自动":"被动",18,forest);
                Text(216,row,438,54,skill.detail,Math.Min(21,435/skill.detail.Length),forest,true);
                row+=54;
            }
            if(filled==0)
            {
                Text(55,y+437,610,53,"最多可上阵 3 位助手",29,forest);
                Text(55,y+493,610,51,reserves?"点选空位，安排已招募的助手":
                    game.coins<game.DrawPrice?"先开店赚金币，再招募第一位助手":"招募第一位助手，解锁专属技能",22,cocoa);
            }
            if(placing)
            {
                var skill=game.SkillFor(incomingHelper);
                PaperTile(55,y+594,610,67,24);
                DrawHelperPortrait(incomingHelper.spec,100,y+627,60);
                Text(147,y+597,506,57,$"待上阵   {incomingHelper.spec.name}   ·   {skill.name}  {skill.summary}",22,forest,true);
                CrewButton(160,y+677,400,75,chosen!=null?"返回员工详情":"返回招募结果",LobbyBack,true);
            }
            else
            {
                string tip=filled==dayTeam.Length?"点选一位助手，更换上阵伙伴":
                    reserves?"点选空位可上阵，点选已有助手可换人":"招募新助手后会自动补上第一个空位";
                Text(55,y+599,610,52,tip,22,forest);
                CrewButton(55,y+665,296,80,"员工宿舍",OpenDayPool,true,32);
                CrewButton(369,y+665,296,80,"招募助手",()=>nightPage=NightPage.Recruit,false,32);
            }
        }
    }
}
