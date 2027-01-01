using System;
using System.Collections.Generic;
using UnityEngine;

namespace CosmicKitchen
{
    public sealed partial class RestaurantMainScene
    {
        enum NightPage { Lobby, Crew, Swap, Recruit, Pool, Result, Place, Shop, Report, Stations, Awards }
        NightPage nightPage, poolOrigin;
        Employee[] dayTeam;
        Employee newHelper => draws==null || DrawSummary ? null : lastDraw;
        bool RevealingBatch => draws!=null && draws.Length>1 && !DrawSummary;
        Employee incomingHelper => chosen ?? newHelper;
        int swapSlot, reservePage;
        const int ShopGroupSize=20, ShopRows=5;
        static readonly string[] shopGroups={ "家常", "精品", "招牌" };
        readonly List<int> shopDishes=new List<int>(ShopGroupSize);
        int shopCategory, shopPage, boughtDish=-1;
        static readonly Color nightGold = Hex(0xffe58f), nightInk = Hex(0x0a1e36);
        TutorialProgress Tutorial => new TutorialProgress(game.daysClosed, daySmoke);
        int ServiceDay => Tutorial.Shift;
        // Show the live result until confirmed. The ledger always reads the last saved result.
        int ReportEarned => service?.earned ?? game.lastEarned;
        int ReportPenalty => service?.penalty ?? game.lastPenalty;
        int ReportServed => service?.served ?? game.lastServed;
        int ReportLost => service?.lost ?? game.lastLost;
        int ReportPromotion => service?.promotionEarned ?? game.lastPromotion;
        int ReportPromotionRate => service?.promotionRate ?? game.lastPromotionRate;
        int ReportStreak => service?.streakEarned ?? game.lastStreak;
        void InitDayCrew()
        {
            dayTeam = game.BindDayCrew();
#if !CK_WX_PACKS || UNITY_EDITOR
            InitLobbyProps();
#endif
        }

        void ShowDayReport()
        {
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

        bool Reserve(Employee hero) => hero?.spec!=null && !OnDayTeam(hero);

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
            if(chestPreview) { chestPreview=false; return; }
            if(nightPage==NightPage.Awards) HideAwardRanks();
            if(nightPage==NightPage.Result && RevealingBatch) { ShowRecruit(draws.Length); return; }
            if (nightPage == NightPage.Report && service != null && Tutorial.Confirm(game, service))
            {
                service = null;
                if (!game.pendingCounterUnlock) StartUnlock(Tutorial.NewFeature);
                Save();
            }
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

        int awardPage;
        readonly int[] awardOrder=new int[Diner.Awards.Length];
        static readonly uint[] AwardTints={0xffebbf,0xdff3da,0xece0fc,0xddeefa,0xffe0cc,0xf1f3cf};
        static readonly string[] RankTitles={"今日销冠","宇宙首富","倒霉蛋"};
        static readonly string[] RankGoals={"当日营业额第一","累计营业额第一","当日被偷金额第一"};
        void OpenAwards()
        {
            nightPage=NightPage.Awards;
            awardPage=0;
            int next=0;
            // Keep cards stationary after a claim so a second tap cannot claim another card.
            for(int group=0;group<3;group++)
                for(int id=0;id<awardOrder.Length;id++)
                    if((game.CanClaim(id)?0:game.Completed(id)?2:1)==group) awardOrder[next++]=id;
        }
        void AwardIcon(int icon,float cx,float top,float size)
        {
            Region("AwardIcons",cx-size/2,top,size,size,(icon%3)/3f,(icon/3)/3f,1/3f,1/3f);
        }
        void CollectAward(int id,bool chest)
        {
            if(nightPage!=NightPage.Awards || chestPreview!=chest || !game.ClaimAward(id,chest)) return;
            chestPreview=false;
            Save();
            PlayCue(Cue.Recipe);
        }
        void TurnAwards(int direction)
        {
            if(chestPreview) return;
            int next=Mathf.Clamp(awardPage+direction,0,2);
            if(next==awardPage) return;
            HideAwardRanks();
            awardPage=next;
        }
        bool chestPreview;
        void DrawChestPreview(int count,int chest)
        {
            float y=height/2-302;
            bool ready=game.ChestReady;
            bool full=ready && game.coins>int.MaxValue-Diner.ChestReward(chest);
            DrawScrim(Tint(.09f,.04f,.02f,.68f));
            HitBox(0,0,720,height,LobbyBack);
            ui.Hit(72,y,576,604,null);
            DayFrame(72,y,576,604,Hex(0xfff1d5),38,true);
            Box(86,y+14,548,180,Hex(0x104951),28);
            AwardIcon(0,360,y+24,111);
            Glint(283,y+79,24);
            Glint(433,y+48,32);
            Text(120,y+133,480,49,"经营勋章宝箱",34,butter);
            PaperTile(567,y+27,53,53,26);
            Text(567,y+23,53,53,"×",38,coffee);
            HitBox(552,y+15,80,80,LobbyBack);

            string hint=chest==0?"全部宝箱已领取":full?"金币余额已达上限":ready?"已达标，可以领取宝箱":$"再集齐 {Diner.ChestGoal(chest)-count} 枚即可领取";
            Text(90,y+201,540,49,$"已有 {count} 枚  ·  {hint}",24,forest);
            for(int i=1;i<=Diner.ChestCount;i++)
            {
                float top=y+260+(i-1)*76;
                bool claimed=(game.chestClaims & (1<<i))!=0;
                int goal=Diner.ChestGoal(i);
                Box(110,top,500,66,i==chest?Gold:Hex(0xedd2a6),18);
                Box(113,top+3,494,60,i==chest?Hex(0xffe7a4):Hex(0xfff9ea),16);
                AwardIcon(7,150,top+12,42);
                Text(181,top,98,65,$"{goal} 枚",25,coffee,true);
                CrewMark(CrewIcon.Coin,298,top+33,36);
                Text(323,top,121,65,$"{Diner.ChestReward(i):N0}",26,coffee,true);
                string state=claimed?"已领取":i==chest && ready?"可领取":count>=goal?"已达标":$"{count} / {goal}";
                Text(450,top,145,65,state,23,claimed||count>=goal?forest:cocoa);
            }
            if(ready && !full)
                CrewButton(148,y+502,424,70,$"领取 {Diner.ChestReward(chest):N0} 金币",()=>CollectAward(chest,true),false,29);
            else CrewButton(148,y+502,424,70,"知道了",LobbyBack,true,29);
        }
        void DrawAwards()
        {
            float h=Mathf.Min(height-24,1220);
            float y=DrawCrewClipboard("成就",h,CrewIcon.Coin,wallet:true);
            int count=game.MedalCount, chest=game.NextChest, goal=Diner.ChestGoal(chest==0?Diner.ChestCount:chest);
            float banner=y+121;
            Box(52,banner,616,120,Gold,27);
            Box(56,banner+4,608,112,Hex(0x104951),24);
            AwardIcon(7,121,banner+10,99);
            Glint(79,banner+29,21);
            Text(169,banner+8,362,46,chest==0?"宝箱已领完":game.ChestReady?$"领取宝箱  +{Diner.ChestReward(chest):N0} 金币":$"集齐 {goal} 枚经营勋章",27,butter);
            Badge(189,banner+62,320,39,Hex(0xfff0c8));
            float progress=312*Mathf.Clamp01((float)count/goal);
            if(progress>0) Badge(193,banner+66,progress,31,Gold);
            Text(189,banner+60,320,39,$"{Math.Min(count,goal)} / {goal}",23,coffee);
            AwardIcon(0,590,banner+10,100);
            if(game.ChestReady)
            {
                Glint(548,banner+25,36);
                DayCircle(638,banner+18,12,Hex(0xf13926));
            }
            HitBox(52,banner,616,120,()=>{ HideAwardRanks(); chestPreview=true; });
            float top=y+255, step=(h-352)/3;
            for(int i=0;i<6;i++)
            {
                int index=awardPage*6+i;
                float x=52+i%2*314, row=top+i/2*step, mid=x+151;
                bool rank=index>=awardOrder.Length;
                int id=rank?index-awardOrder.Length:awardOrder[index];
                var award=rank?default:Diner.Awards[id];
                bool ready=!rank && game.CanClaim(id);
                float bh=step-13;
                Box(x,row+5,302,bh,Hex(0xd5af7f),24);
                Box(x,row,302,bh,ready?Gold:paperWhite,24);
                Box(x+4,row+4,294,bh-8,Hex(ready?0xffdf94:AwardTints[i]),21);
                float size=bh-132;
                if(rank) Region("HonorCharms",mid-size/2,row+7,size,size,id/3f,0,1/3f,1);
                else AwardIcon(award.icon,mid,row+7,size);
                if(ready){ Glint(mid-size*.6f,row+29,24); Glint(mid+size*.57f,row+size*.7f,29); }
                Text(x,row+bh-127,302,42,rank?RankTitles[id]:award.title,31,forest);
                Text(x,row+bh-85,302,32,rank?RankGoals[id]:award.condition,21,cocoa);
                float foot=row+bh-50;
                if(rank)
                {
                    if(!awardRanksVisible) Text(x,foot,302,40,Tutorial.Friends?"微信内查看勋章":"第4天解锁好友榜",21,forest);
                }
                else if(ready) CrewButton(x+30,foot-1,242,44,$"领取  +{award.reward} 金币",()=>CollectAward(id,false),false,22);
                else if(game.Completed(id))
                {
                    CrewMark(CrewIcon.Check,mid-54,foot+20,34);
                    Text(x+27,foot,275,39,"已获得",23,forest);
                }
                else
                {
                    int n=game.AwardProgress(id);
                    if(award.goal==1) Text(x,foot,302,39,"未达成",22,cocoa);
                    else
                    {
                        Badge(x+20,foot+10,123,20,Hex(0xcab495));
                        if(n>0)
                        {
                            float fill=Mathf.Max(3,123f*n/award.goal);
                            Box(x+20,foot+10,fill,20,sea,Mathf.Min(fill/2,10));
                        }
                        string label=$"{n}/{award.goal}";
                        Text(x+146,foot,150,39,label,Math.Min(22,223/label.Length),forest);
                    }
                }
            }
            if(awardPage==2 && !chestPreview) ShowAwardRanks(top+step,step);
            float nav=y+h-90;
            if(awardPage>0) CrewButton(62,nav,101,54,"‹",()=>TurnAwards(-1),true,35);
            if(awardPage<2) CrewButton(557,nav,101,54,"›",()=>TurnAwards(1),true,35);
            Text(167,nav,386,55,awardPage==2?"3 / 3   榜首荣誉独立收藏":$"{awardPage+1} / 3   已获得 {count} / 15",22,forest);
            if(chestPreview) DrawChestPreview(count,chest);
        }

        void DrawDayLobby()
        {
            if((nightPage==NightPage.Place && incomingHelper==null) || (nightPage==NightPage.Result && draws==null))
                nightPage=NightPage.Crew;
            // Register only the active page's hit targets.
            switch(nightPage)
            {
                case NightPage.Awards: DrawAwards(); return;
                case NightPage.Lobby:
                    var r=trophyCase.artwork;
                    int tier=game.MedalCount/5;
                    if(tier>=1) Glint(r.x+r.width*.26f,r.y+r.height*.39f,19);
                    if(tier>=2) Glint(r.x+r.width*.74f,r.y+r.height*.39f,19);
                    if(tier>=3) AwardIcon(4,r.center.x,r.y-7,r.width*.28f);
                    if(game.HasAwards)
                    {
                        DayCircle(r.xMax-34,r.y+40,15,Cream);
                        DayCircle(r.xMax-34,r.y+40,12,Hex(0xec3926));
                        DayCircle(r.xMax-37,r.y+36,3,Cream);
                    }
                    // The angled register's screen is left of centre and slopes down to the right.
                    if (Tutorial.PromptOpen)
                    {
                        float top = openSign.artwork.yMax + 8;
                        DrawTutorialHand(openSign.artwork.xMax - 36, openSign.artwork.center.y, Time.unscaledTime);
                        Badge(176,top,368,52,deepSea);
                        Text(176,top,368,48,"点击开门，开启新的一天",26,Cream);
                    }
                    var ledger=till.artwork;
                    float w=ledger.width, cy=ledger.y+ledger.height*.686f;
                    string balance=game.coins.ToString(game.coins>=1000000?"0":"N0");
                    bool coin=game.coins<10000;
                    float textWidth=w*(coin ? .33f : .47f);
                    // Keep long balances tall enough to read on the small glass display.
                    int fontSize=Mathf.RoundToInt(w*(balance.Length>=7 ? .132f : .155f));
                    float digitScale=Mathf.Min(1,textWidth*1.55f/(fontSize*balance.Length));
                    if(coin) CrewMark(CrewIcon.Coin,ledger.x+w*.222f,cy-w*.004f,w*.132f);
                    ui.Label(ledger.x+w*(coin ? .30f : .16f),cy-w*.096f,textWidth,w*.18f,
                        balance,fontSize,Hex(0xffe79c),false,font,-1.3f,digitScale);
                    return;
                case NightPage.Stations: DrawStations(); return;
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

        void DrawStations()
        {
            float top=DrawCrewClipboard("厨房设备",Mathf.Min(1050,height-16),CrewIcon.Coin,wallet:true);
            for(int i=0;i<4;i++)
            {
                int slot=i, level=game.StationLevel(i), cost=game.StationCost(i);
                float y=top+115+i*130;
                bool max=level>=5, buy=!max && game.coins>=cost;
                PaperTile(66,y,588,123,24);
                DayCircle(147,y+63,54,Hex(0xd19542));
                DayCircle(147,y+62,51,Hex(0xffdd92));
                DayCircle(147,y+59,47,Hex(0xfff6d6));
                float w=i==0?58:i==1?102:82,h=i==1?76:86;
                Equipment(Diner.StationTiles[i],147-w/2,y+61-h/2,w,h);
                Text(218,y+1,221,37,Diner.StationNames[i]+"  Lv."+level,28,coffee,true);
                string time=game.StationSeconds(i).ToString("0.##")+"秒";
                if(!max) time+=" → "+game.StationSeconds(i,1).ToString("0.##")+"秒";
                Text(218,y+34,222,31,time,23,Hex(0x006762),true);
                for(int j=0;j<5;j++) Box(219+j*41,y+68,35,10,j<level?Hex(0x0ba483):Hex(0xe1be88),6);
                string perk=i==0 ? (max?"空锅自动切条 · 5包":level>=3?"点击切条 · 5级自动":"3级点击切条 · 4包") :
                    i==2 ? (max?"空杯自动接饮料":level>=3?"点击接饮料 · 5级自动":"3级 · 点击接饮料") :
                    (level>=3?"已开启 · ":"3级 · ")+(i==1?"自动装盘":"自动打包");
                Text(218,y+81,222,36,perk,20,level>=3?forest:cocoa,true);
                Action upgrade=null;
                if(buy) upgrade=()=>{
                    if(game.UpgradeStation(slot)) { PlayCue(Cue.Recipe); Save(); }
                };
                Text(440,y+1,190,32,max?"已满级":"升级",21,forest);
                CrewButton(447,y+32,179,54,max?"完成":cost.ToString("N0"),upgrade,false,24,
                    buy?(CrewIcon?)CrewIcon.Coin:null);
                string note=max?"已提速至上限":buy?$"节省 {game.StationSeconds(i)-game.StationSeconds(i,1):0.##} 秒":$"还差 {cost-game.coins:N0}";
                Text(440,y+88,190,32,note,20,buy||max?Hex(0x006762):Hex(0xb44c25));
            }
            float row=top+635;
            PaperTile(66,row,588,110,24);
            Equipment(23,85,row+17,80,80);
            Equipment(15,138,row+27,65,72);
            Text(218,row+10,220,40,"自动出餐",28,forest,true);
            Text(218,row+50,220,29,"仅给当前顾客送出",20,cocoa,true);
            Text(218,row+77,220,29,"备好的薯条和饮料",20,cocoa,true);
            bool owned=game.autoServe;
            Action purchase=null;
            if(!owned && game.coins>=Diner.AutoServeCost)
                purchase=()=>{ if(game.BuyAutoServe()) { PlayCue(Cue.Recipe); Save(); } };
            Text(437,row+6,202,37,owned?"永久生效":purchase==null?$"还差 {Diner.AutoServeCost-game.coins:N0}":"永久购买",21,forest);
            CrewButton(447,row+44,179,58,owned?"已拥有":Diner.AutoServeCost.ToString("N0"),purchase,false,24,
                purchase!=null?(CrewIcon?)CrewIcon.Coin:null);
            row+=117;
            int lv=game.VacuumLevel, price=game.VacuumCost;
            PaperTile(66,row,588,119,24);
            Image("CoinVacuum",143,row+20,116,90);
            Text(218,row+6,228,40,"自动收币机  Lv."+lv,26,forest,true);
            Text(218,row+47,225,32,"巡逻并自动吸取钱币",21,cocoa,true);
            for(int j=0;j<5;j++) Box(219+j*41,row+85,35,11,j<lv?Hex(0x0ba483):Hex(0xe1be88),6);
            Action vacuum=null;
            if(lv<5 && game.coins>=price)
                vacuum=()=>{ if(game.UpgradeVacuum()) { PlayCue(Cue.Recipe); Save(); } };
            Text(440,row+3,190,34,lv==5?"已满级":lv==0?"永久购买":"升级",21,forest);
            CrewButton(447,row+32,179,54,lv==5?"完成":price.ToString("N0"),vacuum,false,24,
                vacuum!=null?(CrewIcon?)CrewIcon.Coin:null);
            Text(437,row+86,200,30,lv==5?"已解锁拖尾":vacuum==null?$"还差 {price-game.coins:N0}":lv==0?"自动收款":"提升收币速度",20,
                vacuum==null && lv<5?Hex(0xb44c25):forest);
            row+=126;
            PaperTile(66,row,588,111,24);
            Image("DinerMenu",145,row+6,100,99);
            Text(218,row+5,222,37,"菜单修改器",27,forest,true);
            Text(218,row+43,222,29,"已解锁菜品可上下架",20,cocoa,true);
            Text(218,row+71,222,29,$"至少保留 {Diner.MinimumListed} 道菜",20,cocoa,true);
            bool enabled=game.menuEditor;
            Action edit=null;
            if(enabled) edit=()=>{ SelectShopGroup(0); nightPage=NightPage.Shop; };
            else if(game.coins>=Diner.MenuEditorCost)
                edit=()=>{ if(game.BuyMenuEditor()) { PlayCue(Cue.Recipe); Save(); } };
            Text(437,row+4,202,36,enabled?$"已上架 {game.ListedCount()} 道":edit==null?$"还差 {Diner.MenuEditorCost-game.coins:N0}":"永久购买",21,forest);
            CrewButton(447,row+41,179,56,enabled?"管理菜单":Diner.MenuEditorCost.ToString("N0"),edit,enabled,24,
                !enabled && edit!=null?(CrewIcon?)CrewIcon.Coin:null);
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
            DrawScrim(Tint(.02f,.05f,.14f,.74f));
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
            SpringHeader(y);
            Text(96,y+38,528,68,title,37,nightGold);
            float offset=Math.Min(204,title.Length*18+32);
            Glint(360-offset,y+72,28);
            Glint(360+offset,y+72,28);
            Text(587,y+21,68,70,"×",45,nightGold);
            HitBox(587,y+21,68,70,LobbyBack);
            return y;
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
            float y=DrawCrewClipboard(current==null?"选择助手":"替换上阵",350+rows*128,CrewIcon.Check);
            float row=y+140;
            string caption=current==null?$"空位 {swapSlot+1}":$"当前  {current.spec.name}   ·   {game.SkillFor(current).summary}";
            Text(66,y+100,588,36,caption,21,cocoa);
            if(count==0)
            {
                Text(86,row,548,111,"暂无替补，招募新助手后即可换人",24,forest);
            }
            int index=0;
            foreach(var hero in game.roster)
            {
                if(!Reserve(hero) || index++/pageSize!=reservePage) continue;
                var skill=game.SkillFor(hero);
                int grade=game.DayGrade(hero);
                PaperTile(63,row,594,113,22);
                DrawHelperPortrait(hero.spec,123,row+55,91);
                Text(183,row+12,183,40,hero.spec.name+" · "+game.rules.qualityNames[grade],23,forest,true);
                Text(365,row+12,149,40,skill.name+" · "+(skill.timed?"自动":"被动"),20,cocoa,true);
                Text(183,row+54,331,42,skill.detail,Math.Min(21,326/skill.detail.Length),cocoa,true);
                CrewButton(520,row+27,121,59,"上阵",()=>EquipHelper(hero,swapSlot),true,24);
                HitBox(63,row,457,113,()=>EquipHelper(hero,swapSlot));
                row+=128;
            }
            float footer=y+140+rows*128;
            if(pages>1)
            {
                CrewButton(85,footer+12,60,56,"‹",reservePage>0?()=>reservePage--:(Action)null,true,32);
                CrewButton(575,footer+12,60,56,"›",reservePage+1<pages?()=>reservePage++:(Action)null,true,32);
                Text(210,footer+10,300,56,$"{reservePage+1} / {pages}",22,forest);
            }
            else Text(75,footer+8,570,46,"上阵后，原助手会回到员工宿舍",22,cocoa);
            CrewButton(74,footer+81,270,74,"返回阵容",LobbyBack,true);
            CrewButton(375,footer+81,270,74,"招募助手",()=>nightPage=NightPage.Recruit);
        }

        void AdvanceDayRecruitment(float dt)
        {
            if(nightPage==NightPage.Result && draws!=null)
                AdvanceRecruit(dt);
            AdvanceCardZoom(dt,nightPage==NightPage.Pool);
        }

        bool DayPoolMaxed()
        {
            if(game.roster.Count<game.rules.units.Length) return false;
            foreach(var hero in game.roster)
                if(game.DayGrade(hero)<game.rules.qualityNames.Length-1) return false;
            return true;
        }

        void RecruitDayHelper(int count=1)
        {
            if(nightPage!=NightPage.Recruit && (nightPage!=NightPage.Result || RevealingBatch || drawTime<DrawReady)) return;
            if(game.coins<game.DrawPrice*count || DayPoolMaxed()) return;
            var results=game.Recruit(count,daySmoke ? new System.Random(37) : null);
            if(results==null) return;
            draws=results;
            refreshRecruitRoom=true;
            ShowRecruit(0);
            foreach(var result in results)
            {
                int empty=Array.IndexOf(dayTeam,null);
                if(empty<0) break;
                if(result.points==0) game.EquipHelper(result.hero,empty);
            }
            if(DrawSummary) PlayCue(Cue.Recipe);
            nightPage=NightPage.Result;
            // Commit the hire even if the game is closed during the flip.
            Save();
        }

        const int BatchHeight=930;
        void DrawDayBatch()
        {
            float top=DrawCrewClipboard("十连招募",BatchHeight,CrewIcon.Horn,wallet:true);
            int added=0;
            if(batchFocus<0)batchFocus=Math.Max(0,Array.FindIndex(draws,d=>d.points==0));
            for(int i=0;i<draws.Length;i++)
            {
                var result=draws[i];
                bool fresh=result.points==0;
                if(fresh) added++;
                float step=drawTime-i*.04f;
                float x=56+123*(i%5), y=top+143+210*(i/5);
                if(step<.1f)
                {
                    float width=115*(1-RevealEase(step/.1f));
                    if(width>1) Region(RecruitCardBack,x+(115-width)/2,y, width,193,0,0,1,1);
                    continue;
                }
                float t=RevealEase((step-.1f)/.14f);
                if(t<.01f) continue;
                if(batchFocus==i && t>.9f) Box(x-4,y-4,123,201,forest,23);
                PaperTile(x+57.5f*(1-t),y,115*t,193,Mathf.Min(19,55*t));
                DrawHelperPortrait(result.hero.spec,x+57,y+57,96*t);
                if(t<.75f) continue;
                int index=i;
                HitBox(x,y,115,193,()=>batchFocus=index);
                Text(x,y+104,115,39,result.hero.spec.name,22,cocoa);
                Box(x+8,y+147,99,35,fresh?Hex(0x528435):Hex(0xffdd8e),17);
                Text(x,y+145,115,37,fresh?"新伙伴":"碎片 +1",20,fresh?paperWhite:cocoa);
            }
            if(drawTime<DrawReady) return;
            Text(60,top+560,600,46,$"新伙伴  {added} 位     ·     专属碎片  {draws.Length-added} 枚",25,forest);
            var hero=draws[batchFocus].hero;
            var skill=game.SkillFor(hero);
            Box(62,top+617,596,107,Hex(0x16483f),24);
            Text(72,top+621,576,46,$"{hero.spec.name}  ·  {skill.name}",27,Gold);
            Text(72,top+666,576,46,skill.detail,24,Cream);
            CrewButton(62,top+747,274,78,"员工宿舍",()=>{
                draws=null;
                OpenDayPool();
                poolOrigin=NightPage.Recruit;
            },true,28,CrewIcon.Moon);
            int cost=10*game.DrawPrice;
            var displayed=draws;
            Action again=null;
            if(game.coins>=cost && !DayPoolMaxed())
                again=()=>{ if(draws==displayed) RecruitDayHelper(10); };
            CrewButton(353,top+747,305,78,$"再抽十次  {cost:N0}",again,false,24);
            Text(160,top+833,400,54,"返回招募  ›",24,forest);
            HitBox(160,top+833,400,54,LobbyBack);
        }

        void DrawDayResult()
        {
            if(DrawSummary) { DrawDayBatch(); return; }
            var hero=newHelper;
            bool active=OnDayTeam(hero);
            bool duplicate=draws[drawIndex].points>0;
            int slot=Array.FindIndex(dayTeam,h=>h!=null && h.id==hero.id);
            string status=slot>=0 && !duplicate?$"已自动上阵 · 第 {slot+1} 位":"已入住员工宿舍";
            if(duplicate) status=$"{hero.spec.name}   ·   英雄碎片 {hero.dayPoints} / {game.RequiredShards(hero)}";
            if(RevealingBatch)
            {
                int total=0,current=0;
                for(int i=0;i<draws.Length;i++)
                    if(draws[i].points==0) { total++; if(i<=drawIndex) current++; }
                RevealArt(status,$"{current} / {total}");
                if(drawTime>=DrawReady)
                {
                    int shown=drawIndex;
                    var batch=draws;
                    void Continue(int index)
                    {
                        if(nightPage==NightPage.Result && draws==batch && drawIndex==shown) ShowRecruit(index);
                    }
                    float y=height*.5f+368;
                    CrewButton(206,y,308,78,current<total?"下一位  ›":"查看汇总",()=>Continue(shown+1),false,34);
                    if(current<total)
                    {
                        Text(230,y+84,260,52,"跳过动画",26,Cream);
                        HitBox(230,y+84,260,52,()=>Continue(batch.Length));
                    }
                }
                return;
            }
            RevealArt(status);
            if(drawTime<DrawReady) return;
            float mid=height*.5f;
            RecruitBalance(mid);
            CrewButton(40,mid+378,168,78,"返回招募",LobbyBack,true,24);
            bool maxed=DayPoolMaxed();
            var displayed=draws;
            Action again=null;
            if(!maxed && game.coins>=game.DrawPrice)
                again=()=>{ if(nightPage==NightPage.Result && draws==displayed) RecruitDayHelper(); };
            CrewButton(218,mid+378,284,78,maxed?"全部满级":$"再抽一次  {game.DrawPrice:N0}",again,false,25,again==null?null:(CrewIcon?)CrewIcon.Coin);
            if(duplicate)
                CrewButton(512,mid+378,168,78,game.CanUpgradeDayHero(hero)?"去升级":"查看员工",()=>{
                    draws=null;
                    OpenDayPool();
                    poolOrigin=NightPage.Recruit;
                    chosen=hero;
                },true,24);
            else
                CrewButton(512,mid+378,168,78,active?"查看阵容":"选择上阵",()=>{
                    if(active) { draws=null; nightPage=NightPage.Crew; }
                    else nightPage=NightPage.Place;
                },true,24);
        }

        void UpgradeArrow(float x,float y,float r)
        {
            DayLine(x-r,y,x+r,y,6,Gold);
            DayLine(x+r*.3f,y-r*.65f,x+r,y,6,Gold);
            DayLine(x+r*.3f,y+r*.65f,x+r,y,6,Gold);
        }

        void UpgradeBanner(Employee hero,float top,int grade,bool max)
        {
            if(!SpringFestival && hero.id=="Luma") Region("Stars/UpgradeLuma",50,top,620,340,0,0,1,1);
            else
            {
                // Keep the printed rank and wage out of the landscape crop.
                if(SpringFestival) SpringCardBust(hero.spec,50,top,400,340);
                else Region(hero.spec.card,50,top,400,340,.045f,.135f,.91f,.555f);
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
                case DaySkillKind.Streak: label="每层加成";unit="%";description="连单最多5层，顾客流失清零";break;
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
            int need=game.RequiredShards(hero);
            bool max=cost==0;
            DrawScrim(Tint(.02f,.05f,.14f,.74f));
            HitBox(0,0,720,y,LobbyBack);
            HitBox(0,y+980,720,y,LobbyBack);
            Box(24,y,672,980,Hex(0x643013),47);
            Box(26,y+2,668,976,Gold,45);
            Box(33,y+9,654,962,Hex(0x13304a),38);
            SpringHeader(y-10);
            Glint(84,y+41,32);
            Text(115,y+21,240,69,"英雄升级",42,nightGold,true);
            Wallet(387,y+30,188,53);
            Text(589,y+18,72,72,"×",46,nightGold);
            HitBox(589,y+18,72,72,LobbyBack);
            UpgradeBanner(hero,y+105,grade,max);
            UpgradeTicket(hero,y+465,grade,max);
            Glint(94,y+750,30);
            Text(119,y+739,164,48,"英雄碎片",28,Cream,true);
            if(!max && hero.dayPoints>=need && game.coins<cost)
                Text(272,y+739,216,48,$"还差 {cost-game.coins:N0} 金币",20,nightGold);
            Text(485,y+739,166,48,max?"已满级":$"{hero.dayPoints}/{need}",30,Mint);
            Box(74,y+793,572,43,Hex(0x38777e),21);
            Box(77,y+796,566,37,nightInk,18);
            float fill=max?550:550*Mathf.Clamp01((float)hero.dayPoints/need);
            if(fill>0)
            {
                Box(85,y+802,fill,25,Mint,10);
                Region("ButtonGlass",85,y+802,fill,25,0,0,1,1);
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
                    PlayCue(Cue.Recipe);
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
            if(SpringFestival)
            {
                x+=w*.31f;
                if(unit.id=="Bobo") y+=h*.18f; // Clear the raised right eye.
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
            DrawScrim(Tint(.02f,.05f,.09f,.66f));
            HitBox(0,0,720,y,LobbyBack);
            HitBox(0,y+panelHeight,720,y,LobbyBack);
            if(SpringFestival)
            {
                string menu=SeasonArt("MenuBoard");
                Region(menu,6,y,708,106,0,0,1,.15f);
                Region(menu,6,y+106,708,panelHeight-106,0,.15f,1,.85f);
            }
            else Region("MenuBoard",6,y,708,panelHeight,0,0,1,1);
            Box(589,y+24,61,61,coffee,31);
            Box(592,y+26,55,55,Hex(0xc8432d),28);
            Text(587,y+16,66,70,"×",42,Cream);
            HitBox(581,y+15,78,78,LobbyBack);
            int owned=0;
            for(int i=0;i<game.dishes.Length;i++) if(game.OwnsDayDish(i)) owned++;
            int listed=game.menuEditor?game.ListedCount():owned;
            if(game.menuEditor)
            {
                Text(85,y+105,190,34,$"已上架 {listed} 道",23,nightGold,true);
                Text(85,y+138,190,30,$"已解锁 {owned} / {game.dishes.Length}",19,Cream,true);
            }
            else Text(85,y+116,190,50,$"已解锁  {owned} / {game.dishes.Length}",23,Cream,true);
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
                DrawShopDish(shopDishes[item],y+248+125*row,listed);
            }
            void Turn(int step) { shopPage+=step; boughtDish=-1; }
            if(shopPage>0) Button(79,y+877,120,54,"‹ 上一页",butter,()=>Turn(-1),21);
            if(shopPage+1<pages) Button(521,y+877,120,54,"下一页 ›",butter,()=>Turn(1),21);
            Text(205,y+864,310,40,Diner.BaseDayDish(game.dishes[shopDishes[shopPage*ShopRows]].id) ? "初始菜品" : $"第 {shopCategory*4+shopPage+(shopCategory==0?1:0)} 阶  ·  售价逐阶翻倍",23,Cream);
            string note=boughtDish>=0 ? game.dishes[boughtDish].label+"已加入菜单" : "解锁后顾客就能点这道菜";
            if(game.menuEditor && boughtDish<0)
                note=listed<=Diner.MinimumListed?$"至少上架 {Diner.MinimumListed} 道，请先增加菜品":"仅上架菜品可被点单";
            Text(201,y+904,318,38,note,20,boughtDish>=0?nightGold:Mint);
        }

        void DrawShopDish(int index, float top,int listed)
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
            Text(432,top+9,54,40,sale,sale.Length>4?16:sale.Length>3?18:21,nightGold,true);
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
                if(game.menuEditor)
                {
                    bool active=game.Listed(index);
                    bool blocked=active && listed<=Diner.MinimumListed;
                    Text(485,top+3,148,37,active?"已上架":"已下架",21,active?Mint:Muted);
                    Action toggle=null;
                    if(!blocked) toggle=()=>{
                        if(nightPage!=NightPage.Shop || !game.SetListed(index,!active)) return;
                        boughtDish=-1;
                        Save();
                    };
                    CrewButton(497,top+42,125,54,active?"下架":"上架",toggle,!active,23);
                    return;
                }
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
            float coinX=551-price.Length*5;
            Icon(Symbol.Coin,coinX,y+h*.73f,30);
            Text(coinX+16,y+h*.48f,108,h*.5f,price,price.Length>7?17:20,ink,true);
            if(!ready) Text(481,top+77,156,30,$"还差 {cost-game.coins:N0}",18,Pink);
        }

        const float ReportHeight = 840;
        const float ReportDuration = 1.2f;
        float reportTime;
        float ReportBonusHeight => ReportPromotionRate>0 || ReportStreak>0 ? 142 : 0;
        float ReportTop => (height-ReportHeight-ReportBonusHeight)/2+120;

        void DrawDayReport()
        {
            if(service==null && game.daysClosed==0)
            {
                float start=NightPanel("营业账本",360);
                Text(60,start+129,600,60,"完成首次营业后，可在这里查看收支",26,Cream);
                NightButton(start+241,"回到餐厅",LobbyBack);
                return;
            }
            // Only animate a newly closed day. Reading the register always shows final figures.
            float t=service==null ? ReportDuration : reportTime;
            float PhaseAt(float start,float duration) => Math.Min(1,Math.Max(0,(t-start)/duration));
            float fall=1-PhaseAt(.04f,.43f);
            float y=ReportTop+215*fall*fall*(2.1f*fall-1.1f), extra=ReportBonusHeight;
            int net=ReportEarned-ReportPenalty;
            Color paper=Hex(0xfff7df), ink=Hex(0x60331c), teal=Hex(0x027d70), red=Hex(0xc44332);
            DrawScrim(Tint(.018f,.045f,.093f,.81f*PhaseAt(0,.24f)));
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
            if (SpringFestival) Ornament(Fortune,360,y-119+62*(1-pop)-22*bounce,190);
            else Region("DayGuests",279,y-124+62*(1-pop)-22*bounce,162,157,crop.x/1536,crop.y/1024,crop.width/1536,crop.height/1024);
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
            if (SpringFestival) Ornament(Packet,139,y+11,64);
            else Icon(Symbol.Star,139,y+43,48);
            if (SpringFestival) Ornament(Packet,581,y+11,64,true);
            else Icon(Symbol.Star,581,y+43,48);
            Text(160,y+6,400,72,"营业结算",45,Hex(0x942016));
            Text(160,y+2,400,72,"营业结算",45,Cream);

            ui.cardOpacity=PhaseAt(.24f,.18f);
            Text(125,y+103,470,44,(net<0?"今日亏损":"今日盈利"),26,ink);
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
            Text(130,y+311,230,58,ReportServed+" 单",37,teal);
            Box(359,y+289,2,72,Hex(0xeac999));
            Text(360,y+278,230,40,"流失顾客",24,ink);
            Text(360,y+311,230,58,ReportLost+" 位",37,ReportLost>0?red:teal);
            Perforation(y+388);

            void Row(float top,string label,string value,Color color)
            {
                Text(155,top,214,48,label,25,ink,true);
                Text(358,top,217,48,value,Math.Min(29,335/value.Length),color);
            }
            ui.cardOpacity=PhaseAt(.62f,.19f);
            Row(y+401,"营业收入",ReportEarned.ToString(signed),teal);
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
                bool promo=ReportPromotionRate>0, streak=ReportStreak>0;
                if(promo) Bonus(streak?136:248,"Yan",$"宣传 +{ReportPromotionRate}%",ReportPromotion);
                if(streak) Bonus(promo?368:248,"Jinjin","连赏",ReportStreak);
                Text(125,y+559,470,34,"技能加成已计入营业收入",19,coffee);
                y+=extra;
            }
            ui.cardOpacity=PhaseAt(.72f,.19f);
            Row(y+450,"超时惩罚",(-ReportPenalty).ToString(signed),ReportPenalty>0?red:ink);
            ui.cardOpacity=PhaseAt(.82f,.19f);
            Box(145,y+506,430,2,Hex(0xeac999));
            Row(y+514,"当前余额",game.coins.ToString("N0"),ink);
            Text(118,y+566,484,39,"超时按整单菜品原价赔偿，余额最低为 0",21,Hex(0x95532b));
            ui.cardOpacity=PhaseAt(.98f,.22f);
            if (t<.98f) HitBox(0,0,720,height,()=>reportTime=ReportDuration);
            else
            {
                bool debut = service!=null && service.Completed && service.day==3;
                float backY=y+622+20*(1-ui.cardOpacity);
                if(debut || Tutorial.Friends)
                {
                    if(y+782<=height)
                        FriendButton(backY+82,debut);
                    else
                    {
                        FriendButton(backY,debut,116,222);
                        Button(350,backY,254,66,"回到餐厅",Gold,LobbyBack,26);
                        ui.cardOpacity=1;
                        return;
                    }
                }
                NightButton(backY,"回到餐厅",LobbyBack);
            }
            ui.cardOpacity=1;
        }
    }
}
