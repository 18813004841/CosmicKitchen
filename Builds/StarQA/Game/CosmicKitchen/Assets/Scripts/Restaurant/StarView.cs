using System;
using System.Linq;
#if ORBIT_DESKTOP
using Color=System.Drawing.Color;
#else
using UnityEngine;
#endif
namespace CosmicKitchen
{
    public sealed partial class RestaurantMainScene
    {
#if !ORBIT_DESKTOP
        readonly System.Collections.Generic.List<SpriteRenderer> starSprites=new System.Collections.Generic.List<SpriteRenderer>();
        int activeSprites;
        void FinishStarStaff()
        {
            for(int i=activeSprites;i<starSprites.Count;i++)starSprites[i].enabled=false;
            activeSprites=0;
        }
#endif
        void StarPart(string asset,float x,float y,float size,float angle,bool flip,bool chef,int layer)
        {
#if ORBIT_DESKTOP
            var old=canvas.Save();
            canvas.TranslateTransform(x,y);
            canvas.RotateTransform(angle);
            canvas.ScaleTransform(flip?-1:1,1);
            Image(asset,0,-size/2,size,size);
            canvas.Restore(old);
#else
            if(activeSprites==starSprites.Count)starSprites.Add(new GameObject("StarCrew").AddComponent<SpriteRenderer>());
            var sr=starSprites[activeSprites++];
            sr.enabled=true;
            sr.transform.SetParent(chef?currentFloor.chefs:currentFloor.servers,false);
            sr.sprite=DishSprite(asset);
            sr.sortingOrder=(chef?20:80)+layer;
            sr.flipX=flip;
            float ratio=size*.01f/Math.Max(sr.sprite.bounds.size.x,sr.sprite.bounds.size.y);
            sr.transform.localPosition=new Vector3(x,currentFloor.top-y,0)*.01f;
            sr.transform.localScale=new Vector3(ratio,ratio,1);
            sr.transform.localRotation=Quaternion.Euler(0,0,-angle);
#endif
        }
        void StarStaff(int skin,bool chef,float x,float feet,float size,string clip,float phase,string dish,bool mirror)
        {
            float wave=(float)Math.Sin(phase*2*Math.PI);
            bool idle=clip=="Idle"||clip=="Hold";
            float swing=idle?2:clip=="Chop"?12:7;
            float y=feet-size*(.5f+Math.Abs(wave)*(idle?.014f:.045f));
            StarPart(ActorPath(chef?"Chef":"Waiter",skin,false),x,y,size,swing*wave,mirror,chef,0);
            if(chef&&skin>=5)StarPart("Stars/Toque",x+size*wave*.03f,y-size*.39f,size*.47f,wave*swing,false,true,1);
            if(!idle||dish!=null){
                float side=mirror?1:-1;
                float lift=clip=="Toss"?(float)Math.Sin(phase*Math.PI)*.3f:0;
                float hand=x+side*size*(.23f+.06f*wave);
                StarPart(chef?"Stars/Pan":"Stars/Tray",hand,y+size*(.22f+wave*.04f),size*.55f,chef?wave*16:0,mirror,chef,2);
                if(dish!=null||chef)StarPart(dish??game.dishes[0].icon,hand,y+size*(.12f-lift+wave*.04f),size*.26f,0,false,chef,3);
            }
        }
        Employee chosen;
        bool selecting;
        StarRun run;
        Turn turn;
        float timeInTurn,showTime,arrival;
        int notice;
        bool manualNotice;
        static readonly Color[] tiers={Hex(0xe6f0ff),Hex(0x58f3ae),Hex(0x61cbff),Hex(0xc190ff),Hex(0xffb341)};
        void OpenStars(){OpenCrew(0);selecting=true;}
        void LeaveStars(){
            if(saveError){Save();return;}
            if(Playing)return;
            if(!run.ended){run.ended=true;turn=null;Save();return;}
            OpenStars();
        }
        void HeroPage()
        {
            var h=chosen;
            var u=h.spec;
            var a=h.Stats();
            float y=(height-980)/2;
            Box(0,0,720,height,Tint(.03f,.04f,.14f,.87f));
            Box(32,y,656,980,Ink,42);
            Box(40,y+8,640,964,Paper,36);
            Box(49,y+16,622,309,Navy,29);
            Button(70,y+39,100,52,"返回",Mint,ClosePage,21);
            Wallet(457,y+38,192,56);
            Image(ActorPath(h.chef?"Chef":"Waiter",h.skin,false),360,y+22,226,212);
            Text(55,y+217,610,52,u.name+"  ·  "+game.rules.jobs[u.role].name,33,Cream);
            Text(55,y+268,610,44,game.rules.qualityNames[u.quality]+"     Lv."+h.level+"     "+h.rank+" 阶",24,tiers[u.quality]);
            Text(56,y+337,608,61,$"攻击 {a.attack}       防御 {a.armor}       生命 {a.hp}",26,Ink);
            Card(68,y+409,584,151);
            Text(88,y+418,540,53,$"个人经验 {h.experience}     专属点数 {h.points}",23,Ink);
            string label=h.Locked?"升阶  ·  "+h.Cost+" 点":"升级  ·  "+h.CoinCost+" 金币  +  "+h.XpCost+" 经验";
            bool ok=h.Locked?h.points>=h.Cost:game.coins>=h.CoinCost&&h.experience>=h.XpCost;
            Button(89,y+477,542,59,label,Gold,ok?()=>{if(game.Train(h))Save();}:(Action)null,22);
            Text(55,y+577,610,44,$"烹饪效率 {h.Rate(true)*100:0.#}%       服务效率 {h.Rate(false)*100:0.#}%",22,Sea);
            foreach(bool chef in new[]{true,false}){
                bool on=h.slot>=0&&h.chef==chef;
                string role=chef?"厨师":"服务员";
                string title=on?"撤下"+role:game.CanDeploy(chef)?"安排"+role:!chef&&game.Floors<2?"5级开放服务员":role+"已满";
                Button(71+(chef?0:302),y+638,275,64,title,on?Pink:Mint,on||game.CanDeploy(chef)?()=>{
                    if(on)game.Toggle(h,Now);else game.Assign(h,chef,Now);
                    Save();
                }:(Action)null,23);
            }
            Text(55,y+720,610,40,h.slot<0?"未排班  ·  休息中":$"在岗  ·  日薪 {h.Wage} 金币",21,Slate);
            Text(55,y+774,610,44,"历史最高  "+game.bestStage+" 关     /     首领解锁  "+game.victories.Count+" / 10",20,Ink);
            Button(90,y+838,540,84,"出发  ·  无限星球",Gold,()=>{
                run=new StarRun(game,h,new System.Random(Guid.NewGuid().GetHashCode()));
                turn=null;arrival=.48f;chosen=null;Save();
            },30,Symbol.Rocket);
            Text(50,y+931,620,34,"出战期间餐厅照常营业",18,Sea);
        }

        float Duration=>turn==null?0:(turn.target==null?0:.46f)+turn.attacks.Count*.38f+.36f;
        bool Playing=>timeInTurn<Duration;
        bool Entering=>arrival>0;
        void Strike(Fighter target)
        {
            if(run==null||Entering||Playing||saveError||run.waiting||run.ended)return;
            var result=run.Act(target);
            if(result==null)return;
            turn=result;timeInTurn=showTime=0;notice=0;manualNotice=false;
            if(turn.xp>0||run.ended)Save();
            if(turn.loot.Count>1)turn.loot=turn.loot.OrderByDescending(item=>item.unlocked||item.first).ThenByDescending(item=>item.rarity).ToList();
        }
        void AdvanceStars(float dt)
        {
            if(run==null||saveError)return;
            arrival=Math.Max(0,arrival-dt);
            timeInTurn+=dt;
            if(!Playing){
                float old=showTime;
                showTime+=dt;
                if(old<1.7f&&showTime>=1.7f&&turn!=null&&notice+1<turn.loot.Count&&!manualNotice){
                    var next=turn.loot[notice+1];
                    if(next.first||next.unlocked){notice++;showTime=0;}
                }
            }
        }
        string Portrait(UnitSpec u)=>u.skin<5?ActorPath("Chef",u.skin,false):"Stars/Unit"+u.skin;
        const float TopBar=104, BottomBar=144, CellWidth=132;
        float Pitch=>(height-TopBar-BottomBar)/(StarRun.Horizon+1);
        float BoardY=>TopBar+Pitch/2;
        bool Sharing=>run.enemies.Exists(e=>e.hp>0 && e.column==2 && e.row==run.position);
        float X(Fighter f)=>f==run.hero?(Sharing?395:360):360+(f.column-2)*CellWidth-(f.column==2&&f.row==run.position?35:0);
        float Y(Fighter f)=>BoardY+Pitch*(StarRun.Horizon-(f==run.hero?0:f.row-run.position));
        float CardWidth=>Math.Min(121,(Pitch-13)/1.38f);
        void UnitCard(Fighter f,float x,float y,float size,bool danger)
        {
            var u=f.unit;
            bool mine=f==run.hero;
            float h=size*1.38f,l=x-size/2,t=y-h/2;
            float band=h*.17f;
            Color edge=mine?Mint:f.boss?Gold:Hex(0xff736c);
            if(danger){
                float pulse=5+3*(float)Math.Sin(flightSeconds*8);
                Box(l-pulse,t-pulse,size+2*pulse,h+2*pulse,Hex(0xff385c),19);
            }
            Box(l-2,t-2,size+4,h+8,Ink,15);
            Box(l,t,size,h,edge,14);
            Box(l+4,t+4,size-8,h-8,Ink,11);
            Region("Stars/CardSky",l+5,t+band,size-10,h-2*band,0,0,1,1);
            if(u.skin<5)Region(Portrait(u),x-size*.43f,y-size*.416f,size*.86f,size*.86f,.17f,.07f,.66f,.66f);
            else Image(Portrait(u),x,y-size*.435f,size*.91f,size*.87f);
            Box(l+4,t+3,size-8,band,Paper,9);
            Text(l,t+2,size,band,u.name,(int)Math.Min(size*.157f,(size-10)/u.name.Length),Ink);
            float stats=t+h-band-4;
            int font=Math.Max(10,(int)(size*(f.hp>999?.111f:.151f)));
            Text(l,stats,size/3,band,f.attack.ToString(),font,Gold);
            Text(l+size/3,stats,size/3,band,f.armor.ToString(),font,Mint);
            Text(l+size*.63f,stats,size*.36f,band,f.hp.ToString(),font,Pink);
            float badge=Math.Min(44,size*.3f),bx=l+5,by=t+band+4;
            Box(bx,by,badge,badge,tiers[u.quality],badge/2);
            Image("Stars/Role"+u.role,bx+badge/2,by+1,badge-2,badge-2);
            if(!mine&&!Entering&&!Playing&&!run.ended&&!run.waiting&&!saveError)HitBox(l,t,size,h,()=>Strike(f));
        }

        void DrawRoute(float shift)
        {
            // Derive texture choice from world coordinates to keep cracks and stones
            // attached to the same piece of ground throughout the scroll.
            for(int r=-1;r<=StarRun.Horizon+1;r++){
                float top=TopBar+(StarRun.Horizon-r)*Pitch-shift;
                if(top>=height||top+Pitch<=0)continue;
                for(int k=0;k<5;k++){
                    uint hash=unchecked((uint)((run.position+r)*73856093 ^ (k+1)*19349663));
                    int tile=(int)((hash^(hash>>9)^(hash>>15))&3);
                    Region("Stars/Tile"+run.biome+(tile==0?"":"_"+tile),30+k*CellWidth,top,CellWidth+.25f,Pitch+.5f,0,0,1,1);
                }
            }
        }
        void RouteHeader()
        {
            var s=run;
            Box(0,0,720,TopBar,Ink);
            Button(19,22,108,55,"退出",Pink,LeaveStars,22);
            Text(130,5,460,47,game.rules.biomes[s.biome],31,Gold);
            Text(124,50,472,38,$"第 {s.Cycle+1} 轮   /   第 {s.stage} 关   /   回合 {s.round}",20,Cream);
            Text(574,14,142,35,"首领距离",17,Muted);
            Text(574,46,142,34,s.Blocked?"已到达":(s.Level.gate-s.position)+" 格",21,Mint);
            Box(30,94,660,6,Navy,3);
            Box(30,94,660f*s.position/s.Level.gate,6,Gold,3);
        }
        void BattlePage()
        {
            var s=run;
            float p=Pitch;
            Region("Stars/Sky"+s.biome,0,0,720,height,0,0,1,1);
            float move=Playing&&turn.oldPosition!=s.position?Mathf.Clamp((Duration-timeInTurn)/.36f,0,1):0;
            float shift=p*move*move*(3-2*move);
            DrawRoute(shift);
            float size=CardWidth;
            foreach(var f in s.enemies){
                if(!s.Visible(f)&&!(Playing&&(f==turn.target||f.hp>0&&f.row==turn.oldPosition)))continue;
                if(Playing&&f==turn.target&&f.hp==0&&timeInTurn>.46f)continue;
                float cy=Y(f)-shift+(f.boss?p*.38f:0);
                if(Entering)cy-=p*(arrival/.48f)*(arrival/.48f);
                if(f.boss)cy-=shift*.7f;
                if(cy<-p||cy>height+p)continue;
                if(Playing && f==turn.target && timeInTurn<.36f)cy-=12*(float)Math.Sin(timeInTurn*10);
                if(f.boss){Box(48,cy-26,180,52,Ink,23);Text(48,cy-25,180,50,"首领拦路",24,Gold);}
                UnitCard(f,X(f),cy,f.boss?size*1.7f:f.row==s.position&&f.column==2?67:size,s.Threat(f));
            }
            float xx=X(s.hero),yy=Y(s.hero);
            Fighter source=null,dest=null;
            float phase=0;
            int hit=0;
            if(Playing){
                if(timeInTurn<.46f){source=s.hero;dest=turn.target;phase=timeInTurn/.46f;hit=turn.hit;}
                else{
                    int i=(int)((timeInTurn-.46f)/.38f);
                    if(i<turn.attacks.Count){source=turn.attacks[i];dest=s.hero;phase=(timeInTurn-.46f)/.38f-i;hit=source.Damage(dest);}
                }
                if(dest!=null&&source.unit.role==0&&source==s.hero){
                    float jump=(float)Math.Sin(Math.PI*phase);
                    xx+=(X(dest)-xx)*jump;yy+=(Y(dest)-shift-yy+size*.43f+(dest.boss?p*.38f:0))*jump;
                }
            }
            UnitCard(s.hero,xx,yy,Sharing?67:size,false);
            if(dest!=null){
                float t=source.unit.role==0?(float)Math.Sin(Math.PI*phase):Math.Min(1,phase*1.8f);
                float x=X(source)+(X(dest)-X(source))*t;
                float from=Y(source)-(source==s.hero?0:shift)+(source.boss?p*.38f:0);
                float to=Y(dest)-(dest==s.hero?0:shift)+(dest.boss?p*.38f:0);
                float y=from+(to-from)*t;
                if(source.unit.role==0 && source!=s.hero)UnitCard(source,x,y,size,false);
                else if(source.unit.role!=0)Image("Stars/Shot"+source.unit.role,x,y-31,62,62);
                if(phase>.45f){
                    x=X(dest);y=to;
                    Icon(Symbol.Star,x,y,78);
                    Text(x-70,y-65*phase,140,50,"-"+hit,32,Cream);
                    if(source==s.hero&&turn.collision>0)Text(xx-64,yy+10,128,50,"-"+turn.collision,30,Pink);
                }
            }
            RouteHeader();
            float foot=height-BottomBar;
            Box(0,foot,720,144,Ink);
            Text(26,foot+5,326,43,s.owner.spec.name+"  Lv."+s.owner.level+"   "+s.hero.hp+" / "+s.maxLife,22,Cream,true);
            Box(26,foot+55,305,14,Navy,7);
            Box(26,foot+55,305f*s.hero.hp/s.maxLife,14,Mint,7);
            Text(25,foot+82,98,37,"攻击 "+s.hero.attack,18,Gold,true);
            Text(132,foot+82,98,37,"防御 "+s.hero.armor,18,Mint,true);
            Text(235,foot+82,112,37,"生命 "+s.hero.hp,18,Pink,true);
            if(!Playing&&!s.enemies.Any(s.Visible)&&!s.ended&&!s.waiting)
                Button(380,foot+35,310,67,"向前一步",Gold,()=>Strike(null));
            else{
                Text(340,foot+18,365,56,Entering?"敌人接近":Playing?"交战中":s.Blocked?"击败首领后前进":"点击敌人攻击",25,Gold);
                Text(340,foot+75,365,42,"红色闪烁的敌人将主动攻击",18,Cream);
            }
            if(!Playing&&(s.waiting||s.ended)&&!saveError)Results();
            if(saveError){
                Box(0,0,720,height,Tint(0,0,0,.8f));
                Button(110,height/2,500,75,"存档失败 · 点击重试",Pink,Save);
            }
        }
        void Results()
        {
            float y=height/2-384;
            Box(0,0,720,height,Tint(.02f,.03f,.14f,.8f));
            Box(46,y,628,768,Navy,40);
            Box(53,y+7,614,754,Ink,37);
            Text(50,y+30,620,65,run.ended?(run.hero.hp==0?"挑战结束":"已返回星港"):"首领击破",38,Gold);
            Text(50,y+107,620,45,$"击败 {run.cleared} 位首领   ·   个人经验 +{run.earned}",24,Cream);
            bool won=turn!=null&&turn.victory;
            if(won){
                Text(55,y+156,610,44,run.Level.boss==null?"":game.rules.Unit(run.Level.boss).name+(turn.newBoss?" 已加入召唤池":" 已击败")+"   生命 +"+turn.healed,22,Mint);
                if(turn.loot.Count>0){
                    var item=turn.loot[notice];
                    var color=tiers[item.rarity];
                    float pop=Mathf.Clamp(showTime*3,0,1);
                    float side=165+50*pop;
                    float width=side*Math.Max(.08f,Math.Abs((float)Math.Cos(Math.PI*pop)));
                    if((item.first||item.unlocked)&&item.rarity>=2){
                        for(int i=0;i<=item.rarity*2;i++){
                            float r=10+i*16;
                            Box(360-r,y+224,2*r,245,Tint(.9f,.65f,.4f,.08f),14);
                        }
                    }
                    if(item.first||item.unlocked)for(int i=0;i<18;i++){
                        double a=i*Math.PI/9+showTime*.45;
                        float r=128+36*(i%3)*pop;
                        Icon(Symbol.Star,360+r*(float)Math.Cos(a),y+350+r*.65f*(float)Math.Sin(a),20+i%4*6);
                    }
                    Box(360-width/2,y+350-side/2,width,side,color,Math.Min(width/2,32));
                    Box(367-width/2,y+357-side/2,width-14,side-14,Paper,Math.Min((width-14)/2,26));
                    if(pop<.5f)Icon(Symbol.Star,360,y+350,width*.65f);
                    else if(width>24)Image(Array.Find(game.foods,f=>f.id==item.id).icon,360,y+350-side/2,width-20,side);
                    if(item.unlocked){
                        var recipe=Array.Find(game.dishes,d=>Array.Exists(d.ingredients,a=>a.ingredientId==item.id));
                        if(recipe!=null)Text(66,y+590,588,36,"可用于 "+recipe.label,19,Mint);
                    }
                    string kind=item.unlocked?"食材已解锁":item.first?"NEW · 首次获得":item.stock?"已入库":"食材卡";
                    Text(60,y+480,600,53,kind+"  "+item.label+(item.stock?" ×"+item.amount:"  "+item.total+"/"+item.need),26,color);
                    Text(60,y+540,600,46,$"掉落  {notice+1} / {turn.loot.Count}",22,Cream);
                    if(notice>0)Button(110,y+538,70,46,"‹",Mint,()=>{notice--;manualNotice=true;showTime=0;});
                    if(notice+1<turn.loot.Count)Button(540,y+538,70,46,"›",Mint,()=>{notice++;manualNotice=true;showTime=0;});
                }else Text(60,y+310,600,70,"本次未掉落食材",27,Muted);
            }else Icon(Symbol.Rocket,360,y+360,220);
            Button(110,y+631,500,78,run.ended?"返回英雄列表":"前往第 "+(run.stage+1)+" 关",Gold,()=>{
                if(run.ended)OpenStars();
                else{run.Continue();turn=null;arrival=.48f;Save();}
            },27);
            Text(60,y+717,600,32,"本局收益已保存",18,Mint);
        }
    }
}
