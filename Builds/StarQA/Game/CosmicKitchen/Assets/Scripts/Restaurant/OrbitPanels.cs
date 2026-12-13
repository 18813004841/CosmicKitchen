#if ORBIT_DESKTOP
using Color = System.Drawing.Color;
#else
using UnityEngine;
#endif

namespace CosmicKitchen
{
    public sealed partial class RestaurantMainScene
    {
        static readonly Color Paper=Hex(0xfff1ce), CardFace=Hex(0xfffdf5), Slate=Hex(0x465372),
            Sea=Hex(0x096758), Berry=Hex(0xb03951), Line=Hex(0xe7ca94);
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
            if(page==1 && crewTab==1 && lastDraw!=null){RevealCard();return;}
            if(page==CookingPage){CookingPanel();return;}
            Box(0,0,720,height,Tint(.04f,.06f,.18f,.66f));
            float h=page==4?524:page==1 && crewTab>=2?540:980;
            float y=(height-h)/2;
            if(page!=4)
            {
                HitBox(0,0,720,y-12,ClosePage);
                HitBox(0,y+h+14,720,height-y-h-14,ClosePage);
            }
            Box(19,y-9,682,h+25,Ink,44);
            Box(25,y-3,670,h+12,Gold,39);
            Box(31,y+4,658,h-4,Paper,34);
            Box(31,y+4,658,108,Navy,32);
            Box(31,y+66,658,46,Navy);
            Box(31,y+108,658,5,Gold);
            if(page==3)ShopTabs(y);
            else
            {
            Icon(page==1?Symbol.Hat:page==2?Symbol.Book:Symbol.Rocket,91,y+55,78);
            Text(151,y+21,225,68,page==1?(crewTab>=2?"游戏设置":(selecting?"选择英雄":"英雄管理")):page==2?"星际菜谱":"欢迎回来",36,Cream,true);
            }
            if(page==4) { Rewards(y); return; }
            Wallet(393,y+29,184,53);
            Button(602,y+21,66,63,"×",Pink,ClosePage,40);
            if(page==3 && shoppingStyles)StylesPanel(y);
            else if(page==1) Crew(y);
            else Catalog(y);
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

        int crewTab,crewPage;
        Employee lastDraw;
        void OpenCrew(int tab)
        {
            chosen=null;run=null;selecting=false;
            page=1;
            crewTab=tab;
            crewPage=0;
            lastDraw=null;
        }
        void Restart()
        {
            var fresh=new Diner{viewFloor=1};
            fresh.Bind(game.dishes,game.foods);
            fresh.Configure(game.rules);
            game=fresh;
            tick=messageTime=0;
            holdingCook=false;
            ticketPage=page=crewTab=crewPage=listPage=filter=0;
            lastDraw=null;
            Save();
        }
        void Settings(float y)
        {
            bool confirm=crewTab==3;
            Icon(confirm?Symbol.Rocket:Symbol.Diner,360,y+201,143);
            Text(52,y+275,616,54,confirm?"确定清空进度，重新开始？":"重新开始游戏",31,confirm?Berry:Ink);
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
            Button(57,y+132,182,61,"英雄 "+game.roster.Count,crewTab==0?Mint:CardFace,()=>crewTab=0,24);
            Button(252,y+132,200,61,"星球副本",Pink,OpenStars,24);
            Button(465,y+132,196,61,"抽卡",crewTab==1?Gold:CardFace,()=>crewTab=1,25,Symbol.Star);
            if(crewTab==1){DrawCards(y);return;}
            Text(54,y+207,612,53,$"厨师 {game.chefs}/3      服务员 {game.staff.Count}/10      日薪合计 {game.DailyWage} 金币",22,Ink);
            int count=game.roster.Count;
            if(count==0)
            {
                Icon(Symbol.Chest,360,y+421,232);
                Text(54,y+552,612,60,"先招募一名英雄再出发",32,Ink);
                Text(54,y+619,612,43,"抽取角色后，在这里选择员工上阵",22,Slate);
                Button(153,y+712,414,79,"前往抽卡",Gold,()=>crewTab=1,28);
            }
            for(int i=0;i<4 && crewPage*4+i<count;i++)
            {
                var c=game.roster[count-1-crewPage*4-i];
                bool on=c.slot>=0;
                float t=y+267+i*139;
                Card(53,t,614,127);
                Box(65,t+10,107,107,on?Mint:Paper,24);
                Image(ActorPath(c.chef?"Chef":"Waiter",c.skin,false),119,t+5,116,116);
                Text(189,t+6,305,40,c.spec.name+"  Lv."+c.level+" · "+game.rules.jobs[c.spec.role].name,21,Ink,true);
                Text(189,t+47,300,32,game.rules.qualityNames[c.spec.quality]+"  /  "+(on?(c.chef?"厨师":"服务员")+(c.slot+1)+"号":"休息中"),18,Slate,true);
                Text(189,t+81,300,34,"养成 · 换岗 · 出战  ›",18,Sea,true);
                HitBox(53,t,436,127,()=>chosen=c);
                if(selecting){Button(500,t+32,145,59,"查看",Gold,()=>chosen=c);continue;}
                string action=on?"下阵":!c.chef&&game.Floors<2?"5级开放":game.CanDeploy(c.chef)?"上阵":"已满员";
                Button(500,t+32,145,59,action,on?Pink:Mint,on||game.CanDeploy(c.chef)?
                    ()=>{if(game.Toggle(c,Now))Save();}:(System.Action)null,22);
            }
            if(count>0)
            {
                int pages=(count+3)/4;
                Button(70,y+833,94,53,"‹",Gold,crewPage>0?()=>crewPage--:(System.Action)null,31);
                Text(174,y+833,372,53,$"第 {crewPage+1} / {pages} 页",23,Ink);
                Button(556,y+833,94,53,"›",Gold,crewPage+1<pages?()=>crewPage++:(System.Action)null,31);
            }
            Text(41,y+908,638,47,game.Arrears>0?$"欠薪 {game.Arrears} 金币，将从后续收入补扣":"仅上阵计薪，按实际时长折算，离线也计薪",20,game.Arrears>0?Berry:Slate);
        }
        float drawTime;
        void AdvanceDraw(float dt)
        {
            AdvanceStars(dt);
            if(page==1 && crewTab==1 && lastDraw!=null)
                drawTime=Mathf.Min(2,drawTime+Mathf.Min(.06f,dt));
        }
        void MysteryCard(float x,float cy,float width,float h,Color edge)
        {
            float inset=Mathf.Min(width*.09f,h*.045f);
            Box(x-width/2,cy-h/2,width,h,Ink,inset*2);
            Box(x-width/2+inset*.4f,cy-h/2+inset*.4f,width-inset*.8f,h-inset*.8f,edge,inset*1.6f);
            Box(x-width/2+inset,cy-h/2+inset,width-2*inset,h-2*inset,Navy,inset*1.3f);
            if(width<h*.25f)return;
            Icon(Symbol.Star,x,cy,Mathf.Min(width*.77f,h*.52f));
            Box(x-width*.19f,cy-h*.35f,width*.38f,h*.023f,edge,3);
            Box(x-width*.19f,cy+h*.33f,width*.38f,h*.023f,edge,3);
        }
        void RevealCard()
        {
            var c=lastDraw;
            float t=drawTime,mid=height*.5f;
            float rise=Mathf.Clamp(t/.53f,0,1);
            float flip=Mathf.Clamp((t-.49f)/.66f,0,1);
            float pop=Mathf.Clamp((t-1.15f)/.36f,0,1);
            float wave=(float)System.Math.Sin(pop*System.Math.PI);
            float cy=mid-55+325*(1-rise)*(1-rise)-24*wave;
            float h=260+265*rise+24*wave;
            float width=Mathf.Max(5,h*.71f*(float)System.Math.Abs(System.Math.Cos(flip*System.Math.PI)));
            Color edge=flip<.5f?Gold:Mint;
            Box(0,0,720,height,Tint(.03f,.05f,.17f,.93f));
            float burst=Mathf.Clamp((t-.81f)/.9f,0,1);
            for(int j=0;j<18;j++)
            {
                double angle=j*System.Math.PI/9+t*.36;
                float radius=burst>0?90+burst*(215+j%3*32):230-115*rise;
                float cx=360+(float)System.Math.Cos(angle)*radius;
                float sy=cy+(float)System.Math.Sin(angle)*radius*1.14f;
                float size=12+j%3*6+32*(float)System.Math.Sin(burst*System.Math.PI);
                if(j%3==0)Icon(Symbol.Star,cx,sy,size);
                else Box(cx-size*.15f,sy-size*.15f,size*.3f,size*.3f,j%2==0?edge:Cream,size*.15f);
            }
            Text(30,mid-462,660,80,t<1.1f?"星际招募":(game.gainedPoints>0?"升阶点数 +"+game.gainedPoints:"新英雄加入！"),39,Gold);
            if(flip<.5f)MysteryCard(360,cy,width,h,edge);
            else
            {
                float x=360-width/2,top=cy-h/2;
                Box(x,top,width,h,edge,Mathf.Min(34,width*.2f));
                if(width>28)Box(x+9,top+9,width-18,h-18,Paper,Mathf.Min(27,width*.13f));
                if(width>52)Image(ActorPath(c.chef?"Chef":"Waiter",c.skin,false),360,top+66,width-48,306);
                if(width>308)
                {
                    Text(x,top+18,width,56,game.rules.qualityNames[c.spec.quality]+" · "+game.rules.jobs[c.spec.role].name,27,Slate);
                    Text(x,top+369,width,60,c.spec.name,35,Ink);
                    Box(x+23,top+440,width-46,58,Mint,24);
                    Text(x+23,top+440,width-46,58,$"日薪 {c.Wage} 金币",24,Ink);
                }
            }
            if(t<1.48f)return;
            Text(0,mid+282,720,58,game.gainedPoints>0?"已转为该英雄专属点数":"已加入英雄库",24,Cream);
            Button(62,mid+367,278,79,"返回抽卡",Gold,()=>lastDraw=null,26);
            Button(380,mid+367,278,79,"查看角色",Mint,()=>OpenCrew(0),26);
        }

        void DrawCards(float y)
        {
            Card(55,y+225,609,326);
            MysteryCard(360,y+341,140,190,Gold);
            Icon(Symbol.Star,218,y+307,55);
            Icon(Symbol.Star,502,y+307,55);
            Icon(Symbol.Star,253,y+389,30);
            Icon(Symbol.Star,467,y+389,30);
            Button(164,y+453,392,72,game.rules.drawPrice+"  抽一次",Gold,
                game.coins<game.rules.drawPrice?(System.Action)null:()=>{
                    if(lastDraw!=null)return;
                    drawTime=0;
                    lastDraw=game.Draw();
                    crewPage=0;
                    Save();
                },26,Symbol.Coin);
            Card(55,y+572,609,165);

            Icon(Symbol.Chest,148,y+652,127);
            Text(225,y+603,420,46,"随机召唤一名英雄",24,Ink,true);
            Text(225,y+661,420,40,"重复英雄转为专属升阶点数",21,Slate,true);
            Text(46,y+747,628,48,game.coins<game.rules.drawPrice?"金币不足，前往一楼接单赚取金币":"击败首领可扩充召唤池",21,game.coins<game.rules.drawPrice?Berry:Slate);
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
            Text(44,y+837,632,40,menu?$"当前等级 Lv.{game.level}   ·   已上架 {active} / {count} 道菜":game.NeedsAid?"金币不足，可免费领取一份沙拉食材":$"已发现 {active}/{count}  ·  黑色剪影需通过副本探索发现",20,Slate);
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
            Text(168,top+46,290,37,$"售价 {d.salePrice}   成本 {d.cost}   经验 +{d.experience}",18,Slate,true);
            if(game.menu[n])
            {
                Box(495,top+22,142,51,Hex(0xd6f5e8),22);
                Text(495,top+22,142,51,"已上架",22,Sea);
                return;
            }
            string requirement=game.Requirement(n);
            if(requirement!="")
            {
                bool explore=requirement.StartsWith("探索");
                Text(451,top+9,204,36,explore?"食材未发现":"等级要求",18,Slate);
                Text(448,top+43,210,38,explore?"副本探索":requirement,22,Ink);
            }
            else
            {
                bool enough=game.coins>=d.unlockPrice;
                Button(457,top+15,191,61,enough?d.unlockPrice.ToString("N0")+" 解锁":$"缺 {d.unlockPrice-game.coins:N0}",
                    Gold,enough?()=>{if(game.Unlock(n))Save();}:(System.Action)null,20,Symbol.Coin);
            }
        }

        void ShopBar(float y)
        {
            Button(54,y+129,108,59,"×1",pack==1?Mint:CardFace,()=>pack=1,23);
            Button(174,y+129,108,59,"×10",pack==10?Mint:CardFace,()=>pack=10,23);
            if(game.NeedsAid)
                Button(301,y+129,363,59,"领取应急食材",Gold,()=>{if(game.StarterAid())Save();},22);
            else if(!game.autoSupply)
                Button(301,y+129,363,59,"1000  解锁自动补货",Gold,game.coins<Diner.SupplyPrice?
                    (System.Action)null:()=>{if(game.UnlockSupply())Save();},22,Symbol.Coin);
            else Text(290,y+129,384,59,"已开启自动补货 · 按原价采购",20,Sea);
        }

        void PantryCell(int n,float x,float y)
        {
            var food=game.foods[n];
            bool known=game.discovered[n];
            Card(x,y,200,195);
            Image(food.icon,x+100,y+4,92,81,!known);
            if(!known)
            {
                Text(x,y+87,200,40,"未发现",22,Slate);
                int stage=System.Array.FindIndex(game.rules.stages,s=>System.Array.Exists(s.pool,p=>p.id==food.id));
                if(stage>=0){
                    int rarity=System.Array.Find(game.rules.stages[stage].pool,p=>p.id==food.id).rarity;
                    Text(x,y+131,200,43,$"第{stage+1}关  {game.Cards(food.id)}/{game.rules.required[rarity]}",19,Slate);
                }
                return;
            }
            Text(x+2,y+84,196,41,food.label+" ×"+game.stock[n],food.label.Length>5?17:20,Ink);
            int cost=food.salePrice*pack;
            Button(x+13,y+129,174,49,cost+"  购买",Gold,game.coins<cost?(System.Action)null:
                ()=>{if(game.Buy(n,pack))Save();},20,Symbol.Coin);
        }
    }
}
