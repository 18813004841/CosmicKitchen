using System;
using System.Linq;
using CosmicKitchen;

static class DayServiceChecks
{
    static void Check(bool passed, string name)
    {
        if (!passed) throw new Exception("DayService: " + name);
    }

    // Existing recipe/queue simulations use a scripted player without advancing the shift clock.
    static DayService WithCashier(DayService service)
    {
        service.OrderReady += s => {
            if(s.queue[0].fries)
            {
                if (s.FryTime < 0) Check(s.StartFrying(),"one batch at a time");
                s.AdvanceFryer(s.ReadyTime);
                Check(s.TakeFries() && s.ServeFries(),"provide ordered fries");
            }
            Check((!s.queue[0].drink || s.DrinkServed || (s.Filled || s.Hold(DayService.Pour,1.2f)) && s.ServeDrink()) && s.Hold(DayService.Pack,2), "finish requested tasks");
            for(int i=0;i<s.CoinCount;i++)
                if (s.CoinValue(i) > 0) Check(s.PickCoin(i), "pick each payment");
            Check(!s.Collecting, "no uncollected cash");
        };
        return service;
    }

    static void TestStations(Diner source)
    {
        var game=NewGame(source);
        game.BindDayCrew();
        game.coins=9999;
        Check(!game.BuyAutoServe() && game.coins==9999,"insufficient auto serve funds");
        game.kitchenLevels=new[]{2,3,3,3};
        Check(game.FryBatchSize==3,"base yield");
        var cutter=Simulation(game,1,0,0,0,new Random(246));
        Check(!cutter.TapSlice && cutter.StartFrying(),"hold below level three");
        cutter.CancelSlicing();
        Check(cutter.FryTime<0,"release cancels manual cutting");
        game.kitchenLevels[0]=3;
        Check(cutter.TapSlice && cutter.StartFrying(),"tap cutting at level three");
        cutter.CancelSlicing();
        cutter.Tick(cutter.ReadyTime+.5f);
        Check(cutter.Fries>0,"automatic slicing continues after release");
        Check(game.FryBatchSize==4,"extra portion");
        game.kitchenLevels=new[]{4,2,4,3};
        var tap=Simulation(game,1,0,0,0,new Random(246));
        tap.Tick(1);
        Check(tap.FryTime<0 && !tap.Pouring && !tap.Filled && tap.StartPour() && tap.StartFrying(),"level four waits for a tap");
        game.kitchenLevels=new[]{5,2,5,3};
        var refill=Simulation(game,1,0,0,0,new Random(246));
        refill.Tick(.1f);
        Check(refill.AutoSlice && refill.AutoPour && refill.Pouring && Near(refill.FryTime,.1f),"start both when idle");
        refill.Tick(refill.ReadyTime);
        Check(refill.Filled && !refill.Pouring && !refill.DrinkServed && refill.FryReady && refill.FryerPortions==5,"hold completed stock");
        for(int i=0;i<4;i++) Check(refill.TakeFries(),"manual transfer");
        refill.Tick(.2f);
        Check(refill.FryerPortions==1 && refill.FryReady && refill.TakeFries() && refill.ServeDrink(),"wait for empty stations");
        refill.Tick(.1f);
        Check(refill.Pouring && !refill.Filled && refill.FryerPortions==5 && Near(refill.FryTime,.1f),"restart after manual transfers");
        refill.Close();
        refill.Tick(1);
        Check(!refill.Pouring && !refill.Filled && refill.FryTime<0,"no refill after close");
        game.kitchenLevels=new[]{5,3,3,3};
        var manual=Simulation(game,1,0,0,0,new Random(246));
        Check(manual.StartPour() && !manual.StartPour() && manual.StartFrying(),"start prep");
        manual.CancelHold();
        manual.Tick(manual.ReadyTime+2);
        Check(manual.Fries==5 && manual.Filled && !manual.DrinkServed,"full tray and tap pour without delivery");
        Check(manual.FryTime>=0 && !manual.StartFrying(),"second batch already started");
        manual.Tick(manual.ReadyTime+1);
        Check(manual.FryerPortions==5 && manual.ServeFries(),"full tray keeps batch");
        manual.Tick(.1f);
        Check(manual.Fries==5 && manual.FryerPortions==4,"one space refilled");
        game.coins=20000;
        Check(game.BuyAutoServe() && !game.BuyAutoServe() && game.coins==10000,"one-time purchase");
        game=Reload(game);
        Check(game.autoServe && game.FryBatchSize==5,"station save");
        Check(game.VacuumLevel==0 && game.UpgradeVacuum() && game.coins==0,"buy vacuum");
        Check(!game.UpgradeVacuum(),"no free upgrade");
        game=Reload(game);
        Check(game.VacuumLevel==1,"vacuum save");
        var line=Simulation(game,1,0,0,0,new Random(246));
        line.Tick(3);
        var front=line.queue[0];
        front.drink=front.fries=false;
        var waiting=new DayGuest { id=999, time=100, patience=100, drink=true, fries=true };
        line.queue.Add(waiting);
        Check(line.FryTime>=0 && line.StartPour(),"prepare extra stock");
        line.Tick(line.ReadyTime+1);
        Check(!waiting.gotDrink && !waiting.gotFries && line.Filled && line.Fries>0,
            "no early service for a waiting guest");
        line.queue.RemoveAt(0);
        line.Tick(.05f);
        Check(waiting.gotDrink && waiting.gotFries,"release stock to new current guest");
        game.kitchenLevels[2]=5;
        var s=Simulation(game,1,0,0,0,new Random(246));
        s.Tick(3);
        var first=s.queue[0];
        Check(first.gotDrink && (s.Pouring || s.Filled) && !first.gotFries,"auto delivery starts next cup");
        for(int i=0;i<first.orders.Length;i++) Check(s.Submit(first.id,s.Hint(i),i),"complete dish");
        Check(!s.Packing && !s.Hold(DayService.Pack,3),"wait for fries");
        s.Tick(s.ReadyTime-3+.2f);
        Check(s.Fries==1 && !first.gotFries && !s.Packing,"wait for tray animation");
        s.Tick(.3f);
        Check(first.gotFries && s.Packing && s.served==0,"only pack complete ticket");
        s.CancelHold();
        s.Tick(1.6f);
        Check(s.served==1 && s.PendingCash>0 && s.earned==0,"auto pack leaves loose payment");
        Check(s.MoveVacuum(.1f,i=>-1,i=>0)<0 && s.VacuumX>65,"patrol waits for landing");
        int total=s.PendingCash;
        s.MoveVacuum(1,i=>420,i=>0);
        Check(Near(s.VacuumX,65+55f/12+100),"level one chase speed");
        int coin=s.MoveVacuum(3.5f,i=>420,i=>-12);
        Check(coin>=0 && s.PickCoin(coin) && !s.PickCoin(coin),"collect once");
        Check(s.MoveVacuum(.1f,i=>420,i=>0)<0,"suction delay");
        while(s.Collecting) Check(s.PickCoin(s.MoveVacuum(2,i=>420,i=>0)),"vacuum remainder");
        Check(game.coins==total && s.earned==total,"all loose cash accounted for");
        s.Close();
        Check(s.MoveVacuum(2,i=>420,i=>0)<0,"no pickup after close");
        game.coins=500000;
        for(int n=2;n<=5;n++) Check(game.UpgradeVacuum() && game.VacuumLevel==n,"upgrade vacuum");
        Check(!game.UpgradeVacuum(),"vacuum max");
        Check(Near(s.PickupDelay,.504f),"max vacuum pickup delay");
    }

    static void TestCounter(Diner source)
    {
        var game = NewGame(source);
        var s = Simulation(game,12,0,0,0,new Random(246));
        s.Tick(17);
        var first = s.queue[0];
        for(int i=0;i<first.orders.Length;i++) Check(s.Submit(first.id,s.Hint(i),i),"prepare ticket");
        Check(s.AtCounter && !s.Collecting && s.earned==0 && !s.Prioritize(s.queue[1]),"no auto checkout");
        Check(!s.Hold(DayService.Pack,2) && s.AtCounter, "drink before packing");
        Check(!s.Hold(DayService.Pour,.3f),"brief touch cannot pour");
        s.CancelHold();
        Check(!s.Hold(DayService.Pour,.3f) && s.Hold(DayService.Pour,.9f) && s.ServeDrink(),"release resets pour");
        Check(first.fries && !s.Hold(DayService.Pack,2),"fries required before packing");
        for(int i=0;i<6;i++)
        {
            if (i%3==0)
            {
                Check(s.StartFrying() && !s.TakeFries(),"cannot take raw fries");
                s.AdvanceFryer(s.ReadyTime);
            }
            Check(!s.StartFrying() && s.FryerPortions==3-i%3,"each tap removes one portion");
            Check(s.TakeFries()==(i<5),"only five fit");
        }
        Check(s.Fries==5 && !s.TakeFries() && Near(s.FryTime,s.ReadyTime),"full tray leaves sixth portion in fryer");
        Check(s.ServeFries() && !s.ServeFries() && s.TakeFries() && s.Fries==5 && s.FryerPortions==0 && !s.TakeFries(),"serve one and recover batch");
        Check(!s.PickCoin(0) && !s.Hold(DayService.Pack,.2f),"no premature collection");
        Check(!s.Hold(DayService.Pack,1.7f) && s.Hold(DayService.Pack,.1f) && s.Collecting,"packing completes ticket");
        int price=s.CounterPrice;
        int value = s.CoinValue(0);
        int count = s.CoinCount;
        Check(s.served == 1 && !s.AtCounter && s.queue[0] != first && s.earned == 0, "serve before pickup");
        Check(s.drinkEarned==0 && s.quantityEarned==0,"no bonus before pickup");
        Check(s.PickCoin(0) && !s.PickCoin(0) && s.earned==value,"exactly once pickup");
        var next = s.queue[0];
        Check(!next.fries && !s.ServeFries() && s.Fries==5,"unrequested side stays on tray");
        for(int i=0;i<next.orders.Length;i++) Check(s.Submit(next.id,s.Hint(i),i),"cook despite cash");
        price += s.CounterPrice;
        Check(s.Hold(DayService.Pack,2) && s.CoinCount > count && s.CoinValue(0)==0, "new drops preserve old payment");
        Check(s.PendingCash + s.earned == price, "no money lost between orders");
        s.Tick(DayService.DurationSeconds);
        Check(s.Ended && !s.Collecting && s.PendingCash==0 && !s.PickCoin(1),"closing forfeits loose cash");
        Check(s.served==2 && s.earned==value && game.coins==s.NetEarned,"keep only picked cash");
        Check(s.drinkEarned+s.quantityEarned==Math.Max(0,value-first.basePrice), "bonuses limited to collected amount");
        Check(DayService.Change(216).SequenceEqual(new[]{100,100,10,5,1}),"exact change");
        Console.WriteLine("PASS DayService: hold, cancel, collect, close");
    }

    static void TestVisitors(Diner source)
    {
        var diner = NewGame(source);
        diner.totalStolen = 75;
        var s = Simulation(diner,1,0,0,0,new Random(246));
        Check(s.Hold(DayService.Pour,1.2f) && s.Filled,"prepare before arrival");
        s.Tick(3);
        var front = s.queue[0];
        for(int i=0;i<front.orders.Length;i++) Check(s.Submit(front.id,s.Hint(i),i),"cook");
        s.StartFrying();
        s.Tick(s.ReadyTime);
        Check(s.ServeDrink() && s.TakeFries() && s.ServeFries() && s.Hold(DayService.Pack,2), "prepared meal");
        int total=s.PendingCash, highest=Enumerable.Range(0,s.CoinCount).Max(s.CoinValue);
        int stolen=0, dismissed=0;
        for(int i=0;i<DayService.DurationSeconds-12;i++)
        {
            s.Tick(1);
            stolen+=s.MoveThief(1,j=>360);
            if(s.Visits>1 && s.DismissThief()) dismissed++;
        }
        Check(s.VisitCount>=1 && s.VisitCount<=3 && dismissed==s.VisitCount-1,"one to three visits");
        Check(diner.totalStolen==75+highest && diner.todayStolen==highest && diner.totalRevenue==0,"only successful thefts accumulate separately from revenue");
        Check(stolen==highest && s.PendingCash==total-highest && s.earned==0,"only highest loose money taken");
    }

    static void TestSpecialOrders(Diner source)
    {
        var diner = new Diner { dishes = source.dishes, foods = source.foods };
        DayService Start(int day, int seed) => WithCashier(Simulation(diner, day, 0, 0, 0, new Random(seed)));
        var s = Start(5, 18);
        s.Tick(17);
        var front = s.queue[0];
        var vip = s.queue[1];
        Check(vip.vip && vip.price == 3 * vip.orders.Sum(diner.DayDishPrice) && s.queue[2].regular, "special tickets");
        Check(s.Prioritize(vip) && !s.Prioritize(vip) && s.Prioritize(front), "select a waiting guest");
        Check(s.Hold(DayService.Pour,1.2f) && !s.Hold(DayService.Pour,1.2f),"reserve exactly one drink before food");
        float patience = front.remaining;
        s.Tick(2.5f);
        Check(Near(patience-front.remaining,2.5f), "patience runs continuously");
        int due = s.NextPrice;
        int tip = ((front.price + 2) / 5);
        Check(due == front.price + front.QuantityBonus + tip, "drink quote");
        for (int i = 0; i < front.orders.Length; i++) Check(s.Submit(front.id, s.Hint(i), i), "serve with reserved drink");
        Check(s.earned == due && s.drinkEarned == tip && !s.AtCounter && !s.Filled, "drink consumed once");
        Check(!vip.drink && s.NextPrice == vip.price + vip.QuantityBonus, "no soda surcharge without order");
        float before = vip.remaining;
        s.Tick(8);
        Check(Near(before - vip.remaining, 8), "no time freeze");

        for (int seed = 0; seed < 200; seed++)
        {
            var pair = Start(2, seed);
            pair.Tick(2.5f);
            var guest = pair.queue[0];
            if (guest.orders.Length != 2 || pair.Hint(0).Last() != pair.Hint(1).First()) continue;
            int[] path = pair.Hint(0).Concat(pair.Hint(1).Skip(1)).ToArray();
            Check(pair.Submit(guest.id, path), "shared path serves two dishes");
            Check(pair.quantityEarned == (guest.price + 2) / 4 &&
                pair.earned == guest.price + pair.quantityEarned, "double reward paid once");
            return;
        }
        throw new Exception("Missing linked pair");
    }

    // Balance and equipment simulations exercise the full kitchen independently of unlocks.
    static DayService Simulation(Diner game, int day, DaySkill[] skills, Random random)
        => new DayService(game, new TutorialProgress(day - 1, true), skills, random);
    static DayService Simulation(Diner game, int day, int soothe, int bonus, int cooldown, Random random)
        => Simulation(game, day, new[] { new DaySkill(DaySkillKind.Soothe, soothe),
            new DaySkill(DaySkillKind.Promote, bonus), new DaySkill(DaySkillKind.Assist, cooldown) }, random);

    static void TestWarnings()
    {
        var guest = new DayGuest { patience = 20, time = 5 };
        Check(guest.UpdateWarning(90) && !guest.UpdateWarning(88.01f) &&
              guest.UpdateWarning(88) && guest.UpdateWarning(86), "repeat warning every two seconds");
        guest.time = 6;
        Check(!guest.UpdateWarning(85.9f), "clear warning on recovery");
        guest.time = 4;
        Check(guest.UpdateWarning(85.8f), "warn again after recovery");
        var noble = new DayGuest { noble=true, patience=20, time=4 };
        Check(!guest.UpdateWarning(85,true) && !guest.UpdateWarning(82,true),
            "waiting guests stay silent while noble is present");
        Check(noble.UpdateWarning(85,true) && !noble.UpdateWarning(84,true) &&
            noble.UpdateWarning(83,true), "noble keeps normal warning cadence");
        Check(guest.UpdateWarning(81.9f,false) && !guest.UpdateWarning(81,false),
            "resume one warning for low patience after noble leaves");
        guest.time = 9;
        Check(!guest.UpdateWarning(80,true) && !guest.UpdateWarning(79,false),
            "no stale warning after patience recovered during noble visit");
    }

    static void TestTutorial(Diner source)
    {
        var diner = NewGame(source);
        for (int completed = 0; completed <= 10; completed++)
        {
            var p = new TutorialProgress(completed);
            var feature = completed == 1 ? FeatureUnlock.Fries : completed == 2 ? FeatureUnlock.Menu :
                completed == 3 ? FeatureUnlock.Friends : completed == 4 ? FeatureUnlock.Crew : completed == 6 ? FeatureUnlock.Drinks :
                completed == 10 ? FeatureUnlock.Equipment : FeatureUnlock.None;
            Check(p.NewFeature == feature && new TutorialProgress(completed,true).NewFeature == FeatureUnlock.None,
                "unlock animation boundaries");
            Check(p.Friends == (completed >= 3) && p.Crew == (completed >= 4) && p.Menu == (completed >= 2) &&
                p.Equipment == (completed >= 10) && p.Drinks == (completed >= 6), "unlock boundaries");
            var s = new DayService(diner,p,Array.Empty<DaySkill>(),new Random(13));
            if (completed >= 2)
            {
                s.Tick(4);
                Check(!p.Guided && s.left == 150 - 4 && s.queue[0].drink == p.Drinks, "timed shift");
                Check(p.NextAction(s,2.99f)==TutorialAction.None &&
                    p.NextAction(s,3)==(completed==2 ? TutorialAction.Swipe : TutorialAction.None), "timed hand");
                Check(p.WeakAction(s,10)==TutorialAction.None, "no pulse during puzzle");
                var first = s.queue[0];
                for (int slot=0;slot<first.orders.Length;slot++)
                    if(!first.done[slot]) Check(s.Submit(first.id,s.Hint(slot),slot),"timed puzzle");
                Check(p.WeakAction(s,9.99f)==TutorialAction.None, "idle delay");
                if(completed==2) Check(p.NextAction(s,3)==TutorialAction.Slice,"third day hand");
                else Check(p.WeakAction(s,10)==(first.drink ? TutorialAction.Drink : TutorialAction.Slice),"station priority");
                if(first.drink) Check(s.Hold(DayService.Pour,3) && s.ServeDrink(), "serve drink");
                Check(s.StartFrying(),"start fries");
                s.Tick(9);
                if(completed>2) Check(p.WeakAction(s,10)==TutorialAction.Take,"take pulse");
                Check(s.TakeFries(),"take");
                if(completed>2) Check(p.WeakAction(s,10)==TutorialAction.Serve,"tray pulse");
                Check(s.ServeFries(),"serve");
                if(completed>2) Check(p.WeakAction(s,10)==TutorialAction.Pack,"pack pulse");
                Check(s.Hold(DayService.Pack,3),"timed packing");
                if(completed==2) Check(p.NextAction(s,3)==TutorialAction.Collect,"third day cash");
                else Check(s.Collecting && p.NextAction(s,30)==TutorialAction.None && p.WeakAction(s,30)==TutorialAction.None,"no cash reminder after shift three");
                s.Tick(s.left);
                Check(s.Completed,"150 second close");
                int best=completed==2 ? 0 : diner.bestDailyRevenue;
                Check(p.Confirm(diner,s) && diner.pendingCounterUnlock == (completed == 5),
                    "only the new drink station waits for opening");
                Check(diner.bestDailyRevenue==Math.Max(best,s.earned),"daily revenue high score");
                continue;
            }
            s.Tick(3600);
            Check(!s.Ended && s.lost == 0 && s.queue.Count == (completed == 0 ? 1 : 3), "unlimited patience");
            Check(!s.Hold(DayService.Pour,3) && (completed != 0 || !s.StartFrying()), "locked stations");
            for (int i=0; i<p.GuestLimit; i++)
            {
                var guest=s.queue[0];
                Check(guest.orders.Length==1 && !guest.drink && guest.fries==(i==2) && s.GridSize==3, "guided order");
                Check(p.NextAction(s,2.99f)==(completed==0 ? TutorialAction.Swipe : TutorialAction.None) &&
                    p.NextAction(s,3)==TutorialAction.Swipe, "idle swipe guide");
                Check(s.Submit(guest.id,s.Hint(0)), "guided route");
                if (i==2)
                {
                    Check(p.NextAction(s,0)==TutorialAction.Slice && s.StartFrying(), "slice");
                    s.Tick(100);
                    Check(p.NextAction(s,0)==TutorialAction.Take, "take guide");
                    Check(s.TakeFries(), "take fries");
                    Check(p.NextAction(s,0)==TutorialAction.Serve && s.ServeFries() && p.NextAction(s,0)==TutorialAction.None, "delivery");
                }
                Check(p.NextAction(s,2.99f)==(completed==0 ? TutorialAction.Pack : TutorialAction.None) &&
                    p.NextAction(s,3)==TutorialAction.Pack, "idle pack guide");
                Check(s.Hold(DayService.Pack,3), "guided pack");
                Check(!s.Ended && s.Collecting && p.NextAction(s,0)==TutorialAction.Collect,"manual cash");
                for(int j=0;j<s.CoinCount;j++) if(s.CoinValue(j)>0) Check(s.PickCoin(j),"collect");
            }
            Check(s.Ended && s.earned>0 && diner.daysClosed==completed, "pending settlement");
            var retry = new DayService(diner,p,Array.Empty<DaySkill>(),new Random(42));
            retry.Close();
            Check(!p.Confirm(diner,retry) && diner.daysClosed==completed,"abandon without advancement");
            Check(p.Confirm(diner,s) && !p.Confirm(diner,s) && diner.daysClosed==completed+1,"confirm once");
            Check(diner.pendingCounterUnlock == (completed == 0), "only fries wait for opening");
        }
    }

    public static void Run(Diner game)
    {
        var medals=NewGame(game);
        Check(!medals.HasAwards && !medals.ClaimAward(0) && !medals.ClaimAward(1,true),"locked rewards");
        medals.daysClosed=10;
        medals.lastServed=16;
        medals.lastLost=0;
        Check(medals.MedalCount==5 && medals.ChestReady && medals.CanClaim(1),"old saves unlock milestone");
        Check(medals.ClaimAward(1) && medals.ClaimAward(1,true) && medals.coins==10500,"chest and card");
        medals=Reload(medals);
        Check(!medals.ClaimAward(1) && !medals.ClaimAward(1,true) && medals.coins==10500,"no duplicate awards on restart");
        var allAwards=NewGame(game);
        allAwards.awardClaims=(1<<Diner.Awards.Length)-1;
        foreach(int reward in new[]{10000,30000,100000})
        {
            int tier=allAwards.NextChest, before=allAwards.coins;
            Check(allAwards.ClaimAward(tier,true) && allAwards.coins==before+reward,"milestone payout");
            allAwards=Reload(allAwards);
            Check(!allAwards.ClaimAward(tier,true),"milestone saved once");
        }
        Check(allAwards.NextChest==0 && !allAwards.ChestReady && allAwards.coins==140000,"all milestones paid");
        var shiftForAwards=Shift(medals,5);
        shiftForAwards.dishesServed=100;
        shiftForAwards.noblesServed=1;
        medals.RecordDay(shiftForAwards);
        Check(medals.perfectDay && medals.CanClaim(5) && medals.AwardProgress(4)==1,"carry forward records");
        Console.WriteLine("PASS achievements, milestones, migration and reload");
        var totals = new Diner();
        totals.RecordRevenue(100, 57598);
        totals.RecordRevenue(200, 57599);
        Check(totals.totalRevenue==300 && totals.todayRevenue==300,"combined payments");
        totals.RecordTheft(75,57599);
        Check(totals.todayStolen==75 && totals.todayRevenue==300,"same day theft");
        totals.RecordRevenue(60, 57600);
        Check(totals.todayStolen==0 && totals.totalStolen==75,"income first after midnight");
        Check(totals.totalRevenue==360 && totals.todayRevenue==60,"Beijing midnight rollover");
        totals.RecordTheft(18,144000);
        totals.RecordTheft(12,144001);
        Check(totals.todayStolen==30 && totals.totalStolen==105 && totals.todayRevenue==0 && totals.totalRevenue==360,
              "theft first after midnight, multiple losses");
        TestWarnings();
        TestTutorial(game);
        TestStations(game);
        TestCounter(game);
        TestSpecialOrders(game);
        TestVisitors(game);
        TestTimeoutCharges(game);
        TestDayShop(game);
        TestMenuEditor(game);
        TestBoardRefresh(game);
        TestFirstHire(game);
        TestDayUpgrades(game);
        TestCrew(game);
        // Use the caller's bound configuration without changing its wallet or save.
        var diner = new Diner { dishes = game.dishes, foods = game.foods };
        TestArrivals(diner);
        TestAutomaticAssist(diner);
        TestTea(diner);
        TestStreak(diner);
        TestShortcut(diner);
        DayService Start(int seed, int day = 1, int soothe = 0, int bonus = 0, int cooldown = 0)
            => WithCashier(Simulation(diner, day, soothe, bonus, cooldown, new Random(seed)));

        var countSeen = new bool[4];
        var facesSeen = new bool[5];
        for (int day = 1; day <= 4; day++)
        {
            var seen = new System.Collections.Generic.HashSet<int>();
            for (int seed = 0; seed < 24; seed++)
            {
                var s = Start(seed, day);
                s.Tick(.99f);
                Check(s.queue.Count == 0 && s.Hint(0) == null && s.assists == 0, "empty opening");
                s.Tick(1.51f);
                Check(s.queue.Count == 1, "first arrival");
                countSeen[s.queue[0].orders.Length] = true;
                facesSeen[s.queue[0].face] = true;
                s.Tick(14.5f);
                Check(s.queue.Count == 3 && s.queue.Select(g => g.face).Distinct().Count() == 3, "faces");
                var remaining = s.queue.Select(g => g.remaining).ToArray();
                s.Tick(.5f);
                for (int i = 0; i < 3; i++)
                    Check(Math.Abs(remaining[i] - s.queue[i].remaining - .5f) < .0001f, "parallel patience");

                int before = diner.coins;
                while(s.queue.Count>0)
                {
                    var guest=s.queue[0];
                    int count = guest.orders.Length;
                    Check(count >= 1 && count <= 3 && guest.orders.Distinct().Count() == count, "distinct menu");
                    Check(s.assists == 0 && !s.Submit(guest.id + 1, s.Hint(0)), "no assist or queue jumping");
                    for (int i = count - 1; i >= 0; i--)
                    {
                        seen.Add(guest.orders[i]);
                        int[] route = s.Hint(i);
                        Check(route != null && s.Submit(guest.id, route.Reverse().ToArray()), "reverse hint");
                        Check(!s.Submit(guest.id, route), "no duplicate");
                        if (i > 0) Check(diner.coins == before && s.Hint(i) == null, "no partial payout");
                    }
                    int total = guest.orders.Sum(d => diner.dishes[d].salePrice);
                    before += (guest.noble?2:1)*(total + guest.QuantityBonus + (guest.drink && day>=4 ? (total+2)/5 : 0));
                    Check(diner.coins == before, "full payout");
                }
                Check(s.queue.Count == 0 && s.served == (day>=3?4:3), "no instant replacement");
                s.Tick(2.9f);
                Check(s.queue.Count == 0, "minimum delay");
                s.Tick(4.1f);
                Check(s.queue.Count == 1, "maximum delay");
            }
            Check(seen.Count == 5, "all five recipes on rotation " + day);
        }
        Check(countSeen.Skip(1).All(x => x) && facesSeen.All(x => x), "random opening");

        // Pick real tickets from deterministic seeds for the multi-dish cases.
        DayService Ticket(params string[] dishes)
        {
            for (int seed = 0; seed < 512; seed++)
            {
                var s = Start(seed, bonus: 15, cooldown: 12);
                s.Tick(2.5f);
                var orders = s.queue[0].orders;
                if (orders.Length == dishes.Length && orders.All(i => dishes.Contains(diner.dishes[i].id))) return s;
            }
            throw new Exception("Missing sample order");
        }
        var combo = Ticket("salad", "burger", "ramen");
        var first = combo.queue[0];
        Check(!combo.Submit(first.id, new[] { 2, 5, 4, 3 }), "partial tail");
        Check(!combo.Submit(first.id, new[] { 2, 5, 4, 1, 0 }), "wrong tail");
        Check(!combo.Submit(first.id, new[] { 2, 5, 4, 3, 2 }), "nonadjacent");
        Check(!combo.Submit(first.id, new[] { 2, 5, 4, 3, 16 }), "out of bounds");
        Check(!combo.Submit(first.id, new[] { 2, 5, 4, 5, 2 }), "same dish twice");
        Check(!first.done.Any(x => x) && combo.earned == 0, "atomic rejection");
        Check(combo.Submit(first.id, new[] { 2, 5, 4, 3, 6 }) && combo.earned == 0, "two dishes");
        combo.flightDuration = .48f;
        combo.Tick(2.25f);
        Check(combo.flyingTo == first.id && combo.flyingSlot == Array.IndexOf(first.done, false) && combo.earned == 0, "assist wind-up");
        combo.Tick(.25f);
        Check(combo.promotionEarned == combo.earned - first.QuantityBonus - first.orders.Sum(d => diner.dishes[d].salePrice) && combo.streakEarned == 0, "paid promotion only");
        Check(combo.assists == 1 && combo.assistLeft == 12 && combo.served == 1, "automatic last dish and cooldown");
        Check(combo.earned == first.QuantityBonus + (first.orders.Sum(d => diner.dishes[d].salePrice) * 115 + 50) / 100, "promotion");
        combo.Tick(12);
        Check(combo.assists == 2 && combo.assistLeft == 12, "assist recharged");

        var triple = Ticket("salad", "burger", "ramen");
        Check(triple.Submit(triple.queue[0].id, new[] { 0, 1, 2, 5, 4, 3, 6 }) && triple.served == 1, "triple");
        var idle = Start(35, soothe: 50);
        idle.Tick(2.5f);
        var visitor = idle.queue[0];
        idle.Tick(visitor.remaining);
        Check(visitor.soothed && Math.Abs(visitor.remaining - visitor.patience * .5f) < .001f, "refill");
        idle.Tick(visitor.remaining);
        Check(!idle.queue.Contains(visitor) && idle.lost > 0 && idle.earned == 0, "only one refill");
        var shortFrames = Start(35, soothe: 50);
        for (int i = 0; i < DayService.DurationSeconds*60; i++) shortFrames.Tick(1f / 60);
        idle.Tick(200);
        Check(idle.Ended && shortFrames.Ended && idle.lost == shortFrames.lost, "frame independence");

        // Seed 10 puts a less patient second customer behind a longer first ticket.
        var close = Start(10);
        close.Tick(17);
        var waiting = close.queue[1];
        close.Tick(waiting.remaining);
        Check(close.lost == 1 && close.queue[0].id == 1 && !close.queue.Contains(waiting), "timeout in line");
        // Keep a partially served order at the front regardless of shift length.
        while(close.queue.Count==0 || close.queue[0].orders.Length==1)
        {
            Check(close.left>2,"multi-dish guest before closing");
            close.Tick(1);
        }
        close.queue[0].time=close.left+1;
        close.Tick(close.left - 1);
        int wallet = diner.coins;
        int lost = close.lost;
        int charged = close.penalty;
        Check(close.queue[0].orders.Length > 1 && close.Submit(close.queue[0].id, close.Hint(0)), "unfinished ticket");
        foreach (var guest in close.queue) guest.time = close.left;
        close.Tick(close.left);
        Check(close.Ended && close.left == 0 && close.queue.Count == 0 && close.lost == lost && diner.coins == wallet &&
            close.penalty == charged && close.assists == 0 && !close.Submit(1, new[] { 2, 5, 4 }),
            "closing cancels all tickets without simultaneous timeout charges");
        diner.coins = int.MaxValue - 1;
        var cap = Ticket("salad");
        Check(cap.NextPrice == 1, "wallet cap in quote");
        cap.Tick(2.5f);
        Check(cap.assists == 1 && diner.coins == int.MaxValue && cap.earned == 1, "wallet cap on automatic payment");
        Console.WriteLine("PASS DayService: eight automatic skills, free lineup, arrivals, timers, routes, payments and closing");
    }

    static DayService Shift(Diner diner, int seed, params DaySkill[] skills)
        => WithCashier(Simulation(diner, 1, skills, new Random(seed)));

    static bool Near(float x, float y) => Math.Abs(x - y) < .0001f;

    static Diner NewGame(Diner source)
    {
        var game = Diner.NewDayGame();
        game.Bind(source.dishes, source.foods);
        game.Configure(source.rules);
        return game;
    }

    static void TestTimeoutCharges(Diner source)
    {
        var game = NewGame(source);
        game.coins = 100;
        var partial = Shift(game, 246);
        partial.Tick(17);
        var guest = partial.queue[0];
        Check(guest.price == 72 && partial.Submit(guest.id, partial.Hint(0)), "partly served ticket");
        partial.Tick(guest.remaining);
        Check(partial.lost == 1 && partial.earned == 0 && partial.penalty == 72 &&
            partial.NetEarned == -72 && game.coins == 28, "whole ticket at menu price including finished dishes");

        // Only dish prices count, even with promotion and streak bonuses.
        game.coins = 100;
        var line = Shift(game, 5, new DaySkill(DaySkillKind.Promote, 15), new DaySkill(DaySkillKind.Streak, 5));
        line.Tick(17);
        Check(line.Submit(line.queue[0].id, line.Hint(0)) && line.earned == 29 && line.NextPrice == 40,
            "promoted first sale and next quote");
        int fees = line.queue.Take(2).Sum(g=>g.orders.Sum(game.DayDishPrice));
        line.queue[0].time = line.queue[1].time = .5;
        line.Tick(.5f);
        Check(line.lost == 2 && line.streak == 0 && line.penalty == fees && line.earned == 29 &&
            line.NetEarned == 29-fees && game.coins == 129-fees, "simultaneous losses exclude all bonuses");
        line.Tick(.5f);
        Check(line.penalty == fees && game.coins == 129-fees, "each departure charged once");

        game.coins = 2;
        var soothed = Shift(game, 5, new DaySkill(DaySkillKind.Soothe, 50));
        soothed.Tick(2.5f);
        var first = soothed.queue[0];
        soothed.Tick(first.remaining);
        Check(first.soothed && soothed.penalty == 0 && soothed.lost == 0 && game.coins == 2,
            "a patience refill is not a departure");
        soothed.Tick(first.remaining);
        Check(!soothed.queue.Contains(first) && soothed.penalty == 2 && game.coins == 0,
            "charge only the available balance");
        soothed.Tick(DayService.DurationSeconds);
        game.RecordDay(soothed);
        var saved = Reload(game);
        Check(saved.lastLost > 1 && saved.coins == 0 && saved.lastEarned == 0 && saved.lastPenalty == 2 &&
            soothed.NetEarned == -2, "persist actual charges, not unpaid debt");
        Console.WriteLine("PASS DayService: timeout charges, simultaneous losses, patience refill and wallet floor");
    }

    static void TestMenuEditor(Diner source)
    {
        var game=NewGame(source);
        int[] starters=game.DayMenu();
        int[] extra=Enumerable.Range(0,game.dishes.Length).Except(starters).ToArray();
        game.coins=99999;
        Check(!game.BuyMenuEditor() && !game.SetListed(starters[0],false),"editor needs purchase");
        game.coins++;
        Check(game.BuyMenuEditor() && game.coins==0 && game.ListedCount()==5,"unlock editor");
        game.coins=1000000;
        Check(!game.BuyMenuEditor() && game.coins==1000000 && !game.SetListed(extra[0],true),"no double charge or free dishes");
        for(int i=0;i<6;i++)
        {
            Check(!game.SetListed(starters[0],false),"cannot remove recipes at or below minimum");
            Check(game.BuyDayDish(extra[i]) && game.Listed(extra[i]),"new dish automatically listed");
        }
        int latest=extra[5], wallet=game.coins;
        Check(game.SetListed(latest,false) && !game.SetListed(starters[0],false),"minimum enforced");
        game=Reload(game);
        Check(game.menuEditor && game.OwnsDayDish(latest) && !game.Listed(latest) && !game.BuyDayDish(latest)
            && game.DayMenu().Length==10,"unlisting persists without losing ownership");
        for(int seed=0;seed<30;seed++)
        {
            var day=Simulation(game,12,0,0,0,new Random(seed));
            day.Tick(17);
            Check(day.queue.Count>0 && day.queue.All(g=>g.orders.All(game.Listed)),"no hidden featured or random dishes");
        }
        Check(game.SetListed(latest,true) && game.SetListed(starters[0],false) && game.coins==wallet &&
            !game.DayMenu().Contains(starters[0]) && game.DayMenu().Contains(latest),"swap a starter without spending");
        Console.WriteLine("PASS menu editor, minimum, re-listing, order selection and saves");
    }

    static void TestDayShop(Diner source)
    {
        var game = NewGame(source);
        var basics = new[] { "salad", "burger", "pizza", "ramen", "moon_potato_soup" };
        var original = game.DayMenu();
        Check(original.Select(i => game.dishes[i].id).SequenceEqual(basics) && basics.All(Diner.BaseDayDish),
            "original five dishes and draw order");
        var extras = Enumerable.Range(0, game.dishes.Length).Except(original).ToArray();
        Check(extras.Length == 55 && extras.All(i => !Diner.BaseDayDish(game.dishes[i].id) && !game.OwnsDayDish(i)),
            "new recipes start locked");
        game.coins = 1000;
        foreach (int index in original) game.menu[index] = false;
        Check(original.All(i => game.OwnsDayDish(i) && game.DayDishCost(i) == 0 && !game.BuyDayDish(i) &&
                game.DayDishPrice(i) == game.dishes[i].salePrice) &&
            !game.BuyDayDish(-1) && !game.BuyDayDish(game.dishes.Length) && game.coins == 1000 &&
            game.DayMenu().SequenceEqual(original), "base dishes never require a purchase");
        game.lastDayDish = game.dishes[extras[0]].id;
        var stale = Shift(game, 246);
        stale.Tick(17);
        Check(stale.queue.SelectMany(g => g.orders).All(original.Contains), "stale featured id cannot unlock a recipe");
        game.lastDayDish = string.Empty;

        // Grow the real menu one purchase at a time. No level or boss flags are granted.
        var owned = new System.Collections.Generic.List<int>(original);
        int previousPrice = original.Max(game.DayDishPrice);
        int previousCost = 0;
        foreach (int index in extras)
        {
            var dish = game.dishes[index];
            int catalogPrice = dish.dayUnlockPrice;
            int cost = game.DayDishCost(index);
            int price = game.DayDishPrice(index);
            Check(price>previousPrice && cost>previousCost,"increasing dish prices for "+dish.id);
            if (owned.Count>=10)
            {
                int previousTier=owned[owned.Count-5];
                Check(price==2*game.DayDishPrice(previousTier) && cost==2*game.DayDishCost(previousTier),
                    "five dishes per tier with double price and cost");
            }
            previousPrice=price;
            previousCost=cost;
            string previous = game.lastDayDish;
            game.coins = cost - 1;
            Check(!game.BuyDayDish(index) && game.coins == cost - 1 && !game.OwnsDayDish(index) &&
                game.lastDayDish == previous, "insufficient funds for " + dish.id);
            game.coins = cost;
            Check(game.BuyDayDish(index) && game.coins == 0 && game.menu[index] &&
                game.OwnsDayDish(index) && game.lastDayDish == dish.id && dish.dayUnlockPrice == catalogPrice,
                "pay exact day price without changing the original catalog for " + dish.id);
            game.coins = cost;
            Check(!game.BuyDayDish(index) && game.coins == cost, "no repeat purchase for " + dish.id);
            owned.Add(index);
            Check(game.DayMenu().SequenceEqual(owned), "only purchased dishes follow the base menu");
            for (int day = 1; day <= 4; day++)
            foreach (bool shortcut in new[] { false, true })
            {
                var skills = shortcut ? new[] { new DaySkill(DaySkillKind.Shortcut, 14) } : Array.Empty<DaySkill>();
                var s = WithCashier(Simulation(game, day, skills, new Random(index * 100 + day)));
                s.Tick(2.5f);
                var board = s.cells.ToArray();
                s.Tick(14.5f);
                Check(s.cells.SequenceEqual(board), "later arrivals preserve the current board");
                Check(s.queue.Count == 3 && s.queue[0].orders[0] == index, "first guest tries " + dish.id);
                while(s.queue.Count>0)
                {
                    var guest=s.queue[0];
                    Check(guest.orders.All(owned.Contains), "no locked dishes in queue");
                    ServeShopTicket(game, s, guest);
                }
                Check(s.served == (day>=3?4:3) && s.queue.Count == 0, "solvable orders including the noble after buying " + dish.id);
            }
        }

        var saved = Reload(game);
        Check(saved.coins == game.coins &&
            saved.DayMenu().SequenceEqual(owned) && saved.lastDayDish == game.lastDayDish,
            "all shop purchases and featured order survive reload without old progression");
        var opening = Shift(saved, 17, new DaySkill(DaySkillKind.Promote, 25));
        opening.Tick(2.5f);
        var featured = opening.queue[0];
        Check(saved.dishes[featured.orders[0]].id == saved.lastDayDish, "featured order after reload");
        Check(opening.NextPrice == (featured.orders.Sum(saved.DayDishPrice) * 125 + 50) / 100 + featured.QuantityBonus,
            "promotion uses day prices after reload");
        opening.Tick(DayService.DurationSeconds);
        saved.RecordDay(opening);
        Check(string.IsNullOrEmpty(saved.lastDayDish) && saved.DayMenu().SequenceEqual(owned),
            "only the featured order expires at closing");

        var seen = new System.Collections.Generic.HashSet<int>();
        for (int day = 1; day <= 4; day++)
        for (int seed = 0; seed < 48; seed++)
        {
            var s = WithCashier(Simulation(saved, day, Array.Empty<DaySkill>(), new Random(100 * day + seed)));
            s.Tick(17);
            while(s.queue.Count>0)
            {
                var guest=s.queue[0];
                seen.UnionWith(guest.orders);
                ServeShopTicket(saved, s, guest);
            }
        }
        var sizes = new System.Collections.Generic.HashSet<int>();
        bool lastRow = false;
        foreach (int day in new[] { 1, 2, 3, 6, 7, 14, 15, 30 })
        for (int seed = 0; seed < 24; seed++)
        {
            var s = WithCashier(Simulation(saved, day, Array.Empty<DaySkill>(), new Random(seed)));
            int nobleCount = 0;
            Check(s.GridSize == 3, "every day starts small");
            while (!s.Ended)
            {
                s.Tick(6);
                if (s.queue.Count == 0) continue;
                var front = s.queue[0];
                sizes.Add(s.GridSize);
                if(s.NobleActive)
                {
                    Check(day>=3 && ++nobleCount==1 && s.GridSize==(day>=7 && day%2==1?6:5), "exclusive noble board");
                    Check(s.queue.Count<2 || !s.Prioritize(s.queue[1]), "noble service locks the queue");
                }
                else Check(s.GridSize<=4,"regular guests use small boards");
                Check(s.cells.Length == s.GridSize * s.GridSize && !s.Adjacent(s.GridSize - 1, s.GridSize),
                    "square grid without row wrapping");
                for (int slot = 0; slot < front.orders.Length; slot++)
                    lastRow |= s.Hint(slot).Any(tile => tile >= 32);
                for (int slot = 0; slot < front.orders.Length; slot++)
                    Check(s.Submit(front.id, s.Hint(slot), slot), "solvable throughout the shift");
                Check(s.GridSize <= 4 || s.queue.Count > 0, "no empty challenge");
            }
        }
        Check(sizes.SetEquals(new[] { 3, 4, 5, 6 }) && lastRow, "all sizes and routes beyond 32 tiles");
        var swap = WithCashier(Simulation(saved, 15, Array.Empty<DaySkill>(), new Random(0)));
        swap.Tick(17);
        swap.served = 12;
        swap.Tick(45);
        Check(swap.queue.Count >= 2, "waiting guests for swap test");
        Check(swap.GridSize<=4 && swap.Prioritize(swap.queue[1]) && swap.GridSize<=4,
            "switching regular guests keeps small boards");
        Check(seen.SetEquals(owned), "every unlocked recipe can appear outside the featured order");
        Console.WriteLine("PASS DayService: 55 rising prices and saving targets, four opening days, normal and shortcut routes, 60 random dishes");
    }

    static void ServeShopTicket(Diner game, DayService service, DayGuest guest)
    {
        int wallet = game.coins;
        int due = guest.orders.Sum(game.DayDishPrice);
        if(guest.drink && service.day>=4) due+=(due+2)/5;
        if(guest.noble) due*=2;
        else due+=(guest.price * (guest.orders.Length - 1) + 2) / 4;
        var board = service.cells.ToArray();
        Check(service.queue[0] == guest && service.NextPrice == due && guest.orders.Length >= 1 &&
            guest.orders.Length <= 3 && guest.orders.Distinct().Count() == guest.orders.Length, "valid shop ticket");
        for (int slot = 0; slot < guest.orders.Length; slot++)
        {
            var dish = game.dishes[guest.orders[slot]];
            var route = service.Hint(slot);
            bool usesShortcut = service.shortcutReady && dish.ingredients.Length > 2;
            float expectedCooldown = usesShortcut ? 14 : service.shortcutLeft;
            Check(route != null && route.Length == (usesShortcut ? 2 : dish.ingredients.Length) &&
                route.All(i => i >= 0 && i < service.cells.Length), "hint length and bounds for " + dish.id);
            for (int k = 1; k < route.Length; k++)
            {
                int a = route[k - 1], b = route[k];
                Check(service.Adjacent(a, b), "orthogonal hint for " + dish.id);
            }
            var types = route.Select(i => service.cells[i]).ToArray();
            Check(types.Distinct().Count() == route.Length && types.All(i => dish.ingredients.Any(p => p.index == i)),
                "matching ingredient types for " + dish.id);
            Check(service.Submit(guest.id, route, slot) && guest.done[slot] && guest.done.Count(x => x) == slot + 1 &&
                service.shortcutLeft == expectedCooldown, "serve only the requested slot for " + dish.id);
            if (slot + 1 < guest.orders.Length)
                Check(service.cells.SequenceEqual(board), "partial order keeps the board for " + dish.id);
        }
        Check(game.coins == wallet + due && !service.cells.SequenceEqual(board),
            "mixed menu ticket pays once and refreshes the board immediately");
    }

    static void TestBoardRefresh(Diner source)
    {
        var game = NewGame(source);
        var solo = Shift(game, 5);
        solo.Tick(2.5f);
        ServeShopTicket(game, solo, solo.queue.Single());
        Check(solo.served == 1 && solo.queue.Count == 0 && solo.Hint(0) == null,
            "last payment refreshes even an empty counter");
        solo.Tick(7);
        ServeShopTicket(game, solo, solo.queue[0]);

        // Seed 246 opens with three dishes. The assistant makes the first and the
        // last, leaving the shortcut ready for whoever advances from the queue.
        var line = Shift(game, 246, new DaySkill(DaySkillKind.Assist, 20),
            new DaySkill(DaySkillKind.Shortcut, 14));
        line.Tick(2.5f);
        var first = line.queue.Single();
        var board = line.cells.ToArray();
        line.Tick(14.5f);
        Check(line.assists == 1 && first.done[0] && line.queue.Count == 3 && line.cells.SequenceEqual(board),
            "automatic partial dish and new arrivals leave the board intact");
        Check(line.Submit(first.id, new[] { 2, 5, 4 }, 1) && first.done[1] && line.shortcutReady &&
            line.cells.SequenceEqual(board), "full salad keeps the same board and shortcut");
        var next = line.queue[1];
        line.Tick(line.assistLeft);
        Check(line.assists == 2 && line.served == 1 && line.queue[0] == next && line.shortcutReady &&
            !line.cells.SequenceEqual(board), "automatic last dish refreshes before the next customer plays");
        ServeShopTicket(game, line, next);
        ServeShopTicket(game, line, line.queue.Single());
        Check(line.queue.Count == 0 && line.served == 3, "shortcut and normal hints work on consecutive new boards");
        Console.WriteLine("PASS DayService: board persists through partial orders and refreshes on manual or automatic payment");
    }

    static void TestArrivals(Diner diner)
    {
        var plain = Shift(diner, 35);
        var welcome = Shift(diner, 35, new DaySkill(DaySkillKind.Welcome, 6),
            new DaySkill(DaySkillKind.Soothe, 50));
        var fast = Shift(diner, 35, new DaySkill(DaySkillKind.Attract, 40));
        foreach (var s in new[] { plain, welcome, fast }) s.Tick(17);
        float Arrival(DayGuest g) => 17 - (g.patience - g.remaining);
        float first = Arrival(plain.queue[0]);
        for (int i = 0; i < 3; i++)
        {
            var guest = plain.queue[i];
            var greeted = welcome.queue[i];
            Check(greeted.patience == guest.patience + 6 && Near(greeted.remaining, guest.remaining + 6),
                "welcome extends both initial patience and cap");
            Check(Near(Arrival(fast.queue[i]), first + (Arrival(guest) - first) * .6f),
                "attract shortens only subsequent intervals");
        }
        var head = welcome.queue[0];
        welcome.Tick(head.remaining);
        Check(head.soothed && Near(head.remaining, head.patience / 2), "soothe uses welcome cap");
    }

    static void TestAutomaticAssist(Diner diner)
    {
        // Seed 5 opens with two single-dish tickets, a burger then a soup.
        var s = Shift(diner, 5, new DaySkill(DaySkillKind.Assist, 20),
            new DaySkill(DaySkillKind.Promote, 15), new DaySkill(DaySkillKind.Streak, 3));
        int wallet = diner.coins;
        s.Tick(4.75f);
        int first = s.NextPrice;
        var board = s.cells.ToArray();
        Check(s.assists == 0 && s.assistLeft == .25f && s.queue[0].orders.Length == 1 && first == 29,
            "opening grace period and promoted price");
        s.Tick(.25f);
        Check(s.assists == 1 && s.served == 1 && s.assistLeft == 20 && s.queue.Count == 0 &&
            s.earned == first && diner.coins == wallet + first && s.streak == 1 && !s.cells.SequenceEqual(board),
            "single-dish automatic payment immediately refreshes an empty counter");
        s.Tick(19.75f);
        int second = s.NextPrice;
        Check(s.assists == 1 && s.assistLeft == .25f && second == 39, "second price includes streak");
        s.Tick(.25f);
        Check(s.assists == 2 && s.served == 2 && s.streak == 2 && s.earned == first + second &&
            diner.coins == wallet + s.earned, "repeated automatic payment");

        // A short cooldown expires before the next customer arrives at 8.22s.
        var empty = Shift(diner, 5, new DaySkill(DaySkillKind.Assist, 2));
        empty.Tick(2);
        Check(empty.assists == 1 && empty.assistLeft == 2, "first assist respects shorter cooldown");
        empty.Tick(6);
        Check(empty.queue.Count == 0 && empty.assists == 1 && empty.assistLeft == 0, "charged while empty");
        empty.Tick(.5f);
        Check(empty.assists == 2 && empty.served == 2 && empty.assistLeft > 1.5f && empty.assistLeft < 2,
            "charged assistant acts on arrival");

        // Make the first deadline coincide exactly with the first assist.
        var expire = Shift(diner, 5, new DaySkill(DaySkillKind.Assist, 30));
        expire.Tick(2.5f);
        var overdue = expire.queue[0];
        overdue.time = 2.5;
        expire.Tick(2.5f);
        Check(expire.lost == 1 && expire.assists == 0 && !overdue.done[0] && expire.earned == 0,
            "timeout beats simultaneous assist");

        var held = Shift(diner, 246, new DaySkill(DaySkillKind.Assist, 30));
        held.Tick(2.5f);
        var drawing = held.queue[0];
        held.Tick(drawing.remaining, drawing.id);
        Check(!held.queue.Contains(drawing) && !drawing.done.Any(x => x) && held.assists == 1 &&
            held.queue[0].done[0], "stale finger cannot block the next customer");

        // Schedule the sixth assist exactly at closing, five cooldowns after the first.
        var closing = Shift(diner, 246, new DaySkill(DaySkillKind.Assist, (DayService.DurationSeconds - 5) / 5));
        closing.Tick(DayService.DurationSeconds-.25f);
        Check(closing.assists == 5 && closing.assistLeft == .25f && closing.queue.Count > 0,
            "multiple assist deadlines in one long frame");
        int paid = closing.earned;
        closing.Tick(.25f);
        closing.Tick(1);
        Check(closing.Ended && closing.assists == 5 && closing.earned == paid, "closing beats simultaneous assist");

        var skills = new[] { new DaySkill(DaySkillKind.Assist, 12), new DaySkill(DaySkillKind.Tea, 3),
            new DaySkill(DaySkillKind.Streak, 4) };
        var single = Shift(diner, 246, skills);
        var frames = Shift(diner, 246, skills);
        int start = diner.coins;
        single.Tick(DayService.DurationSeconds+4);
        diner.coins = start;
        for (int i = 0; i < DayService.DurationSeconds*60; i++) frames.Tick(1f / 60);
        Check(frames.Ended && single.Ended && single.assists == 13 && single.assists == frames.assists &&
            single.served == frames.served && single.lost == frames.lost && single.earned == frames.earned &&
            single.penalty == frames.penalty && diner.coins == start + frames.NetEarned,
            "assist schedule and payments independent of frame rate");
    }

    static void TestTea(Diner diner)
    {
        // Seed 246 starts with ramen, salad and burger. Leave ramen for the assistant.
        var s = Shift(diner, 246, new DaySkill(DaySkillKind.Tea, 3), new DaySkill(DaySkillKind.Assist, 30));
        s.Tick(2.5f);
        var front = s.queue[0];
        s.Tick(14.5f, front.id);
        Check(s.assists == 0 && s.assistLeft == 0 && !front.done.Any(x => x) && s.queue.Count == 3,
            "drag protects unfinished dishes while cooldown and arrivals advance");
        var waiting = s.queue.Skip(1).ToArray();
        var before = waiting.Select(g => g.remaining).ToArray();
        float original = front.remaining;
        void CheckTea(int dishes, float elapsed = 0)
        {
            Check(front.remaining == original, "tea excludes current guest");
            for (int i = 0; i < waiting.Length; i++)
                Check(Near(waiting[i].remaining, Math.Min(waiting[i].patience, before[i] + dishes * 3) - elapsed),
                    "tea per dish for each waiting guest, capped at full patience");
        }
        Check(!s.Submit(front.id, new[] { 2, 5, 4, 1, 0 }), "tea rejects bad chain");
        CheckTea(0);
        Check(s.Submit(front.id, new[] { 2, 5, 4, 3, 6 }) && s.earned == 0, "tea on two dishes");
        CheckTea(2);
        s.Tick(.25f);
        Check(s.assists == 1 && s.assistLeft == 29.75f && s.served == 1 && s.streak == 0,
            "charged assistant finishes remaining dish at start of released frame");
        CheckTea(3, .25f);
    }

    static void TestStreak(Diner diner)
    {
        var reward = new DaySkill(DaySkillKind.Streak, 3);
        var s = Shift(diner, 246, reward, new DaySkill(DaySkillKind.Promote, 15));
        Check(s.NextPrice == 0, "empty queue has no price");
        s.Tick(17);
        int wallet = diner.coins;
        for (int n = 0; n < 7; n++)
        {
            if (s.queue.Count == 0) s.Tick(7);
            var guest = s.queue[0];
            int basePrice = (guest.orders.Sum(i => diner.dishes[i].salePrice) * 115 + 50) / 100;
            int due = basePrice + guest.QuantityBonus + (guest.basePrice * Math.Min(n, 5) * 3 + 50) / 100;
            for (int i = 0; i < guest.orders.Length; i++)
            {
                Check(s.streak == Math.Min(n, 5) && s.NextPrice == due && diner.coins == wallet,
                    "next price includes promotion and only completed orders");
                Check(s.Submit(guest.id, s.Hint(i)), "streak order");
            }
            wallet += due;
            Check(diner.coins == wallet && s.served == n + 1, "streak payment and five-stack cap");
        }

        // Use only the ten most expensive dishes to exercise percentage payouts at late-game prices.
        var rich=Diner.NewDayGame();
        rich.Bind(diner.dishes,diner.foods);
        rich.menuEditor=true;
        var premium=Enumerable.Range(0,rich.dishes.Length).OrderByDescending(rich.DayDishPrice).Take(10).ToArray();
        foreach(int i in premium) rich.menu[i]=true;
        foreach(int i in rich.DayMenu().Except(premium).ToArray()) Check(rich.SetListed(i,false),"premium menu");
        var late=WithCashier(Simulation(rich,12,new[]{Diner.DaySkillAt("Jinjin",4)},new Random(246)));
        late.Tick(17);
        for(int n=0;n<7;n++)
        {
            if(late.queue.Count==0) late.Tick(7);
            var ticket=late.queue[0];
            int percent=Math.Min(n,5)*12;
            int multiplier=ticket.noble?2:1;
            int extra=(ticket.basePrice*percent+50)/100;
            int drink=ticket.drink?(ticket.basePrice+2)/5:0;
            int quote=multiplier*(ticket.basePrice+extra+ticket.QuantityBonus+drink);
            int start=rich.coins, prior=late.streakEarned;
            Check(late.StreakPercent==percent && late.NextPrice==quote,"late-game streak preview");
            for(int i=0;i<ticket.orders.Length;i++) Check(late.Submit(ticket.id,late.Hint(i),i),"premium dish");
            Check(rich.coins==start+quote && late.streakEarned==prior+multiplier*extra,"late-game streak receipt");
        }

        // Seed 3's third customer runs out of patience before the second one.
        var line = Shift(diner, 3, reward, new DaySkill(DaySkillKind.Soothe, 50));
        line.Tick(17);
        var first = line.queue[0];
        for (int i = 0; i < first.orders.Length; i++)
            Check(line.Submit(first.id, line.Hint(i)), "earn first stack");
        var front = line.queue[0];
        var waiting = line.queue[1];
        line.Tick(waiting.remaining);
        Check(waiting.soothed && line.streak == 1 && line.NextPrice == front.price + front.QuantityBonus + (front.basePrice * 3 + 50) / 100, "soothe preserves streak");
        int before = diner.coins;
        int fee = waiting.orders.Sum(diner.DayDishPrice);
        line.Tick(waiting.remaining);
        Check(line.lost == 1 && line.queue[0] == front && !line.queue.Contains(waiting) && line.streak == 0 &&
            line.NextPrice == front.price + front.QuantityBonus && line.penalty == fee && diner.coins == before - fee,
            "timeout in the back charges its own ticket and resets the front quote");
    }

    static void TestShortcut(Diner diner)
    {
        var skill = new DaySkill(DaySkillKind.Shortcut, 14);
        var plain = Shift(diner, 246);
        plain.Tick(17);
        Check(!plain.shortcutReady && float.IsPositiveInfinity(plain.shortcutLeft) &&
            !plain.Submit(1, new[] { 0, 1 }), "shortcut not equipped");
        var s = Shift(diner, 246, skill);
        Check(!s.shortcutReady && s.shortcutLeft == 0, "shortcut requires a customer");
        s.Tick(17);
        var guest = s.queue[0];
        Check(s.shortcutReady && s.Hint(0).Length == 2, "shortcut ready automatically on arrival");
        Check(!s.Submit(guest.id, new[] { 6, 7 }) && !s.Submit(guest.id, new[] { 2, 4 }) &&
            !s.Submit(guest.id, new[] { 0, 0 }) && !s.Submit(guest.id + 1, s.Hint(0)) &&
            s.shortcutReady && s.shortcutLeft == 0 && !guest.done.Any(x => x), "invalid pairs do not consume shortcut");
        Check(s.Submit(guest.id, new[] { 0, 1, 2 }) && s.shortcutReady && s.shortcutLeft == 0,
            "three ingredients preserve shortcut");
        Check(s.Submit(guest.id, new[] { 5, 4 }) && guest.done.Count(x => x) == 2 && !s.shortcutReady &&
            s.shortcutLeft == 14 && s.earned == 0 && s.assists == 0, "pair makes one dish without assist");
        s.Tick(13.5f);
        Check(!s.shortcutReady && Near(s.shortcutLeft, .5f) && s.Hint(2).Length == 3 &&
            !s.Submit(guest.id, new[] { 6, 3 }), "shortcut cooling requires a full recipe");
        s.Tick(.5f);
        Check(s.shortcutReady && s.Hint(2).Length == 2 && s.Submit(guest.id, new[] { 6, 3 }) &&
            s.served == 1 && !s.shortcutReady && s.shortcutLeft == 14, "shortcut cooldown carries to next customer");

        var chain = Shift(diner, 246, skill, new DaySkill(DaySkillKind.Assist, 30));
        chain.Tick(2.5f);
        Check(chain.Submit(1, new[] { 2, 5, 4, 3, 6 }) &&
            chain.shortcutReady && chain.shortcutLeft == 0, "normal chain preserves shortcut");
        chain.Tick(2.5f);
        Check(chain.assists == 1 && chain.queue.Count == 0 && !chain.shortcutReady && chain.shortcutLeft == 0,
            "automatic assist does not consume shortcut");
        chain.Tick(5);
        Check(chain.shortcutReady && chain.Hint(0).Length == 2, "shortcut ready for next customer");
        chain.Tick(DayService.DurationSeconds);
        Check(!chain.shortcutReady && chain.NextPrice == 0, "shortcut ends at close");

        var selected = Shift(diner, 2, skill);
        selected.Tick(17);
        var order = selected.queue[0];
        int selectedSoup = Array.FindIndex(order.orders, i => diner.dishes[i].id == "moon_potato_soup");
        Check(selectedSoup > 0 && selected.shortcutReady &&
            selected.Submit(order.id, new[] { 2, 5 }, selectedSoup) && order.done[selectedSoup] && !order.done[0],
            "highlighted recipe wins an ambiguous two-ingredient stroke");

        // The salad and soup share tomato and egg. Each hint must serve its own slot.
        for (int day = 1; day <= 4; day++)
        {
            var pair = WithCashier(Simulation(diner, day, new[] { skill }, new Random(2)));
            pair.Tick(17);
            var first = pair.queue[0];
            int soup = Array.FindIndex(first.orders, i => diner.dishes[i].id == "moon_potato_soup");
            Check(soup > 0 && pair.shortcutReady && pair.Submit(first.id, pair.Hint(soup)) &&
                first.done[soup] && !first.done[0], "unambiguous shortcut hint on rotation " + day);
        }
    }

    static Diner Reload(Diner game)
    {
        var json = new System.Web.Script.Serialization.JavaScriptSerializer();
        var saved = json.Deserialize<Diner>(json.Serialize(game));
        saved.Bind(game.dishes, game.foods);
        saved.Configure(game.rules);
        return saved;
    }

    static void WorkUntilClosing(DayService service)
    {
        while (!service.Ended)
        {
            foreach (var guest in service.queue.ToArray())
                for (int i = 0; i < guest.orders.Length; i++)
                    if (!guest.done[i]) Check(service.Submit(guest.id, service.Hint(i), i), "serve before closing");
            service.Tick(5);
        }
    }

    static void TestFirstHire(Diner source)
    {
        var game = NewGame(source);
        Check(game.DrawPrice == 500, "day mode sets the recruitment price before the first draw");
        var team = game.BindDayCrew();
        Check(game.coins == 0 && game.DrawPrice == 500 && game.roster.Count == 0 &&
            team.Length == 3 && team.All(h => h == null) && game.dayCrew.All(id => id == string.Empty),
            "new day-service restaurant has no coins and three empty slots");
        game = Reload(game);
        team = game.BindDayCrew();
        Check(game.roster.Count == 0 && team.All(h => h == null) && game.DaySkills().SequenceEqual(new DaySkill[3]),
            "empty lineup survives reload without a free helper");

        Check(game.Draw() == null && game.Recruit(1) == null && game.coins == 0 && game.roster.Count == 0,
            "no free recruitment on the first night");
        var shortByOne = Reload(game);
        shortByOne.BindDayCrew();
        shortByOne.coins = game.DrawPrice - 1;
        Check(shortByOne.DrawPrice == 500 && shortByOne.Draw() == null && shortByOne.Recruit(1) == null &&
            shortByOne.coins == game.DrawPrice - 1 && shortByOne.roster.Count == 0,
            "one coin short cannot buy a helper");
        var solo = Shift(game, 246, game.DaySkills());
        solo.Tick(17);
        var order = solo.queue[0];
        int price = order.orders.Sum(i => game.dishes[i].salePrice) + order.QuantityBonus;
        Check(solo.assists == 0 && !solo.shortcutReady && solo.NextPrice == price &&
            !solo.Submit(order.id, new[] { 0, 1 }) &&
            solo.Submit(order.id, new[] { 0, 1, 2, 5, 4, 3, 6 }) && game.coins == price,
            "working alone pays the full unboosted price");
        WorkUntilClosing(solo);
        game.RecordDay(solo);
        Check(solo.served > 2 && game.coins == solo.earned && solo.earned >= game.DrawPrice &&
            solo.penalty == 0 && game.roster.Count == 0, "working alone earns enough for the first paid hire");

        // Seed 37 recruits Luma, then Motuan. Put the first hire in the last slot.
        var rng = new Random(37);
        var first = game.Draw(rng);
        int change = solo.earned - game.DrawPrice;
        Check(first?.id == "Luma" && game.roster.Single() == first && game.coins == change && team.All(h => h == null),
            "service earnings buy one helper, still unassigned");
        Check(game.EquipHelper(first, 2) && !game.EquipHelper(first, 0) && team[2] == first &&
            game.dayCrew.SequenceEqual(new[] { "", "", first.id }), "assign to any empty slot only once");
        game = Reload(game);
        team = game.BindDayCrew();
        Check(team[0] == null && team[1] == null && team[2] == game.roster.Single() &&
            game.DaySkills().Select(s => s.power).SequenceEqual(new[] { 0, 0, 40 }), "single helper stays in slot three");
        game.dayCrew = new[] { "Unknown", "Yan", first.id };
        team = game.BindDayCrew();
        Check(game.roster.Count == 1 && team[0] == null && team[1] == null && team[2].id == first.id &&
            game.dayCrew.SequenceEqual(new[] { "", "", first.id }), "unknown and unowned entries leave gaps");

        var one = Shift(game, 246, game.DaySkills());
        one.Tick(17);
        Check(one.assists == 1 && !one.shortcutReady && one.queue[0].done[0] &&
            one.Submit(one.queue[0].id, new[] { 2, 5, 4, 3, 6 }) && game.coins == change + price,
            "one paid helper works from the last slot without other bonuses");
        WorkUntilClosing(one);
        game.RecordDay(one);
        int before = game.coins;
        var second = game.Draw(rng);
        Check(second?.id == "Motuan" && game.coins == before - game.DrawPrice && game.EquipHelper(second, 0),
            "service proceeds fund a second hire");
        game = Reload(game);
        team = game.BindDayCrew();
        Check(game.roster.Count == 2 && team[0].id == second.id && team[1] == null && team[2].id == first.id &&
            game.DaySkills().Select(s => s.power).SequenceEqual(new[] { 30, 0, 40 }), "two hires retain middle gap");
        var two = Shift(game, 246, game.DaySkills());
        two.Tick(17);
        Check(two.assists == 1 && two.shortcutReady && two.Submit(two.queue[0].id, two.Hint(1)) &&
            two.shortcutLeft == 30 && two.Hint(2).Length == 3, "two automatic skills with an empty middle slot");
        Console.WriteLine("PASS DayService: empty save, 500-coin recruitment and partial lineups");
    }

    static void TestDayUpgrades(Diner source)
    {
        var game = NewGame(source);
        game.BindDayCrew();
        var costs = game.rules.dayUpgradeCoins;
        game.coins = 12 * game.DrawPrice + costs[0];
        // Repeat the same roll to target Luma, including when the second hire is protected.
        RecruitResult Roll() => game.Recruit(1, new Random(37)).Single();
        var first = Roll();
        var hero = first.hero;
        Check(hero.id == "Luma" && first.grade == 0 && first.points == 0 && hero.dayPoints == 0 &&
            game.EquipHelper(hero, 0) && Roll().hero != hero && game.roster.Count == 2, "first two hires are distinct");
        for (int i = 1; i <= 10; i++)
        {
            var repeat = Roll();
            Check(repeat.hero == hero && repeat.grade == 0 && repeat.points == 1 && hero.dayPoints == i &&
                hero.points == 0 && game.DayGrade(hero) == 0 && game.DaySkills()[0].power == 40,
                "duplicates give one point without upgrading");
            if (i == 9)
                Check(!game.UpgradeDayHero(hero) && hero.dayPoints == 9 && game.coins == costs[0] + game.DrawPrice,
                    "nine points cannot buy an upgrade");
        }
        var preview = new Employee { id = hero.id, spec = hero.spec, dayLevel = 1, dayPoints = 10 };
        Check(!game.UpgradeDayHero(preview) && preview.dayPoints == 10 && game.coins == costs[0], "unowned upgrade");
        game.coins--;
        Check(!game.UpgradeDayHero(hero) && hero.dayPoints == 10 && game.coins == costs[0] - 1, "one coin short");
        game.coins++;
        Check(game.UpgradeDayHero(hero) && hero.dayPoints == 0 && game.coins == 0 && game.DaySkills()[0].power == 35,
            "exact payment upgrades an equipped hero");
        game.coins = game.DrawPrice + costs[1];
        hero.dayPoints = 32;
        var card = Roll();
        Check(card.hero == hero && card.grade == 0 && card.points == 1 && game.DayGrade(hero) == 1 &&
            game.UpgradeDayHero(hero) && game.coins == 0 && hero.dayPoints == 3, "common duplicate and point carryover");
        game = Reload(game);
        hero = game.BindDayCrew()[0];
        Check(hero.id == "Luma" && hero.dayPoints == 3 && game.DayGrade(hero) == 2 &&
            game.DaySkills()[0].power == 30 && game.coins == 0, "paid grade and spare points survive reload");
    }

    static void TestCrew(Diner source)
    {
        var game = new Diner();
        game.Bind(source.dishes, source.foods);
        game.Configure(source.rules);
        var old = new Employee { id = game.rules.units.First(u => u.quality == 0).id };
        game.roster.Add(old);
        game.Configure(source.rules);
        int quality = old.spec.quality;
        old.rank = 1;
        old.points = game.rules.points[quality];
        game.BindDayCrew();
        Check(game.DrawPrice == 500 && game.DayGrade(old) == quality + 2 && old.dayPoints == 0 &&
            old.points == game.rules.points[quality], "old automatic grade retained without reusing expedition points");
        old.points = 0;
        game = Reload(game);
        game.BindDayCrew();
        Check(game.DayGrade(game.roster.Single()) == quality + 2, "legacy grade migrates only once");
        game.coins = game.DrawPrice;
        Check(game.Recruit(1, new Random(23))?.Length == 1 && game.coins == 0,
            "exact day price buys one helper through the recruitment screen");

        game = NewGame(source);
        game.BindDayCrew();
        var rng = new Random(23);
        game.coins = 100 * game.DrawPrice;
        for (int i = 0; i < 10; i++)
            Check(game.Recruit(10, rng).All(card => card.grade == 0), "only common cards in a batch");
        Check(game.roster.Count == 8 && game.coins == 0 && game.Draw(rng) == null &&
            game.roster.All(h => h.dayLevel == 1 && h.points == 0) && game.roster.Sum(h => h.dayPoints) == 92,
            "all eight heroes start common and keep their own duplicate points");
        Employee Hero(string id) => game.roster.Single(h => h.id == id);

        void CheckSkill(string id, DaySkillKind kind, string name, int basePower, int step)
        {
            var hero = Hero(id);
            int maxGrade = game.rules.qualityNames.Length - 1;
            for (int grade = 0; grade <= maxGrade; grade++)
            {
                var skill = game.SkillFor(hero);
                Check(skill.kind == kind && skill.name == name && !string.IsNullOrWhiteSpace(skill.summary) &&
                    !string.IsNullOrWhiteSpace(skill.detail), id + " unique skill and description");
                Check(skill.timed == (kind == DaySkillKind.Assist || kind == DaySkillKind.Shortcut),
                    id + " timed skill");
                Check(skill.power == basePower + step * grade, id + " quality scaling");
                if (grade == maxGrade) break;
                game.coins = game.rules.dayUpgradeCoins[grade];
                hero.dayPoints = new[] {10,30,90,270}[grade];
                Check(game.UpgradeDayHero(hero) && game.coins == 0 && hero.dayPoints == 0, id + " upgrade cost");
            }
        }
        CheckSkill("Bobo", DaySkillKind.Soothe, "安抚", 35, 7);
        CheckSkill("Luma", DaySkillKind.Assist, "助攻", 40, -5);
        CheckSkill("Yan", DaySkillKind.Promote, "宣传", 5, 5);
        CheckSkill("AuntGu", DaySkillKind.Welcome, "迎宾", 6, 2);
        CheckSkill("Rongqiu", DaySkillKind.Tea, "续茶", 2, 1);
        CheckSkill("Taoyu", DaySkillKind.Attract, "揽客", 20, 10);
        CheckSkill("Jinjin", DaySkillKind.Streak, "连赏", 4, 2);
        game.coins = 10 * game.DrawPrice;
        Check(game.Recruit(10, rng).All(card => card.hero.id == "Motuan"), "maxed heroes leave the pool");
        CheckSkill("Motuan", DaySkillKind.Shortcut, "巧手", 30, -4);
        var maxed = Hero("Motuan");
        maxed.dayPoints = 10;
        int balance = game.coins = game.rules.dayUpgradeCoins.Last();
        Check(game.DayUpgradeCost(maxed) == 0 && !game.UpgradeDayHero(maxed) && maxed.dayPoints == 10 &&
            game.Draw(rng) == null && game.Recruit(10, rng) == null && game.coins == balance, "full pool prevents charges");
        game.coins = 0;
        Console.WriteLine("PASS DayService: common draws, duplicates, paid upgrades, migration and full collection");

        // Cover zero to three helpers, including gaps between occupied positions.
        var tested = new int[4];
        var options = game.roster.Concat(new Employee[] { null }).ToArray();
        foreach (var a in options)
        foreach (var b in options)
        foreach (var c in options)
        {
            var picks = new[] { a, b, c };
            int count = picks.Count(h => h != null);
            if (picks.Where(h => h != null).Distinct().Count() != count) continue;
            game.dayCrew = picks.Select(h => h?.id ?? string.Empty).ToArray();
            var lineup = game.BindDayCrew();
            var skills = game.DaySkills();
            Check(lineup.SequenceEqual(picks) && skills.SequenceEqual(picks.Select(h =>
                h == null ? default(DaySkill) : game.SkillFor(h))) &&
                skills.Where(s => s.power > 0).Select(s => s.kind).Distinct().Count() == count,
                "distinct skills survive any seating order");
            var service = Shift(game, 246, skills);
            service.Tick(17);
            var guest = service.queue[0];
            int due = service.NextPrice;
            bool assist = skills.Any(s => s.kind == DaySkillKind.Assist);
            bool shortcut = skills.Any(s => s.kind == DaySkillKind.Shortcut);
            Check(service.assists == (assist ? 1 : 0) && guest.done[0] == assist &&
                service.shortcutReady == shortcut && float.IsPositiveInfinity(service.assistLeft) == !assist &&
                float.IsPositiveInfinity(service.shortcutLeft) == !shortcut, "automatic skills follow lineup");
            for (int i = 0; i < guest.done.Length; i++)
                if (!guest.done[i]) Check(service.Submit(guest.id, service.Hint(i), i), "lineup route");
            Check(service.served == 1 && service.earned == due && game.coins == due, "lineup payout");
            game.coins = 0;
            tested[count]++;
        }
        Check(tested.SequenceEqual(new[] { 1, 24, 168, 336 }), "all zero- to three-hero permutations");
        Console.WriteLine("PASS DayService: 56 teams in all 336 seating orders plus 193 incomplete lineups");

        game.dayCrew = new[] { "Yan", "Yan", "Luma" };
        var team = game.BindDayCrew();
        Check(team[0] == Hero("Yan") && team[1] == null && team[2] == Hero("Luma") &&
            game.dayCrew.SequenceEqual(new[] { "Yan", "", "Luma" }), "clear duplicates without shifting later positions");
        game.dayCrew = new[] { "AuntGu", "Luma", "Yan" };
        team = game.BindDayCrew();
        Check(team.Select(h => h.id).SequenceEqual(new[] { "AuntGu", "Luma", "Yan" }) &&
            game.DaySkills().Select(s => s.kind).SequenceEqual(new[] {
                DaySkillKind.Welcome, DaySkillKind.Assist, DaySkillKind.Promote }), "old crew picks up unique effects");
        var legacy = new[] { "AuntGu", "Motuan", "Jinjin" };
        game.dayCrew = legacy.ToArray();
        team = game.BindDayCrew();
        Check(team.Select(h => h.id).SequenceEqual(legacy), "legacy lineup retained");
        var unowned = new Employee { id = "Luma", spec = Hero("Luma").spec };
        Check(!game.EquipHelper(Hero("AuntGu"), 1) && !game.EquipHelper(unowned, 0) &&
            !game.EquipHelper(Hero("Bobo"), -1) && !game.EquipHelper(Hero("Bobo"), 3) &&
            !game.EquipHelper(null, 1) && game.dayCrew.SequenceEqual(legacy) &&
            team.Select(h => h.id).SequenceEqual(legacy), "invalid assignments leave both lineups intact");
        // The old implementation restricted these three helpers to the same slot.
        Check(game.EquipHelper(Hero("Rongqiu"), 0) && game.EquipHelper(Hero("AuntGu"), 1) &&
            game.EquipHelper(Hero("Bobo"), 2), "three formerly competing helpers can serve together");
        var equipped = new[] { "Rongqiu", "AuntGu", "Bobo" };
        Check(game.dayCrew.SequenceEqual(equipped) && team.Select(h => h.id).SequenceEqual(equipped), "free slot order");
        var shift = WithCashier(Simulation(game, 1, game.DaySkills(), rng));
        shift.Tick(17);
        Check(shift.assists == 0 && !shift.shortcutReady && float.IsPositiveInfinity(shift.assistLeft) &&
            float.IsPositiveInfinity(shift.shortcutLeft), "unequipped timed skills unavailable");
        int[] order = shift.queue[0].orders;
        for (int i = 0; i < order.Length; i++) shift.Submit(1, shift.Hint(i));
        shift.Tick(DayService.DurationSeconds);
        game.RecordDay(shift);
        var saved = Reload(game);
        var loaded = saved.BindDayCrew();
        Check(saved.daysClosed == 1 && saved.lastServed == 1 && saved.lastEarned == shift.earned &&
            saved.lastPenalty == shift.penalty && saved.lastEarned - saved.lastPenalty == saved.coins &&
            saved.lastLost > 0 && loaded.Select(h => h.id).SequenceEqual(game.dayCrew),
            "saved daily report and lineup");
    }
}
