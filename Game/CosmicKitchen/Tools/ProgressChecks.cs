using System;
using System.Linq;
using System.IO;
using System.Globalization;
using System.Collections.Generic;
using CosmicKitchen;

partial class DinerCheck
{
    static void ProgressChecks()
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        const string output="Library/OrbitEvidence";
        Directory.CreateDirectory(output);
        var cases=new List<string>{"route,seed,firstChef,server,firstSale,firstAuto,burger,level5,opened,paid,missed,coins,manualSeconds"};
        var events=new List<string>{"seconds,event,level,completed,coins,stock,order,floor,dish,phase"};
        var career=new List<string>{"cooks,level,hours,completed,lost,periodLossPercent,netPerMin,coins,menu,maxQueue,maxElevatorWaitSeconds"};
        var model=StarGame();
        var map=model.dishes.Where(d=>!string.IsNullOrEmpty(d.firstBoss)).ToArray();
        Check(map.Length==10 && map.Select(x=>x.firstBoss).Distinct().Count()==10 &&
            map.All(d=>model.BossStage(d.firstBoss)>0),"ten boss recipes");
        Check(model.sources.Count(x=>x!=int.MaxValue)==53,"independent ingredient sources");
        foreach(var dish in map)
        {
            int index=Array.IndexOf(model.dishes,dish);
            var early=new Diner{coins=9999999};
            early.Bind(model.dishes,model.foods);
            early.Configure(model.rules);
            early.level=dish.requiredLevel;
            foreach(var p in dish.ingredients)early.discovered[p.index]=true;
            Check(!early.Unlock(index),"cards cannot bypass first victory");
            foreach(bool before in new[]{false,true}){
                var gate=new Diner{coins=9999999};
                gate.Bind(model.dishes,model.foods);
                if(before)gate.FirstVictory(dish.firstBoss);
                gate.level=dish.requiredLevel;
                gate.RefreshSources();
                if(!before)gate.FirstVictory(dish.firstBoss);
                Check(gate.Unlock(index),"available at stated level: "+dish.id);
            }
        }
        var salad=model.dishes[0];
        float half=salad.cookSeconds*Diner.CookScale/2;
        Check(ServiceRules.Tip(salad,half-.01f)==0 && ServiceRules.Tip(salad,half)==1,"tip boundary");
        var reserve=New(2);
        reserve.spawn=1000;reserve.coins=9;Array.Clear(reserve.stock,0,reserve.stock.Length);
        for(int i=0;i<2;i++)reserve.guests.Add(new Customer{seat=i,id=i+1,level=1,patience=90,phase=Phase.Queue});
        reserve.Step(.05f);
        Check(reserve.coins==0 && reserve.guests.Count(x=>x.prepared)==1,"one portion, two orders");
        var shortOrder=New();
        shortOrder.coins=8;
        Array.Clear(shortOrder.stock,0,shortOrder.stock.Length);
        Check(!shortOrder.Supplied(shortOrder.dishes[0]) && shortOrder.NeedsAid,"short one coin");
        shortOrder.stock[0]=1;
        int cost=shortOrder.MissingCost(shortOrder.dishes[0]);
        shortOrder.Arrive();shortOrder.spawn=999;
        for(int t=0;t<300 && !shortOrder.guests[0].prepared;t++)shortOrder.Step(.05f);
        Check(shortOrder.coins==8-cost && shortOrder.stock.Sum()==0,"buy difference only");
        var paidSupply=New();
        paidSupply.coins=1001;
        Check(paidSupply.UnlockSupply()&&paidSupply.coins==1 && !paidSupply.UnlockSupply(),"1001 supply");
        var cap=New();
        cap.autoSupply=paidSupply.autoSupply;
        paidSupply.savedAt=cap.savedAt=1;
        paidSupply.Offline(28801);cap.Offline(86401);
        Check(paidSupply.pendingCoins>0 && paidSupply.pendingCoins==cap.pendingCoins &&
            paidSupply.pendingXp==cap.pendingXp,"offline cap");
        cap.Claim();int balance=cap.coins;
        cap.Claim();cap.Offline(86401);
        Check(cap.coins==balance && cap.pendingCoins==0,"offline cannot repeat");
        var old=New();
        old.coins=1000;Array.Clear(old.stock,0,old.stock.Length);
        Check(old.UnlockSupply() && old.coins==0 && old.Supplied(old.dishes[0]) && !old.StarterAid(),"empty wallet restart");
        old.menu[41]=true; // pre-update owner
        var restore=json.Deserialize<Diner>(json.Serialize(old));
        restore.Bind(old.dishes,old.foods);
        Check(restore.autoSupply && !restore.UnlockSupply() && restore.menu[41] &&
            restore.dishes[41].ingredients.All(p=>restore.discovered[p.index]),"grandfather recipe");
        var legacy=StarGame();
        legacy.menu[1]=true;legacy.stock[1]=12;legacy.discovered[5]=true;
        Array.Resize(ref legacy.menu,4);Array.Resize(ref legacy.stock,6);Array.Resize(ref legacy.discovered,6);
        string sample=Path.Combine(output,"legacy-"+Guid.NewGuid().ToString("N")+".json");
        var fields=json.Deserialize<Dictionary<string,object>>(json.Serialize(legacy));
        foreach(string name in new[]{"upstairsSales","trialPending","autoSupply"})fields.Remove(name);
        string original=json.Serialize(fields);
        ProgressFile.Write(sample,original);
        ProgressFile.Write(sample,"{");
        var migrated=ProgressFile.Load(sample,json.Deserialize<Diner>,null);
        migrated.Bind(legacy.dishes,legacy.foods);
        Check(!migrated.autoSupply && migrated.menu[1] && migrated.stock[1]==12 && migrated.discovered[5] &&
            File.ReadAllText(sample+".before-upgrade")==original,"legacy recovery");
        var change=StarGame(); change.coins=500;change.spawn=999;
        var cookA=change.Draw(new Random(2));var cookB=change.Draw(new Random(3));
        change.Assign(cookA,true,1);change.Arrive();
        for(int t=0;t<100;t++)change.Step(.05f);
        Check(change.guests[0].phase==Phase.Cooking,"chef started");
        change.Toggle(cookA,2);change.Assign(cookB,true,2);
        for(int t=0;t<420;t++)change.Step(.05f);
        Check(cookA.experience==1 && cookB.experience==1 && change.completed==1 && change.coins==357,"handoff credits actual workers");
        var trial=StarGame();
        trial.FirstVictory(trial.rules.stages[0].boss);
        trial.deferTrial=true;trial.Arrive();
        Check(!trial.guests[0].trial && trial.trialPending,"trial waits for return");
        trial.deferTrial=false;trial.Arrive();
        var sponsored=trial.guests[1];
        Check(sponsored.trial && sponsored.prepared && !trial.menu[sponsored.dish] && trial.stock.Sum()==4,"trial is separate");
        var book=StarGame();
        book.level=49;book.coins=9999999;book.RefreshSources();
        for(int i=0;i<book.dishes.Length;i++)book.Unlock(i);
        Check(book.Known==50,"independent menu");
        foreach(var stage in book.rules.stages)
        {
            int before=book.Known;
            book.FirstVictory(stage.boss);
            int n=Array.FindIndex(book.dishes,d=>d.firstBoss==stage.boss);
            Check(book.Unlock(n) && book.Known==before+1,"exclusive "+stage.boss);
        }
        book.Arrive();book.FirstVictory(book.rules.stages[0].boss);
        Check(book.guests[0].trial && !book.trialPending && book.Known==60,"one trial per account");
        // A ledger for each dish using the actual cook, payment and unlock paths.
        var profitTable=new List<string>{"id,label,level,boss,unlock,price,materialCost,gross,baseSeconds,grossPerSecond,manualTip"};
        for(int i=0;i<model.dishes.Length;i++)
        {
            var d=new Diner{level=model.dishes[i].requiredLevel,coins=1000000,spawn=999};
            d.Bind(model.dishes,model.foods);
            d.Configure(model.rules);
            var dish=d.dishes[i];
            if(!string.IsNullOrEmpty(dish.firstBoss))d.FirstVictory(dish.firstBoss);
            Check(d.menu[i]||d.Unlock(i),"recipe requirements "+dish.id);
            d.Assign(d.Draw(new Random(2)),true,1);
            Array.Clear(d.stock,0,d.stock.Length);
            int start=d.coins;
            d.guests.Add(new Customer{id=1,level=1,phase=Phase.Queue,dish=i,patience=Diner.MealTime});
            d.Step(.05f);
            Check(d.guests[0].prepared && d.coins==start-dish.cost && d.stock.Sum()==0,"order cost "+dish.id);
            for(int t=0;t<2000 && d.completed==0;t++)d.Step(.05f);
            int gross=dish.salePrice-dish.cost;
            float seconds=dish.cookSeconds*Diner.CookScale;
            Check(d.completed==1 && d.coins==start+gross && d.xp==dish.experience &&
                d.roster[0].experience==1 && gross>0,"checkout "+dish.id);
            Check(ServiceRules.Tip(dish,seconds*.49f)==0 && ServiceRules.Tip(dish,seconds*.5f)==ServiceRules.Tip(dish,seconds),"manual contribution "+dish.id);
            profitTable.Add($"{dish.id},{dish.label},{dish.requiredLevel},{dish.firstBoss},{dish.unlockPrice},{dish.salePrice},{dish.cost},{gross},{seconds:F1},{gross/seconds:F2},{ServiceRules.Tip(dish,seconds)}");
        }
        File.WriteAllLines(Path.Combine(output,"recipes.csv"),profitTable,System.Text.Encoding.UTF8);
        Console.WriteLine("PASS finance: unlock, purchase, cook and collect each of 60 dishes");
        var cash=StarGame();
        cash.Assign(cash.Draw(new Random(2)),true,1);
        cash.spawn=999;
        for(int n=1;n<=5;n++){
            cash.Arrive();
            for(int t=0;t<600 && cash.completed<n;t++)cash.Step(.05f);
            Check(cash.coins==29+8*n && cash.completed==n,"cash flow "+n);
        }
        Check(cash.roster[0].experience==5 && cash.Unlock(1) && cash.coins==44 && cash.MissingCost(cash.dishes[1])==12,"burger budget");
        cash.guests.Add(new Customer{id=99,level=1,phase=Phase.Queue,dish=1,patience=Diner.MealTime});
        cash.Step(.05f);
        Check(cash.coins==32,"burger first charge");
        Console.WriteLine("PASS service ledger / 53 sources / 50+10 / first victory / migration");

        // One shared model for immutable definitions. New() normally loads from disk.
        Diner Session(int seed)
        {
            var d=new Diner{seed=seed,viewFloor=1};
            d.Bind(model.dishes,model.foods);
            d.Configure(model.rules);
            return d;
        }
        foreach(bool explore in new[]{false,true})
        {
            var openings=new List<double>();
            var paid=new List<double>();
            int late=0,slow=0;
            for(int seed=1;seed<=100;seed++){
                var d=Session(seed*71237);
                var rng=new Random(seed);
                StarRun battle=null;
                int start=0;bool fought=false;
                double open=0,first=0,second=0,burger=0,five=0,held=0;
                var states=new Dictionary<int,Phase>();
                int previous=-1;
                string route=explore?"exploration":"restaurant";
                for(int tick=0;tick<24000;tick++){
                    var ticket=d.guests.Find(g=>g.phase==Phase.Queue);
                    if(d.completed==0 && ticket!=null && d.TakeOrder(ticket))
                        for(int i=0;i<3;i++)d.SelectIngredient(i);
                    if(d.completed>=1 && d.roster.Count==0)d.Assign(d.Draw(rng),true,1);
                    if(battle==null && d.completed>=12 && d.roster.Count==1 && d.coins>=110)d.Draw(rng);
                    if(battle==null && d.level>=5 && d.staff.Count==0 && d.roster.Count>=2){
                        d.Assign(d.roster[1],false,1);
                        openings.Add(open=tick*.05);
                    }
                    if(explore && !fought && tick>=3600 && d.roster.Count>0){
                        fought=true;start=tick;
                        battle=new StarRun(d,d.roster[0],rng);
                    }
                    if(battle!=null && (tick-start)%40==0){
                        battle.SimulateAction();
                        if(battle.ended||battle.waiting)battle=null;
                    }
                    if(tick%100==0 && battle==null)
                        for(int i=1;i<5;i++)
                            if(d.coins>=d.dishes[i].unlockPrice+30)d.Unlock(i);
                    d.deferTrial=battle!=null;
                    bool hold=d.playerOrderId>0;
                    if(hold)held+=.05;
                    d.Step(.05f,hold,battle==null);
                    double now=(tick+1)*.05;
                    if(first==0 && d.completed>=1)first=now;
                    if(second==0 && d.completed>=2)second=now;
                    if(five==0 && d.level>=5)five=now;
                    if(burger==0 && d.menu[1])burger=now;
                    if(!explore && seed==1){
                        foreach(var g in d.guests){
                            if(states.TryGetValue(g.id,out var last)&&last==g.phase&&previous==d.coins)continue;
                            states[g.id]=g.phase;
                            events.Add($"{now:F2},{(previous==d.coins?"state":"balance")},{d.level},{d.completed},{d.coins},{d.stock.Sum()},{g.id},{g.level},{d.dishes[g.dish].id},{g.phase}");
                        }
                        previous=d.coins;
                    }
                    if(d.upstairsSales>0){
                        Check(open>0 && d.Open==2 && d.staff.Count==1 && second>0 && burger>0,"new game route");
                        cases.Add($"{route},{seed},{d.roster[0].id},{d.roster[1].id},{first:F2},{second:F2},{burger:F2},{five:F2},{open:F2},{now:F2},{d.missed},{d.coins},{held:F2}");
                        paid.Add(now);
                        if(now-open>120)slow++;
                        break;
                    }
                }
                if(open==0 || open>1080)late++;
            }
            openings.Sort();paid.Sort();
            Check(openings.Count==100 && paid.Count==100,"opening completion");
            double median=(openings[49]+openings[50])/2;
            Check(median>=600 && median<=900 && late<=10 && slow==0,"opening acceptance");
            Console.WriteLine($"New saves {(explore?"exploration":"restaurant")}: n=100 open median {(openings[49]+openings[50])/2:F1}s p90 {openings[89]:F1}s >18min {late}, first upstairs sale median {(paid[49]+paid[50])/2:F1}s service>120s {slow}");
        }
        File.WriteAllLines(Path.Combine(output,"openings.csv"),cases);
        File.WriteAllLines(Path.Combine(output,"first-session.csv"),events);
        foreach(int cookCount in new[]{2,3})
        {
            var d=Session(71237);var rng=new Random(532);
            int prev=0,lastSales=0,lastLost=0,lastTick=0,lastCoins=100,maxQueue=0;
            float longestWait=0;
            var waiting=new Dictionary<Server,float>();
            for(int t=0;t<14400000;t++){
                if(t%100==0){
                    d.Payroll(1+t/20);
                    if(d.roster.Count<5 && d.coins>=100)d.Draw(rng);
                    foreach(var h in d.roster){
                        if(h.slot<0)d.Assign(h,d.chefs<cookCount,1+t/20);
                        if(d.coins>500)d.Train(h);
                    }
                    for(int n=0;n<d.menu.Length;n++)
                        if(!d.menu[n] && d.coins>d.dishes[n].unlockPrice+150)d.Unlock(n);
                }
                d.Step(.05f);
                if(t%20==0){
                    int queued=0;
                    foreach(var guest in d.guests)if(guest.phase==Phase.Queue)queued++;
                    maxQueue=Math.Max(maxQueue,queued);
                    foreach(var server in d.staff){
                        waiting.TryGetValue(server,out var duration);
                        waiting[server]=server.ride==Ride.Waiting?duration+1:0;
                        longestWait=Math.Max(longestWait,waiting[server]);
                    }
                }
                if((d.level!=prev && d.level%5==0) || d.Known==50){
                    int lost=d.missed-lastLost,sales=d.completed-lastSales;
                    career.Add($"{cookCount},{d.level},{t/72000.0:F3},{d.completed},{d.missed},{100.0*lost/(lost+sales):F2},{1200.0*(d.coins-lastCoins)/(t-lastTick):F2},{d.coins},{d.Known},{maxQueue},{longestWait}");
                    lastSales=d.completed;lastLost=d.missed;lastCoins=d.coins;lastTick=t;
                    maxQueue=0;longestWait=0;
                    Console.WriteLine($"Staff {cookCount} cooks, Lv{d.level} {t/72000.0:F2}h sales {d.completed} lost {d.missed} menu {d.Known} coins {d.coins}");
                }
                prev=d.level;
                if(d.Known==50 && d.Open==10)break;
            }
            Console.WriteLine($"Staff {cookCount} cooks, all 50 Lv{d.level}, {d.completed} paid, {d.missed} lost");
            Check(d.Known==50 && d.Open==10 && d.victories.Count==0 && d.roster.Count==5,"restaurant career");
        }
        File.WriteAllLines(Path.Combine(output,"career.csv"),career);
    }
}
