using System;
using System.Collections.Generic;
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
        enum WalkView { Right, Front, Back }
        const int WalkColumns=8,WalkRows=3,WalkCount=WalkColumns*WalkRows;
        static readonly string[] walkNames={"Right","Front","Back"};
        static readonly string[] carryNames={"CarryRight","CarryFront","CarryBack"};
        [Serializable] public class TrayFrame { public float x,y,size; }
        [Serializable] public class TrayTrack { public string name; public TrayFrame[] keys; }
        [Serializable] public class TrayMotion { public TrayTrack[] clips; }
        TrayMotion trayMotion;
        sealed class CrewSheet
        {
            public string asset;
            public bool checkedAsset,available;
            public TrayFrame[] tray;
#if !ORBIT_DESKTOP
            public Sprite[] frames;
#endif
        }
        readonly Dictionary<UnitSpec,Dictionary<string,CrewSheet>> crewSheets=
            new Dictionary<UnitSpec,Dictionary<string,CrewSheet>>();
        CrewSheet FindWalk(UnitSpec unit,WalkView view)=>FindCrewSheet(unit,walkNames[(int)view]);
        CrewSheet FindCrewSheet(UnitSpec unit,string motion)
        {
            if(!crewSheets.TryGetValue(unit,out var sheets)){
                sheets=new Dictionary<string,CrewSheet>();
                crewSheets.Add(unit,sheets);
            }
            if(!sheets.TryGetValue(motion,out var sheet)){
                sheet=new CrewSheet{asset="CrewWalk/"+unit.id+"/"+motion};
                sheets.Add(motion,sheet);
            }
            if(!sheet.checkedAsset){
                sheet.checkedAsset=true;
#if ORBIT_DESKTOP
                sheet.available=typeof(RestaurantMainScene).Assembly.GetManifestResourceInfo(sheet.asset+".png")!=null;
#else
                var tex=Texture(sheet.asset);
                sheet.available=tex && tex.width*WalkRows==tex.height*WalkColumns;
                if(sheet.available)sheet.frames=new Sprite[WalkCount];
#endif
            }
            return sheet.available?sheet:null;
        }
        CrewSheet FindService(UnitSpec unit,string motion)
        {
            var sheet=FindCrewSheet(unit,motion);
            if(sheet==null || sheet.tray!=null)return sheet;
            if(trayMotion==null){
#if ORBIT_DESKTOP
                trayMotion=Read<TrayMotion>("CrewWalk/TrayMotion.json");
#else
                var data=Resources.Load<TextAsset>("CrewWalk/TrayMotion");
                if(!data)return null;
                trayMotion=JsonUtility.FromJson<TrayMotion>(data.text);
#endif
            }
            foreach(var track in trayMotion.clips)
                if(track.name==motion && track.keys.Length==WalkCount){
                    sheet.tray=track.keys;
                    return sheet;
                }
            return null;
        }
        // Positions come from the same poses as the baked hands. Only the dish
        // changes with the order. In the rear view it passes behind the actor.
        bool DrawService(UnitSpec unit,string motion,float phase,float x,float y,float size,bool flip,string dish,int layer=0)
        {
            var sheet=FindService(unit,motion);
            if(sheet==null)return false;
            int frame=Math.Min(WalkCount-1,Math.Max(0,(int)(phase*WalkCount)));
            var key=sheet.tray[frame];
            bool rear=motion=="CarryBack";
            void Food()
            {
                if(dish==null || key.size<=0)return;
                float scale=size/512;
                float dx=(key.x-256)*scale*(flip?-1:1);
                StarPart(dish,x+(framingShip?dx/HullScale:dx),y+(key.y-256)*scale,
                    key.size*scale,0,false,false,layer+(rear?-1:1));
            }
            if(rear)Food();
            StarPart(sheet.asset,x,y,size,0,flip,false,layer,frame,sheet);
            if(!rear)Food();
            return true;
        }
        bool DrawCrewWalk(UnitSpec unit,WalkView view,float phase,float x,float y,float size,bool flip,int layer=0)
        {
            var sheet=FindWalk(unit,view);
            if(sheet==null)return false;
            int frame=(int)(phase*WalkCount)%WalkCount;
            StarPart(sheet.asset,x,y,size,0,view==WalkView.Right&&flip,false,layer,frame,sheet);
            return true;
        }
#if !ORBIT_DESKTOP
        Sprite CrewFrame(CrewSheet sheet,int index)
        {
            if(!sheet.frames[index]){
                var tex=Texture(sheet.asset);
                float cell=tex.width/(float)WalkColumns;
                var rect=new Rect(index%WalkColumns*cell,tex.height-(1+index/WalkColumns)*cell,cell,cell);
                sheet.frames[index]=Sprite.Create(tex,rect,Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
            }
            return sheet.frames[index];
        }
        void ReleaseCrewFrames()
        {
            foreach(var sheets in crewSheets.Values)
                foreach(var sheet in sheets.Values)
                    if(sheet?.frames!=null)foreach(var sprite in sheet.frames)if(sprite)Destroy(sprite);
        }
        readonly System.Collections.Generic.List<SpriteRenderer> starSprites=new System.Collections.Generic.List<SpriteRenderer>();
        int activeSprites;
        readonly Sprite[] walkFrames=new Sprite[29*8];
        Sprite WalkFrame(int index)
        {
            if(!walkFrames[index])
            {
                var tex=Texture("LiftWalk");
                float cell=tex.width/16f;
                var rect=new Rect(index%16*cell,tex.height-(1+index/16)*cell,cell,cell);
                walkFrames[index]=Sprite.Create(tex,rect,Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
            }
            return walkFrames[index];
        }
        void FinishStarStaff()
        {
            for(int i=activeSprites;i<starSprites.Count;i++)starSprites[i].enabled=false;
            activeSprites=0;
        }
#endif
        void StarPart(string asset,float x,float y,float size,float angle,bool flip,bool chef,int layer,int walkFrame=-1,CrewSheet sheet=null)
        {
#if ORBIT_DESKTOP
            var old=canvas.Save();
            canvas.TranslateTransform(x,y);
            if(framingShip)canvas.ScaleTransform(1/HullScale,1);
            canvas.RotateTransform(angle);
            canvas.ScaleTransform(flip?-1:1,1);
            if(sheet!=null)Region(asset,-size/2,-size/2,size,size,
                (walkFrame%WalkColumns)/(float)WalkColumns,(walkFrame/WalkColumns)/(float)WalkRows,1f/WalkColumns,1f/WalkRows);
            else if(walkFrame<0)Image(asset,0,-size/2,size,size);
            else Region(asset,-size/2,-size/2,size,size,walkFrame%16/16f,(walkFrame/16)/15f,1/16f,1/15f);
            canvas.Restore(old);
#else
            Sprite sprite=sheet!=null?CrewFrame(sheet,walkFrame):walkFrame<0?DishSprite(asset):WalkFrame(walkFrame);
            PlaceStarSprite(sprite,x,y,size,angle,flip,chef,layer);
#endif
        }
#if !ORBIT_DESKTOP
        void PlaceStarSprite(Sprite sprite,float x,float y,float size,float angle,bool flip,bool chef,int layer)
        {
            if(activeSprites==starSprites.Count)starSprites.Add(new GameObject("StarCrew").AddComponent<SpriteRenderer>());
            var sr=starSprites[activeSprites++];
            sr.enabled=true;
            sr.transform.SetParent(characterGallery?restaurant:chef?currentFloor.chefs:currentFloor.servers,false);
            sr.sprite=sprite;
            sr.sortingOrder=(chef?20:80)+layer;
            sr.flipX=flip;
            float ratio=size*.01f/Math.Max(sr.sprite.bounds.size.x,sr.sprite.bounds.size.y);
            sr.transform.localPosition=new Vector3(x,(characterGallery?0:currentFloor.top)-y,0)*.01f;
            sr.transform.localScale=new Vector3(framingShip?ratio/HullScale:ratio,ratio,1);
            sr.transform.localRotation=Quaternion.Euler(0,0,-angle);
        }
#endif
        void StarStaff(int skin,bool chef,float x,float feet,float size,string clip,float phase,string dish,bool mirror)
        {
            float wave=(float)Math.Sin(phase*2*Math.PI);
            bool idle=clip=="Idle"||clip=="Hold";
            bool toss=clip=="Toss",stir=clip=="Stir",chop=clip=="Chop";
            float Pulse(float center,float width){
                float u=(phase-center)/width;
                float v=Math.Max(0,1-u*u);
                return v*v;
            }
            float snap=toss?Pulse(.375f,.16f):0;
            float load=toss?Pulse(.2f,.19f)+Pulse(.75f,.16f):0;
            float strike=chop?Pulse(.56f,.19f):0;
            float drive=stir?.72f*Pulse(.18f,.085f)+Pulse(.665f,.10f):0;
            float raise=stir?.56f*Pulse(.09f,.09f)+Pulse(.54f,.13f)+.42f*Pulse(.805f,.115f):0;
            float lean=stir?2*drive-2.5f*raise:idle?0:chef?3*wave+3*load-5*snap:4*wave;
            float y=feet-size*(.5f+(idle?0:chef?.012f:.026f)*wave*wave+.03f*snap-.017f*(load+strike));
            if(stir){
                y+=size*(.049f*drive-.038f*raise);
                x+=size*(.012f*raise-.008f*drive);
            }
            // Respect both immediate drawing order and SpriteRenderer depth for tall eye stalks.
            bool hat=chef && skin>=5;
            bool behind=hat && heroArt.TryGetValue(skin,out var look) && look.hatBehindEyes;
            void Toque()=>StarPart("Stars/Toque",x+size*lean*.0068f,y-size*.39f,
                size*(behind?.37f:.47f),idle?.35f*wave:lean-2*wave,false,true,behind?-1:2);
            if(behind)Toque();
            StarPart(Portrait(skin),x,y,size,lean,mirror,chef,0);
            string expression=chef?CookFace(skin,clip):null;
            if(expression!=null)StarPart(expression,x,y,size,lean,mirror,true,1);
            if(hat && !behind)Toque();
            if(idle&&dish==null)return;
            float side=mirror?1:-1;
            if(chef&&dish==null){
                float panX=x+size*(-.095f+.02f*wave-.035f*snap);
                float panY=feet-size*(.315f+.04f*snap-.02f*load+.048f*raise-.021f*drive);
                float tilt=12*snap-6*load+2*wave+9*raise-6*drive;
                float u=(phase-.375f)/.375f;
                float flight=toss?Math.Max(0,4*u*(1-u)):0;
                StarPart(chop?"Stars/Tray":"Stars/Pan",panX,panY,size*.55f,chop?0:tilt,false,true,2);
                StarPart("Stars/Ingredients",panX+size*(-.04f-.07f*flight+(stir?.04f*wave:0)),
                    panY-size*(.055f+.15f*flight),size*.17f,tilt-24*flight,false,true,3);
                StarPart("Stars/Spatula",panX+size*(.05f+(stir?.04f*wave:0)),
                    panY-size*(.09f+.045f*flight+(chop?.065f*(1-strike):0)),size*.24f,
                    -22+wave*12+strike*18+20*drive-15*raise,true,true,4);
                return;
            }
            float hand=chef?x:x+side*size*.2f;
            float trayY=feet-size*(.305f+(clip=="Present"?.05f*Pulse(.58f,.42f):0));
            StarPart("Stars/Tray",hand,trayY,size*.55f,0,mirror,chef,2);
            if(dish!=null)StarPart(dish,hand,trayY-size*.1f,size*.26f,0,false,chef,3);
        }
        Employee chosen;
        bool selecting;
        StarRun run;
        Turn turn;
        float timeInTurn,showTime,arrival;
        int notice;
        bool manualNotice;
        static readonly Color[] tiers={Hex(0xe6f0ff),Hex(0x58f3ae),Hex(0x61cbff),Hex(0xc190ff),Hex(0xffb341)};
        bool resumePrompt,leavePrompt;
        void CheckpointRun()
        {
            game.challenge=run?.Capture(turn,departureCoins,departureCount,departureMissed);
        }
        void ResumeChallenge()
        {
            var c=game.challenge;
            if(c==null||c.version==0)return;
            run=StarRun.Restore(game);
            if(run==null){
                kitchenMessage="挑战记录无法恢复，餐厅进度已保留";
                messageTime=6;return;
            }
            departureCoins=c.coins;departureCount=c.completed;departureMissed=c.missed;
            turn=c.waiting?new Turn{victory=true,newBoss=c.first,healed=c.healed,loot=c.loot}:null;
            page=1;resumePrompt=true;timeInTurn=10;showTime=2;
        }
        void OpenStars(){OpenCrew(0);selecting=true;shipment=StarRun.Recommend(game);}
        int departureCoins, departureMissed, departureCount;
        void ReturnToKitchen()
        {
            if(saveError){Save();return;}
            if(run!=null&&!run.ended){
                run.ended=true;
                Save();
                if(saveError)return;
            }
            int net=game.coins-departureCoins;
            kitchenMessage=$"营业 {game.completed-departureCount} 单  ·  净额 {net:+0;-0;0}  ·  超时 {game.missed-departureMissed}";
            int next=game.AvailableRecipe();
            if(next>=0)kitchenMessage+="  ·  可上架 "+game.dishes[next].label;
            messageTime=4;
            run=null;turn=null;chosen=null;selecting=false;
            page=game.pendingCoins+game.pendingXp>0?4:0;
            focus=1;
            Save();
        }
        void LeaveStars(){
            if(saveError){Save();return;}
            if(Playing)return;
            if(!run.ended){leavePrompt=!leavePrompt;return;}
            ReturnToKitchen();
        }
        // Keep the thumbnail in place behind the centred pop-up.
        const float DetailCardWidth=217, DetailCardX=67, DetailCardAspect=600f/420;
        const float CardOpenTime=.38f, CardCloseTime=.20f;
        Employee zoomHero;
        float zoomTime,zoomReturn;
        bool zoomClosing;

        void CloseCardZoom()
        {
            if(zoomHero==null||zoomClosing)return;
            zoomClosing=true;
            zoomReturn=0;
        }
        void AdvanceCardZoom(float dt,bool active)
        {
            if(zoomHero==null)return;
            if(!active||chosen!=zoomHero){zoomHero=null;return;}
            if(!zoomClosing)zoomTime=Math.Min(CardOpenTime,zoomTime+dt);
            else{
                zoomReturn+=dt;
                if(zoomReturn>=CardCloseTime)zoomHero=null;
            }
        }
        void DetailCard(Employee h,bool owned,float top,bool banner=false)
        {
            if(!banner) HeroCard(h.spec,DetailCardX,top,DetailCardWidth,owned?h:null);
            if(zoomHero!=h){
                HitBox(banner?50:DetailCardX,top,banner?620:DetailCardWidth,banner?340:DetailCardWidth*DetailCardAspect,()=>{
                    zoomHero=h;zoomTime=zoomReturn=0;zoomClosing=false;
                });
                return;
            }

            // Freeze the current pose on a mid-flight tap, then ease out of that pose.
            float remaining=1-RevealEase(zoomReturn/CardCloseTime);
            float shade=RevealEase(zoomTime/.16f)*remaining;
            float pop=.34f+.74f*RevealEase(zoomTime/.19f)
                -.105f*RevealEase((zoomTime-.19f)/.11f)
                +.025f*RevealEase((zoomTime-.30f)/.08f);
            float target=Math.Min(622,(height-146)/DetailCardAspect);
            float width=target*pop*(.52f+.48f*remaining);
            float cardHeight=width*DetailCardAspect;
            float x=360-width*.5f;
            float y=height*.5f-24-cardHeight*.5f;
            Box(0,0,720,height,Tint(.018f,.023f,.075f,.88f*shade));
            Box(x-5,y+12,width+10,cardHeight+6,Tint(0,0,.04f,.46f*shade),32);
            RecruitOpacity(RevealEase(zoomTime/.08f)*remaining);
            HeroCard(h.spec,x,y,width,owned?h:null);
            RecruitOpacity(1);
            float hint=RevealEase((zoomTime-.23f)/.15f)*remaining;
            if(hint>0)Text(0,height*.5f+target*DetailCardAspect*.5f-2,720,44,
                banner?"轻触卡面中央收起":"轻触任意位置收起",21,Tint(.91f,.94f,1,.86f*hint));
            HitBox(0,0,720,height,CloseCardZoom);
        }

        void HeroPage()
        {
            HeroDetails();
            DetailCard(chosen,game.roster.Contains(chosen),(height-980)/2+101);
        }
        void HeroHeader(UnitSpec u,float y,Action back,Color accent,string subtitle,string info)
        {
            Box(0,0,720,height,Tint(.03f,.04f,.14f,.87f));
            Box(32,y,656,980,Ink,42);
            Box(40,y+8,640,964,Paper,36);
            Box(49,y+16,622,410,Navy,29);
            Button(70,y+39,100,52,"返回",Mint,back,21);
            Wallet(457,y+38,192,56);
            Text(305,y+109,346,48,u.name,32,Cream,true);
            Text(305,y+160,346,36,subtitle,20,accent,true);
            Box(304,y+211,340,2,accent);
            Text(305,y+226,346,36,"角色介绍",21,Gold,true);
            string intro=u.intro??"";
            for(int i=0;i<intro.Length;i+=16)
                Text(305,y+268+i/16*31,346,31,intro.Substring(i,Math.Min(16,intro.Length-i)),20,Cream,true);
            Text(305,y+363,350,37,info,20,Mint,true);
        }
        void HeroDetails()
        {
            var h=chosen;
            var u=h.spec;
            var a=h.Stats();
            float y=(height-980)/2;
            bool owned=game.roster.Contains(h);
            HeroHeader(u,y,ClosePage,RecruitColors[u.quality],
                game.rules.qualityNames[u.quality]+"  ·  "+game.rules.jobs[u.role].name+
                    (owned?"  Lv."+h.level+"  "+h.rank+" 阶":"  ·  未拥有"),
                $"烹饪 {h.Rate(true)*100:0.#}%    服务 {h.Rate(false)*100:0.#}%");
            Text(56,y+431,608,50,$"{(owned?"":"初始   ")}攻击 {a.attack}       防御 {a.armor}       生命 {a.hp}",24,Ink);
            if(!owned){
                Text(55,y+488,610,46,"可通过招募获得",22,Sea);
                Button(89,y+545,542,59,"前往招募",Gold,()=>{chosen=null;recruiting=true;},23);
            }else if(!selecting){
            Card(68,y+484,584,135);
            Text(88,y+487,540,53,$"个人经验 {h.experience}     专属点数 {h.points}",23,Ink);
            string label=h.Locked?"升阶  ·  "+h.Cost+" 点":"升级  ·  "+h.CoinCost+" 金币  +  "+h.XpCost+" 经验";
            bool ok=h.Locked?h.points>=h.Cost:game.coins>=h.CoinCost&&h.experience>=h.XpCost;
            Button(89,y+544,542,59,label,Gold,ok?()=>{if(game.Train(h))Save();}:(Action)null,22);
            }
            for(int i=0;i<3;i++){
                float top=y+(selecting?488:633)+i*(selecting?112:102);
                var art=Art.Heroes[h.id][i];
                SkillIcon(h.id,i,105,top+43,69);
                Text(151,top,499,36,art.name+"  ·  "+(i==0?"主攻":"辅助")+(h.rank<i?"  升至 "+i+" 阶解锁":owned?"  已开放":"  初始技能"),22,h.rank<i?Slate:Sea,true);
                SkillDescription(art.effect,151,top+36,499,26,27,18);
            }
            if(!selecting)return;
            Button(90,y+838,540,84,routeChoice==2?"出发  ·  食材补给":"出发  ·  无限星球",Gold,()=>{
                departureCoins=game.coins;departureCount=game.completed;departureMissed=game.missed;
                run=new StarRun(game,h,new System.Random(Guid.NewGuid().GetHashCode()),routeChoice==2?shipment:null);
                turn=null;arrival=.48f;chosen=null;Save();
            },30,Symbol.Rocket);
            Text(50,y+931,620,34,"出战期间餐厅照常营业",18,Sea);
        }

        float AttackTime=>turn==null||turn.target==null?0:turn.cast!=null?.68f:turn.passive!=null?.46f:.36f;
        float CombatEnd=>turn==null?0:AttackTime+turn.attacks.Count*.38f;
        const float CoinFall=.23f,CoinFlight=.36f,CoinDelay=.035f;
        float DeathTime(Fighter f)
        {
            if(f==run.hero)return CombatEnd;
            int index=turn.attacks.IndexOf(f);
            if(index>=0)return AttackTime+(index+1)*.38f;
            return turn.impacts.Contains(f)?AttackTime*.5f:CombatEnd;
        }
        float Duration
        {
            get{
                if(turn==null)return 0;
                float end=CombatEnd+.36f;
                foreach(var drop in turn.coinDrops)
                    end=Math.Max(end,DeathTime(drop.source)+CoinFall+CoinFlight+CoinDelay*(Math.Min(5,drop.amount)-1)+.12f);
                return end;
            }
        }
        bool Playing=>timeInTurn<Duration;
        bool Entering=>arrival>0;
        void Strike(Fighter target)
        {
            if(run==null||Entering||Playing||saveError||run.waiting||run.ended)return;
            var result=run.Act(target);
            if(result==null)return;
            turn=result;timeInTurn=showTime=0;notice=0;manualNotice=false;
            Save();
            if(turn.loot.Count>1)turn.loot=turn.loot.OrderByDescending(item=>item.unlocked||item.first).ThenByDescending(item=>item.rarity).ToList();
        }
        void AdvanceStars(float dt)
        {
            if(run==null||saveError||resumePrompt||leavePrompt)return;
            arrival=Math.Max(0,arrival-dt);
            timeInTurn+=dt;
            if(!Playing&&!run.Choosing){
                // Resolve empty stretches automatically. Never spend a turn with a target in range.
                if(!Entering && !run.ended && !run.waiting && !run.enemies.Exists(run.Visible) && run.NearbyBook==null &&
                    timeInTurn-Duration>(run.RiftNearby?1.6f:.45f)){ Strike(null); return; }
                float old=showTime;
                showTime+=dt;
                if(old<1.7f&&showTime>=1.7f&&turn!=null&&notice+1<turn.loot.Count&&!manualNotice){
                    var next=turn.loot[notice+1];
                    if(next.first||next.unlocked){notice++;showTime=0;}
                }
            }
        }
        const float TopBar=104, BottomBar=144, CellWidth=132;
        float Pitch=>(height-TopBar-BottomBar)/(StarRun.Horizon+1);
        float BoardY=>TopBar+Pitch/2;
        // Give the hero a sixth lane on a crowded row. Keep card dimensions constant.
        float Lane(Fighter f,int row,bool before)
        {
            bool mine=f==run.hero;
            if((mine||f.row==row)&&((!run.InRift&&run.cards.drops.Exists(b=>b.row==row&&b.column==2))||
                run.enemies.Exists(e=>e.row==row&&e.column==2&&
                (before?run.Visible(e)||turn.fallen.Contains(e):run.Visible(e)))))
                return mine?420:60+120*(f.column>2?f.column+1:f.column);
            return mine?360:360+(f.column-2)*CellWidth;
        }
        float X(Fighter f)
        {
            float x=Lane(f,run.position,false);
            if(!Playing)return x;
            float t=Mathf.Clamp((Duration-timeInTurn)/.36f,0,1);
            return x+(Lane(f,turn.oldPosition,true)-x)*t*t*(3-2*t);
        }
        float Y(Fighter f)=>BoardY+Pitch*(StarRun.Horizon-(f==run.hero?0:f.row-run.position));
        float CardWidth=>Math.Min(116,(Pitch-13)/1.38f);
        void UnitCard(Fighter f,float x,float y,float size,bool danger,bool preview=false)
        {
            var u=f.unit;
            bool mine=!preview && f==run.hero;
            float h=size*1.38f,l=x-size/2,t=y-h/2;
            float band=h*.17f;
            Color edge=mine?Mint:f.boss||f.kind>0?Gold:Hex(0xff736c);
            if(danger){
                float pulse=5+3*(float)Math.Sin(flightSeconds*8);
                Box(l-pulse,t-pulse,size+2*pulse,h+2*pulse,Hex(0xff385c),19);
            }
            Box(l-2,t-2,size+4,h+8,Ink,15);
            Box(l,t,size,h,edge,14);
            Box(l+4,t+4,size-8,h-8,Ink,11);
            Region("Stars/CardSky",l+5,t+band,size-10,h-2*band,0,0,1,1);
            if(f.kind==1)Icon(Symbol.Star,x,y,size*.6f);
            else if(heroArt.ContainsKey(u.skin))Region(Portrait(u),x-size*.43f,y-size*.416f,size*.86f,size*.86f,.17f,.07f,.66f,.66f);
            else Image(Portrait(u),x,y-size*.435f,size*.91f,size*.87f);
            Box(l+4,t+3,size-8,band,Paper,9);
            string name=f.kind==0?u.name:f.label;
            Text(l,t+2,size,band,name,(int)Math.Min(size*.157f,(size-10)/name.Length),Ink);
            string status=f.kind==1?"点破":f.kind==2?"召唤":f.barrier>0?"盾 "+f.barrier:f.burn>0?"灼烧":f.poison>0?"中毒":f.link>0?"连线":f.mark>0?"标记":mine&&run.cards.shield>0?"盾 "+run.cards.shield:mine&&run.cards.steam>0?"蒸汽":"";
            if(status.Length>0){
                Box(x-35,t+h-band-31,70,27,Ink,9);
                Text(x-35,t+h-band-31,70,27,status,16,f.kind>0?Gold:Mint);
            }
            float stats=t+h-band-4;
            int font=Math.Max(10,(int)(size*(f.hp>999?.111f:.151f)));
            Text(l,stats,size/3,band,f.attack.ToString(),font,Gold);
            Text(l+size/3,stats,size/3,band,f.armor.ToString(),font,Mint);
            Text(l+size*.63f,stats,size*.36f,band,f.hp.ToString(),font,Pink);
            float badge=Math.Min(44,size*.3f),bx=l+5,by=t+band+4;
            Box(bx,by,badge,badge,tiers[u.quality],badge/2);
            Image("Stars/Role"+u.role,bx+badge/2,by+1,badge-2,badge-2);
            if(mine){
                float d=size*.274f;
                for(int slot=0;slot<3;slot++){
                    if(run.cards.levels[slot]==0)continue;
                    SkillIcon(run.owner.id,slot,l+size-d*.36f,by+d*(slot+.5f),d);
                }
            }
            if(!preview&&!mine&&!run.Choosing&&!Entering&&!Playing&&!run.ended&&!run.waiting&&!saveError)HitBox(l,t,size,h,()=>Strike(f));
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
            Region("CabinRim",0,0,720,TopBar,0,0,1,1);
            Button(19,22,108,55,"退出",Pink,LeaveStars,22);
            Text(130,5,460,47,s.InRift?"星界裂隙 · 精英挑战":s.Warning!=""?s.Warning:s.Supply?"补给 · "+game.rules.biomes[s.biome]:game.rules.biomes[s.biome],s.Warning!=""?21:29,Gold);
            Text(124,50,472,38,s.Supply?$"食材补给    {s.stage} / 3 关   ·   回合 {s.round}":$"第 {s.Cycle+1} 轮   /   第 {s.stage} 关   /   回合 {s.round}",20,Cream);
            int incoming=s.IncomingSkill;
            Text(574,14,142,35,s.InRift?"击破奖励":incoming>0?"技能伤害":"首领距离",17,Muted);
            Text(574,46,142,34,s.InRift?StarRun.EliteCoins+" 副本币":incoming>0?"预计 "+incoming:s.Blocked?"已到达":(s.Gate-s.position)+" 格",21,incoming>0?Pink:Mint);
            Box(30,94,660,6,Navy,3);
            Box(30,94,660f*s.position/s.Gate,6,Gold,3);
        }
        // Keep in sync with Tools/SkillArt.mjs. Each row owns three consecutive icons.
        static readonly string[] skillRows={"Yan","Bobo",null,null,null,null,"Jinjin","Taoyu",null,null,"Luma","AuntGu"};
        // Share effect atlas rows with matching elements, independently of combat logic.
        static string SkillVisual(string id)=>id=="Motuan"?"AuntGu":id=="Rongqiu"?"Bobo":id;
        void SkillIcon(string id,int slot,float x,float y,float d)
        {
            int i=slot<3?Array.IndexOf(skillRows,SkillVisual(id))*3+slot:45+slot-3;
            Region("Stars/SkillIcons",x-d/2,y-d/2,d,d,(i%8)/8f,(i/8)/8f,1f/8,1f/8);
        }
        void SkillDescription(string text,float x,float y,float width,int columns,int spacing,int fontSize)
        {
            for(int i=0;i<text.Length;y+=spacing){
                int count=Math.Min(columns,text.Length-i);
                if(i+count<text.Length&&"，。、；：".Contains(text[i+count].ToString()))count--;
                Text(x,y,width,spacing,text.Substring(i,count),fontSize,Ink,true);
                i+=count;
            }
        }
        void Spark(int row,int frame,float x,float y,float d)
        {
            Region("Stars/SkillHits",x-d/2,y-d/2,d,d,frame/8f,row/16f,1f/8,1f/16);
        }
        void SpellFlight(int row,float ax,float ay,float dx,float dy,float progress,float arc,int projectile=-1)
        {
            int count=economyMode?4:9;
            for(int k=count;k>=0;k--){
                float t=progress-.33f*k/count;
                if(t<0||t>1)continue;
                float h=(float)Math.Sin(t*Math.PI);
                float x=ax+(dx-ax)*t,y=ay+(dy-ay)*t-arc*h;
                Spark(row,0,x,y,12+58f*(count-k)/count);
                if(k==0&&projectile>=0)Spark(15,projectile,x,y,projectile==6?126:90);
            }
        }
        void BasicHit(float x,float y,float phase,int amount,bool incoming)
        {
            if(phase<.48f)return;
            float t=(phase-.48f)/.52f;
            if(t<.42f)Spark(15,7,x,y,32-50*t);
            float top=y-38-26*t;
            Text(x-52,top+2,104,32,"-"+amount,22,Ink);
            Text(x-52,top,104,32,"-"+amount,22,incoming?Pink:Cream);
        }
        void SpellHit(Fighter e,float f,float shift,int amount)
        {
            bool primary=e==turn.target;
            string id=SkillVisual(run.owner.id);
            int row=Array.IndexOf(skillRows,id);
            float x=X(e),y=Y(e)-shift+(e.boss?Pitch*.38f:0);
            if(turn.cast==null&&turn.passive==null){
                BasicHit(x,y,f,amount,false);
                return;
            }
            float start=primary?.42f:.5f;
            float u=(f-start)/(1-start);
            if(turn.cast!=null){
                float flight=f/start;
                if(id=="Jinjin"){
                    SpellFlight(row,x+86,y-265,x,y,flight,0,0);
                }else if(id=="AuntGu"){
                    SpellFlight(row,x-176,y+30,x,y,flight,98);
                }else if(id=="Yan"||id=="Bobo"){
                    SpellFlight(row,x,y+(id=="Yan"?115:-125),x,y,flight,0);
                }else if(primary){
                    int projectile=id=="Luma"?2:4;
                    SpellFlight(row,X(run.hero),Y(run.hero),x,y,flight,id=="Taoyu"?156:65,projectile);
                }else{
                    SpellFlight(row,X(turn.target),Y(turn.target)-shift,x,y,(f-.32f)*4,47);
                }
                if(u>=0){
                    float scale=1-.48f*(float)Math.Exp(-11*u)+.18f*u;
                    Spark(row,1+(int)(6.999f*u),x,y,(primary?304:208)*scale);
                    if(primary&&!economyMode){
                        for(int k=0;k<10;k++){
                            double a=k*Math.PI/5+.25;
                            float radius=(k%2==0?168:125)*(float)Math.Sqrt(u);
                            Spark(row,0,x+radius*(float)Math.Cos(a),y+radius*(float)Math.Sin(a)+42*u*u,34*(1-u));
                        }
                    }
                }
            }else if(turn.passive!=null){
                if(!primary)SpellFlight(row,X(turn.target),Y(turn.target)-shift,x,y,(f-.25f)*2.7f,38);
                if(u>=0)SkillIcon(id,turn.passive==run.Arts[1].name?1:2,x,y,61-23*u);
            }
            if(u<.1f)return;
            float w=primary?106:84,h=primary?43:34,top=y-38-53*u;
            Box(x-w/2,top,w,h,Ink,12);
            Text(x-w/2,top,w,h,"-"+amount,primary?30:23,primary?Cream:Gold);
        }
        void DrawFighter(Fighter f,float x,float y,float size)
        {
            float opacity=1;
            if(f.hp<=0){
                if(!Playing)return;
                opacity=Mathf.Clamp(1-(timeInTurn-DeathTime(f))/.32f,0,1);
                if(opacity<=0)return;
            }
#if ORBIT_DESKTOP
            cardOpacity=opacity;
#else
            ui.cardOpacity=opacity;
#endif
            UnitCard(f,x,y,f.boss?size*1.7f:size,f!=run.hero&&run.Threat(f));
#if ORBIT_DESKTOP
            cardOpacity=1;
#else
            ui.cardOpacity=1;
#endif
        }
        // Rewards are checkpointed immediately. Only the displayed balance waits for landing.
        void DungeonWallet(float foot)
        {
            const float tx=408;
            float ty=foot+28,pulse=0;
            int balance=run.cards.coins;
            if(Playing)foreach(var drop in turn.coinDrops){
                var f=drop.source;
                float x=Lane(f,turn.oldPosition,true);
                float y=Y(f)-Pitch*(run.position-turn.oldPosition)+(f.boss?Pitch*.38f:0);
                int count=Math.Min(5,drop.amount);
                float age=timeInTurn-DeathTime(f);
                for(int i=0;i<count;i++){
                    float elapsed=age-CoinDelay*i;
                    if(elapsed>=CoinFall+CoinFlight){
                        pulse=Math.Max(pulse,1-(elapsed-CoinFall-CoinFlight)/.14f);
                        continue;
                    }
                    balance-=drop.amount/count+(i<drop.amount%count?1:0);
                    if(elapsed<0)continue;
                    float spread=i-(count-1)*.5f;
                    float a=Math.Min(1,elapsed/CoinFall);
                    float b=Mathf.Clamp((elapsed-CoinFall)/CoinFlight,0,1);
                    float travel=b*b*(3-2*b);
                    float px=x+spread*24*a;
                    float py=y+Math.Min(72,foot-y-20)*a-48*4*a*(1-a);
                    px+=(tx-px)*travel;
                    py+=(ty-py)*travel-60*4*b*(1-b);
                    Icon(Symbol.Coin,px,py,(29+9*a)*(1-.38f*b));
                }
            }
            Icon(Symbol.Coin,tx,ty,36+12*pulse);
            Text(435,foot+6,265,43,"副本币 "+balance,22,Gold,true);
            if(turn!=null&&turn.coins>0&&balance==run.cards.coins&&timeInTurn<Duration+.75f)
                Text(596,foot+6,108,43,"+"+turn.coins,22,Mint);
        }
        void VisitRift()
        {
            if(Playing||Entering||saveError||!run.EnterRift())return;
            turn=null;arrival=.48f;Save();
        }
        float BookX(GroundBook b)
        {
            float offset=run.enemies.Exists(e=>run.Visible(e)&&e.row==b.row&&e.column==b.column)?49:0;
            if(b.row==run.position&&run.cards.drops.Exists(other=>other.row==b.row&&other.column==2))
                return 60+120*(b.column>2?b.column+1:b.column)+offset;
            return 360+(b.column-2)*CellWidth+offset;
        }
        float BookY(GroundBook b)=>BoardY+Pitch*(StarRun.Horizon-b.row+run.position);
        void GroundBooks(float shift)
        {
            if(run.InRift||run.ended||run.waiting)return;
            foreach(var book in run.cards.drops){
                float x=BookX(book),y=BookY(book)-shift;
                if(Playing&&turn.fallen.Exists(e=>e.row==book.row&&e.column==book.column)&&timeInTurn<AttackTime*.5f)continue;
                Box(x-42,y-47,84,104,Ink,15);
                BookIcon(x,y-10);
                Text(x-42,y+20,84,32,"经验书",19,Gold);
                if(!Playing&&!Entering&&!saveError)
                    HitBox(x-48,y-54,96,116,()=>{if(run.OpenBook(book))Save();});
            }
        }
        void BookIcon(float x,float y)
        {
            Box(x-25,y-30,50,60,Ink,7);
            Box(x-22,y-27,44,54,Gold,5);
            Box(x-16,y-24,35,44,tiers[3],4);
            Box(x-17,y+20,38,5,Cream,2);
            Icon(Symbol.Star,x+2,y-2,23);
        }
        void BattlePage()
        {
            var s=run;
            float p=Pitch;
#if ORBIT_DESKTOP
            Region("OrbitSky"+s.biome,0,-topInset,720,height+topInset,0,0,1,1);
            if(topInset>0)canvas.IntersectClip(new System.Drawing.RectangleF(0,0,720,height));
#else
            ui.Picture(Texture("OrbitSky"+s.biome),new Rect(0,0,1,1),0,-topInset,720,height+topInset,clipToSafeArea:false);
#endif
            if((resumePrompt||leavePrompt)&&!saveError){
                float top=height/2-223;
                Box(46,top,628,446,Ink,32);
                Text(60,top+34,600,55,leavePrompt?"结束本次挑战？":"继续上次挑战",34,Gold);
                Text(60,top+100,600,48,(s.Supply?"食材补给":"无限星球")+" · 第 "+s.stage+" 关 · "+s.owner.spec.name,25,Cream);
                Text(60,top+156,600,40,"生命 "+s.hero.hp+" / "+s.maxLife+"    本局强化 "+s.cards.total+" 次",21,Mint);
                Text(60,top+210,600,42,"结束将清空副本币、经验书和本局强化",20,Cream);
                Button(82,top+272,556,68,"继续挑战",Gold,()=>{resumePrompt=leavePrompt=false;});
                Button(82,top+357,556,58,"结束回店",Pink,()=>{resumePrompt=leavePrompt=false;ReturnToKitchen();});
                return;
            }
            if(s.Choosing&&!Playing&&!saveError){
                float y=(height-820)/2;
                Box(26,y,668,820,Ink,30);
                Text(50,y+26,620,56,"经验书  ·  购买一项强化",34,Gold);
                Text(50,y+83,620,44,"副本币 "+s.cards.coins+"    ·    强化持续至本局结束",21,Cream);
                for(int k=0;k<3;k++){
                    int index=k,id=s.cards.options[k];
                    float top=y+132+198*k;
                    bool afford=s.cards.coins>=s.Price(id);
                    Button(52,top,616,185,"",!afford?Muted:id<3||id==6?Gold:Mint,()=>{
                        if(s.PickCard(index))Save();
                    });
                    SkillIcon(s.owner.id,id,122,top+66,88);
                    Text(54,top+115,133,32,s.Price(id)+" 币",22,Ink);
                    Text(54,top+145,133,30,afford?"购买":"余额不足",17,Ink);
                    Text(188,top+19,457,50,s.CardTitle(id),27,Ink,true);
                    SkillDescription(s.CardEffect(id),188,top+72,457,22,32,20);
                }
                Button(135,y+739,450,60,"放弃本书 · 保留副本币",Pink,()=>{if(s.SkipBook())Save();},21);
                return;
            }
            float move=Playing&&turn.oldPosition!=s.position?Mathf.Clamp((Duration-timeInTurn)/.36f,0,1):0;
            float shift=p*move*move*(3-2*move);
            DrawRoute(shift);
            bool rift=s.InRift||Playing&&turn.target?.label==StarRun.Elite;
            if(rift)
                Box(30,TopBar,660,height-TopBar-BottomBar,Tint(.32f,.05f,.53f,.61f));
            float size=CardWidth;
            float xx=X(s.hero),yy=Y(s.hero);
            Fighter source=null,dest=null;
            float phase=0;
            int hit=0;
            if(Playing){
                if(timeInTurn<AttackTime){source=s.hero;dest=turn.target;phase=timeInTurn/AttackTime;hit=turn.hit;}
                else{
                    int i=(int)((timeInTurn-AttackTime)/.38f);
                    if(i<turn.attacks.Count){source=turn.attacks[i];dest=s.hero;phase=(timeInTurn-AttackTime)/.38f-i;hit=i<turn.incoming.Count?turn.incoming[i]:source.Damage(dest);}
                }
            }
            bool melee=dest!=null&&source.unit.role==0;
            float rush=melee?(float)Math.Sin(Math.PI*phase):0;
            float recoil=melee&&phase>.47f&&phase<.77f?12*(float)Math.Sin(Math.PI*(phase-.47f)/.3f):0;
            foreach(var f in s.enemies){
                if((f.label==StarRun.Elite)!=rift)continue;
                bool dying=Playing&&turn.fallen.Contains(f);
                if(!dying&&!s.Visible(f)&&!(Playing&&f.hp>0&&f.row==turn.oldPosition))continue;
                float cy=Y(f)-shift+(f.boss?p*.38f-shift*.7f:0);
                if(Entering)cy-=p*(arrival/.48f)*(arrival/.48f);
                if(cy<-p||cy>height+p)continue;
                if(f.boss&&!dying){Box(48,cy-26,180,52,Ink,23);Text(48,cy-25,180,50,"技能 × "+s.BossSkills,24,Gold);}
                if(melee&&source==f)continue;
                if(dest==f)cy-=recoil;
                if(Playing&&timeInTurn<AttackTime*.69f&&timeInTurn>AttackTime*.44f&&turn.impacts.Contains(f)&&turn.cast!=null)
                    cy-=18*Math.Max(0,(float)Math.Sin((timeInTurn/AttackTime-.44f)*4*Math.PI));
                DrawFighter(f,X(f),cy,size);
            }
            if(melee&&source==s.hero){
                xx+=(X(dest)-xx)*rush;
                yy+=(Y(dest)-shift+(dest.boss?p*.38f:0)-yy)*rush;
            }
            DrawFighter(s.hero,xx,yy+(dest==s.hero?recoil:0),size);
            if(melee&&dest==s.hero){
                float ax=X(source),ay=Y(source)-shift+(source.boss?p*.38f:0);
                DrawFighter(source,ax+(xx-ax)*rush,ay+(yy-ay)*rush,size);
            }
            if(source==s.hero&&turn.cast!=null){
                float intensity=Math.Min(1,Math.Min(phase*6,(1-phase)*3));
                Box(0,TopBar,720,height-TopBar-BottomBar,Tint(.035f,.025f,.14f,.39f*intensity));
                if(phase<.37f){
                    int row=Array.IndexOf(skillRows,SkillVisual(s.owner.id));
                    float charge=phase/.37f;
                    for(int k=0;k<6;k++){
                        double a=k*Math.PI/3+charge*1.8;
                        float r=108-78*charge;
                        Spark(row,0,xx+r*(float)Math.Cos(a),yy+r*(float)Math.Sin(a),16+31*charge);
                    }
                }
            }
            if(dest!=null){
                float t=source.unit.role==0?(float)Math.Sin(Math.PI*phase):Math.Min(1,phase*1.8f);
                float x=X(source)+(X(dest)-X(source))*t;
                float from=Y(source)-(source==s.hero?0:shift)+(source.boss?p*.38f:0);
                float to=Y(dest)-(dest==s.hero?0:shift)+(dest.boss?p*.38f:0);
                float y=from+(to-from)*t;
                if(source.unit.role!=0&&(source!=s.hero||turn.cast==null)&&phase<.54f)Image("Stars/Shot"+source.unit.role,x,y-16,32,32);
                if(source!=s.hero)BasicHit(X(dest),to,phase,hit,true);
            }
            if(Playing&&timeInTurn<AttackTime){
                float f=timeInTurn/AttackTime;
                if(s.cards.shield>0){
                    Color border=Mint;
                    for(int i=0;i<14;i++){
                        double angle=i*Math.PI/7+f;
                        Box(xx+(float)Math.Cos(angle)*69,yy+(float)Math.Sin(angle)*81,6,6,border,3);
                    }
                }
                for(int i=0;i<turn.impacts.Count;i++){
                    var e=turn.impacts[i];
                    if(e!=turn.target)SpellHit(e,f,shift,turn.damage[i]);
                }
                SpellHit(turn.target,f,shift,turn.hit);
                if(turn.collision>0&&f>.5f)Text(xx-64,yy+10,128,50,"-"+turn.collision,30,Pink);
            }
            // Keep the entrance anchored to its tile during strikes and scrolling.
            bool passingRift=Playing&&s.cards.rift>0&&turn.oldPosition==s.cards.rift+3;
            if(s.RiftNearby||passingRift){
                int row=s.cards.rift+StarRun.Horizon;
                int col=0;
                while(col<5&&(s.enemies.Exists(e=>e.row==row&&e.column==col)||s.cards.drops.Exists(b=>b.row==row&&b.column==col)))col++;
                if(col<5){
                    float x=360+(col-2)*CellWidth,y=BoardY+p*(s.position-s.cards.rift)-shift;
                    if(passingRift)x-=(x+60)*(1-shift/p);
                    Box(x-58,y-61,116,122,tiers[3],32);
                    Box(x-54,y-57,108,114,Ink,30);
                    Text(x-54,y-46,108,44,"裂隙",25,tiers[3]);
                    Text(x-54,y,108,40,"挑战 +"+StarRun.EliteCoins,19,Gold);
                    if(!Playing&&!Entering&&!saveError)HitBox(x-58,y-61,116,122,VisitRift);
                }
            }
            GroundBooks(shift);
            RouteHeader();
            float foot=height-BottomBar;
            Box(0,foot,720,144,Ink);
            Box(0,foot,720,4,Gold);
            Text(26,foot+5,326,43,s.owner.spec.name+"  Lv."+s.owner.level+"   "+s.hero.hp+" / "+s.maxLife,22,Cream,true);
            Box(26,foot+55,305,14,Navy,7);
            Box(26,foot+55,305f*s.hero.hp/s.maxLife,14,Mint,7);
            Text(25,foot+82,98,37,"攻击 "+s.hero.attack,18,Gold,true);
            Text(132,foot+82,98,37,"防御 "+s.hero.armor,18,Mint,true);
            Text(235,foot+82,112,37,"生命 "+s.hero.hp,18,Pink,true);
            if(Playing&&s.RiftNearby&&!saveError){
                Text(340,foot+58,190,55,turn.books>0?"掉落经验书":"交战中",19,Cream);
                Button(530,foot+54,176,70,"进入裂隙 +"+StarRun.EliteCoins,tiers[3],VisitRift,20);
            }else if(!Playing&&!Entering&&!s.ended&&!s.waiting&&!saveError){
                Text(340,foot+58,190,55,s.NearbyBook!=null?"点击地上经验书":"强化仅本局有效",18,s.NearbyBook!=null?Gold:Muted);
                if(s.RiftNearby&&s.NearbyBook!=null&&!s.enemies.Any(s.Visible))
                    Button(530,foot+54,176,70,"向前一步",Mint,()=>Strike(null),21);
                else if(s.RiftNearby)
                    Button(530,foot+54,176,70,"进入裂隙 +"+StarRun.EliteCoins,tiers[3],VisitRift,20);
                else if(!s.enemies.Any(s.Visible))
                    Button(530,foot+54,176,70,"向前一步",Mint,()=>Strike(null),21);
                else Text(522,foot+55,190,70,s.InRift?"击败精英返回":s.Blocked?"点亮标反制":"点击敌人攻击",20,Cream);
            }else if(Playing&&(turn.cast!=null||turn.passive!=null)){
                int slot=turn.cast!=null?0:turn.passive==s.Arts[1].name?1:2;
                SkillIcon(s.owner.id,slot,414,foot+65,59);
                Text(455,foot+39,245,56,s.Arts[slot].name,24,Gold,true);
            }else Text(340,foot+55,365,56,Entering?"敌人接近":Playing&&turn.books>0?"掉落经验书 ×"+turn.books:"交战中",23,Cream);
            DungeonWallet(foot);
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
            Text(50,y+30,620,65,run.Supply&&run.ended&&run.hero.hp>0?"补给已入库":run.ended?(run.hero.hp==0?"挑战结束":"已返回星港"):"首领击破",38,Gold);
            Text(50,y+107,620,45,run.Supply?"食材补给   ·   "+run.stage+" / 3 关":$"击败 {run.cleared} 位首领   ·   个人经验 +{run.earned}",24,Cream);
            bool won=turn!=null&&turn.victory;
            if(won){
                Text(55,y+156,610,44,run.Level.boss==null?"":game.rules.Unit(run.Level.boss).name+(turn.newBoss?" 首胜":" 已击败")+"   生命 +"+turn.healed+"   副本币 +"+StarRun.BossCoins,22,Mint);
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
                    if(item.first||item.unlocked)for(int i=0;i<(economyMode?6:18);i++){
                        double a=i*Math.PI/(economyMode?3:9)+showTime*.45;
                        float r=128+36*(i%3)*pop;
                        Icon(Symbol.Star,360+r*(float)Math.Cos(a),y+350+r*.65f*(float)Math.Sin(a),20+i%4*6);
                    }
                    Box(360-width/2,y+350-side/2,width,side,color,Math.Min(width/2,32));
                    Box(367-width/2,y+357-side/2,width-14,side-14,Paper,Math.Min((width-14)/2,26));
                    if(pop<.5f)Icon(Symbol.Star,360,y+350,width*.65f);
                    else if(width>24)Image(Array.Find(game.foods,f=>f.id==item.id).icon,360,y+350-side/2,width-20,side);
                    if(item.unlocked && !turn.newBoss){
                        var recipe=Array.Find(game.dishes,d=>Array.Exists(d.ingredients,a=>a.ingredientId==item.id));
                        if(recipe!=null)Text(66,y+590,588,36,"可用于 "+recipe.label,19,Mint);
                    }
                    string kind=item.unlocked&&item.stock?"首胜解锁":item.unlocked?"食材已解锁":item.first?"新卡 · 未解锁":item.stock?"已入库":"食材卡";
                    Text(60,y+480,600,53,kind+"  "+item.label+(item.stock?" ×"+item.amount:"  "+item.total+"/"+item.need),26,color);
                    Text(60,y+540,600,46,$"{game.rules.qualityNames[item.rarity]}  ·  掉落 {notice+1} / {turn.loot.Count}",22,Cream);
                    if(notice>0)Button(110,y+538,70,46,"‹",Mint,()=>{notice--;manualNotice=true;showTime=0;});
                    if(notice+1<turn.loot.Count)Button(540,y+538,70,46,"›",Mint,()=>{notice++;manualNotice=true;showTime=0;});
                }else Text(60,y+310,600,70,run.Supply?"通过第三关后统一发放配料":"本次未掉落食材",27,Muted);
            }else Icon(Symbol.Rocket,360,y+360,220);
            if(won && turn.newBoss){
                var dish=Array.Find(game.dishes,d=>d.firstBoss==run.Level.boss);
                if(dish!=null)Text(50,y+584,620,40,"限定资格 · "+dish.label+(game.trialPending?"  +  披萨试做":""),20,Gold);
            }
            if(!run.ended)Button(310,y+631,338,72,"前往第 "+(run.stage+1)+" 关",Gold,()=>{
                run.Continue();turn=null;arrival=.48f;Save();
            },25);
            Button(72,y+631,run.ended?576:218,72,run.ended?"返回餐厅":"结束回店",Mint,ReturnToKitchen,24);
            Text(53,y+717,614,32,"收益已保存  ·  回店后下次从第 1 关开始",17,Mint);
        }
    }
}

