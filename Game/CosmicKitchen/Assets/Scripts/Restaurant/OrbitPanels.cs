#if ORBIT_DESKTOP
using Color = System.Drawing.Color;
#else
using UnityEngine;
#endif

namespace CosmicKitchen
{
    public sealed partial class RestaurantMainScene
    {
        static readonly Color CardFace=Hex(0xfffdf5), Slate=Hex(0x465372),
            Sea=Hex(0x096758), Berry=Hex(0xb03951), Line=Hex(0xe7d2ae);
        const int MenuRows=6, PantryCells=9;
        int filter, pack=1;
        // Dungeon completion calls this once for each ingredient found.
        public bool OnIngredientDiscovered(string ingredientId)
        {
            if(game==null || !game.DiscoverIngredient(ingredientId))return false;
            Save();
            return true;
        }
        readonly System.Collections.Generic.List<int> visibleItems=new System.Collections.Generic.List<int>();
        void OpenList(int next)
        {
            shoppingStyles=false;
            page=next;
            filter=listPage=0;
        }

        void Panel()
        {
            if(page==1 && run!=null){BattlePage();return;}
            if(page==1 && chosen!=null){HeroPage();return;}
            if(RevealingHero){RevealCard();return;}
            if(page==AlbumPage){AlbumPanel();return;}
            if(page==TourPage){TourPanel();return;}
            if(page==CookingPage){CookingPanel();return;}
            float h=page==4?524:page==1 && crewTab>=2?540:980;
            float y=(height-h)/2;
            PanelFrame(y,h,page==4?null:(System.Action)ClosePage);
            if(page==3)ShopTabs(y);
            else
            {
            Icon(page==1&&!selecting?Symbol.Hat:page==2?Symbol.Book:Symbol.Rocket,91,y+55,78);
            Text(151,y+21,225,68,page==1?(crewTab>=2?"游戏设置":(selecting?(routeChoice==0?"选择副本":"选择英雄"):"员工管理")):page==2?"星际菜谱":"欢迎回来",36,Cream,true);
            }
            if(page==4) { Rewards(y); return; }
            Wallet(393,y+29,184,53);
            Button(602,y+21,66,63,"×",Pink,ClosePage,40);
            if(page==3 && shoppingStyles)StylesPanel(y);
            else if(page==1) Crew(y);
            else Catalog(y);
        }

        void PanelFrame(float y,float h,System.Action close)
        {
            Box(0,0,720,height,Tint(.04f,.06f,.18f,.66f));
            if(close!=null)
            {
                HitBox(0,0,720,y-12,close);
                HitBox(0,y+h+14,720,height-y-h-14,close);
            }
            Box(19,y-9,682,h+25,Ink,44);
            Box(25,y-3,670,h+12,Gold,39);
            Box(31,y+4,658,h-4,Paper,34);
            Box(31,y+4,658,108,Navy,32);
            Box(31,y+66,658,46,Navy);
            Region("CabinRim",31,y+39,658,74,0,0,1,1);
        }

        void Rewards(float y)
        {
            Text(372,y+22,297,64,"离线收益 · 最多 8 小时",21,Cream);
            Icon(Symbol.Chest,163,y+250,198);
            for(int i=0;i<2;i++)
            {
                float top=y+150+i*113;
                Card(280,top,376,96);
                Icon(i==0?Symbol.Coin:Symbol.Star,331,top+48,63);
                Text(377,top+7,240,32,i==0?"金币":"经验",19,Slate,true);
                Text(377,top+35,260,52,"+"+(i==0?game.pendingCoins:game.pendingXp).ToString("N0"),32,Ink,true);
            }
            Button(110,y+401,500,85,"领取并继续营业",Gold,()=>{game.Claim();page=0;ResumeKitchen();Save();},29);
        }

        void Card(float x,float y,float w,float h)
        {
            Box(x,y,w,h+3,Line,22);
            Box(x+2,y+2,w-4,h-3,CardFace,20);
        }

        int crewTab,crewPage,routeChoice;
        bool recruiting,kitchenRole=true;
        Dish shipment;
        RecruitResult[] draws;
        int drawIndex;
        Employee lastDraw=>draws[drawIndex].hero;
        void OpenCrew(int tab)
        {
            chosen=null;run=null;selecting=false;
            page=1;
            crewTab=tab;recruiting=tab==1;routeChoice=0;shipment=null;kitchenRole=game.chefs==0||game.Floors==1||game.staff.Count>0;
            crewPage=0;
            draws=null;
        }
        void Restart()
        {
            var fresh=new Diner{viewFloor=1};
            fresh.Bind(game.dishes,game.foods);
            fresh.Configure(game.rules);
            ResetTourView();
            game=fresh;
            tick=messageTime=receiptTime=celebrationTime=0;
            holdingCook=false;
            ticketPage=page=crewTab=crewPage=listPage=filter=0;
            draws=null;
            Save();
        }
        void Settings(float y)
        {
            bool confirm=crewTab==3;
            #if !ORBIT_DESKTOP
            if(!confirm)
            {
                Button(76,y+165,266,71,speaker && speaker.mute?"声音  ·  关":"声音  ·  开",Mint,()=>{
                    if(!speaker)return;
                    speaker.mute=!speaker.mute;
                    if(music)music.mute=speaker.mute;
                    PlayerPrefs.SetInt("ck.silent",speaker.mute?1:0);
                    PlayerPrefs.Save();
                },23);
                Button(372,y+165,270,71,economyMode?"省电  ·  30 帧":"流畅  ·  60 帧",Gold,()=>{
                    economyMode=!economyMode;
                    Application.targetFrameRate=economyMode?30:60;
                    PlayerPrefs.SetInt("ck.power",economyMode?1:0);
                    PlayerPrefs.Save();
                },23);
            }else
#endif
            Icon(confirm?Symbol.Rocket:Symbol.Diner,360,y+192,118);
            if(confirm)Text(52,y+275,616,54,"确定清空进度，重新开始？",31,Berry);
            else Button(119,y+262,482,58,night?"餐厅灯光  ·  夜景":"餐厅灯光  ·  日景",night?Mint:Gold,ToggleLight,23,night?Symbol.Sun:Symbol.Moon);
            Text(48,y+335,624,48,confirm?"等级、金币、角色和餐厅进度都将清空，无法撤销。":"从一楼开始，初始 100 金币，无上阵员工。",21,Slate);
            if(confirm)
            {
                Button(68,y+411,269,76,"取消",Mint,()=>crewTab=2,27);
                Button(381,y+411,269,76,"确认重开",Pink,Restart,27);
            }
            else Button(119,y+411,482,76,"重新开始游戏",Pink,()=>crewTab=3,27);
        }
        void Crew(float y)
        {
            if(crewTab>=2){Settings(y);return;}
            if(selecting){
                if(routeChoice==0){Routes(y);return;}
                Button(59,y+136,130,56,"‹ 副本",Mint,()=>routeChoice=0,21);
                Text(200,y+134,450,58,routeChoice==1?"无限星球":"食材补给  ·  "+shipment.label,25,Ink);
            }else{
                Button(56,y+130,293,62,"餐厅",crewTab==0?Mint:CardFace,()=>{crewTab=crewPage=0;recruiting=false;},24);
                Button(368,y+130,293,62,"员工宿舍",crewTab==1?Gold:CardFace,()=>{crewTab=1;crewPage=0;recruiting=false;},24);
                if(crewTab==1){
                    if(recruiting)DrawCards(y);else Dormitory(y,Residents());
                    return;
                }
                Button(56,y+209,293,52,"厨师  "+game.chefs+" / 3",kitchenRole?Gold:CardFace,()=>{kitchenRole=true;crewPage=0;},21);
                Button(368,y+209,293,52,game.Floors<2?"服务员  ·  5级开放":"服务员  "+game.staff.Count+" / 10",!kitchenRole?Gold:CardFace,()=>{kitchenRole=false;crewPage=0;},21);
            }
            int count=game.roster.Count;
            if(count==0)
            {
                Icon(Symbol.Chest,360,y+421,232);
                Text(54,y+552,612,60,"先招募一名英雄再出发",32,Ink);
                Text(54,y+619,612,43,"抽取角色后，在这里选择员工上阵",22,Slate);
                Button(153,y+712,414,79,"前往招募",Gold,()=>OpenCrew(1),28);
            }
            for(int i=0;i<4 && crewPage*4+i<count;i++)
            {
                var c=game.roster[count-1-crewPage*4-i];
                bool on=c.slot>=0;
                float t=y+267+i*139;
                Card(53,t,614,127);
                Box(65,t+10,107,107,on?Mint:Paper,24);
                Image(Portrait(c.spec),119,t+5,116,116);
                Text(189,t+6,305,40,c.spec.name+"  Lv."+c.level+" · "+game.rules.jobs[c.spec.role].name,21,Ink,true);
                Text(189,t+47,300,32,game.rules.qualityNames[c.spec.quality]+"  /  "+(on?(c.chef?"厨师":"服务员")+(c.slot+1)+"号":"休息中"),18,Slate,true);
                if(selecting){
                    for(int slot=0;slot<3;slot++)SkillIcon(c.id,slot,207+slot*40,t+97,36);
                    Text(312,t+81,180,34,Art.Heroes[c.id][0].name,18,Sea,true);
                }else Text(189,t+81,300,34,"岗位效率 "+c.Rate(kitchenRole).ToString("P0")+"  ·  日薪 "+c.Wage,18,Sea,true);
                if(selecting)HitBox(53,t,436,127,()=>chosen=c);
                if(selecting){Button(500,t+32,145,59,"查看",Gold,()=>chosen=c);continue;}
                bool kitchen=kitchenRole;
                on=on&&c.chef==kitchen;
                string action=on?"撤下":!game.CanDeploy(kitchen)?(!kitchen&&game.Floors<2?"未开放":"已满员"):c.slot>=0?"调任":"任职";
                Button(500,t+32,145,59,action,on?Pink:Mint,on||game.CanDeploy(kitchen)?
                    ()=>{int open=game.Open;
                        if(on?game.Toggle(c,Now):game.Assign(c,kitchen,Now)){
                            if(game.Open>open)Celebrate("新楼层开业  ·  "+game.Open+"F");
                            Save();
                        }}:(System.Action)null,22);
            }
            if(count>0)
            {
                int pages=(count+3)/4;
                Button(70,y+833,94,53,"‹",Gold,crewPage>0?()=>crewPage--:(System.Action)null,31);
                Text(174,y+833,372,53,$"第 {crewPage+1} / {pages} 页",23,Ink);
                Button(556,y+833,94,53,"›",Gold,crewPage+1<pages?()=>crewPage++:(System.Action)null,31);
            }
            Text(41,y+908,638,47,selecting?"在岗英雄出战仍会正常工作":game.Arrears>0?$"欠薪 {game.Arrears} 金币，将从后续收入补扣":game.chefs==1?"撤下唯一厨师会暂停自动制作与离线收益":"结账获得岗位经验  ·  在岗按时计薪",20,game.Arrears>0?Berry:Slate);
        }
        void Routes(float y)
        {
            Card(52,y+151,616,349);
            Icon(Symbol.Rocket,151,y+259,115);
            Text(239,y+194,385,54,"无限星球",33,Ink,true);
            Text(239,y+259,385,40,"十关循环  ·  首胜解锁限定菜资格",20,Sea,true);
            Text(239,y+310,385,40,"最高 "+game.bestStage+" 关   首胜 "+game.victories.Count+" / 10",20,Slate,true);
            Button(86,y+388,548,77,"选择英雄",Gold,()=>{routeChoice=1;crewPage=0;},26);
            Card(52,y+531,616,388);
            Icon(Symbol.Chest,151,y+647,115);
            Text(239,y+574,390,54,"食材补给",33,Ink,true);
            Text(239,y+633,397,40,"三关挑战  ·  通关后配料入库",20,Sea,true);
            if(shipment==null)return;
            int amount=StarRun.SupplyCount(shipment);
            Text(239,y+680,399,43,shipment.label+" × "+amount+" 份配料",21,Slate,true);
            Text(56,y+732,608,43,string.Join("  ",System.Array.ConvertAll(shipment.ingredients,p=>game.foods[p.index].label+"×"+p.quantity*amount)),16,Ink);
            Button(86,y+800,548,77,"选择英雄",Mint,()=>{routeChoice=2;crewPage=0;},26);
        }
        void IllustratedCard(UnitSpec unit,float x,float top,float w,float h,Employee employee,int? drawGrade=null){
            Region(unit.card,x,top,w,h,0,0,1,1);
#if !ORBIT_DESKTOP
            if(useDayService){
                int grade=drawGrade??(employee==null?0:game.DayGrade(employee));
                DayCardCaption(unit,grade,x,top,w,h);
                return;
            }
#endif
            // The illustration lists the starting wage. A reassignment changes payroll.
            if(employee==null || employee.chef==(unit.cook>=unit.serve) || w<h*.62f)return;
            float label=w*.57f;
            Box(x+(w-label)/2,top+h*.906f,label,h*.058f,Navy,6);
            Text(x+(w-label)/2,top+h*.906f,label,h*.058f,
                game.rules.jobs[unit.role].name+" · 日薪 "+employee.Wage+" 金币",(int)(w*.045f),Cream);
        }
        void HeroCard(UnitSpec unit,float x,float top,float w,Employee employee)
        {
            float height=w*600/420;
            if(!string.IsNullOrEmpty(unit.card)){
                IllustratedCard(unit,x,top,w,height,employee);
                return;
            }
            int q=unit.quality;
            Region(RecruitArt+q,x,top,w,height,0,0,1,1);
            float size=w*(unit.skin<5?.85f:.74f);
            Region(Portrait(unit),x+(w-size)/2,top+height*.43f-size/2,size,size,0,0,1,1);
            int font=(int)(w*.095f);
            Text(x,top+height*.018f,w,height*.09f,game.rules.qualityNames[q],font,RecruitColors[q]);
            Text(x,top+height*.755f,w,height*.11f,unit.name,font+3,Cream);
            Text(x,top+height*.874f,w,height*.075f,game.rules.jobs[unit.role].name,font-1,RecruitColors[q]);
        }
        readonly System.Collections.Generic.List<Employee> dormResidents=new System.Collections.Generic.List<Employee>();
        System.Collections.Generic.List<Employee> Residents()
        {
            // Keep the catalogue order, but only recruited employees occupy a slot.
            dormResidents.Clear();
            foreach(var unit in game.rules.units){
                if(unit.monster)continue;
                foreach(var hero in game.roster)
                    if(hero?.spec!=null && hero.id==unit.id) { dormResidents.Add(hero); break; }
            }
            return dormResidents;
        }

        void Dormitory(float y,System.Collections.Generic.List<Employee> residents,float panelHeight=980,
            System.Action recruit=null,System.Func<Employee,string> status=null)
        {
            const int perPage=6;
            int start=crewPage*perPage;
            int visible=System.Math.Min(perPage,residents.Count-start);
            for(int slot=0;slot<visible;slot++)
            {
                var h=residents[start+slot];
                float x=55+slot%3*207,top=y+206+slot/3*296;
                if(visible<=3)
                {
                    x+=(3-visible)*103.5f;
                    top+=(panelHeight-684)/2;
                }
                Box(x,top,196,288,Navy,19);
                HeroCard(h.spec,x+10,top+4,176,h);
                string caption=status!=null?status(h):"Lv."+h.level+"   ·   "+h.rank+" 阶";
                Text(x,top+254,196,31,caption,18,Mint);
                HitBox(x,top,196,288,()=>chosen=h);
            }
            if(residents.Count==0)
            {
                Icon(Symbol.Moon,360,y+416,188);
                Icon(Symbol.Star,258,y+381,38);
                Icon(Symbol.Star,457,y+454,52);
                Text(52,y+526,616,55,"还没有员工入住",32,Ink);
                Text(52,y+587,616,46,"招募后，可以在这里查看员工技能和升级",22,Slate);
            }
            if(residents.Count>perPage)
            {
                int pages=(residents.Count+perPage-1)/perPage;
                Button(70,y+803,94,52,"‹",Gold,crewPage>0?()=>crewPage--:(System.Action)null,31);
                Text(174,y+803,372,52,$"第 {crewPage+1} / {pages} 页",22,Ink);
                Button(556,y+803,94,52,"›",Gold,crewPage+1<pages?()=>crewPage++:(System.Action)null,31);
            }
            else if(residents.Count>0 && status!=null)
                Text(52,y+panelHeight-170,616,52,"点选员工查看技能、升级或调整上阵位置",22,Slate);
            Button(70,y+panelHeight-107,578,73,"招募员工",Gold,recruit??(()=>recruiting=true),26);
        }
        float drawTime;
        const float TurnEdge=.26f, DrawReady=.62f;
        const string RecruitArt="Stars/Recruit";
        static readonly Color[] RecruitColors={Hex(0xc5e6ff),Hex(0x69ffdf),Hex(0xe1beff),Hex(0xffdb73),Hex(0xffc3f5)};
        bool RevealingHero=>page==1 && crewTab==1 && draws!=null && chosen==null && run==null;
        bool DrawSummary=>drawIndex==draws.Length;

        void RecruitButton(float x,float y,float w,string label,int count)
        {
            long cost=(long)game.rules.drawPrice*count;
            System.Action buy=null;
            var displayed=draws;
            if(game.coins>=cost && (draws==null || drawTime>=.4f))
                buy=()=>{
                    if(draws!=displayed || !recruiting || page!=1 || crewTab!=1)return;
                    var results=game.Recruit(count);
                    if(results==null)return;
                    draws=results;
                    crewPage=0;
                    ShowRecruit(0);
                    Save();
                };
            Button(x,y,w,74,label+"  "+cost,count==10?Gold:Mint,buy,23,Symbol.Coin);
        }
        void ShowRecruit(int index)
        {
            drawTime=0;
            drawIndex=index;
            if(draws.Length>1)
                while(!DrawSummary && !draws[drawIndex].Spotlight)drawIndex++;
        }

        void AdvanceDraw(float dt)
        {
            AdvanceCardZoom(dt,page==1 && run==null);
            AdvanceStars(dt);
            if(RevealingHero)AdvanceRecruit(dt);
        }
        int DrawGrade=>draws[drawIndex].grade;
        void AdvanceRecruit(float dt)
        {
            float previous=drawTime;
            drawTime+=dt;
            if(DrawSummary)return;
            if(previous<TurnEdge && drawTime>=TurnEdge)Sound(DrawGrade>=2?3:2);
            if(draws.Length>1 && drawTime>=1.55f)ShowRecruit(drawIndex+1);
        }
        static float RevealEase(float p)
        {
            p=Mathf.Clamp(p,0,1);
            return p*p*(3-2*p);
        }
        void RecruitOpacity(float alpha)
        {
#if ORBIT_DESKTOP
            cardOpacity=alpha;
#else
            ui.cardOpacity=alpha;
#endif
        }
        void Glint(float x,float y,float size)
        {
            if(size>2)Image(RecruitArt+"Spark",x,y,size,size);
        }
        void RecruitBurst(int quality,float cy,float age)
        {
            if(age<0)return;
            float p=Mathf.Min(1,age/.65f),travel=p*(2-p);
            float pulse=(float)System.Math.Sin(age*2.6);
            float halo=780+quality*78+30*pulse+250*(1-p);
            RecruitOpacity(quality==4?.34f:.21f+quality*.08f+.44f*(1-p));
            Image(RecruitArt+"Halo",360,cy-halo/2,halo,halo);
            if(quality==4){
                float ring=744+15*pulse;
                RecruitOpacity(.82f);
                Image(RecruitArt+"Prism",360,cy-ring/2,ring,ring);
                if(p<1 && !economyMode){
                    float shock=270+1230*travel;
                    RecruitOpacity(1-p);
                    Image(RecruitArt+"Prism",360,cy-shock/2,shock,shock);
                }
            }
            RecruitOpacity(1);
            int count=(economyMode?6:12)+quality*(economyMode?2:5);
            for(int i=0;i<count;i++)
            {
                double angle=i*2.39996+age*.09;
                float radius=110+travel*(154+i*47%143);
                float x=360+radius*(float)System.Math.Cos(angle);
                float y=cy+radius*1.23f*(float)System.Math.Sin(angle);
                float blink=.5f+.5f*(float)System.Math.Sin(i*4+age*4);
                Glint(x,y,(1-p)*(42+quality*9)+(10+i%4*7)*blink);
            }
        }
        void RecruitFace(float cy,float scale,float turn,float age)
        {
            var unit=lastDraw.spec;
            int q=DrawGrade;
            Color accent=RecruitColors[q];
            float top=cy-300*scale,w=420*scale*turn;
            if(!string.IsNullOrEmpty(unit.card)){
                IllustratedCard(unit,360-w/2,top,w,600*scale,lastDraw,q);
            }else{
                Region(RecruitArt+q,360-w/2,top,w,600*scale,0,0,1,1);
                // Square portraits share the frame's horizontal foreshortening.
                float size=(unit.skin<5?357:310)*scale;
                float bob=q<2?0:4*(float)System.Math.Sin(age*3);
                Region(Portrait(unit),360-size*turn/2,cy-42*scale-size/2+bob,size*turn,size,0,0,1,1);
                float alpha=RevealEase((age-.11f)/.14f);
                if(alpha>0)
                {
                    RecruitOpacity(alpha);
                    Text(200,top+11*scale,320,54,game.rules.qualityNames[q],32,accent);
                    Text(180,top+456*scale,360,62,unit.name,39,Cream);
                    Text(180,top+528*scale,360,42,game.rules.jobs[unit.role].name+"   ·   日薪 "+lastDraw.Wage+" 金币",23,accent);
                    RecruitOpacity(1);
                }
            }
            if(q<2)return;
            // Two light points chase each other around the foil trim.
            float phase=(age*650)%2040;
            for(int i=0;i<2;i++)
            {
                float d=(phase+i*1020)%2040;
                float x=d<420?d:d<1020?420:d<1440?1440-d:0;
                float y=d<420?0:d<1020?d-420:d<1440?600:2040-d;
                Glint(360+(x-210)*scale*turn,top+y*scale,46+q*9);
            }
        }
        void RevealArt(string status=null)
        {
            int points=draws[drawIndex].points;
            float t=drawTime,mid=height*.5f,age=t-TurnEdge;
            int q=DrawGrade;
            float rise=RevealEase(t/.24f);
            float turn=Mathf.Max(.012f,(float)System.Math.Abs(System.Math.Sin(Mathf.Clamp(age/.20f,-1,1)*System.Math.PI*.5)));
            float kick=RevealEase(age/.18f)*(1-RevealEase((age-.18f)/.18f));
            float scale=.32f+.68f*rise+.055f*kick;
            float cy=mid-46-103*(1-rise)-10*kick;
            Region(RecruitArt+"Sky",0,0,720,height,0,0,1,1);
            RecruitBurst(q,cy,age);
            if(age<0)Region(RecruitArt+"Back",360-210*scale*turn,cy-300*scale,420*scale*turn,600*scale,0,0,1,1);
            else RecruitFace(cy,scale,turn,age);

            float flash=1-Mathf.Min(1,System.Math.Abs(age-.035f)/.16f);
            if(flash>0)
            {
                RecruitOpacity(flash*flash);
                Region(RecruitArt+"Spark",0,cy-410,720,820,0,0,1,1);
                RecruitOpacity(1);
            }
            float title=RevealEase((age-.12f)/.20f);
            if(title>0)
            {
                RecruitOpacity(title);
                Text(0,mid-458+20*(1-title),720,80,points>0?"英雄碎片 +"+points:"新英雄加入！",42,RecruitColors[q]);
                Glint(163,mid-418,45);Glint(557,mid-418,45);
                Text(0,mid+269,720,52,status??(points>0?"已转为该英雄专属碎片":"已加入英雄库"),24,Cream);
                RecruitOpacity(1);
            }
        }
        void RevealCard()
        {
            if(DrawSummary){RecruitSummary();return;}
            RevealArt();
            float t=drawTime,mid=height*.5f;
            if(t<DrawReady)return;

            if(draws.Length>1){
                Text(0,mid+321,720,40,"十连招募   ·   第 "+(drawIndex+1)+" 张",21,Gold);
                Button(199,mid+378,322,70,"继续",Mint,()=>{
                    if(RevealingHero && !DrawSummary && drawTime>=DrawReady)ShowRecruit(drawIndex+1);
                },25);
                return;
            }
            RecruitBalance(mid);
            Button(34,mid+378,180,74,"返回抽卡",Cream,()=>draws=null,23);
            RecruitButton(228,mid+378,264,"继续抽卡",1);
            Button(506,mid+378,180,74,"查看角色",Gold,()=>{chosen=lastDraw;draws=null;recruiting=false;},23);
        }
        void RecruitBalance(float mid)
        {
            bool shortfall=game.coins<(long)game.DrawPrice*draws.Length;
            Text(0,mid+318,720,44,"剩余 "+game.coins+" 金币"+(shortfall?"   ·   金币不足":""),21,Gold);
        }
        void RecruitSummary()
        {
            float mid=height*.5f;
            Region(RecruitArt+"Sky",0,0,720,height,0,0,1,1);
            Text(0,mid-465,720,78,"十连招募",44,Gold);
            Glint(202,mid-426,52);Glint(518,mid-426,52);
            int fresh=0,rare=0;
            for(int i=0;i<draws.Length;i++){
                var result=draws[i];
                var unit=result.hero.spec;
                int q=result.grade;
                if(result.points==0)fresh++;
                if(q>=2)rare++;
                float x=20+(i%5)*138,y=mid-309+(i/5)*280;
                Color accent=RecruitColors[q];
                Box(x,y,128,262,accent,16);
                Box(x+3,y+3,122,256,Hex(0x10112f),14);
                bool illustrated=!string.IsNullOrEmpty(unit.card);
                if(illustrated)Region(unit.card,x+3,y+3,122,136,0,0,1,.78f);
                else Region(RecruitArt+q,x+3,y+3,122,136,0,0,1,.78f);
                Box(x+29,y+4,70,24,Hex(0x151434),9);
                Text(x,y+4,128,24,game.rules.qualityNames[q],16,accent);
                if(!illustrated)Image(Portrait(unit),x+64,y+24,104,101);
                Text(x,y+137,128,40,unit.name,19,Cream);
                Text(x,y+173,128,33,game.rules.jobs[unit.role].name,17,accent);
                Box(x+10,y+211,108,39,result.points==0?Gold:Navy,13);
                Text(x+10,y+211,108,39,result.points==0?"首次获得":"点数 +"+result.points,17,result.points==0?Ink:Cream);
                if(q>=2)Glint(x+122,y+6,39);
            }
            Text(0,mid-392,720,52,"新英雄 "+fresh+" 位     ·     SR 及以上 "+rare+" 张",23,Cream);
            Text(0,mid+251,720,54,"重复英雄已转为各自的升阶点数",21,Cream);
            RecruitBalance(mid);
            Button(48,mid+378,255,74,"返回抽卡",Cream,()=>draws=null,24);
            RecruitButton(321,mid+378,351,"再抽十次",10);
        }
        void DrawCards(float y)
        {
            Card(55,y+225,609,326);
            Image(RecruitArt+"Back",360,y+245,140,192);
            Icon(Symbol.Star,218,y+307,55);
            Icon(Symbol.Star,502,y+307,55);
            Icon(Symbol.Star,253,y+389,30);
            Icon(Symbol.Star,467,y+389,30);
            RecruitButton(75,y+453,277,"抽一次",1);
            RecruitButton(366,y+453,277,"十连抽",10);
            Card(55,y+572,609,165);

            Icon(Symbol.Chest,148,y+652,127);
            Text(225,y+603,420,46,game.roster.Count<2?"前两位员工不会重复":"随机召唤一名英雄",24,Ink,true);
            Text(225,y+661,420,40,"重复英雄转为专属升阶点数",21,Slate,true);
            Text(46,y+747,628,48,game.coins<game.rules.drawPrice?"金币不足，前往一楼接单赚取金币":"招募后可在餐厅安排岗位",21,game.coins<game.rules.drawPrice?Berry:Slate);
            Box(55,y+807,609,146,Navy,23);
            Text(55,y+816,609,48,"上阵员工",23,Gold);
            Text(55,y+865,609,37,$"厨师  {game.chefs} / 3          服务员  {game.staff.Count} / 10",21,Cream);
            Text(55,y+905,609,38,$"每日工资合计  {game.DailyWage} 金币",19,Mint);
        }

        void Catalog(float y)
        {
            bool menu=page==2;
            int count=menu?game.menu.Length:game.stock.Length;
            int perPage=menu?MenuRows:PantryCells, active=0;
            visibleItems.Clear();
            for(int i=0;i<count;i++)
            {
                bool available=menu?game.menu[i]:game.discovered[i];
                if(available) active++;
                if(filter==0 || (filter==1)==available) visibleItems.Add(i);
            }
            int pages=System.Math.Max(1,(visibleItems.Count+perPage-1)/perPage);
            listPage=System.Math.Min(listPage,pages-1);
            if(!menu)ShopBar(y);
            else for(int i=0;i<3;i++)
            {
                int choice=i;
                float x=53+i*208;
                string label=i==0?$"全部 {count}":i==1?"已上架 "+active:"未解锁 "+(count-active);
                bool selected=filter==i;
                Box(x,y+130,198,61,selected?Navy:Hex(0xf1dcae),22);
                Text(x,y+130,198,61,label,22,selected?Cream:Slate);
                HitBox(x,y+125,198,71,()=>{filter=choice;listPage=0;});
            }
            for(int i=0;i<perPage;i++)
            {
                int index=listPage*perPage+i;
                if(index>=visibleItems.Count) break;
                int n=visibleItems[index];
                if(menu) DishRow(n,y+207+i*105);
                else PantryCell(n,51+i%3*209,y+207+i/3*208);
            }
            if(visibleItems.Count==0)
            {
                Icon(Symbol.Star,360,y+450,122);
                Text(50,y+520,620,60,menu?"这个分类暂时没有菜品":"这个分类暂时没有食材",24,Slate);
            }
            Text(44,y+837,632,40,menu?$"当前等级 Lv.{game.level}   ·   已上架 {active} / {count} 道菜":game.NeedsAid?"金币不足，可免费领取一份沙拉食材":$"已发现 {active}/{count}  ·  "+(game.OnlineSupply?"在线按单补货已开启":"派厨师开启在线补货"),20,Slate);
            Button(60,y+888,184,64,"‹  上一页",Mint,listPage>0?()=>listPage--:(System.Action)null,22);
            Text(245,y+886,230,70,$"{listPage+1}  /  {pages}",25,Ink);
            Button(476,y+888,184,64,"下一页  ›",Mint,listPage+1<pages?()=>listPage++:(System.Action)null,22);
        }

        void DishRow(int n,float top)
        {
            var d=game.dishes[n];
            Card(51,top,618,95);
            Image(d.icon,110,top+1,98,92,!game.menu[n]);
            Text(168,top+6,278,40,d.label,d.label.Length>10?21:24,Ink,true);
            Text(168,top+46,290,37,!game.menu[n]&&game.Requirement(n)==""?
                $"毛利 {d.salePrice-d.cost}   首份缺料 {game.MissingCost(d)} 金币":$"售价 {d.salePrice}   成本 {d.cost}   经验 +{d.experience}",18,Slate,true);
            if(game.menu[n])
            {
                Box(495,top+22,142,51,Hex(0xd6f5e8),22);
                Text(495,top+22,142,51,"已上架",22,Sea);
                return;
            }
            string requirement=game.Requirement(n);
            if(requirement!="")
            {
                bool explore=requirement.StartsWith("探索") || requirement.StartsWith("首胜");
                Text(451,top+9,204,36,explore?"限定食材":"经营解锁",18,Slate);
                Text(448,top+43,210,38,requirement,22,Ink);
            }
            else
            {
                bool enough=game.coins>=d.unlockPrice;
                Button(457,top+15,191,61,enough?d.unlockPrice.ToString("N0")+" 解锁":$"缺 {d.unlockPrice-game.coins:N0}",
                    Gold,enough?()=>{if(game.Unlock(n)){Celebrate("新菜上架  ·  "+d.label);Save();}}:(System.Action)null,20,Symbol.Coin);
            }
        }

        void ShopBar(float y)
        {
            Button(54,y+129,108,59,"×1",pack==1?Mint:CardFace,()=>pack=1,23);
            Button(174,y+129,108,59,"×10",pack==10?Mint:CardFace,()=>pack=10,23);
            if(game.NeedsAid)
                Button(301,y+129,363,59,"领取应急食材",Gold,()=>{if(game.StarterAid())Save();},22);
            else if(!game.autoSupply)
                Button(301,y+129,363,59,Diner.SupplyPrice+"  解锁离线补货",Gold,game.coins<Diner.SupplyPrice?
                    (System.Action)null:()=>{if(game.UnlockSupply())Save();},22,Symbol.Coin);
            else Text(290,y+129,384,59,game.chefs>0?"离线补货已开启 · 最多 8 小时":"已购离线补货 · 需厨师在岗",20,Sea);
        }

        void PantryCell(int n,float x,float y)
        {
            var food=game.foods[n];
            bool known=game.discovered[n];
            Card(x,y,200,195);
            Image("CabinPlate",x+100,y+3,86,86);
            Image(food.icon,x+100,y+10,74,72,!known);
            if(!known)
            {
                Text(x,y+87,200,40,food.label,food.label.Length>7?16:19,Slate);
                Text(x,y+131,200,43,game.FoodSource(n),18,Slate);
                return;
            }
            Text(x+2,y+84,196,41,food.label+" ×"+game.stock[n],food.label.Length>5?17:20,Ink);
            int cost=food.salePrice*pack;
            Button(x+13,y+129,174,49,cost+"  购买",Gold,game.coins<cost?(System.Action)null:
                ()=>{if(game.Buy(n,pack))Save();},20,Symbol.Coin);
        }
    }
}
