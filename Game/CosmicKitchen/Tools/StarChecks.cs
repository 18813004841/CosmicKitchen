using System;
using System.Linq;
using System.Collections.Generic;
using CosmicKitchen;
partial class DinerCheck
{
    // One row per attempted gate. End the observation after the second loop reset.
    static void MeasureCampaign(string path)
    {
        var source=StarGame();
        using(var csv=new System.IO.StreamWriter(path,false,new System.Text.UTF8Encoding(true))){
            csv.WriteLine("hero,job,rank,level,policy,seed,stage,win,evolutionStage,turns,choices,estimatedSeconds,boss,warning1,warning2,warning3,collisionDamage,bossDamage,otherAttacks");
            foreach(var u in source.rules.units.Where(x=>!x.monster))
            for(int rank=0;rank<=2;rank++)
            foreach(string policy in new[]{"skill","stats","mixed"})
            for(int seed=1234;seed<1244;seed++){
                var d=new Diner();
                d.Bind(source.dishes,source.foods);
                var member=new Employee{id=u.id,level=Math.Max(1,10*rank),rank=rank};
                d.roster.Add(member);
                d.Configure(source.rules);
                var run=new StarRun(d,member,new Random(seed));
                var priority=policy=="skill"?new[]{0,1,2,6,4,5,3}:new[]{4,3,5,0,1,2,6};
                var mixed=new[]{0,4,5,3,6,1,2};
                int evo=0;
                while(!run.ended && run.cleared<21){
                    if(run.waiting)run.Continue();
                    int turns=0,picks=0,collision=0,boss=0,other=0;
                    var alerts=new int[3];
                    double seconds=0;
                    while(!run.ended&&!run.waiting){
                        if(run.OpenBook()||run.Choosing){
                            int pick=(policy=="mixed"&&evo==0?mixed:priority).Where(id=>run.cards.options.Contains(id)&&run.Price(id)<=run.cards.coins).DefaultIfEmpty(-1).First();
                            Check(pick<0?run.SkipBook():run.PickCard(Array.IndexOf(run.cards.options,pick)),"measurement draft");
                            if(evo==0&&run.cards.levels.Take(3).Any(l=>l>=5))evo=run.stage;
                            picks++;seconds+=2;
                            continue;
                        }
                        var aim=run.enemies.Where(run.Visible).OrderByDescending(e=>e.kind>0)
                            .ThenByDescending(run.Threat).ThenBy(e=>e.hp).FirstOrDefault();
                        int before=run.cards.sequence;
                        var t=run.Act(aim);
                        Check(t!=null&&++turns<500,"measurement stalled");
                        if(run.cards.sequence>before&&run.cards.timer>0)alerts[run.cards.move]++;
                        seconds+=(t.target==null?0:.46)+t.attacks.Count*.38+.36;
                        collision+=t.collision;
                        for(int i=0;i<t.attacks.Count;i++){
                            if(t.attacks[i].boss)boss+=t.incoming[i];
                            else other+=t.incoming[i];
                        }
                    }
                    csv.WriteLine(string.Join(",",u.id,d.rules.jobs[u.role].name,rank,member.level,
                        policy,seed,run.stage,run.waiting?1:0,evo,turns,picks,
                        seconds.ToString("F2",System.Globalization.CultureInfo.InvariantCulture),
                        run.Level.boss,alerts[0],alerts[1],alerts[2],collision,boss,other));
                }
            }
        }
    }
    sealed class FixedRoll : Random {
        readonly Queue<int> numbers;
        public FixedRoll(params int[] values){numbers=new Queue<int>(values);}
        public override int Next(int max){return numbers.Count==0?0:numbers.Dequeue()%max;}
    }
    static Diner StarGame()
    {
        var d=New(0);d.Configure(Data<Expedition>("Expedition"));return d;
    }
    static void NewServerChecks()
    {
        foreach(string id in new[]{"Motuan","Rongqiu","Taoyu"}){
            var game=StarGame();
            game.coins=100000;game.level=5;
            int tier=id=="Rongqiu"?1:0;
            int role=id=="Motuan"?2:id=="Rongqiu"?0:1;
            var eligible=game.rules.units.Where(u=>!u.monster&&!u.boss&&u.quality==tier).ToArray();
            int pick=Array.FindIndex(eligible,u=>u.id==id);
            Check(pick>=0,"missing new server "+id);
            int roll=tier==0?0:game.rules.weights[0];
            var h=game.Draw(new FixedRoll(roll,pick));
            Check(h.id==id && h.spec.role==role && !h.chef && h.Wage==40 && h.spec.card=="Stars/Recruit"+id,"recruit "+id);
            game.Draw(new FixedRoll(80,0));
            Check(game.Draw(new FixedRoll(roll,pick))==h && h.points==game.rules.points[tier],"duplicate "+id);
            h.experience=10000;
            while(h.level<10)Check(game.Train(h),"level "+id);
            Check(game.Train(h)&&h.rank==1,"rank "+id);
            Check(game.Assign(h,true,1)&&game.CookSkin(0)==h.skin&&h.Wage==60,"kitchen "+id);
            Check(game.Assign(h,false,2)&&game.staff[0].skin==h.skin&&h.Wage==40,"service "+id);
            var mission=new StarRun(game,h,new Random(99));
            game.challenge=mission.Capture(null,0,0,0);
            var copy=json.Deserialize<Diner>(json.Serialize(game));
            copy.Bind(game.dishes,game.foods);copy.Configure(game.rules);
            var loaded=StarRun.Restore(copy);
            Check(loaded!=null && loaded.owner.id==id && loaded.owner.rank==1 &&
                loaded.owner.spec.card==h.spec.card && copy.staff[0].skin==h.skin,"restore "+id);
            Console.WriteLine("PASS recruit / duplicate / rank / jobs / checkpoint "+id);
        }
    }
    static void DungeonChecks()
    {
        NewServerChecks();
        var legacy=StarGame();
        legacy.level=10;
        var keeper=legacy.Draw(new Random(2));
        legacy.roster.Add(new Employee{id="Meteor",chef=true,slot=0});
        legacy.chefs=1;
        legacy.roster.Add(new Employee{id="Spore",slot=0});
        legacy.staff.Add(new Server{skin=6});
        Check(legacy.Assign(keeper,false,1),"legacy job");
        legacy.victories.Add("Meteor");
        legacy.challenge=new StarRun(legacy,keeper,new Random(42)).Capture(null,0,0,0);
        legacy.challenge.enemies.Single(e=>e.boss).unitId="Meteor";
        legacy.Configure(legacy.rules);
        Check(legacy.roster.Single()==keeper && legacy.chefs==0 && keeper.slot==0 && legacy.staff.Count==1 &&
            legacy.victories.Single()==legacy.rules.stages[0].boss && StarRun.Restore(legacy)?.owner==keeper,"retired hero migration");
        legacy.challenge.hero.unitId="Spore";
        legacy.Configure(legacy.rules);
        Check(legacy.challenge==null,"retired hero checkpoint");
        var game=StarGame();
        var crew=game.rules.units.Where(u=>!u.monster).ToArray();
        Check(crew.Length==8 && Art.Heroes.Count==crew.Length && Art.Bosses.Count==10,"catalog coverage");
        foreach(var id in new[]{"AuntGu","Bobo","Jinjin","Yan","Luma"}){
            var card=game.rules.Unit(id).card;
            Check(card=="Stars/Recruit"+id && System.IO.File.Exists("Assets/Art/Resources/"+card+".png"),"illustrated card "+id);
        }
        foreach(var unit in crew){
            var player=new Employee{id=unit.id,level=20};
            game.roster.Add(player);game.Configure(game.rules);
            var arts=Art.Heroes[unit.id];
            Check(arts.Length==3&&arts.All(k=>k.name.Length>0&&k.evolution.Length>0),"three skills "+unit.id);
            for(int r=0;r<=2;r++){
                player.rank=r;
                var test=new StarRun(game,player,new Random(10+r));
                while(!test.Choosing)test.SimulateAction();
                var options=test.cards.options;
                Check(options.Contains(0)&&options.Distinct().Count()==3&&options.All(i=>i==0||i<=r||i>=3),"rank pool");
                Check(!test.PickCard(Array.IndexOf(options,0))&&test.Choosing,"early skill unaffordable");
                test.cards.coins=1000;
                test.PickCard(Array.IndexOf(options,0));
                for(int j=0;j<=r;j++){
                    test.cards.levels[j]=4;
                    test.cards.options=new[]{j,3,5};
                    Check(test.PickCard(0)&&test.cards.levels[j]==5&&test.cards.Power(j)>1,"evolution");
                    var value=test.cards.Power(j);
                    test.cards.options=new[]{j,3,5};
                    Check(test.PickCard(0)&&test.cards.Power(j)>value,"continued growth");
                }
                while(!test.ended&&!test.waiting)test.SimulateAction();
                Check(test.waiting,"evolved first boss "+unit.id);
            }
        }
        foreach(var player in game.roster){
            var trial=new StarRun(game,player,new FixedRoll());
            trial.cards.levels=new[]{5,5,5,0,0,0,0};
            trial.cards.windows=new int[0];
            var group=trial.enemies.Take(3).ToArray();
            for(int i=0;i<3;i++){
                group[i].hp=10000;group[i].row=4;group[i].column=i;
            }
            trial.position=3;
            for(int i=0;i<4;i++){
                trial.position=3;trial.hero.hp=trial.maxLife;
                var hit=trial.Act(group[1]);
                Check(hit.cast==trial.Arts[0].name&&hit.hit>0,"forced proc "+player.id);
                if(i==0&&player.id=="AuntGu")Check(group.All(e=>e.weak>=1),"steam weakens whole row");
            }
        }
        var d=StarGame();
        var h=d.Draw(new Random(2));
        // The proc roll must not multiply when an arrow storm hits multiple units.
        var aimTest=StarGame();
        var archer=new StarRun(aimTest,aimTest.Draw(new Random(2)),new FixedRoll());
        archer.cards.levels=new[]{5,1,0,0,0,0,0};
        var primary=archer.enemies.First();
        var neighbor=archer.enemies[1];
        neighbor.row=primary.row;
        primary.hp=neighbor.hp=1000;
        var arrow=archer.Act(primary);
        Check(arrow.cast=="万箭齐发"&&arrow.passive=="闪电箭"&&arrow.collision==0&&
            arrow.impacts.Count>=2&&1000-neighbor.hp==(int)Math.Round(archer.hero.attack*.73*1.72)+(int)Math.Round(archer.hero.attack*.7),"single chain proc");
        foreach(var role in crew.Where(u=>!u.boss)){
            foreach(bool prioritizeSkill in new[]{true,false})
            foreach(int lv in new[]{1,5,10}){
                int wins=0;
                for(int seed=0;seed<40;seed++){
                    var ch=new Employee{id=role.id,level=lv,spec=role,rules=d.rules};
                    d.roster.Add(ch);
                    var attempt=new StarRun(d,ch,new Random(1234+seed),StarRun.Recommend(d));
                    while(!attempt.ended){
                        if(attempt.waiting)attempt.Continue();
                        else if(attempt.OpenBook()||attempt.Choosing){
                            var priorities=prioritizeSkill?new[]{0,6,4,5,3}:new[]{4,3,5,0,6};
                            int chosen=priorities.Where(option=>attempt.cards.options.Contains(option)&&attempt.cards.coins>=attempt.Price(option)).DefaultIfEmpty(-1).First();
                            if(chosen<0)attempt.SkipBook();else attempt.PickCard(Array.IndexOf(attempt.cards.options,chosen));
                        }
                        else {
                            var aim=attempt.enemies.Where(attempt.Visible).OrderByDescending(e=>e.kind>0)
                                .ThenByDescending(e=>attempt.Threat(e)).ThenBy(e=>e.hp).FirstOrDefault();
                            Check(attempt.Act(aim)!=null&&attempt.round<600,"supply progress");
                        }
                    }
                    if(attempt.hero.hp>0)wins++;
                    d.roster.Remove(ch);
                }
                Console.WriteLine("SUPPLY "+(prioritizeSkill?"skill ":"stats ")+role.id+" Lv"+lv+" wins "+wins+"/40");
            }
        }
        var steamRun=new StarRun(game,game.roster.First(hh=>hh.id=="AuntGu"),new FixedRoll());
        steamRun.cards.levels[0]=1;
        var weakTarget=steamRun.enemies.First();
        weakTarget.hp=1;
        steamRun.Act(weakTarget);
        Check(steamRun.cards.steam>0,"steam survives the killing blow");
        var dish=StarRun.Recommend(d);
        Check(dish.id=="salad","starter supply");
        int[] before=(int[])d.stock.Clone();
        var supply=new StarRun(d,h,new Random(5),dish);
        supply.hero.attack=500;supply.hero.armor=500;
        for(int stage=1;stage<=3;stage++){
            while(!supply.waiting&&!supply.ended)supply.SimulateAction();
            Check(supply.cards.picks>=2&&supply.cards.picks<=3,"supply picks");
            if(stage<3){Check(before.SequenceEqual(d.stock),"no premature payout");supply.Continue();}
        }
        Check(supply.ended&&supply.Act(null)==null&&d.bestStage==0&&d.victories.Count==0&&h.experience==0&&!d.trialPending,"supply isolation");
        foreach(var p in dish.ingredients)Check(d.stock[p.index]==before[p.index]+3*p.quantity,"one payout");
        var tour=new StarRun(d,h,new Random(13));
        tour.hero.attack=10000;tour.hero.armor=10000;
        int[] hp={158,119,237,178};
        for(int i=1;i<=31;i++){
            var boss=tour.enemies.Last();
            if(i==10||i==11||i==20||i==21)Check(boss.hp==hp[Array.IndexOf(new[]{10,11,20,21},i)],"boss health");
            int n=(i-1)%10;
            Check(tour.BossSkills==Math.Min(3,(i-1)/10+(n<3?1:n<7?2:3)),"boss skills");
            while(!tour.Blocked||tour.Choosing){
                tour.hero.hp=tour.maxLife;tour.SimulateAction();
            }
            Check(tour.Warning!=""&&tour.enemies.Any(f=>f.kind!=0&&tour.Visible(f)),"boss warning "+i);
            d.challenge=tour.Capture(null,100,2,0);
            var copy=json.Deserialize<Diner>(json.Serialize(d));copy.Bind(d.dishes,d.foods);copy.Configure(d.rules);
            var restored=StarRun.Restore(copy);
            Check(restored.Warning==tour.Warning&&restored.cards.timer>0&&restored.IncomingSkill==tour.IncomingSkill,"telegraph restored");
            if(i==1){
                Check(restored.IncomingSkill==2,"falling rock estimate");
                var rock=restored.enemies.Single(e=>e.kind==1);
                int earned=restored.earned;
                var counter=restored.Act(rock);
                Check(rock.hp==0&&restored.earned==earned&&restored.IncomingSkill==0&&!counter.attacks.Any(f=>f.boss),"break charge");
            }
            // Probe the actual charge sequence before testing a fast kill.
            var simulatedBoss=restored.enemies.Single(e=>e.boss);
            restored.hero.attack=1;restored.hero.armor=10000;
            Array.Clear(restored.cards.levels,0,7);
            simulatedBoss.hp=Math.Min(100,simulatedBoss.hp);
            var seenMoves=new HashSet<int>();
            for(int turnIndex=0;turnIndex<20&&simulatedBoss.hp>0;turnIndex++){
                if(restored.cards.timer>0)seenMoves.Add(restored.cards.move);
                if(restored.Choosing)restored.SimulateAction();else restored.Act(simulatedBoss);
                Check(restored.enemies.Count(e=>e.kind!=0&&e.hp>0)<=2,"summon cap");
            }
            if(i>=21)Check(seenMoves.Count==3,"late boss sequence "+i+" "+string.Join(",",seenMoves));
            tour.Act(boss);
            Check(tour.waiting,"boss clear "+i);
            tour.Continue();
        }
        Console.WriteLine("PASS dungeon catalog, ranks, evolutions, supply, 31 gates and restored warnings");
    }
    static void BossMaterialChecks()
    {
        var d=StarGame();
        var hero=d.Draw(new Random(2));
        var run=new StarRun(d,hero,new Random(35));
        run.hero.attack=run.hero.armor=10000;
        for(int i=0;i<20;i++){
            int n=Array.FindIndex(d.foods,f=>f.id==run.Level.unlockFood);
            bool[] before=(bool[])d.discovered.Clone();
            Check(before[n]==(i>=10),"no other boss unlocked the material");
            run.position=run.Gate;
            var result=run.Act(run.enemies.Single(e=>e.boss));
            Check(result.victory&&d.discovered[n]&&result.loot.All(l=>l.stock),"real inventory rewards");
            if(i<10)Check(result.loot.First().id==d.foods[n].id&&result.loot.First().unlocked,"guaranteed unlock");
            else Check(result.loot.All(l=>!l.unlocked),"no repeated first win");
            Check(result.loot.All(l=>l.id==d.foods[n].id||before[Array.FindIndex(d.foods,f=>f.id==l.id)]),"only known stock");
            run.Continue();
        }
        foreach(var food in d.foods)d.DiscoverIngredient(food.id);
        double previous=-1;
        for(int i=0;i<10;i++){
            run.stage=i+1;
            var weights=run.Level.materialWeights;
            double mean=weights.Select((w,j)=>w*j).Sum()/100d;
            Check(mean>previous,"increasing material rarity");
            previous=mean;
            int sum=0;
            for(int j=0;j<1000;j++){
                var loot=run.Drop();
                Check(weights[loot.rarity]>0&&loot.stock,"available rarity");
                sum+=loot.rarity;
            }
            Check(Math.Abs(sum/1000d-mean)<.12,"rarity distribution");
            Console.WriteLine("Boss "+(i+1)+" mean rarity "+sum/1000d);
        }
    }
    static void RiftChecks()
    {
        var game=StarGame();
        var owner=game.Draw(new Random(2));
        var run=new StarRun(game,owner,new Random(90));
        int wallet=game.coins;
        Check(run.Gate*2==run.Level.gate*3&&!run.EnterRift(),"route length and early entry");
        run.position=run.cards.rift+4;
        Check(!run.EnterRift(),"walk past rift");
        int road=run.position=run.cards.rift;
        Check(run.EnterRift()&&!run.EnterRift(),"optional rift");
        game.challenge=run.Capture(null,0,0,0);
        var copy=json.Deserialize<Diner>(json.Serialize(game));
        copy.Bind(game.dishes,game.foods);copy.Configure(game.rules);
        run=StarRun.Restore(copy);
        var elite=run.enemies.Single(run.Visible);
        var mob=run.enemies.First(e=>e!=elite&&e.unit==elite.unit);
        Check(run.InRift&&elite.hp>mob.hp&&elite.attack>mob.attack&&elite.armor>mob.armor,"stronger elite");
        run.hero.attack=999;
        var turn=run.Act(elite);
        Check(turn.coinDrops.Single().source==elite&&turn.coinDrops.Single().amount==14&&turn.coins==14&&run.cards.coins==14&&!run.InRift&&!run.EnterRift()&&run.position==road&&copy.coins==wallet,"return and isolated coins");
        run.cards.drops.Clear();
        var left=new GroundBook{row=road,column=0};
        var right=new GroundBook{row=road,column=4};
        run.cards.drops.AddRange(new[]{left,right});
        Check(run.OpenBook(right)&&!run.OpenBook(right)&&run.SkipBook()&&run.NearbyBook==left&&run.cards.coins==14,"specific book and skip");
        Check(run.OpenBook()&&run.PickCard(Array.FindIndex(run.cards.options,id=>id>=3&&id<=5))&&run.cards.coins==6&&!run.PickCard(0),"single basic purchase");
        run.position=run.Gate;
        var boss=run.enemies.Single(e=>e.boss);
        var victory=run.Act(boss);
        Check(victory.coinDrops.Single().source==boss&&victory.coins==18&&run.cards.coins==24,"guaranteed boss currency");
        run.Continue();
        Check(run.cards.coins==24&&run.Gate*2==run.Level.gate*3,"carry within run");
        Check(new StarRun(game,owner,new Random(2)).cards.coins==0,"fresh wallet");
        Console.WriteLine("PASS rift, books, wallet and skip");
    }
    static void StarChecks()
    {
        DungeonChecks();
        RiftChecks();
        var d=StarGame();
        Check(d.rules.stages.Select(x=>d.rules.Unit(x.boss).quality).SequenceEqual(new[]{1,1,2,2,2,2,3,3,3,4}),"boss qualities");
        var h=d.Draw(new Random(2));
        var run=new StarRun(d,h,new Random(13));
        while(run.NearbyBook==null&&!run.ended&&!run.waiting)run.SimulateAction();
        var ground=run.NearbyBook;
        Check(run.enemies.Any(e=>e.hp==0&&e.row==ground.row&&e.column==ground.column),"book at kill site");
        d.challenge=run.Capture(null,45,0,0);
        var saved=json.Deserialize<Diner>(json.Serialize(d));saved.Bind(d.dishes,d.foods);saved.Configure(d.rules);
        var loaded=StarRun.Restore(saved);
        Check(loaded.NearbyBook.row==ground.row&&loaded.NearbyBook.column==ground.column,"ground book restored");
        loaded.position=ground.row+1;
        Check(!loaded.OpenBook(loaded.cards.drops[0]),"cannot use a passed book");
        Check(!run.Choosing&&run.OpenBook()&&run.Choosing&&run.Act(run.enemies.Find(run.Visible))==null,"freeze during draft");
        run.cards.coins=50;
        d.challenge=run.Capture(null,45,0,0);
        var copy=json.Deserialize<Diner>(json.Serialize(d));
        copy.Bind(d.dishes,d.foods);copy.Configure(d.rules);
        var resumed=StarRun.Restore(copy);
        Check(resumed.Choosing&&resumed.cards.options.SequenceEqual(run.cards.options),"same card choices");
        resumed.SimulateAction();
        copy.challenge=resumed.Capture(null,45,0,0);
        var picked=json.Deserialize<Diner>(json.Serialize(copy));
        picked.Bind(copy.dishes,copy.foods);picked.Configure(copy.rules);
        resumed=StarRun.Restore(picked);
        Check(!resumed.Choosing&&resumed.cards.coins==22&&resumed.Price(0)==31&&resumed.cards.total==1&&resumed.cards.levels[0]==1,"choice committed");
        copy=picked;
        while(!run.ended&&!run.waiting)run.SimulateAction();
        while(!resumed.ended&&!resumed.waiting)resumed.SimulateAction();
        Check(resumed.hero.hp==run.hero.hp&&resumed.cards.levels.SequenceEqual(run.cards.levels)&&
            resumed.earned==run.earned&&copy.victories.SequenceEqual(d.victories),"resumed combat");
        copy.challenge=resumed.Capture(new Turn{victory=true},45,0,0);
        var rewardSave=json.Deserialize<Diner>(json.Serialize(copy));
        rewardSave.Bind(copy.dishes,copy.foods);rewardSave.Configure(copy.rules);
        var savedWin=StarRun.Restore(rewardSave);
        Check(savedWin.waiting&&savedWin.Act(null)==null&&rewardSave.victories.Count==1&&rewardSave.stock.SequenceEqual(copy.stock),"paid checkpoint");
        rewardSave.challenge.cards.move=10;
        Check(StarRun.Restore(rewardSave)==null&&rewardSave.victories.Count==1,"invalid challenge preserves restaurant");
        Check(run.cards.picks>=2&&run.cards.picks<=3&&run.cards.levels[0]>0,"guaranteed main and draft count");
        Check(run.waiting && d.victories.Count==1,"first fight");
        Console.WriteLine("STAR CHECK "+h.id+" "+h.experience+" "+run.hero.hp);
        d=StarGame();
        d.coins=0;
        Check(d.Draw()==null && d.roster.Count==0,"no forced draw");
        d.coins=100;
        h=d.Draw(new FixedRoll(80,1));
        Check(h.id=="Yan" && d.coins==20,"quality roll");
        d.coins=100000;
        Check(d.Draw(new FixedRoll(80,1))!=h && d.roster.Count==2,"protected second recruit");
        Check(d.Draw(new FixedRoll(80,1))==h && h.points==20 && d.roster.Count==2,"duplicate");
        Check(d.Assign(h,true,1)&& !d.Assign(h,false,1)&&h.slot==0&&d.chefs==1,"failed switch");
        d.level=5;
        Check(d.Assign(h,false,2)&&d.chefs==0&&d.staff.Count==1,"shift");
        Check(d.Assign(h,true,3)&&d.staff.Count==0,"return");
        h.experience=5000;
        float speed=h.Rate(true);
        while(h.level<10)Check(d.Train(h),"level");
        int exp=h.experience;
        Check(h.Rate(true)>speed&&h.Locked,"speed");
        speed=h.Rate(true);
        h.points=9;
        Check(!d.Train(h)&&h.experience==exp&&h.points==9,"rank blocked");
        run=new StarRun(d,h,new Random(1));
        var kill=run.Act(run.enemies[0]);
        Check(kill.collision>0&&h.experience>exp&&h.level==10,"locked xp");
        h.points=50;exp=h.experience;
        Check(d.Train(h)&&h.points==40&&h.experience==exp&&h.Rate(true)>speed&&d.Train(h)&&h.level==11,"rank and level");
        var mage=d.Draw(new FixedRoll(80,0));
        var shooter=d.Draw(new FixedRoll(50,0));
        foreach(var person in new[]{mage,shooter,h}){
            var r=new StarRun(d,person,new Random(4));
            Check(r.enemies.Where(r.Visible).All(f=>f.row==StarRun.Horizon&&r.Threat(f)==(f.unit.role==0)), "top-only opening");
            r.position=r.enemies.First(f=>f.row>StarRun.Horizon).row-StarRun.Horizon;
            var far=r.enemies.First(f=>f.row==r.position+StarRun.Horizon);
            Check(r.Visible(far)&&far.row-r.position==StarRun.Horizon,"far");
            var t=r.Act(far);
            Check((t.collision>0)==(person==h)&&t.attacks.Contains(r.enemies[0]),"collision and independent attacks");
            foreach(var u in d.rules.units.Where(a=>a.monster)){
                var e=new Fighter{unit=u,hp=1,column=0,row=r.position+d.rules.jobs[u.role].reach};
                Check(r.Threat(e),"in range");e.row++;Check(r.Threat(e)==(u.role==0),"melee ignores reach");
                e.row=r.position-1;Check(!r.Threat(e),"passed");
            }
        }
        var test=new StarRun(d,h,new Random(2));
        test.position=test.Gate;
        var boss=test.enemies.Last();
        boss.hp=9999;
        test.cards.rest=10;test.cards.windows=new int[0]; // Direct gate fixture skips the entire wave.
        int pos=test.position;
        for(int i=0;i<3;i++)Check(test.Act(boss).attacks.Contains(boss)&&test.position==pos,"gate");
        boss.hp=1;test.hero.hp=1;
        var end=test.Act(boss);
        Check(end.victory&&test.ended&&end.healed==0&&end.newBoss&&test.Act(boss)==null,"mutual death");
        Check(d.Draw(new FixedRoll(50,1)).id!=boss.unit.id,"boss excluded from summons");
        int n=Array.FindIndex(d.foods,f=>f.id==d.rules.stages[0].unlockFood);
        Check(end.loot[0].id==d.foods[n].id&&end.loot[0].stock&&d.stock[n]>=d.rules.stockAmount,"fixed first win");
        var restored=json.Deserialize<Diner>(json.Serialize(d));
        restored.Bind(d.dishes,d.foods);restored.Configure(d.rules);
        Check(restored.stock[n]==d.stock[n]&&restored.victories.Count==1&&restored.discovered[n]&&restored.roster[0].level==11,"save");
        run=new StarRun(d,h,new Random(33));
        run.hero.attack=1000000;run.hero.armor=1000000;
        int previous=0;
        for(int s=1;s<=100;s++){
            int map=run.biome;
            var chief=run.enemies.Last();
            if(s%10==1){Check(chief.hp>previous,"cycle");previous=chief.hp;}
            Check(run.Gate>=24&&run.Level.enemies.Length>=20,"long wave route");
            int guard=0;
            while(!run.waiting){
                if(run.Choosing||run.NearbyBook!=null){run.SimulateAction();continue;}
                Check(++guard<=run.Gate+10&&!run.ended&&run.enemies.Count(e=>run.Visible(e)&&e.kind==0)<=8&&run.enemies.Count(e=>run.Visible(e)&&e.kind!=0)<=2,"no stall");
                run.hero.hp=run.maxLife; // Isolate scrolling from cumulative minimum damage.
                int origin=run.position;
                bool atGate=run.Blocked;
                var seen=run.enemies.Where(run.Visible).ToList();
                run.SimulateAction();
                foreach(var newcomer in run.enemies.Where(run.Visible).Except(seen))
                    Check(newcomer.kind!=0||newcomer.row-run.position==StarRun.Horizon,"wave entered below top");
                Check(run.position==(atGate?origin:origin+1),"one row");
            }
            if(s<=11)Console.WriteLine($"Stage {s} {chief.unit.id} / {guard} turns, XP {run.earned}");
            run.Continue();Check(map!=run.biome,"scene change");
        }
        Check(d.victories.Count==10&&run.stage==101,"loop");
        var fresh=StarGame();
        foreach(var unit in fresh.rules.units.Where(u=>!u.monster&&!u.boss)){
            var member=new Employee{id=unit.id};
            fresh.roster.Add(member);fresh.Configure(fresh.rules);
            int wins=0,total=0,choices=0,hp=0,gaps=0;
            for(int seed=0;seed<100;seed++){
                var rng=new Random(seed);
                var trial=new StarRun(fresh,member,rng);
                while(!trial.waiting&&!trial.ended){
                    Check(trial.round<500,"turn limit");
                    if(trial.Choosing||trial.NearbyBook!=null){trial.SimulateAction();continue;}
                    var visible=trial.enemies.Where(trial.Visible).ToArray();
                    if(visible.Length==0)gaps++;
                    if(visible.Length>1)choices++;
                    trial.Act(visible.Length==0?null:visible[rng.Next(visible.Length)]);
                }
                if(trial.waiting)wins++;
                total+=trial.round-1;hp+=trial.hero.hp;
            }
            Console.WriteLine($"Lv1 {unit.id} random target stage1: {wins}/100 in {total/100f} turns, HP {hp/100f:F1}, decisions {choices/100f:F1}, empty {gaps/100f:F1}");
        }
        fresh=StarGame();
        var sample=fresh.Draw(new FixedRoll(80,1));
        var first=new StarRun(fresh,sample,new Random(22));
        var enemy=first.enemies.Last();
        first.position=first.Gate;
        first.hero.hp=30;enemy.hp=1;
        var victory=first.Act(enemy);
        Check(victory.healed==first.maxLife*30/100&&first.hero.hp==29+victory.healed,"heal amount");
        Check(first.Act(enemy)==null,"wait for switch");
        first.Continue();
        first.position=first.Gate;
        first.hero.hp=first.maxLife;enemy=first.enemies.Last();enemy.hp=1;
        first.Act(enemy);Check(first.hero.hp==first.maxLife,"overheal");
        var meal=StarGame();meal.coins=0;
        Array.Clear(meal.stock,0,meal.stock.Length);
        Check(meal.StarterAid()&&meal.Supplied(meal.dishes[0]),"zero coin recovery");
        var input=StarGame();
        var only=input.Draw(new FixedRoll(50,0));
        var changed=new StarRun(input,only,new Random(1));
        var sniper=changed.enemies[1];
        changed.position=sniper.row-2;
        Check(changed.Threat(sniper),"default reach");
        input.rules.jobs[1].reach=1;
        Check(!changed.Threat(sniper),"config reach");
        var rngStats=new Random(35);
        var balance=StarGame();
        balance.victories.AddRange(balance.rules.stages.Select(s=>s.boss));
        balance.coins=100000000;
        int[] totals=new int[5];
        for(int step=0;step<50000;step++)totals[balance.Draw(rngStats).spec.quality]++;
        Check(balance.roster.Count==8 && balance.roster.All(h=>!h.spec.monster),"unique hero count");
        Console.WriteLine("50000 draws (all unlocked) "+string.Join(",",totals));
        BossMaterialChecks();
        var longRun=StarGame();
        var carry=longRun.Draw(new FixedRoll(80,1));
        longRun.coins=10000000;carry.experience=1000000;
        while(carry.level<45){
            if(carry.Locked)longRun.Draw(new FixedRoll(80,1));
            if(!carry.Locked||carry.points>=carry.Cost)Check(longRun.Train(carry),"long run training");
        }
        var route=new StarRun(longRun,carry,new Random(29));
        for(int stage=1;stage<=11;stage++){
            while(!route.waiting&&!route.ended)route.SimulateAction();
            Check(route.waiting,"level 45 reaches "+stage);
            Console.WriteLine($"Lv45 Yan stage {stage}, remaining HP {route.hero.hp} / {route.maxLife}, XP {route.earned}");
            route.Continue();
        }
        var sim=StarGame();
        sim.coins=99999999;sim.victories.AddRange(sim.rules.stages.Select(x=>x.boss));
        var prices=new List<int>();
        var rolls=new Random(84);
        for(int trial=0;trial<100;trial++){
            int step=0;
            Employee c;
            do{ c=sim.Draw(rolls); step++; }while(c.id!="Yan" || sim.gainedPoints==0);
            prices.Add(step);
            sim.roster.Clear();
        }
        Console.WriteLine($"Yan first rank from empty roster, mean draws {prices.Average():F1}");
        var earnings=StarGame();
        var chef=earnings.Draw(new FixedRoll(80,1));
        earnings.Assign(chef,true,1);
        earnings.autoSupply=true;earnings.coins=500;
        int balanceBefore=earnings.coins;
        var active=new StarRun(earnings,chef,new Random(4));
        for(int i=0;i<1200;i++)earnings.Step(.05f);
        Check(active.round==1 && earnings.completed>=2,"restaurant independent clock");
        Console.WriteLine($"60 seconds in battle, completed {earnings.completed}, net {earnings.coins-balanceBefore} coins");
        Console.WriteLine("PASS star progression, combat, rewards, saves and 100 stages");
    }
}
