using System;
using System.Collections.Generic;

namespace CosmicKitchen
{
    [Serializable] public class RecipeBook { public Dish[] rows; }
    [Serializable] public class Pantry { public Food[] rows; }
    [Serializable] public class Food
    {
        public string id, label, icon, unlockDishId;
        public int salePrice;
    }
    [Serializable] public class Portion
    {
        public string ingredientId;
        public int quantity;
        [NonSerialized] public int index;
    }
    [Serializable] public class Dish
    {
        public string id, label, icon;
        public int salePrice, cookSeconds, orderChance, experience, unlockPrice, requiredLevel;
        public bool startsUnlocked;
        public Portion[] ingredients;
        [NonSerialized] public int cost;
    }
    public enum Phase { Arriving, Calling, Queue, Cooking, Ready, Serving, Eating, Leaving }
    public enum Ride { Walking, Waiting, Inside }

    [Serializable] public class Person
    {
        public int floor = 1, target = 1, skin;
        public float x = Diner.Door;
        public float stride;
        public int facing;
        public Ride ride;
        public bool Walk(int level, float end, float dt)
        {
            if (ride != Ride.Walking) return false;
            target = level;
            float distance = (floor == level ? end : Diner.Door) - x;
            facing = Math.Sign(distance);
            stride = (stride + Math.Min(Math.Abs(distance), dt * 42) / 22f) % 1f;
            x += Math.Sign(distance) * Math.Min(Math.Abs(distance), dt * 42);
            if (Math.Abs(distance) > dt * 42) return false;
            if (floor == level) return true;
            ride = Ride.Waiting;
            return false;
        }
    }

    [Serializable] public class Customer : Person
    {
        public int id, seat, level, dish, chef = -1;
        public Phase phase;
        public float patience, time;
        public float seatedFor, standTime;
        public bool unhappy, prepared;
        public float Table => level == 1 ? 17 + 25 * seat : 12 + 20 * seat;
    }
    [Serializable] public class Server : Person
    {
        public int job;
        public bool carrying;
        public float interaction;
        // Lateral and row coordinates in the two-row dining view. Keep them
        // continuous across task handoffs and when resuming a saved trip.
        public float aisle, row;
        public int roomFacing;
        // The close view folds four table positions into two columns.
        public float RoomX=>641-305*aisle-10*Math.Min(1,row);
        public bool Approach(int level,float end,float dt,float targetAisle=0,float targetRow=0)
        {
            if (ride!=Ride.Walking) return false;
            if (level!=floor) { targetAisle=0; targetRow=0; }
            float remaining=Math.Abs((level==floor?end:Diner.Door)-x);
            float t=remaining<=dt*42 ? 1 : dt*42/remaining;
            float before=RoomX;
            float delta=targetAisle-aisle;
            aisle+=delta*t;
            row+=(targetRow-row)*t;
            roomFacing=Math.Sign(RoomX-before);
            return Walk(level,end,dt);
        }
        public bool Interact(float dt)
        {
            facing = 0;
            interaction += dt;
            if (interaction < .45f) return false;
            interaction = 0;
            return true;
        }
    }

    [Serializable] public class Lift
    {
        public int floor = 1, direction = 1, next;
        public float progress, stop;
        public string last = "1F";
        public string trip = "";
        public float Position => next == 0 ? floor : floor + (next - floor) * progress;

        // Commit to one adjacent floor at a time. A reversing pickup is served
        // only when no destination or hall call remains farther ahead.
        public void Tick(float dt, List<Person> traffic)
        {
            if (next != 0)
            {
                progress += dt / .85f;
                if (progress < 1) return;
                floor = next;
                progress = 0;
                next = 0;
            }
            bool ahead = false, behind = false;
            int exits = 0, entries = 0;
            foreach (var p in traffic)
            {
                if (p.ride == Ride.Walking) continue;
                if (p.ride == Ride.Inside && p.target == floor)
                {
                    trip = $"{p.floor}F → {floor}F";
                    p.floor = floor;
                    p.facing = 0;
                    p.ride = Ride.Walking;
                    exits++;
                    continue;
                }
                int delta = ((p.ride == Ride.Inside ? p.target : p.floor) - floor) * direction;
                if (delta > 0) ahead = true;
                if (delta < 0) behind = true;
                if (delta == 0)
                {
                    if ((p.target - floor) * direction > 0) ahead = true;
                    else behind = true;
                }
            }
            if (!ahead && behind) direction *= -1;
            foreach (var p in traffic)
            {
                if (p.ride != Ride.Waiting || p.floor != floor || (p.target - floor) * direction <= 0) continue;
                p.ride = Ride.Inside;
                entries++;
            }
            if (entries + exits > 0)
            {
                last = $"{floor}F  进 {entries}  出 {exits}";
                stop = .7f;
            }
            stop = Math.Max(0, stop - dt);
            if (stop == 0 && (ahead || behind)) next = floor + direction;
        }
    }

    [Serializable] public partial class Employee
    {
        public bool chef;
        public int skin, slot=-1;
        public const int ChefWage=60, ServerWage=40;
        public int Wage => chef?ChefWage:ServerWage;
    }

    [Serializable] public partial class Diner
    {
        public const float Door = 91, CallTime = 30, MealTime = 90, CookScale = .9f;
        public int level = 1, xp, coins = 100, chefs, sequence, completed, missed;
        public long savedAt;
        public int viewFloor;
        public float viewScroll;
        public int pendingCoins, pendingXp;
        public int[] stock;
        public bool[] discovered;
        public bool autoSupply;
        public const int SupplyPrice=1000;
        public bool[] menu;
        public List<Customer> guests = new List<Customer>();
        public List<Server> staff = new List<Server>();
        public Lift lift = new Lift();
        public float spawn;
        public float motionTime;
        public int seed = 71237;
        [NonSerialized] public Dish[] dishes;
        [NonSerialized] public Food[] foods;
        [NonSerialized] List<Person> traffic;
        public int Floors => Math.Min(10, 1 + level / 5);
        public int Open => staff.Count == 0 ? 1 : Floors;
        public int Known
        {
            get { int total = 0; foreach (bool unlocked in menu) if (unlocked) total++; return total; }
        }
        // Saved indices are stable. Append new styles to the end of this catalog.
        public sealed class Style
        {
            public readonly string name, kitchen, dining, furniture, mini;
            public readonly int price, prosperity;
            public readonly uint tileA,tileB,trim;
            public Style(string name,int price,int prosperity,string prefix,uint tileA,uint tileB,uint trim)
            {
                this.name=name;this.price=price;this.prosperity=prosperity;
                kitchen=prefix+"Kitchen";dining=prefix+"Dining";furniture=prefix+"Furnishing";
                mini=prefix==""?null:prefix+"Mini";
                this.tileA=tileA;this.tileB=tileB;this.trim=trim;
            }
        }
        public static readonly Style[] Styles={
            new Style("经典星港",0,0,"",0xffedbb,0xffbc95,0xb65b50),
            new Style("春樱小筑",8000,4,"Room1",0xffede3,0xffb8ce,0xb45772),
            new Style("翡翠花园",25000,9,"Room2",0xe2f9c0,0x88ddae,0x248370),
            new Style("冰晶雪境",60000,16,"Room3",0xe2fbff,0x99ccff,0x4967b8),
            new Style("星辉宫殿",128000,25,"Room4",0x9881c6,0x534181,0xe8b860)
        };
        public bool[] ownedStyles=new bool[Styles.Length];
        public int[] floorStyles=new int[10];
        public int StyleBonus
        {
            get
            {
                int total=0;
                for(int i=0;i<Floors;i++)total+=Styles[floorStyles[i]].prosperity;
                return total;
            }
        }
        public int Prosperity => 10 * Open + Known * 2 + StyleBonus;
        public bool EquipStyle(int floor,int id)
        {
            if(floor<1 || floor>Floors || id<0 || id>=Styles.Length || floorStyles[floor-1]==id)return false;
            if(!ownedStyles[id])
            {
                if(coins<Styles[id].price)return false;
                coins-=Styles[id].price;
                ownedStyles[id]=true;
            }
            floorStyles[floor-1]=id;
            return true;
        }
        public List<Employee> roster = new List<Employee>();
        public long payrollAt, wageUnits;
        public int DailyWage => chefs*Employee.ChefWage+staff.Count*Employee.ServerWage;
        public long Arrears => wageUnits/86400;
        public int Goal => Math.Min(45, level) * Math.Min(45, level) * 18 + 20;

        public void Bind(Dish[] recipes, Food[] ingredients)
        {
            Array.Resize(ref ownedStyles,Styles.Length);
            Array.Resize(ref floorStyles,10);
            ownedStyles[0]=true;
            for(int i=0;i<floorStyles.Length;i++)
            {
                int id=floorStyles[i];
                if(id<0 || id>=Styles.Length || !ownedStyles[id])floorStyles[i]=0;
            }
            // Convert legacy staff in place so assigned orders and elevator trips survive.
            if(roster==null)roster=new List<Employee>();
            if(roster.Count==0)
            {
                for(int i=0;i<chefs;i++)roster.Add(new Employee{chef=true,skin=i,slot=i});
                for(int i=0;i<staff.Count;i++)roster.Add(new Employee{skin=staff[i].skin,slot=i});
            }
            kitchenTeam=null;
            traffic = new List<Person>();
            dishes = recipes;
            foods = ingredients;
            foreach (var d in dishes)
            {
                d.cost = 0;
                foreach (var item in d.ingredients)
                {
                    item.index = Array.FindIndex(foods, f => f.id == item.ingredientId);
                    d.cost += foods[item.index].salePrice * item.quantity;
                }
            }
            if(stock==null || stock.Length!=foods.Length || menu==null || menu.Length!=dishes.Length)
            {
                stock=new int[foods.Length];
                menu=new bool[dishes.Length];
                for(int i=0;i<dishes.Length;i++)
                {
                    if(!dishes[i].startsUnlocked)continue;
                    menu[i]=true;
                    foreach(var p in dishes[i].ingredients)stock[p.index]+=p.quantity;
                }
            }
            // Existing menus and purchases remain usable on the first migration.
            if(discovered==null || discovered.Length!=foods.Length)
            {
                discovered=new bool[foods.Length];
                for(int i=0;i<stock.Length;i++)discovered[i]=stock[i]>0;
                for(int i=0;i<menu.Length;i++)
                    if(menu[i])foreach(var p in dishes[i].ingredients)discovered[p.index]=true;
            }
        }

        public bool DiscoverIngredient(string id)
        {
            int n=Array.FindIndex(foods,f=>f.id==id);
            if(n<0 || discovered[n])return false;
            return discovered[n]=true;
        }
        public bool Buy(int n,int quantity)
        {
            if(n<0 || n>=foods.Length || !discovered[n] || quantity<=0 ||
               quantity>int.MaxValue-stock[n] || (long)foods[n].salePrice*quantity>coins)return false;
            coins-=foods[n].salePrice*quantity;
            stock[n]+=quantity;
            return true;
        }
        public bool UnlockSupply()
        {
            if(autoSupply || coins<SupplyPrice)return false;
            coins-=SupplyPrice;
            return autoSupply=true;
        }
        public bool NeedsAid=>MissingCost(dishes[0],1)>coins;
        public bool StarterAid()
        {
            if(!NeedsAid)return false;
            foreach(var p in dishes[0].ingredients)stock[p.index]=Math.Max(stock[p.index],p.quantity);
            return true;
        }
        public bool Supplied(Dish dish)
        {
            foreach(var p in dish.ingredients)if(!discovered[p.index])return false;
            int missing=MissingCost(dish,1);
            return missing==0 || (autoSupply && missing<=coins);
        }

        public void Earn(int money, int experience)
        {
            coins += money;
            PayDue();
            xp += experience;
            while (xp >= Goal) { xp -= Goal; level++; }
        }

        // Accumulate coin-seconds across roster changes, including offline time.
        public void Payroll(long now)
        {
            if(payrollAt!=0 && now>payrollAt)wageUnits+=(now-payrollAt)*DailyWage;
            payrollAt=Math.Max(now,payrollAt);
            PayDue();
        }
        void PayDue()
        {
            int paid=(int)Math.Min(coins,Arrears);
            coins-=paid;
            wageUnits-=paid*86400L;
        }
        [NonSerialized] Employee[] kitchenTeam;
        Employee Cook(int slot)
        {
            if(slot<0 || slot>=3)return null;
            if(kitchenTeam==null)
            {
                kitchenTeam=new Employee[3];
                foreach(var c in roster)if(c.chef && c.slot>=0)kitchenTeam[c.slot]=c;
            }
            return kitchenTeam[slot];
        }
        public int CookSkin(int slot)=>Cook(slot)?.skin??slot;
        public bool CanDeploy(bool chef)=>chef?chefs<3:Floors>=2 && staff.Count<10;
        public bool Toggle(Employee card,long now)
        {
            if(card==null || !roster.Contains(card))return false;
            Payroll(now);
            if(card.chef)kitchenTeam=null;
            if(card.slot<0)
            {
                if(!CanDeploy(card.chef))return false;
                card.slot=card.chef?chefs++:staff.Count;
                if(!card.chef)staff.Add(new Server{skin=card.skin});
                return true;
            }
            int slot=card.slot;
            if(card.chef)
            {
                chefs--;
                foreach(var g in guests)
                {
                    if(g.phase!=Phase.Cooking || g.chef<slot)continue;
                    if(g.chef==slot){g.chef=-1;g.phase=Phase.Queue;}
                    else g.chef--;
                }
            }
            else
            {
                var w=staff[slot];
                if(w.carrying)
                    foreach(var g in guests)if(g.id==w.job && g.phase==Phase.Serving)g.phase=Phase.Ready;
                staff.RemoveAt(slot);
            }
            foreach(var other in roster)if(other.chef==card.chef && other.slot>slot)other.slot--;
            card.slot=-1;
            return true;
        }

        public string Requirement(int i)
        {
            var d = dishes[i];
            if (level < d.requiredLevel) return $"Lv.{d.requiredLevel}";
            foreach (var item in d.ingredients)
            {
                if(!discovered[item.index])return "探索发现食材";
            }
            return "";
        }

        public bool Unlock(int i)
        {
            if (menu[i] || coins < dishes[i].unlockPrice || Requirement(i) != "") return false;
            coins -= dishes[i].unlockPrice;
            return menu[i] = true;
        }

        int Roll(int limit)
        {
            seed = unchecked(seed * 1664525 + 1013904223);
            return (int)(((uint)seed >> 4) % limit);
        }

        public float ArrivalRate => Math.Min(.13f, .074f + Prosperity * .00025f);
        public void Offline(long now)
        {
            Payroll(now);
            if (savedAt == 0) { savedAt = now; return; }
            long seconds = Math.Min(28800L, Math.Max(0L, now - savedAt));
            savedAt = Math.Max(now, savedAt);
            double profit = 0, work = 0, experience = 0, odds = 0;
            for (int i = 0; i < menu.Length; i++)
            {
                if (!menu[i]) continue;
                Dish d = dishes[i];
                profit += (d.salePrice - d.cost) * d.orderChance;
                work += d.cookSeconds * CookScale * d.orderChance;
                experience += d.experience * d.orderChance;
                odds += d.orderChance;
            }
            double cooking=chefs, service=staff.Count;
            foreach(var h in roster)if(h.slot>=0){
                if(h.chef)cooking+=h.Rate(true)-1;
                else service+=h.Rate(false)-1;
            }
            double capacity = Math.Min(ArrivalRate, cooking * odds / work);
            if (Open > 1) capacity = Math.Min(capacity, .04 + service / (12.0 + Open));
            if(!autoSupply)
            {
                // Consume only stocked portions. The player has already paid for these ingredients.
                int meals=(int)(seconds*capacity);
                double cash=0, xpGain=0;
                for(int i=0;i<menu.Length && meals>0;i++)
                {
                    if(!menu[i])continue;
                    var dish=dishes[i];
                    int portions=meals;
                    foreach(var p in dish.ingredients)portions=Math.Min(portions,stock[p.index]/p.quantity);
                    foreach(var p in dish.ingredients)stock[p.index]-=portions*p.quantity;
                    meals-=portions;
                    cash+=portions*(dish.cost+(dish.salePrice-dish.cost)*.5);
                    xpGain+=portions*dish.experience*.3;
                }
                pendingCoins+=(int)cash;
                pendingXp+=(int)xpGain;
                return;
            }
            pendingCoins += (int)(seconds * capacity * profit / odds * .5);
            pendingXp += (int)(seconds * capacity * experience / odds * .3);
        }
        public void Claim()
        {
            Earn(pendingCoins, pendingXp);
            pendingCoins = pendingXp = 0;
        }


        // Reserve a seat before a guest joins the lift queue.
        public void Arrive()
        {
            int chosen = 0, free = 0, seat = 0;
            for (int f = 1; f <= Open; f++)
            {
                int occupied = 0;
                foreach (var g in guests)
                    if (g.level == f && g.phase != Phase.Leaving) occupied |= 1 << g.seat;
                int count = 0, candidate = 0;
                for (int s = 0; s < (f == 1 ? 3 : 4); s++)
                    if ((occupied & (1 << s)) == 0 && Roll(++count) == 0) candidate = s;
                if (count > 0 && Roll(++free) == 0) { chosen = f; seat = candidate; }
            }
            if (chosen == 0) return;
            int dish = 0, weight = 0;
            for (int i = 0; i < dishes.Length; i++)
            {
                var d = dishes[i];
                if (!menu[i] || !Supplied(d)) continue;
                weight += d.orderChance;
                if (Roll(weight) < d.orderChance) dish = i;
            }
            guests.Add(new Customer { id = ++sequence, level = chosen, seat = seat, dish = dish, skin = Roll(5), x = 101 });
        }

        int MissingCost(Dish dish, int batches)
        {
            int total = 0;
            foreach (var p in dish.ingredients)
                total += Math.Max(0, batches * p.quantity - stock[p.index]) * foods[p.index].salePrice;
            return total;
        }

        bool Prepare(Dish dish)
        {
            if(!Supplied(dish))return false;
            int batches = 1;
            if (MissingCost(dish, 1) > 0)
            {
                batches = 10;
                while (batches > 1 && MissingCost(dish, batches) > coins) batches--;
                int price = MissingCost(dish, batches);
                coins -= price;
                foreach (var p in dish.ingredients)
                    stock[p.index] = Math.Max(stock[p.index], batches * p.quantity);
            }
            foreach (var p in dish.ingredients) stock[p.index] -= p.quantity;
            return true;
        }

        static void Order(Customer g)
        {
            g.phase = Phase.Queue;
            g.patience = MealTime;
        }

        static void Eat(Customer g)
        {
            g.phase = Phase.Eating;
            g.time = 7;
        }

        void Leave(Customer g)
        {
            if(g.id==playerOrderId)playerOrderId=selectedIngredients=0;
            g.unhappy = g.phase != Phase.Eating;
            g.standTime = .55f;
            g.facing = 0;
            g.phase = Phase.Leaving;
            g.chef = -1;
            foreach (var w in staff)
            {
                if (w.job != g.id) continue;
                w.job = 0;
                w.interaction = 0;
                w.carrying = false;
                if (w.ride == Ride.Waiting) w.ride = Ride.Walking;
            }
        }

        // Work is stored in chef-seconds. Switching cooks keeps the same
        // fraction complete and never repeats the inventory transaction.
        public const float OfferSeconds=3;
        public int playerOrderId, selectedIngredients;
        public float PlayerSpeed => 2.5f+.12f*(level-1);
        public Customer PlayerOrder()
        {
            if(playerOrderId!=0)
                foreach(var g in guests)if(g.id==playerOrderId)return g;
            return null;
        }
        public bool TakeOrder(Customer g)
        {
            if(playerOrderId!=0 || g==null || g.id<=0 || !guests.Contains(g) ||
               g.phase!=Phase.Queue || g.chef>=0 || g.patience<=0)return false;
            playerOrderId=g.id;
            selectedIngredients=g.prepared?RecipeMask(g):0;
            return true;
        }
        int RecipeMask(Customer g)=> (1<<dishes[g.dish].ingredients.Length)-1;
        public void SelectIngredient(int index)
        {
            var g=PlayerOrder();
            if(g!=null&&!g.prepared&&index>=0&&index<dishes[g.dish].ingredients.Length)
                selectedIngredients^=1<<index;
        }
        public bool CanCook(Customer g)
        {
            if(g==null||playerOrderId==0||g.id!=playerOrderId||selectedIngredients!=RecipeMask(g))return false;
            var dish=dishes[g.dish];
            return g.prepared || Supplied(dish);
        }
        public void ReturnOrder()
        {
            var g=PlayerOrder();
            if(g!=null)g.phase=Phase.Queue;
            playerOrderId=selectedIngredients=0;
        }
        bool StartCooking(Customer g,int chef)
        {
            if(!g.prepared)
            {
                var dish=dishes[g.dish];
                if(!Prepare(dish))return false;
                g.time=dish.cookSeconds*CookScale;
                g.prepared=true;
            }
            g.chef=chef;
            g.phase=Phase.Cooking;
            return true;
        }

        void Kitchen(bool offer)
        {
            int busy = 0;
            foreach (var g in guests)
                if (g.phase == Phase.Cooking && g.chef>=0) busy |= 1 << g.chef;
            for (int i = 0; i < chefs; i++)
            {
                if ((busy & (1 << i)) != 0) continue;
                Customer first = null;
                foreach (var g in guests)
                {
                    if(g.phase!=Phase.Queue || (playerOrderId!=0 && g.id==playerOrderId))continue;
                    if(!g.prepared && !Supplied(dishes[g.dish]))continue;
                    if(offer && !g.prepared && g.patience>MealTime-OfferSeconds)continue;
                    if(first==null||g.patience<first.patience)first=g;
                }
                if(first==null||!StartCooking(first,i))return;
            }
        }

        void Dispatch()
        {
            foreach (var g in guests)
            {
                if (g.phase != Phase.Ready && g.phase != Phase.Calling) continue;
                Server best = null;
                float distance = float.MaxValue;
                int floor = g.phase == Phase.Ready ? 1 : g.level;
                foreach (var w in staff)
                {
                    if (w.job == g.id) { best = null; break; }
                    if (w.job != 0 || w.ride != Ride.Walking) continue;
                    float score = Math.Abs(w.floor - floor) * 100 + Math.Abs(w.x - (floor == 1 ? 78 : g.Table));
                    if (score < distance) { best = w; distance = score; }
                }
                if (best != null) best.job = g.id;
            }
        }

        void Work(Server w, float dt)
        {
            if (w.job == 0)
            {
                if (w.ride == Ride.Walking)
                {
                    int slot = 0;
                    foreach (var other in staff)
                    {
                        if (other == w) break;
                        if (other.floor == w.floor && other.job == 0) slot++;
                    }
                    w.Approach(w.floor,82-slot*8,dt,(slot/2)%3,1+slot%2);
                }
                return;
            }
            Customer g = null;
            foreach (var candidate in guests)
                if (candidate.id == w.job) { g = candidate; break; }
            if (g == null) { w.job = 0; w.interaction = 0; w.carrying = false; return; }
            if (g.phase == Phase.Ready)
            {
                if (w.Approach(1,78,dt) && w.Interact(dt))
                {
                    w.carrying = true;
                    g.phase = Phase.Serving;
                }
                return;
            }
            if (!w.Approach(g.level,g.Table+8,dt,1-g.seat%2,1+g.seat/2) || !w.Interact(dt)) return;
            if (w.carrying) Eat(g);
            else Order(g);
            w.carrying = false;
            w.job = 0;
        }

        public void Step(float dt,bool hold=false,bool offer=false)
        {
            motionTime = (motionTime + dt) % 60f;
            spawn -= dt;
            if (spawn <= 0)
            {
                if (sequence == 0 || Roll(10000) < ArrivalRate * 20000) Arrive();
                spawn = 2;
            }
            for (int i = guests.Count - 1; i >= 0; i--)
            {
                Customer g = guests[i];
                if (g.phase != Phase.Arriving && g.phase != Phase.Leaving)
                    g.seatedFor = Math.Min(.8f, g.seatedFor + dt);
                if (g.phase >= Phase.Calling && g.phase <= Phase.Serving && (g.patience -= dt) <= 0)
                {
                    missed++;
                    Leave(g);
                }
                switch (g.phase)
                {
                    case Phase.Arriving:
                        if (!g.Walk(g.level, g.Table, dt)) break;
                        g.facing = 0;
                        if (g.level == 1) Order(g);
                        else { g.phase = Phase.Calling; g.patience = CallTime; }
                        break;
                    case Phase.Queue:
                        if(!hold || !CanCook(g) || !StartCooking(g,-1))break;
                        goto case Phase.Cooking;
                    case Phase.Cooking:
                        if(g.chef<0 && g.id==playerOrderId && playerOrderId!=0)
                        {
                            if(!hold || (g.time-=dt*PlayerSpeed)>0)break;
                            playerOrderId=selectedIngredients=0;
                        }
                        else if ((g.time -= dt*(Cook(g.chef)?.Rate(true)??1)) > 0) break;
                        g.chef = -1;
                        if (g.level == 1) Eat(g);
                        else g.phase = Phase.Ready;
                        break;
                    case Phase.Eating:
                        if ((g.time -= dt) > 0) break;
                        Earn(dishes[g.dish].salePrice, dishes[g.dish].experience);
                        completed++;
                        Leave(g);
                        break;
                    case Phase.Leaving:
                        if (g.standTime > 0) { g.standTime = Math.Max(0, g.standTime-dt); break; }
                        if (g.Walk(1, 103, dt)) guests.RemoveAt(i);
                        break;
                }
            }
            Kitchen(offer);
            Dispatch();
            for(int i=0;i<staff.Count;i++)
            {
                float speed=1;
                foreach(var h in roster)if(!h.chef && h.slot==i){speed=h.Rate(false);break;}
                Work(staff[i],dt*speed);
            }
            traffic.Clear();
            traffic.AddRange(guests);
            traffic.AddRange(staff);
            lift.Tick(dt, traffic);
        }
    }
}
