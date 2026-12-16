using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using CosmicKitchen;
partial class DinerCheck
{
    static void Check(bool ok, string name) { if (!ok) throw new Exception(name); }
    static JavaScriptSerializer json = new JavaScriptSerializer();
    static T Data<T>(string name) => json.Deserialize<T>(File.ReadAllText("Assets/Configs/Resources/RestaurantConfig/" + name + ".json"));
    static readonly int drawPrice=Data<Expedition>("Expedition").drawPrice;
    static Diner New(int cooks=1)
    {
        var game = new Diner{chefs=cooks};
        game.Bind(Data<RecipeBook>("Menu").rows, Data<Pantry>("Ingredients").rows);
        return game;
    }
    static void TestManual()
    {
        Diner Ticket(int floor=1,int dish=0)
        {
            var d=New();
            d.spawn=999;
            d.guests.Add(new Customer{id=1,level=floor,floor=floor,x=12,dish=dish,patience=90,phase=Phase.Queue});
            return d;
        }
        void SelectAll(Diner d)
        {
            for(int i=0;i<d.dishes[d.PlayerOrder().dish].ingredients.Length;i++)d.SelectIngredient(i);
        }
        var auto=Ticket();
        for(int i=0;i<50;i++)auto.Step(.05f,false,true);
        Check(auto.guests[0].phase==Phase.Queue,"manual opportunity");
        for(int i=0;i<13;i++)auto.Step(.05f,false,true);
        Check(auto.guests[0].phase==Phase.Cooking&&!auto.TakeOrder(auto.guests[0]),"chef locked");
        var d=Ticket();
        var g=d.guests[0];
        Check(d.TakeOrder(g)&&!d.TakeOrder(g),"exclusive claim");
        d.SelectIngredient(0);
        d.Step(.05f,true);
        Check(g.phase==Phase.Queue&&d.stock.Sum()==4,"requires full recipe");
        d.SelectIngredient(0);
        SelectAll(d);
        d.Step(.05f,true);
        float remaining=g.time;
        Check(g.phase==Phase.Cooking&&g.chef<0&&d.stock.Sum()==0,"charge once");
        d.Step(.1f);
        Check(g.time==remaining,"release pauses");
        var copy=json.Deserialize<Diner>(json.Serialize(d));
        copy.Bind(d.dishes,d.foods);
        Check(copy.CanCook(copy.PlayerOrder())&&copy.PlayerOrder().time==remaining,"resume");
        copy.ReturnOrder();
        copy.Step(.05f);
        Check(copy.guests[0].chef==0&&copy.guests[0].time==remaining&&copy.coins==100,"chef inherits prepaid work");
        for(int i=0;i<60;i++)d.Step(.05f,true);
        Check(g.phase==Phase.Eating&&d.playerOrderId==0&&d.coins==100,"direct meal");
        for(int i=0;i<150;i++)d.Step(.05f);
        Check(d.completed==1&&d.coins==118,"meal payment once");
        var high=Ticket(2);
        high.level=20;
        Check(high.PlayerSpeed>d.PlayerSpeed,"level multiplier");
        high.TakeOrder(high.guests[0]);SelectAll(high);
        for(int i=0;i<32;i++)high.Step(.05f,true);
        Check(high.guests[0].phase==Phase.Ready,"upstairs requires service");
        high.staff.Add(new Server{floor=1,x=78});
        for(int i=0;i<500;i++)high.Step(.05f);
        Check(high.completed==1&&high.coins==118,"manual delivery");
        var lost=Ticket();
        lost.TakeOrder(lost.guests[0]);SelectAll(lost);
        lost.Step(.05f,true);lost.guests[0].patience=.01f;lost.Step(.05f,true);
        Check(lost.missed==1&&lost.stock.Sum()==0&&lost.playerOrderId==0&&lost.coins==100,"manual timeout");
        for(int i=0;i<d.dishes.Length;i++)
        {
            var recipe=Ticket(1,i);
            recipe.coins=100000;
            foreach(var p in recipe.dishes[i].ingredients)recipe.DiscoverIngredient(p.ingredientId);
            recipe.UnlockSupply();
            recipe.TakeOrder(recipe.guests[0]);SelectAll(recipe);
            Check(recipe.CanCook(recipe.PlayerOrder()),"select "+i);
            recipe.Step(.05f,true);
            Check(recipe.guests[0].prepared&&recipe.stock.All(n=>n>=0),"prepare "+i);
        }
        Console.WriteLine("PASS player cooking, 60 recipes");
    }
    static bool Recruit(Diner d,bool chef)
    {
        if(!d.CanDeploy(chef))return false;
        if(d.coins<drawPrice)return false;
        d.coins-=drawPrice;
        var c=new Employee{chef=chef};
        d.roster.Add(c);
        return d.Toggle(c,1);
    }
    static void TestCards()
    {
        var d=New(0);
        Check(d.roster.Count==0 && d.DailyWage==0,"empty restaurant");
        d.Offline(1); d.Offline(300);
        Check(d.pendingCoins==0&&d.pendingXp==0,"no free offline revenue");
        d.Configure(Data<Expedition>("Expedition"));
        var c=d.Draw();
        Check(c.slot==-1 && d.chefs==0 && d.coins==20 && d.Draw()==null,"draw to collection");
        Check(c.skin>=0 && c.skin<d.rules.units.Length && c.spec==d.rules.units[c.skin] && !c.spec.boss && !c.spec.monster,"mixed pool skin");
        // Use fixed roles for the independent shift and payroll tests.
        c.chef=true;c.skin=0;c.spec=null;
        Check(d.Toggle(c,300)&&d.chefs==1,"deploy");
        d.Payroll(43500);
        Check(d.coins==0 && d.Arrears==10,"half day");
        d.Earn(300,0);
        d.Offline(86700);d.Offline(86700);
        Check(d.coins==260 && d.Arrears==0,"one full day");
        foreach(var p in d.dishes[0].ingredients)Check(d.Buy(p.index,p.quantity),"restock after offline");
        d.spawn=999;
        var g=new Customer{id=1,level=1,dish=0,phase=Phase.Queue,patience=90};
        d.guests.Add(g);d.Step(.05f);
        float t=g.time;d.Step(.1f);
        Check(Math.Abs(t-g.time-.1)<.001,"cook speed");
        d.Toggle(c,86700);
        Check(g.prepared && g.phase==Phase.Queue && g.chef==-1 && d.DailyWage==0,"preserve cooking");
        var w=new Employee();d.roster.Add(w);
        Check(!d.Toggle(w,86700),"floor gate");
        d.level=5;
        Check(d.Toggle(w,86700),"server");
        var server=d.staff[0];
        server.x=0;server.Approach(1,70,.1f);
        Check(Math.Abs(server.x-4.2)<.001,"movement");
        server.carrying=true;server.job=1;g.phase=Phase.Serving;
        d.Toggle(w,86700);
        Check(g.phase==Phase.Ready && d.staff.Count==0,"return dish");
        d.Toggle(c,86700);
        var saved=json.Deserialize<Diner>(json.Serialize(d));saved.Bind(d.dishes,d.foods);
        Check(saved.chefs==1 && saved.CookSkin(0)==0 && saved.roster.Count==2 && saved.DailyWage==60,"save roster");
        Console.WriteLine("PASS cards, payroll, deployment, speed, handoff, save");
    }
    static void TestShop()
    {
        var d=New(0);
        Check(!d.autoSupply && d.discovered.Count(x=>x)==3 && !d.UnlockSupply(),"starter pantry");
        Check(!d.Buy(3,1)&&!d.Unlock(1)&&!d.Buy(0,-1)&&!d.Buy(1,int.MaxValue)&&d.coins==100,"locked and invalid purchases");
        Check(!d.DiscoverIngredient("unknown") && d.DiscoverIngredient("flour") && !d.DiscoverIngredient("flour") && !d.Unlock(1),"exploration");
        d.level=2;
        Check(d.DiscoverIngredient("beef") && d.Unlock(1) && d.Buy(3,10) && d.coins==65 && d.stock[3]==10,"shop and menu");
        d=New(0);
        d.spawn=999;
        Array.Clear(d.stock,0,d.stock.Length);
        d.guests.Add(new Customer{id=1,level=1,phase=Phase.Queue,patience=80});
        d.Step(.05f);
        Check(!d.guests[0].prepared && d.coins==100,"no automatic purchase");
        Check(d.TakeOrder(d.guests[0]),"claim shortage");
        for(int i=0;i<3;i++)d.SelectIngredient(i);
        Check(!d.CanCook(d.PlayerOrder()),"no free cooking");
        d.coins=0;
        Check(d.StarterAid() && !d.StarterAid() && d.CanCook(d.PlayerOrder()),"manual rescue");
        d.Step(.05f,true);
        d.chefs=1;
        d.coins=999;
        Check(!d.UnlockSupply() && d.coins==999,"price");
        d.coins=2000;
        Check(d.UnlockSupply() && !d.UnlockSupply() && d.coins==1000,"once");
        d.guests.Add(new Customer{id=2,level=1,phase=Phase.Queue,patience=80});
        d.Step(.05f);
        Check(d.guests[1].prepared && d.coins==991 && d.stock[0]==0,"paid refill");
        var restored=json.Deserialize<Diner>(json.Serialize(d));
        restored.Bind(d.dishes,d.foods);
        Check(restored.autoSupply && restored.stock[0]==0 && !restored.discovered[4],"shop persistence");
        d=New();d.savedAt=1;d.Offline(3601);
        int money=d.pendingCoins; d.Offline(7201);
        Check(money>0 && d.pendingCoins==money && d.stock.Sum()==0,"offline stock limit");
        Console.WriteLine("PASS shop, discovery, shortages, paid refill, offline limits");
    }
    static void TestFacing()
    {
        var guest=new Customer{x=101};
        guest.Walk(1,17,.05f);
        Check(guest.facing==-1,"enter from right");
        guest.Walk(1,103,.05f);
        Check(guest.facing==1,"reverse toward exit");
        var waiter=new Server{floor=2,x=40,aisle=0,row=1};
        // Moving from table 2 to 3 goes right in the overview and left in-room.
        waiter.Approach(2,60,.05f,1,2);
        Check(waiter.facing==1 && waiter.roomFacing==-1,"folded aisle left");
        waiter.Approach(2,40,.05f,0,1);
        Check(waiter.facing==-1 && waiter.roomFacing==1,"folded aisle right");
        waiter.ride=Ride.Inside;waiter.target=1;
        var arrival=new Lift();
        var passenger=new List<Person>{waiter};
        arrival.Tick(.05f,passenger);
        Check(waiter.ride==Ride.Inside,"wait for doors before leaving");
        arrival.Tick(Lift.Slide,passenger);
        Check(waiter.ride==Ride.Walking && waiter.facing==0,"no stale stride at elevator exit");
        var lift=new Lift{floor=2,direction=-1};
        var first=new Customer{ride=Ride.Waiting,floor=2,target=1};
        var late=new Server{floor=2,target=1};
        var riders=new List<Person>{first,late};
        lift.Tick(.05f,riders,2.6f);
        lift.Tick(Lift.Slide/2,riders,2.6f);
        Check(first.ride==Ride.Waiting && Math.Abs(lift.DoorFraction(0)-.5f)<.001f,"opening independent of travel speed");
        lift.Tick(Lift.Slide/2,riders,2.6f);
        Check(first.ride==Ride.Inside && first.boardingLeft>0 && lift.IsOpen(2),"guest boarding");
        lift.Tick(.3f,riders);
        late.ride=Ride.Waiting;
        lift.Tick(.05f,riders);
        Check(late.boardingLeft>first.boardingLeft && late.ride==Ride.Inside,"separate boarding clocks");
        lift.Tick(Lift.Dwell-.1f,riders);
        Check(first.boardingLeft==0 && late.boardingLeft>0 && lift.DoorFraction(0)==1,"no replay on delayed pickup");
        lift.Tick(.1f+Lift.Slide/2,riders);
        Check(lift.next==0 && Math.Abs(lift.DoorFraction(0)-.5f)<.001f,"close before departure");
        var extra=new Customer{ride=Ride.Waiting,floor=2,target=1};
        riders.Add(extra);
        lift.Tick(Lift.Slide*.1f,riders);
        Check(extra.ride==Ride.Waiting && Math.Abs(lift.DoorFraction(0)-.352f)<.001f,"reverse from current gap");
        lift.Tick(Lift.Slide*.6f,riders);
        Check(extra.ride==Ride.Inside && first.boardingLeft==0,"reopen for new rider only");
        lift.Tick(Lift.Dwell+Lift.Slide,riders);
        Check(lift.next==1 && !lift.IsOpen(2) && lift.LitFloor==2,"departure light");
        lift.Tick(.40f,riders);
        Check(lift.LitFloor==2,"light before descending midpoint");
        lift.Tick(.05f,riders);
        Check(lift.LitFloor==1 && !lift.IsOpen(1),"light after descending midpoint");
        lift.Tick(.45f,riders);
        Check(first.ride==Ride.Inside && lift.IsOpen(1),"doors start to open at destination");
        lift.Tick(Lift.Slide,riders);
        Check(lift.IsOpen(1)&&first.floor==1&&late.floor==1&&extra.floor==1,"all disembark");
        Check(first.exitLeft==Lift.ExitTime && late.exitLeft==Lift.ExitTime,"one exit per rider");
        lift.Tick(Lift.ExitTime,riders);
        Check(first.exitLeft==0 && late.exitLeft==0,"exit animation complete");
        lift=new Lift{floor=1,next=2};
        for(int i=0;i<18;i++){
            Check(lift.LitFloor==(lift.Position>=1.5f?2:1),"continuous ascent light");
            lift.Tick(.05f,riders);
        }
        Console.WriteLine("PASS guest turns, staff directions, concurrent boarding, lift lights and exit");
    }
    static void TestStyles()
    {
        var d=New(0);
        d.ownedStyles=null;d.floorStyles=null;
        d.Bind(d.dishes,d.foods);
        int start=d.Prosperity;
        Check(d.ownedStyles[0]&&d.StyleBonus==0&&!d.EquipStyle(1,1)&&d.coins==100,"classic migration and funds");
        d.coins=300000;
        Check(!d.EquipStyle(2,1)&&!d.EquipStyle(1,99),"floor and catalog bounds");
        d.level=45;
        for(int i=1;i<Diner.Styles.Length;i++)
        {
            var a=Diner.Styles[i];int balance=d.coins;
            Check(a.prosperity>Diner.Styles[i-1].prosperity && a.price>Diner.Styles[i-1].price,"progression");
            Check(d.EquipStyle(i,i)&&!d.EquipStyle(i,i)&&d.EquipStyle(10,i),"buy once");
            Check(d.coins==balance-a.price&&d.floorStyles[i]==0,"isolated floor and price");
        }
        Check(d.Prosperity==start+4+9+16+25+25 && d.EquipStyle(10,0) && d.StyleBonus==54,"replace bonus");
        var restored=json.Deserialize<Diner>(json.Serialize(d));
        restored.Bind(d.dishes,d.foods);
        Check(restored.StyleBonus==54 && restored.EquipStyle(9,4)&&restored.coins==d.coins,"permanent unlock");
        Console.WriteLine("PASS room styles, migration, purchase, reuse and prosperity");
    }
    static void Main(string[] args)
    {
        if(args.Length==2 && args[0]=="--measure"){MeasureCampaign(args[1]);return;}
        if(args.Contains("--dungeons")){DungeonChecks();return;}
        var dayGame=New(0);
        dayGame.Configure(Data<Expedition>("Expedition"));
        DayServiceChecks.Run(dayGame);
        if(args.Contains("--day"))return;
        TourChecks();
        if(args.Contains("--tour"))return;
        ProgressChecks();
        StarChecks();
        TestStyles();
        TestFacing();
        TestShop();
        TestCards();
        TestManual();
        var lift = new Lift();
        var riders = new List<Person> {
            new Person { floor=1, target=5, ride=Ride.Waiting },
            new Person { floor=2, target=4, ride=Ride.Waiting },
            new Person { floor=3, target=1, ride=Ride.Waiting }
        };
        string route = "";
        for (int i=0;i<200;i++)
        {
            string before=lift.last;
            lift.Tick(.1f,riders);
            if (before!=lift.last) route+=lift.floor;
        }
        Check(route=="124531","route "+route);
        var g=New();
        g.level=5;
        Check(g.Open==1 && Recruit(g,false) && g.Open==2,"opening");
        g.spawn=500;
        g.guests.Add(new Customer {id=1,level=2,seat=1});
        for (int i=0;i<600;i++) g.Step(.1f);
        Check(g.completed==1 && g.guests.Count==0 && g.coins==37,"solo");
        foreach (var phase in new[]{Phase.Queue,Phase.Cooking,Phase.Ready,Phase.Serving})
        {
            var t=New();
            t.spawn=500;
            var c=new Customer {id=1, level=2,phase=Phase.Queue,patience=10};
            t.guests.Add(c);
            if (phase!=Phase.Queue) t.Step(.1f);
            c.phase=phase;
            c.patience=.01f;
            t.staff.Add(new Server {job=1, carrying=phase==Phase.Serving});
            t.Step(.1f);
            Check(t.stock.Sum()==(phase==Phase.Queue?4:0) && t.missed==1 && t.coins==100 && t.staff[0].job==0,"timeout");
        }
        var split=New();
        split.autoSupply=true;
        split.level=10;
        split.staff.Add(new Server{floor=3,x=20});
        split.staff.Add(new Server{floor=1,x=78});
        split.spawn=500;
        var guest=new Customer{id=1,level=3,floor=3,x=12,phase=Phase.Calling,patience=1};
        split.guests.Add(guest);
        split.Step(.05f);
        Check(guest.phase==Phase.Calling && split.staff[0].interaction>0,"recording order");
        for(int i=0;i<12 && guest.phase==Phase.Calling;i++) split.Step(.05f);
        Check(guest.phase==Phase.Queue && guest.patience==Diner.MealTime,"reset patience");
        for(int i=0;i<156;i++) split.Step(.05f);
        Check(split.staff[1].carrying && !split.staff[0].carrying,"split delivery");
        guest.patience=.01f;
        split.Step(.05f);
        Check(split.missed==1 && !split.staff[1].carrying && split.staff[1].job==0,"cancel delivery");
        split.guests.Add(new Customer{id=2,level=3,floor=3,x=12,phase=Phase.Calling,patience=30});
        for(int i=0;i<1200;i++) split.Step(.05f);
        Check(split.completed==1 && split.missed==1,"replacement guest");
        var a=New(); var b=New();
        a.savedAt=b.savedAt=1;
        a.Offline(36001); b.Offline(28801);
        Check(a.pendingCoins==b.pendingCoins && a.pendingXp==b.pendingXp && a.pendingXp>0,"offline");
        a.Claim(); int balance=a.coins; a.Claim(); Check(a.coins==balance,"claim");
        var d=New();
        d.Configure(Data<Expedition>("Expedition"));
        foreach(var stage in d.rules.stages)d.victories.Add(stage.boss);
        foreach(var f in d.foods)d.DiscoverIngredient(f.id);
        d.autoSupply=true;
        for(int tick=0; tick<7200000; tick++)
        {
            int prev=d.level;
            d.Step(.05f);
            if(tick%200==0)
            {
                if(d.Open==1 && d.Floors>1) Recruit(d,false);
                if(d.level>=4) Recruit(d,true);
                if(d.staff.Count<d.Open) Recruit(d,false);
                for(int i=0;i<d.menu.Length;i++) if(!d.menu[i] && d.coins>d.dishes[i].unlockPrice+100) d.Unlock(i);
                Check(d.lift.Position>=1 && d.lift.Position<=d.Open,"shaft");
                Check(d.guests.Where(c=>c.phase!=Phase.Leaving).GroupBy(c=>c.level*10+c.seat).All(s=>s.Count()==1),"seat");
            }
            if(prev!=d.level && d.level%5==0)
                Console.WriteLine($"Lv{d.level} {tick/72000.0:F2}h guests {d.completed} lost {d.missed} recipes {d.Known}");
            if(d.level>=49 && d.Known==60) break;
        }
        Check(d.level>=45 && d.Known==60,"progress");
        d.coins=1000000;
        while(Recruit(d,false)) {}
        Check(d.staff.Count==10 && !Recruit(d,true) && d.chefs==3 && d.Open==10,"capacity");
        d.guests.Clear();
        for(int i=0;i<60;i++) d.Arrive();
        Check(d.guests.Count==39 && d.guests.Count(c=>c.level==1)==3,"all seats");
        Console.WriteLine("PASS");
    }
}
