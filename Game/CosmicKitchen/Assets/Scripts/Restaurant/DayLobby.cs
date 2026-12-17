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
        enum NightPage { Lobby, Crew, Swap, Recruit, Pool, Result, Place, Shop, Report, Workshop }
        NightPage nightPage, poolOrigin;
        Employee[] dayTeam;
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
            InitLobbyProps();
        }

        void SaveDayReport(DayService service)
        {
            game.RecordDay(service);
            reportTime=0;
            nightPage = NightPage.Report;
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
            if(nightPage==NightPage.Report) service=null;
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

        void DrawDayLobby()
        {
            if(incomingHelper==null && (nightPage==NightPage.Place || nightPage==NightPage.Result))
                nightPage=NightPage.Crew;
            // Register only the active page's hit targets.
            switch(nightPage)
            {
                case NightPage.Lobby: DrawGearSign(); return;
                case NightPage.Workshop: DrawWorkshop(); return;
                case NightPage.Crew: DrawDayTeam(false); return;
                case NightPage.Place: DrawDayTeam(true); return;
                case NightPage.Swap: DrawDaySwap(); return;
                case NightPage.Recruit: DrawDayRecruit(); return;
                case NightPage.Pool: DrawDayPool(); return;
                case NightPage.Result: DrawDayResult(); return;
                case NightPage.Shop: DrawDayShop(); return;
                case NightPage.Report: DrawDayReport(); return;
            }
        }

        int gearPage, selectedGear;
        void OpenWorkshop()
        {
            if (nightPage == NightPage.Report) service = null;
            selectedGear = game.GearGoal();
            gearPage = Math.Max(0, selectedGear) / 4;
            nightPage = NightPage.Workshop;
        }

        void DrawGearSign()
        {
            int goal = game.GearGoal(), price = game.GearCost(goal);
            int rating = 0;
            foreach (int level in game.equipment) rating += level;
            int lights = game.Gear(7);
            Color trim = lights == 3 ? Hex(0xe4afff) : lights == 2 ? Gold : Mint;
            DayFrame(64, 24, 592, 117, deepSea, 30);
            Icon(Symbol.Crate, 120, 78, 76);
            Text(166,33,195,45,"厨房设备",29,Gold,true);
            Text(366,33,252,46,$"{game.coins} 金币   ›",24,Cream);
            if (goal >= 0)
            {
                Text(166,76,209,39,(game.wishId > 0 ? "心愿 " : "推荐 ") + Diner.GearNames[goal],22,Cream,true);
                Box(375,91,110,11,Ink,5);
                if (game.coins>0) Box(375,91,110*Math.Min(1f,(float)game.coins/price),11,trim,5);
                Text(487,74,145,40,game.coins >= price ? "可购买" : $"差{price-game.coins}金",21,trim);
            }
            else Text(166,76,426,40,"厨房设备已全部满级",23,Mint);
            HitBox(64,24,592,117,OpenWorkshop);
            if (rating == 0) return;
            DrawShelfMachines();
            int stars = Math.Min(5, 1 + rating / 6);
            Box(223,145,274,48,deepSea,20);
            for(int i=0;i<5;i++)
            {
                float x=260+i*50;
                if(lights>0) DayCircle(x,169,20,trim);
                if(i<stars) Icon(Symbol.Star,x,169,40);
                else DayCircle(x,169,9,sea);
            }
        }

        // Anchor miniatures to the shelf art, which is cropped differently on short screens.
        void DrawShelfMachines()
        {
            float shelf = schedule.bounds.y + schedule.bounds.height * .77f;
            if (game.Gear(1)>0)
            {
                Color body=game.Gear(1)>=4 ? Mint : Hex(0xff8056);
                Box(258,shelf-73,60,75,coffee,10);
                Box(261,shelf-70,54,69,body,8);
                Box(266,shelf-65,44,18,deepSea,7);
                for(int n=0;n<game.Gear(1);n++) DayCircle(273+7*n,shelf-56,2.8f,Gold);
                Box(269,shelf-43,38,36,deepSea,5);
                Box(285,shelf-43,6,10,Gold,2);
                Box(278,shelf-25,20,18,Cream,5);
                Box(276,shelf-27,24,5,Mint,2);
                HitBox(258,shelf-73,60,75,()=>InspectMachine(1));
            }
            if (game.Gear(3)>0)
            {
                Box(325,shelf-49,39,51,coffee,12);
                Box(328,shelf-46,33,45,Hex(0xb466ed),10);
                Box(329,shelf-54,31,11,Gold,4);
                Glint(345,shelf-25,26);
                HitBox(325,shelf-54,39,56,()=>InspectMachine(3));
            }
            if (game.Gear(6)>0)
            {
                Box(379,shelf-33,42,34,coffee,10);
                Box(382,shelf-30,36,29,Mint,9);
                Box(370,shelf-71,60,48,coffee,17);
                Box(373,shelf-68,54,42,Cream,15);
                Box(377,shelf-62,46,29,deepSea,12);
                DayCircle(390,shelf-48,5,Mint);
                DayCircle(409,shelf-48,5,Mint);
                Icon(Symbol.Star,400,shelf-14,23);
                HitBox(370,shelf-71,60,72,()=>InspectMachine(6));
            }
        }

        void InspectMachine(int id)
        {
            OpenWorkshop();
            selectedGear=id;
            gearPage=id/4;
        }

        void DrawWorkshop()
        {
            float y = NightPanel("厨房设备", 946);
            Text(97,y+102,526,43,$"余额  {game.coins:N0} 金币   ·   购买后永久生效",23,Cream);
            for(int page=0;page<2;page++)
            {
                int p=page;
                Button(82+282*p,y+158,273,56,p==0?"备餐工具":"星际科技",gearPage==p?Gold:Mint,()=>gearPage=p);
            }
            for(int row=0;row<4;row++)
            {
                int id=4*gearPage+row, cost=game.GearCost(id), level=game.Gear(id);
                float top=y+233+row*150;
                bool wish=game.wishId==id+1;
                Box(77,top,566,138,id==selectedGear?Hex(0xffd784):Hex(0xfff3d7),21);
                Text(98,top+8,354,42,Diner.GearNames[id]+(level>0?$"  Lv.{level}":""),26,coffee,true);
                Text(98,top+47,361,36,game.GearEffect(id),19,coffee,true);
                if(cost==0) { Text(454,top+42,171,52,"已满级",25,sea); continue; }
                Text(99,top+88,344,36,game.coins>=cost?$"花费 {cost:N0} 金币":$"还差 {cost-game.coins:N0} 金币",21,sea,true);
                Action buy=null;
                if(game.coins>=cost) buy=()=>{
                    if(nightPage!=NightPage.Workshop || game.GearCost(id)!=cost || !game.BuyGear(id)) return;
                    selectedGear=id;
                    Sound(2);
                    Save();
                };
                Button(458,top+10,169,56,(level==0?"购买 ":"升级 ")+cost,Gold,buy,21);
                Button(458,top+75,169,49,wish?"取消心愿":"设为心愿",wish?Gold:Mint,()=>{
                    game.wishId=wish?0:id+1; selectedGear=game.GearGoal(); Save();
                },21);
            }
            NightButton(y+850,"回到餐厅",LobbyBack);
        }

        void NightButton(float y, string label, Action action)
        {
            const float w=310, h=66, x=360-w/2;
            if(action==null) { Button(x,y,w,h,label,Gold,null,27); return; }
            HitBox(x,y,w,h,action);
            if(Holding(x,y,w,h)) y+=5;
            Box(x,y+8,w,h,Hex(0x8a3a0a),h/2);
            Box(x,y,w,h,Hex(0x9b4610),h/2);
            Box(x+3,y+2,w-6,h-4,Hex(0xfff7ba),h/2-2);
            Box(x+6,y+6,w-12,h-11,Hex(0xffbc2f),h/2-5);
            Region("ButtonGlass",x+6,y+6,w-12,h-11,0,0,1,1);
            Text(x,y+2,w,h,label,29,Cream);
            Text(x,y,w,h,label,29,Hex(0x72300b));
        }

        float NightPanel(string title, float h)
        {
            float y=(height-h)*.5f;
            Box(0,0,720,height,Tint(.02f,.05f,.14f,.74f));
            // The report can replace a live board while a finger is still down.
            if(nightPage!=NightPage.Report)
            {
                HitBox(0,0,720,y,LobbyBack);
                HitBox(0,y+h,720,y,LobbyBack);
            }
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
                NightButton(y+675,chosen!=null?"返回员工详情":"返回招募结果",LobbyBack);
            }
            else
            {
                string tip=filled==dayTeam.Length ? "点选一位助手，更换上阵伙伴" :
                    hasReserves && filled>0 ? "点选空位可上阵，点选已有助手可换人" : "招募新助手后会自动补上第一个空位";
                Text(80,y+599,560,52,tip,22,Mint);
                Button(84,y+675,264,66,"员工宿舍",Mint,OpenDayPool,26,Symbol.Moon);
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

        bool DayPoolMaxed()
        {
            int total=0;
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
            if(game.coins<game.DrawPrice || DayPoolMaxed()) return;
            var results=game.Recruit(1,daySmoke ? new System.Random(37) : null);
            if(results==null) return;
            draws=results;
            ShowRecruit(0);
            int empty=Array.IndexOf(dayTeam,null);
            autoSlot=-1;
            if(results[0].points==0 && empty>=0 && game.EquipHelper(newHelper,empty))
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
            bool maxed=DayPoolMaxed();
            Button(175,y+507,370,55,$"员工宿舍    {Residents().Count} 人    ›",Mint,OpenDayPool,24,Symbol.Moon);
            int cost=game.DrawPrice;
            Text(86,y+568,548,31,"只招募普通卡，重复卡为对应英雄增加 1 点",21,Cream);
            Text(86,y+599,548,28,$"攒满 {Diner.DayUpgradePoints} 点，可在员工宿舍花金币升级",19,Mint);
            if(maxed) NightButton(y+634,"全部满级",null);
            else if(game.coins<cost) NightButton(y+634,$"还差 {cost-game.coins} 金币",null);
            else NightButton(y+634,$"招募一次  {cost} 金币",RecruitDayHelper);
            NightLink(y+735,"查看阵容",NightPage.Crew);
        }

        void DrawDayResult()
        {
            var hero=newHelper;
            bool active=OnDayTeam(hero);
            bool duplicate=draws[drawIndex].points>0;
            string status=autoSlot>=0?$"已自动上阵 · 第 {autoSlot+1} 位":active?"已在阵容中":"已入住员工宿舍";
            if(duplicate) status=$"{hero.spec.name}   ·   英雄点数 {hero.dayPoints} / {Diner.DayUpgradePoints}";
            RevealArt(status);
            if(drawTime<DrawReady) return;
            float mid=height*.5f;
            RecruitBalance(mid);
            Button(34,mid+378,180,74,"返回招募",Cream,LobbyBack,23);
            bool maxed=DayPoolMaxed();
            var displayed=draws;
            Action again=null;
            if(!maxed && game.coins>=game.DrawPrice)
                again=()=>{ if(nightPage==NightPage.Result && draws==displayed) RecruitDayHelper(); };
            Button(228,mid+378,264,74,maxed?"全部满级":$"继续抽卡  {game.DrawPrice}",Mint,again,23,Symbol.Coin);
            if(duplicate)
                Button(506,mid+378,180,74,game.CanUpgradeDayHero(hero)?"去升级":"查看员工",Gold,()=>{
                    draws=null;
                    OpenDayPool();
                    poolOrigin=NightPage.Recruit;
                    chosen=hero;
                },23);
            else
                Button(506,mid+378,180,74,active?"查看阵容":"选择上阵",Gold,()=>{
                    if(active) { draws=null; nightPage=NightPage.Crew; }
                    else nightPage=NightPage.Place;
                },23);
        }

        string PoolStatus(Employee hero)
        {
            string progress=game.DayUpgradeCost(hero)==0 ? "已满级" :
                game.CanUpgradeDayHero(hero) ? "可升级" : $"{hero.dayPoints}/{Diner.DayUpgradePoints} 点";
            return (OnDayTeam(hero)?"上阵中":"已招募")+"  ·  "+progress;
        }

        void DrawDayPool()
        {
            var residents=Residents();
            if(chosen!=null && !residents.Contains(chosen)) chosen=null;
            if(chosen!=null) { DrawDayHero((height-980)/2); return; }
            float panelHeight=residents.Count>0 && residents.Count<=3 ? 684 : 980;
            float y=(height-panelHeight)/2;
            PanelFrame(y,panelHeight,LobbyBack);
            Icon(Symbol.Moon,91,y+55,78);
            Text(151,y+21,225,68,"员工宿舍",36,Cream,true);
            Wallet(393,y+29,184,53);
            Button(602,y+21,66,63,"×",Pink,LobbyBack,40);
            Button(56,y+130,293,62,"上阵助手",CardFace,()=>nightPage=NightPage.Crew,24);
            Button(368,y+130,293,62,$"已入住  {residents.Count} 人",Gold,()=>crewPage=0,24);
            Dormitory(y,residents,panelHeight,()=>nightPage=NightPage.Recruit,PoolStatus);
        }


        void UpgradeArrow(float x,float y,float r)
        {
            DayLine(x-r,y,x+r,y,6,Gold);
            DayLine(x+r*.3f,y-r*.65f,x+r,y,6,Gold);
            DayLine(x+r*.3f,y+r*.65f,x+r,y,6,Gold);
        }

        void UpgradeBanner(Employee hero,float top,int grade,bool max)
        {
            if(hero.id=="Luma") Region("Stars/UpgradeLuma",50,top,620,340,0,0,1,1);
            else
            {
                // Keep the printed rank and wage out of the landscape crop.
                Region(hero.spec.card,50,top,400,340,.045f,.135f,.91f,.555f);
                Region("Stars/UpgradeFade",50,top,620,340,0,0,1,1);
            }
            Region("Stars/UpgradeFrame",50,top,620,340,0,0,1,1);
            Text(440,top+60,206,74,hero.spec.name,Math.Min(58,192/hero.spec.name.Length),Cream);
            bool active=OnDayTeam(hero);
            Box(487,top+145,112,37,active?Mint:Cream,18);
            Text(487,top+144,112,37,active?"上阵中":"已招募",22,Ink);
            Box(441,top+202,83,39,Hex(0x365676),19);
            Text(441,top+201,83,39,game.rules.qualityNames[grade],21,Cream);
            if(!max) UpgradeArrow(543,top+221,11);
            Box(562,top+202,85,39,max?Gold:RecruitColors[grade+1],19);
            Text(562,top+201,85,39,max?"满级":game.rules.qualityNames[grade+1],21,Ink);
        }

        void UpgradeTicket(Employee hero,float top,int grade,bool max)
        {
            var skill=game.SkillFor(hero);
            string label,unit,description;
            switch(skill.kind)
            {
                case DaySkillKind.Assist: label="代炒间隔";unit="秒";description="开业5秒后自动代炒";break;
                case DaySkillKind.Shortcut: label="冷却时间";unit="秒";description="连两格自动成菜";break;
                case DaySkillKind.Soothe: label="耐心恢复";unit="%";description="耐心耗尽时恢复，每人一次";break;
                case DaySkillKind.Promote: label="售价提升";unit="%";description="提高所有菜品的售价";break;
                case DaySkillKind.Welcome: label="额外耐心";unit="秒";description="增加每位顾客的初始耐心";break;
                case DaySkillKind.Tea: label="恢复耐心";unit="秒";description="上菜时为后排顾客恢复耐心";break;
                case DaySkillKind.Attract: label="间隔缩短";unit="%";description="首位顾客入座后加快来客";break;
                case DaySkillKind.Streak: label="每层奖励";unit="金";description="连单最多5层，顾客流失清零";break;
                default: throw new ArgumentOutOfRangeException();
            }
            Region("Stars/UpgradeTicket",66,top,588,252,0,0,1,1);
            if(skill.kind==DaySkillKind.Assist) Image("Stars/UpgradeWok",161,top+3,155,155);
            else SkillBust(hero.spec,161,top+145,119);
            Text(278,top+20,110,63,skill.name,43,Ink,true);
            Box(404,top+31,132,39,Sea,19);
            Text(404,top+30,132,39,skill.timed?"自动触发":"被动技能",23,Cream);
            Text(278,top+83,360,51,description,Math.Min(26,341/description.Length),Ink,true);
            Text(103,top+162,174,77,label,30,Ink);
            Text(284,top+162,141,77,skill.power+unit,34,Ink);
            if(!max)UpgradeArrow(445,top+201,16);
            Text(466,top+161,157,77,max?"已满级":Diner.DaySkillAt(hero.id,grade+1).power+unit,39,Sea);
        }

        void DrawDayHero(float y)
        {
            var hero=chosen;
            int grade=game.DayGrade(hero), cost=game.DayUpgradeCost(hero);
            const int need=Diner.DayUpgradePoints;
            bool max=cost==0;
            Box(0,0,720,height,Tint(.02f,.05f,.14f,.74f));
            HitBox(0,0,720,y,LobbyBack);
            HitBox(0,y+980,720,y,LobbyBack);
            Box(24,y,672,980,Hex(0x643013),47);
            Box(26,y+2,668,976,Gold,45);
            Box(33,y+9,654,962,Hex(0x13304a),38);
            Glint(84,y+41,32);
            Text(115,y+21,240,69,"英雄升级",42,nightGold,true);
            Wallet(387,y+30,188,53);
            Text(589,y+18,72,72,"×",46,nightGold);
            HitBox(589,y+18,72,72,LobbyBack);
            UpgradeBanner(hero,y+105,grade,max);
            UpgradeTicket(hero,y+465,grade,max);
            Glint(94,y+750,30);
            Text(119,y+739,164,48,"英雄点数",28,Cream,true);
            if(!max && hero.dayPoints>=need && game.coins<cost)
                Text(272,y+739,216,48,$"还差 {cost-game.coins:N0} 金币",20,nightGold);
            Text(485,y+739,166,48,max?"已满级":$"{hero.dayPoints}/{need}",30,Mint);
            Box(74,y+793,572,43,Hex(0x38777e),21);
            Box(77,y+796,566,37,nightInk,18);
            float step=550f/need;
            for(int i=0;i<need;i++)
            {
                float x=87+i*step;
                bool filled=max || i<hero.dayPoints;
                Box(x,y+802,step-4,25,filled?Mint:Hex(0x234562),10);
                if(filled)Region("ButtonGlass",x,y+802,step-4,25,0,0,1,1);
            }
            if(OnDayTeam(hero))
                Button(82,y+875,213,69,"查看阵容",Mint,()=>{ chosen=null; nightPage=NightPage.Crew; },23);
            else
                Button(82,y+875,213,69,"选择上阵位置",Mint,()=>nightPage=NightPage.Place,23);
            Action upgrade=null;
            if(game.CanUpgradeDayHero(hero))
                upgrade=()=>{
                    if(chosen!=hero || game.DayGrade(hero)!=grade || !game.UpgradeDayHero(hero)) return;
                    Save();
                    Sound(3);
                };
            Button(310,y+875,328,69,max?"已满级":"",Gold,upgrade,28);
            if(!max)
            {
                float top=y+875+(upgrade!=null && Holding(310,y+875,328,69)?3:0);
                Color ink=upgrade==null?Slate:Ink;
                Text(347,top,87,69,"升级",30,ink);
                Icon(Symbol.Coin,458,top+34,47);
                Text(489,top,135,69,cost.ToString("N0"),28,ink,true);
            }
            DetailCard(hero,true,y+105,true);
        }

        // Original illustrations include the old daily wage and starting grade.
        // Keep the frame and artwork while showing today's skill and any upgrade.
        void DayCardCaption(UnitSpec unit,int grade,float x,float y,float w,float h)
        {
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
            const int panelHeight=996;
            float y=(height-panelHeight)*.5f;
            Box(0,0,720,height,Tint(.02f,.05f,.09f,.66f));
            HitBox(0,0,720,y,LobbyBack);
            HitBox(0,y+panelHeight,720,y,LobbyBack);
            Region("MenuBoard",6,y,708,panelHeight,0,0,1,1);
            Box(589,y+24,61,61,coffee,31);
            Box(592,y+26,55,55,Hex(0xc8432d),28);
            Text(587,y+16,66,70,"×",42,Cream);
            HitBox(581,y+15,78,78,LobbyBack);
            int owned=0;
            for(int i=0;i<game.dishes.Length;i++) if(game.OwnsDayDish(i)) owned++;
            Text(85,y+116,190,50,$"已解锁  {owned} / {game.dishes.Length}",23,Cream,true);
            Text(280,y+103,160,67,"菜单",41,nightGold);
            Glint(289,y+139,27);
            Glint(431,y+139,27);
            Wallet(464,y+113,190,52,false);
            for(int i=0;i<shopGroups.Length;i++)
            {
                int category=i;
                float x=83+188*i;
                bool active=i==shopCategory || Holding(x,y+175,178,54);
                Text(x,y+171,178,54,shopGroups[i],26,active?nightGold:Cream);
                if(active) Box(x+38,y+223,102,5,nightGold,2);
                HitBox(x,y+175,178,54,()=>SelectShopGroup(category));
            }
            Box(83,y+232,554,2,Tint(1,.96f,.85f,.55f));
            int pages=(shopDishes.Count+ShopRows-1)/ShopRows;
            for(int row=0;row<ShopRows;row++)
            {
                int item=ShopRows*shopPage+row;
                if(item>=shopDishes.Count) break;
                DrawShopDish(shopDishes[item],y+248+125*row);
            }
            void Turn(int step) { shopPage+=step; boughtDish=-1; }
            if(shopPage>0) Button(79,y+877,120,54,"‹ 上一页",butter,()=>Turn(-1),21);
            if(shopPage+1<pages) Button(521,y+877,120,54,"下一页 ›",butter,()=>Turn(1),21);
            Text(205,y+864,310,40,$"第 {shopPage+1} / {pages} 页",23,Cream);
            string note=boughtDish>=0 ? game.dishes[boughtDish].label+"已加入菜单" : "解锁后顾客就能点这道菜";
            Text(201,y+904,318,38,note,20,boughtDish>=0?nightGold:Mint);
        }

        void DrawShopDish(int index, float top)
        {
            var dish=game.dishes[index];
            bool owned=game.OwnsDayDish(index);
            if(index==boughtDish) Box(76,top,568,114,Tint(1,.85f,.3f,.18f),18);
            Box(83,top+116,554,2,Tint(1,.96f,.85f,.28f));
            Image(dish.icon,133,top+11,94,92);
            Text(188,top+9,173,40,dish.label,dish.label.Length>7?20:23,Cream,true);
            Text(360,top+9,48,40,"售价",18,Muted);
            Icon(Symbol.Coin,419,top+29,28);
            string sale=game.DayDishPrice(index).ToString();
            Text(436,top+9,45,40,sale,sale.Length>3?18:21,nightGold,true);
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
                Text(489,top+21,139,38,"已解锁",23,Mint);
                Text(489,top+57,139,32,Diner.BaseDayDish(dish.id)?"初始菜品":"已加入菜单",17,Cream);
                return;
            }
            int cost=game.DayDishCost(index);
            bool ready=game.coins>=cost;
            if(ready) HitBox(487,top+10,144,94,()=>BuyShopDish(index));
            float y=top+(ready?Holding(487,top+10,144,94)?20:16:9);
            float h=ready?82:66;
            Color ink=ready?coffee:Cream;
            if(ready) Box(487,y+4,144,h,caramel,19);
            Box(487,y,144,h,ready?Gold:Tint(1,.96f,.85f,.1f),19);
            if(ready) Region("ButtonGlass",487,y,144,h,0,0,1,1);
            Text(487,y+2,144,h*.48f,"解锁",22,ink);
            string price=cost.ToString("N0");
            float coinX=548-price.Length*6;
            Icon(Symbol.Coin,coinX,y+h*.73f,30);
            Text(coinX+18,y+h*.48f,94,h*.5f,price,20,ink,true);
            if(!ready) Text(481,top+77,156,30,$"还差 {cost-game.coins:N0}",18,Pink);
        }

        const float ReportHeight = 840;
        const float ReportDuration = 1.2f;
        float reportTime;
        float ReportBonusHeight => game.lastPromotionRate>0 || game.lastStreak>0 ? 142 : 0;
        float ReportTop => (height-ReportHeight-ReportBonusHeight)/2+120;

        void DrawDayReport()
        {
            if(service==null && game.daysClosed==0)
            {
                float start=NightPanel("营业账本",360);
                Text(60,start+129,600,60,"完成首日营业后，可在这里查看收支",26,Cream);
                NightButton(start+241,"回到餐厅",LobbyBack);
                return;
            }
            // Only animate a newly closed day. Reading the register always shows final figures.
            float t=service==null ? ReportDuration : reportTime;
            float PhaseAt(float start,float duration) => Math.Min(1,Math.Max(0,(t-start)/duration));
            float fall=1-PhaseAt(.04f,.43f);
            float y=ReportTop+215*fall*fall*(2.1f*fall-1.1f), extra=ReportBonusHeight;
            int net=game.lastEarned-game.lastPenalty;
            Color paper=Hex(0xfff7df), ink=Hex(0x60331c), teal=Hex(0x027d70), red=Hex(0xc44332);
            Box(0,0,720,height,Tint(.018f,.045f,.093f,.81f*PhaseAt(0,.24f)));
            float paperAlpha=PhaseAt(.04f,.21f);
            ui.cardOpacity=paperAlpha;

            // A brass-edged receipt, with the house mascot peeking over its nameplate.
            Box(99,y+43,522,633+extra,Tint(.06f,.025f,.01f,.45f),39);
            Box(101,y+28,518,631+extra,coffee,36);
            Box(106,y+31,508,620+extra,Hex(0xf2a73d),31);
            Box(111,y+34,498,609+extra,Color.white,27);
            Box(113,y+41,494,599+extra,paper,25);
            var crop=dayPortraits[0];
            float pop=PhaseAt(.18f,.32f);
            float bounce=(float)Math.Sin(pop*Math.PI);
            ui.cardOpacity=pop;
            Region("DayGuests",279,y-124+62*(1-pop)-22*bounce,162,157,crop.x/1536,crop.y/1024,crop.width/1536,crop.height/1024);
            for(int s=-1;s<=1;s+=2)
            {
                float flash=(float)Math.Sin(Math.PI*PhaseAt(.29f,.54f));
                Icon(Symbol.Star,360+s*(84+34*pop),y-42-18*bounce,63+14*bounce);
                Glint(360+s*(163+24*flash),y-20-30*flash,26+23*flash);
                Glint(360+s*(91+18*flash),y-86-30*flash,20+14*flash);
            }
            ui.cardOpacity=paperAlpha;
            Box(78,y+8,564,87,Hex(0x8b311c),29);
            Box(78,y,564,88,coffee,29);
            Box(82,y+3,556,80,Gold,25);
            Box(86,y+7,548,72,Hex(0xc83629),22);
            ui.cardOpacity=.58f*paperAlpha;
            Region("ButtonGlass",86,y+7,548,72,0,0,1,1);
            ui.cardOpacity=paperAlpha;
            Icon(Symbol.Star,139,y+43,48);
            Icon(Symbol.Star,581,y+43,48);
            Text(160,y+6,400,72,"营业结算",45,Hex(0x942016));
            Text(160,y+2,400,72,"营业结算",45,Cream);

            ui.cardOpacity=PhaseAt(.24f,.18f);
            Text(125,y+103,470,44,$"第 {game.daysClosed} 天  ·  "+(net<0?"今日亏损":"今日盈利"),26,ink);
            double remaining=1-PhaseAt(.28f,.60f);
            int shown=(int)Math.Round(net*(1-remaining*remaining));
            const string signed="+#,0;-#,0;0";
            string amount=shown.ToString(signed);
            int digits=net.ToString(signed).Length;
            int size=Math.Min(78,570/digits);
            float pulse=(float)Math.Sin(Math.PI*PhaseAt(.76f,.3f));
            Icon(Symbol.Coin,342-digits*size*.30f,y+201,96+12*pulse);
            Text(165,y+140,470,102,amount,size,net<0?red:teal);

            void Perforation(float top)
            {
                ui.Picture(orderDivider,new Rect(0,0,31,1),143,top,434,3);
                DayCircle(108,top,13,caramel);
                DayCircle(612,top,13,caramel);
            }
            ui.cardOpacity=PhaseAt(.48f,.20f);
            Perforation(y+264);
            Text(130,y+278,230,40,"完成订单",24,ink);
            Text(130,y+311,230,58,game.lastServed+" 单",37,teal);
            Box(359,y+289,2,72,Hex(0xeac999));
            Text(360,y+278,230,40,"流失顾客",24,ink);
            Text(360,y+311,230,58,game.lastLost+" 位",37,game.lastLost>0?red:teal);
            Perforation(y+388);

            void Row(float top,string label,string value,Color color)
            {
                Text(155,top,214,48,label,25,ink,true);
                Text(358,top,217,48,value,Math.Min(29,335/value.Length),color);
            }
            ui.cardOpacity=PhaseAt(.62f,.19f);
            Row(y+401,"营业收入",game.lastEarned.ToString(signed),teal);
            if(extra>0)
            {
                void Bonus(float x,string id,string label,int value)
                {
                    var hero=Array.Find(game.rules.units,u=>u.id==id);
                    SkillBust(hero,x+47,y+553,94);
                    Text(x+105,y+455,121,32,hero.name,22,ink);
                    Text(x+105,y+484,121,30,label,20,ink);
                    string gain="+"+value.ToString("N0");
                    Text(x+105,y+511,121,43,gain,Math.Min(29,188/gain.Length),teal);
                }
                bool promo=game.lastPromotionRate>0, streak=game.lastStreak>0;
                if(promo) Bonus(streak?136:248,"Yan",$"宣传 +{game.lastPromotionRate}%",game.lastPromotion);
                if(streak) Bonus(promo?368:248,"Jinjin","连赏",game.lastStreak);
                Text(125,y+559,470,34,"技能加成已计入营业收入",19,coffee);
                y+=extra;
            }
            ui.cardOpacity=PhaseAt(.72f,.19f);
            Row(y+450,"超时惩罚",(-game.lastPenalty).ToString(signed),game.lastPenalty>0?red:ink);
            ui.cardOpacity=PhaseAt(.82f,.19f);
            Box(145,y+506,430,2,Hex(0xeac999));
            Row(y+514,"当前余额",game.coins.ToString("N0"),ink);
            int goal=game.GearGoal();
            if(goal>=0)
            {
                int gap=game.GearCost(goal)-game.coins;
                Box(132,y+560,456,58,deepSea,18);
                string label=game.wishId>0?"心愿":game.lastHints>=2 && goal==0?$"提示{game.lastHints}次":"推荐";
                Text(137,y+559,446,31,$"{label} · {Diner.GearNames[goal]}   "+(gap>0?$"差{gap}金":"去购买")+"  ›",21,Gold);
                Text(137,y+586,446,29,game.GearEffect(goal),18,Cream);
                if(t>=.98f) HitBox(132,y+560,456,58,OpenWorkshop);
            }
            else Text(118,y+566,484,39,"设备已全部满级",21,teal);
            ui.cardOpacity=PhaseAt(.98f,.22f);
            if (t<.98f) HitBox(0,0,720,height,()=>reportTime=ReportDuration);
            else NightButton(y+622+20*(1-ui.cardOpacity),"回到餐厅",LobbyBack);
            ui.cardOpacity=1;
        }
    }
}
