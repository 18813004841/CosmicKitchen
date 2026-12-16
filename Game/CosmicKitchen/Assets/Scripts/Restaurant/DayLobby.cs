using System;
using System.Collections.Generic;
#if ORBIT_DESKTOP
using Color = System.Drawing.Color;
#else
using UnityEngine;
#endif

namespace CosmicKitchen
{
    public sealed partial class RestaurantMainScene
    {
        enum NightPage { Lobby, Crew, Swap, Recruit, Pool, Result, Place, Shop, Report }
        NightPage nightPage, poolOrigin;
        Employee[] dayTeam;
        UnitSpec poolCover;
        Employee newHelper => draws==null ? null : lastDraw;
        Employee incomingHelper => chosen ?? newHelper;
        int swapSlot, reservePage, autoSlot=-1;
        const int ShopGroupSize=20, ShopRows=5;
        static readonly string[] shopGroups={ "家常", "精品", "招牌" };
        readonly List<int> shopDishes=new List<int>(ShopGroupSize);
        int shopCategory, shopPage, boughtDish=-1;
        static readonly Color nightGold = Hex(0xffe58f), nightInk = Hex(0x0a1e36);
        int ServiceDay => game.daysClosed + 1;
        void InitDayCrew()
        {
            dayTeam = game.BindDayCrew();
            poolCover = Array.Find(game.rules.units, u => !u.monster && !string.IsNullOrEmpty(u.card));
        }

        void SaveDayReport(DayService service)
        {
            game.RecordDay(service);
            nightPage = NightPage.Lobby;
        }

        bool OnDayTeam(Employee hero)
        {
            if(hero==null) return false;
            foreach(var member in dayTeam)
                if(member!=null && member.id==hero.id) return true;
            return false;
        }

        bool Reserve(Employee hero) => hero?.spec!=null && !hero.spec.monster && !OnDayTeam(hero);

        void EquipHelper(Employee hero, int slot)
        {
            if(!game.EquipHelper(hero,slot)) return;
            draws=null;
            chosen=null;
            nightPage = NightPage.Crew;
            Save();
        }

        void OpenDayPool()
        {
            if(nightPage==NightPage.Pool) return;
            poolOrigin=nightPage;
            crewPage=0;
            chosen=null;
            nightPage=NightPage.Pool;
        }

        void LobbyBack()
        {
            if(zoomHero!=null) { CloseCardZoom(); return; }
            if(nightPage==NightPage.Pool && chosen!=null) { chosen=null; return; }
            if(nightPage==NightPage.Swap) nightPage=NightPage.Crew;
            else if(nightPage==NightPage.Place) nightPage=chosen!=null?NightPage.Pool:NightPage.Result;
            else if(nightPage==NightPage.Pool) nightPage=poolOrigin;
            else if(nightPage==NightPage.Result)
            {
                draws=null;
                nightPage=NightPage.Recruit;
            }
            else nightPage=NightPage.Lobby;
        }

        void ShowDayCrew(BarLayout layout)
        {
            float available=layout.bar-height*.5f-52;
            for(int slot=0;slot<dayTeam.Length;slot++)
            {
                if(dayTeam[slot]==null) continue;
                int skin=dayTeam[slot].skin;
                // Waiter portraits include their feet. Tuck them behind the worktop
                // and leave enough clearance for chefs wearing the additional hat.
                bool rigged=heroArt.TryGetValue(skin,out var art) && art.cookRig>=0;
                // The three rigged chefs own keys 0, 1, 2 regardless of counter position.
                // Keep the scene's Chef_01 attached to Luma even when she moves.
                int cook=rigged?skin:slot;
                float size=StaffSize(skin,limit:available*(skin>=5?1.1f:1.60f));
                if(!rigged && skin<5)size=Math.Min(328,available*1.60f);
                float line=layout.PrepLine(size)+(rigged?0:size*.14f);
                ShowCook(cook,skin,layout.X(slot),line,size,"Idle",RestPhase(17+slot),null);
            }
        }

        void DrawDayLobby()
        {
            if(incomingHelper==null && (nightPage==NightPage.Place || nightPage==NightPage.Result))
                nightPage=NightPage.Crew;
            // Register only the active page's hit targets.
            switch(nightPage)
            {
                case NightPage.Crew: DrawDayTeam(false); return;
                case NightPage.Place: DrawDayTeam(true); return;
                case NightPage.Swap: DrawDaySwap(); return;
                case NightPage.Recruit: DrawDayRecruit(); return;
                case NightPage.Pool: DrawDayPool(); return;
                case NightPage.Result: DrawDayResult(); return;
                case NightPage.Shop: DrawDayShop(); return;
                case NightPage.Report: DrawDayReport(); return;
            }
            float top = 45 + (height-1280)*.12f;
            NightShortcut(top, "助手", NightPage.Crew, Hex(0x057571));
            NightShortcut(top+132, "招募", NightPage.Recruit, Hex(0x6938a3));
            NightShortcut(top+264, "英雄池", NightPage.Pool, Hex(0x3b438d));
            NightShortcut(top+396, "商城", NightPage.Shop, Hex(0x976124));
            if(game.daysClosed>0) NightShortcut(top+528, "账本", NightPage.Report, Hex(0xb4413a));
            NightButton(height*.5f-46, "开始新的一天", BeginService, true);
        }

        void NightShortcut(float y, string title, NightPage target, Color fill)
        {
            HitBox(598,y,102,110,()=>{
                if(target==NightPage.Pool) { OpenDayPool(); return; }
                if(target==NightPage.Shop) SelectShopGroup(0);
                nightPage=target;
            });
            if(Holding(598,y,102,110)) y+=4;
            Box(602,y+3,94,94,Hex(0x61250d),47);
            Box(605,y+5,88,88,Gold,44);
            Box(610,y+10,78,78,fill,39);
            if(target==NightPage.Recruit)Image(RecruitArt+"Back",649,y+5,59,73);
            else if(target==NightPage.Pool)
            {
                if(poolCover!=null) DrawHelperPortrait(poolCover,649,y+45,73);
                else Icon(Symbol.Star,649,y+38,78);
                Glint(678,y+21,30);
            }
            else Icon(target==NightPage.Crew?Symbol.Hat:target==NightPage.Shop?Symbol.Diner:Symbol.Book,649,y+38,83);
            Box(601,y+72,96,36,Gold,18);
            Box(603,y+74,92,32,Hex(0x12374d),16);
            Text(601,y+71,96,36,title,24,Cream);
        }

        void NightButton(float y, string label, Action action, bool start=false)
        {
            float w=start?408:310, h=start?86:66, x=360-w/2;
            if(action==null) { Button(x,y,w,h,label,Gold,null,27); return; }
            HitBox(x,y,w,h,action);
            if(Holding(x,y,w,h)) y+=5;
            Box(x,y+8,w,h,Hex(0x8a3a0a),h/2);
            Box(x,y,w,h,Hex(0x9b4610),h/2);
            Box(x+3,y+2,w-6,h-4,Hex(0xfff7ba),h/2-2);
            Box(x+6,y+6,w-12,h-11,Hex(0xffbc2f),h/2-5);
            Region("ButtonGlass",x+6,y+6,w-12,h-11,0,0,1,1);
            if(start)
            {
                Icon(Symbol.Sun,x+68,y+h/2,78);
                Glint(x+w-59,y+8,34);
                x+=79; w-=79;
            }
            Text(x,y+2,w,h,label,start?39:29,Cream);
            Text(x,y,w,h,label,start?39:29,Hex(0x72300b));
        }

        float NightPanel(string title, float h)
        {
            float y=(height-h)*.5f;
            Box(0,0,720,height,Tint(.02f,.05f,.14f,.74f));
            HitBox(0,0,720,y,LobbyBack);
            HitBox(0,y+h,720,y,LobbyBack);
            Box(42,y,636,h,Hex(0x643013),46);
            Box(45,y+3,630,h-6,Gold,43);
            Box(51,y+9,618,h-18,nightInk,38);
            Box(54,y+12,612,h-24,Hex(0x13304a),35);
            Text(96,y+38,528,68,title,37,nightGold);
            float offset=Math.Min(204,title.Length*18+32);
            Glint(360-offset,y+72,28);
            Glint(360+offset,y+72,28);
            Text(587,y+21,68,70,"×",45,nightGold);
            HitBox(587,y+21,68,70,LobbyBack);
            return y;
        }

        void NightLink(float y, string title, NightPage target)
        {
            Text(150,y,420,56,title,23,Mint);
            HitBox(150,y,420,56,()=>nightPage=target);
        }

        void HelperCard(Employee hero, float x, float y, float w)
        {
            var skill=game.SkillFor(hero);
            int grade=game.DayGrade(hero);
            Color trim=RecruitColors[grade];
            Box(x-3,y-3,w+6,w+80,Ink,25);
            Box(x,y,w,w+72,trim,22);
            Box(x+4,y+4,w-8,w+64,nightInk,19);
            // Use the illustrated card without its old job and payroll text.
            Region(hero.spec.card,x+6,y+7,w-12,w-18,.08f,.104f,.84f,.55f);
            Box(x+4,y+w-11,w-8,3,trim);
            Box(x+3,y+w-45,65,35,trim,12);
            Text(x+3,y+w-46,65,35,game.rules.qualityNames[grade],20,Ink);
            Text(x,y+w-1,w,36,hero.spec.name+" · "+skill.name,23,Cream);
            Text(x,y+w+33,w,30,skill.summary,20,skill.timed?nightGold:Mint);
        }

        void EmptyHelperCard(int slot, float x, float y, bool hasReserves)
        {
            float cx=x+87;
            Box(x-3,y-3,180,254,Ink,25);
            Box(x,y,174,246,Hex(0x50889b),22);
            Box(x+3,y+3,168,240,nightInk,19);
            RecruitOpacity(.28f);
            Image(RecruitArt+"Back",cx,y+7,160,230);
            RecruitOpacity(1);
            Box(cx-40,y+42,80,80,nightGold,40);
            Box(cx-37,y+45,74,74,sea,37);
            Box(cx-20,y+78,40,8,Cream,4);
            Box(cx-4,y+62,8,40,Cream,4);
            Glint(cx+31,y+35,22);
            Box(x+8,y+144,158,94,nightInk,14);
            Text(x,y+151,174,40,$"空位 {slot+1}",24,Cream);
            Text(x,y+191,174,36,hasReserves?"选择助手":"去招募",20,Mint);
        }

        void DrawDayTeam(bool placing)
        {
            bool hasReserves=game.roster.Exists(Reserve);
            int filled=0;
            foreach(var member in dayTeam) if(member!=null) filled++;
            float y=NightPanel(placing?"选择要替换的助手":"上阵助手",794);
            Box(83,y+400,554,180,nightInk,26);
            float row=y+490-filled*25;
            for(int i=0; i<dayTeam.Length; i++)
            {
                int slot=i;
                float x=84+189*i;
                var hero=dayTeam[slot];
                HitBox(x,y+125,174,246,()=>{
                    if(placing) EquipHelper(incomingHelper,slot);
                    else if(hero==null && !hasReserves) nightPage=NightPage.Recruit;
                    else { swapSlot=slot; reservePage=0; nightPage=NightPage.Swap; }
                });
                if(hero==null)
                {
                    EmptyHelperCard(slot,x,y+125,hasReserves);
                    continue;
                }
                HelperCard(hero,x,y+125,174);
                var skill=game.SkillFor(hero);
                Text(94,row,70,26,skill.name,21,nightGold);
                Text(94,row+25,70,20,skill.timed?"自动":"被动",15,skill.timed?nightGold:Mint);
                Text(170,row,452,46,skill.detail,21,Cream,true);
                row+=50;
            }
            if(filled==0)
            {
                Icon(Symbol.Hat,163,y+488,98);
                Text(236,y+432,377,53,"最多可上阵 3 位助手",29,nightGold,true);
                Text(236,y+489,377,51,hasReserves?"点选空位，安排已招募的助手":
                    game.coins<game.DrawPrice?"先开店赚金币，再招募第一位助手":"招募第一位助手，解锁专属技能",21,Cream,true);
            }
            if(placing)
            {
                var incoming=game.SkillFor(incomingHelper);
                Text(80,y+599,560,52,$"让{incomingHelper.spec.name}上阵   ·   {incoming.name}  {incoming.summary}",22,Mint);
                NightButton(y+675,chosen!=null?"返回英雄详情":"返回招募结果",LobbyBack);
            }
            else
            {
                string tip=filled==dayTeam.Length ? "点选一位助手，更换上阵伙伴" :
                    hasReserves && filled>0 ? "点选空位可上阵，点选已有助手可换人" : "招募新助手后会自动补上第一个空位";
                Text(80,y+599,560,52,tip,22,Mint);
                Button(84,y+675,264,66,"英雄池",Mint,OpenDayPool,26,Symbol.Book);
                Button(372,y+675,264,66,"招募助手",Gold,()=>nightPage=NightPage.Recruit,26);
            }
        }

        void DrawDaySwap()
        {
            // A saved roster can have all eight heroes in reserve. Keep at most five rows on screen.
            const int pageSize=5;
            int count=0;
            foreach(var hero in game.roster)
                if(Reserve(hero)) count++;
            int pages=Math.Max(1,(count+pageSize-1)/pageSize);
            int rows=Math.Max(1,Math.Min(pageSize,count));
            var current=dayTeam[swapSlot];
            string title=current==null?$"选择助手 · 空位 {swapSlot+1}":"替换"+current.spec.name;
            float y=NightPanel(title,350+rows*128);
            float row=y+118;
            if(count==0)
            {
                Text(86,row,548,111,"暂无替补，招募新助手后即可换人",24,Cream);
            }
            int index=0;
            foreach(var hero in game.roster)
            {
                if(!Reserve(hero) || index++/pageSize!=reservePage) continue;
                var skill=game.SkillFor(hero);
                int grade=game.DayGrade(hero);
                Box(82,row,556,111,Slate,22);
                Box(85,row+3,550,105,nightInk,19);
                DrawHelperPortrait(hero.spec,144,row+55,88);
                Text(207,row+12,150,41,hero.spec.name+" · "+game.rules.qualityNames[grade],23,RecruitColors[grade],true);
                Text(361,row+12,175,41,skill.name+" · "+(skill.timed?"自动":"被动"),21,skill.timed?nightGold:Mint,true);
                Text(207,row+55,409,40,skill.detail,Math.Min(21,403/skill.detail.Length),Cream,true);
                Box(529,row+12,88,42,sea,19);
                Text(529,row+10,88,42,"上阵",22,nightGold);
                HitBox(82,row,556,111,()=>EquipHelper(hero,swapSlot));
                row+=128;
            }
            float footer=y+118+rows*128;
            if(pages>1)
            {
                Button(85,footer+12,60,56,"‹",Gold,reservePage>0?()=>reservePage--:(Action)null,32);
                Button(575,footer+12,60,56,"›",Gold,reservePage+1<pages?()=>reservePage++:(Action)null,32);
                Text(210,y+87,300,30,$"{reservePage+1} / {pages}",18,Mint);
            }
            NightLink(footer+12,"招募更多助手",NightPage.Recruit);
            NightButton(footer+98,"返回阵容",LobbyBack);
        }

        void AdvanceDayRecruitment(float dt)
        {
            if(nightPage==NightPage.Result && draws!=null) AdvanceRecruit(dt);
            AdvanceCardZoom(dt,nightPage==NightPage.Pool);
        }

        bool DayPoolMaxed(out int total)
        {
            total=0;
            foreach(var unit in game.rules.units)
                if(!unit.monster) total++;
            if(game.roster.Count<total) return false;
            foreach(var hero in game.roster)
                if(game.DayGrade(hero)<game.rules.qualityNames.Length-1) return false;
            return true;
        }

        void RecruitDayHelper()
        {
            if(nightPage!=NightPage.Recruit && (nightPage!=NightPage.Result || drawTime<DrawReady)) return;
            if(game.coins<game.DrawPrice || DayPoolMaxed(out _)) return;
            var results=game.Recruit(1,daySmoke ? new System.Random(29) : null);
            if(results==null) return;
            draws=results;
            ShowRecruit(0);
            int empty=Array.IndexOf(dayTeam,null);
            autoSlot=-1;
            if(empty>=0 && !OnDayTeam(newHelper) && game.EquipHelper(newHelper,empty))
                autoSlot=empty;
            nightPage=NightPage.Result;
            // Commit the hire even if the game is closed during the flip.
            Save();
        }

        void DrawDayRecruit()
        {
            float y=NightPanel("招募助手",832);
            Wallet(260,y+124,200,54);
            Image(RecruitArt+"Back",264,y+237,160,228);
            Image(RecruitArt+"Back",456,y+237,160,228);
            Image(RecruitArt+"Back",360,y+200,206,294);
            Glint(256,y+215,58);
            Glint(475,y+471,46);
            bool maxed=DayPoolMaxed(out int total);
            Button(175,y+507,370,55,$"英雄池    {game.roster.Count} / {total}    ›",Mint,OpenDayPool,24,Symbol.Book);
            int cost=game.DrawPrice;
            Text(86,y+573,548,42,$"每次 {cost} 金币，重复招募可提升助手品质",21,Mint);
            if(maxed) NightButton(y+634,"全部满级",null);
            else if(game.coins<cost) NightButton(y+634,$"还差 {cost-game.coins} 金币",null);
            else NightButton(y+634,$"招募一次  {cost} 金币",RecruitDayHelper);
            NightLink(y+735,"查看阵容",NightPage.Crew);
        }

        void DrawDayResult()
        {
            var hero=newHelper;
            bool active=OnDayTeam(hero);
            string status=autoSlot>=0?$"已自动上阵 · 第 {autoSlot+1} 位":active?"已在阵容中":"已加入英雄池";
            RevealArt(status);
            if(drawTime<DrawReady) return;
            float mid=height*.5f;
            RecruitBalance(mid);
            Button(34,mid+378,180,74,"返回招募",Cream,LobbyBack,23);
            bool maxed=DayPoolMaxed(out _);
            var displayed=draws;
            Action again=null;
            if(!maxed && game.coins>=game.DrawPrice)
                again=()=>{ if(nightPage==NightPage.Result && draws==displayed) RecruitDayHelper(); };
            Button(228,mid+378,264,74,maxed?"全部满级":$"继续抽卡  {game.DrawPrice}",Mint,again,23,Symbol.Coin);
            Button(506,mid+378,180,74,active?"查看阵容":"选择上阵",Gold,()=>{
                if(active) { draws=null; nightPage=NightPage.Crew; }
                else nightPage=NightPage.Place;
            },23);
        }

        string PoolStatus(Employee hero) =>
            game.rules.qualityNames[game.DayGrade(hero)]+"   ·   "+(OnDayTeam(hero)?"上阵中":"已招募");

        void DrawDayPool()
        {
            float y=(height-980)/2;
            if(chosen!=null) { DrawDayHero(y); return; }
            PanelFrame(y,980,LobbyBack);
            Icon(Symbol.Hat,91,y+55,78);
            Text(151,y+21,225,68,"助手管理",36,Cream,true);
            Wallet(393,y+29,184,53);
            Button(602,y+21,66,63,"×",Pink,LobbyBack,40);
            Button(56,y+130,293,62,"上阵助手",CardFace,()=>nightPage=NightPage.Crew,24);
            Button(368,y+130,293,62,"英雄池",Gold,()=>crewPage=0,24);
            Pool(y,()=>nightPage=NightPage.Recruit,PoolStatus);
        }

        void DrawDayHero(float y)
        {
            var hero=chosen;
            bool owned=game.roster.Contains(hero);
            int grade=game.DayGrade(hero);
            var skill=game.SkillFor(hero);
            string state=owned?PoolStatus(hero):game.rules.qualityNames[grade]+"   ·   待招募";
            HeroHeader(hero.spec,y,LobbyBack,RecruitColors[grade],state,"轻触卡牌查看大图");
            Card(65,y+451,590,119);
            Text(82,y+460,556,43,skill.name+"   ·   "+(skill.timed?"自动触发":"被动技能"),26,Sea);
            Text(82,y+505,556,49,skill.detail,Math.Min(23,540/skill.detail.Length),Ink);
            int start=hero.spec.quality;
            int count=game.rules.qualityNames.Length-start;
            float step=225f/count;
            Text(65,y+581,590,45,"重复招募提升品质",22,Slate);
            for(int q=start;q<game.rules.qualityNames.Length;q++)
            {
                float top=y+629+(q-start)*step;
                bool current=q==grade;
                if(current) Box(82,top,556,step-3,Navy,14);
                Color ink=current?Cream:Slate;
                Text(93,top,112,step-3,game.rules.qualityNames[q],21,current?RecruitColors[q]:Slate);
                Text(208,top,310,step-3,Diner.DaySkillAt(hero.id,q).summary,21,ink);
                if(current) Text(520,top,100,step-3,owned?"当前":"初始",20,Mint);
            }
            if(!owned)
                Button(89,y+875,542,69,"前往招募",Gold,()=>{ chosen=null; nightPage=NightPage.Recruit; },25);
            else if(OnDayTeam(hero))
                Button(89,y+875,542,69,"查看阵容",Gold,()=>{ chosen=null; nightPage=NightPage.Crew; },25);
            else
                Button(89,y+875,542,69,"选择上阵位置",Gold,()=>nightPage=NightPage.Place,25);
            DetailCard(hero,owned,y+101);
        }

        // Original illustrations include the old daily wage and starting grade.
        // Keep the frame and artwork while showing today's skill and any upgrade.
        void DayCardCaption(UnitSpec unit,Employee hero,float x,float y,float w,float h)
        {
            int grade=hero==null?unit.quality:game.DayGrade(hero);
            var skill=Diner.DaySkillAt(unit.id,grade);
            Color trim=RecruitColors[grade];
            bool readable=w>=h*.55f;
            float size=w*.058f;
            Box(x+w*.16f,y+h*.909f,w*.68f,h*.061f,Ink,w*.032f);
            if(readable)
            {
                string effect=skill.timed ? (skill.kind==DaySkillKind.Assist?"代炒 ":"两格 ")+skill.power+"秒" : skill.summary;
                Text(x,y+h*.909f,w,h*.061f,skill.name+" · "+effect,(int)size,nightGold);
            }
            if(grade==unit.quality) return;
            Box(x+w*.331f,y+h*.024f,w*.338f,h*.084f,trim,w*.047f);
            Box(x+w*.34f,y+h*.030f,w*.32f,h*.072f,Ink,w*.04f);
            if(readable)
                Text(x,y+h*.03f,w,h*.072f,game.rules.qualityNames[grade],(int)(w*.077f),trim);
        }

        void SelectShopGroup(int category)
        {
            shopCategory=category;
            shopPage=0;
            boughtDish=-1;
            shopDishes.Clear();
            int start=category*ShopGroupSize, end=Math.Min(game.dishes.Length,start+ShopGroupSize);
            // Put the original five recipes on the last page. Never reorder a row after a purchase.
            for(int pass=0;pass<2;pass++)
                for(int i=start;i<end;i++)
                    if(Diner.BaseDayDish(game.dishes[i].id)==(pass==1)) shopDishes.Add(i);
        }

        void BuyShopDish(int index)
        {
            if(nightPage!=NightPage.Shop || game.OwnsDayDish(index) || !game.BuyDayDish(index)) return;
            boughtDish=index;
            Save();
        }

        void DrawDayShop()
        {
            if(shopDishes.Count==0) SelectShopGroup(shopCategory);
            float y=NightPanel("菜谱商城",996);
            int owned=0;
            for(int i=0;i<game.dishes.Length;i++) if(game.OwnsDayDish(i)) owned++;
            Icon(Symbol.Book,106,y+137,53);
            Text(145,y+110,235,50,$"已解锁  {owned} / {game.dishes.Length}",23,Cream,true);
            Box(146,y+154,195,6,nightInk,3);
            Box(146,y+154,195f*owned/game.dishes.Length,6,Mint,3);
            Wallet(402,y+110,233,52);
            for(int i=0;i<shopGroups.Length;i++)
            {
                int category=i;
                float x=83+188*i;
                if(i==shopCategory) Button(x,y+175,178,54,shopGroups[i],Gold,()=>SelectShopGroup(category),24);
                else
                {
                    Box(x,y+175,178,54,nightInk,25);
                    Text(x,y+175,178,54,shopGroups[i],23,Cream);
                    HitBox(x,y+175,178,54,()=>SelectShopGroup(category));
                }
            }
            int pages=(shopDishes.Count+ShopRows-1)/ShopRows;
            for(int row=0;row<ShopRows;row++)
            {
                int item=ShopRows*shopPage+row;
                if(item>=shopDishes.Count) break;
                DrawShopDish(shopDishes[item],y+248+125*row);
            }
            void Turn(int step) { shopPage+=step; boughtDish=-1; }
            Button(79,y+887,120,58,"‹ 上一页",Mint,shopPage>0?()=>Turn(-1):(Action)null,21);
            Button(521,y+887,120,58,"下一页 ›",Mint,shopPage+1<pages?()=>Turn(1):(Action)null,21);
            Text(205,y+877,310,40,$"第 {shopPage+1} / {pages} 页",23,Cream);
            string note=boughtDish>=0 ? game.dishes[boughtDish].label+"已加入菜单" : "解锁后顾客就能点这道菜";
            Text(201,y+918,318,38,note,20,boughtDish>=0?nightGold:Mint);
        }

        void DrawShopDish(int index, float top)
        {
            var dish=game.dishes[index];
            bool owned=game.OwnsDayDish(index);
            Box(76,top,568,114,index==boughtDish?Gold:owned?Hex(0x389287):Hex(0x395874),23);
            Box(79,top+3,562,108,nightInk,20);
            Image(dish.icon,133,top+11,94,92);
            Text(188,top+9,173,40,dish.label,dish.label.Length>7?20:23,Cream,true);
            Text(360,top+9,48,40,"售价",18,Muted);
            Icon(Symbol.Coin,419,top+29,28);
            Text(436,top+9,45,40,dish.salePrice.ToString(),21,nightGold,true);
            // Service uses one tile per ingredient type, independent of old pantry quantities.
            for(int i=0;i<dish.ingredients.Length;i++)
            {
                float cx=210+56*i;
                if(i>0) Text(cx-37,top+55,18,41,"+",17,Muted);
                Box(cx-21,top+54,42,42,Hex(0xffe5ac),21);
                Image(game.foods[dish.ingredients[i].index].icon,cx,top+56,38,38);
            }
            if(owned)
            {
                Box(489,top+16,139,82,Hex(0x13474c),19);
                Text(489,top+21,139,38,"已解锁",23,Mint);
                Text(489,top+57,139,32,Diner.BaseDayDish(dish.id)?"初始菜品":"已加入菜单",17,Cream);
                return;
            }
            int cost=game.DayDishCost(index);
            bool ready=game.coins>=cost;
            if(ready) HitBox(487,top+10,144,94,()=>BuyShopDish(index));
            float y=top+(ready?Holding(487,top+10,144,94)?20:16:9);
            float h=ready?82:66;
            Color ink=ready?coffee:Muted;
            Box(487,y+4,144,h,ready?caramel:nightInk,19);
            Box(487,y,144,h,ready?Gold:Hex(0x304964),19);
            if(ready) Region("ButtonGlass",487,y,144,h,0,0,1,1);
            Text(487,y+2,144,h*.48f,"解锁",22,ink);
            string price=cost.ToString("N0");
            float coinX=548-price.Length*6;
            Icon(Symbol.Coin,coinX,y+h*.73f,30);
            Text(coinX+18,y+h*.48f,94,h*.5f,price,20,ink,true);
            if(!ready) Text(481,top+77,156,30,$"还差 {cost-game.coins:N0}",18,Pink);
        }

        void DrawDayReport()
        {
            float y=NightPanel($"第 {game.daysClosed} 天 · 营业账本",609);
            Box(83,y+122,554,334,nightInk,24);
            void Row(int index, string label, string value, Color color)
            {
                float top=y+136+51*index;
                if(index>0) Box(114,top,492,1,Slate);
                Text(124,top,215,51,label,23,Cream,true);
                if(index>=2) Icon(Symbol.Coin,353,top+25,37);
                Text(381,top,226,51,value,25,color);
            }
            int net=game.lastEarned-game.lastPenalty;
            Row(0,"完成订单",game.lastServed+" 单",nightGold);
            Row(1,"超时离开",game.lastLost+" 位",nightGold);
            Row(2,"营业收入",game.lastEarned.ToString("+#,0;-#,0;0"),nightGold);
            Row(3,"超时扣款 (20%)",(-game.lastPenalty).ToString("+#,0;-#,0;0"),Pink);
            Row(4,"净收益",net.ToString("+#,0;-#,0;0"),net<0?Pink:Mint);
            Row(5,"持有金币",game.coins.ToString("N0"),nightGold);
            NightButton(y+490,"收好账本",LobbyBack);
        }
    }
}
