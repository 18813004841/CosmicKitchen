using System;
using System.Collections.Generic;

namespace CosmicKitchen
{
    public sealed class DayGuest
    {
        public int id, face, price, basePrice;
        public float arrivedAt, teaAt = -1;
        public float sootheAt = -1, warningAt = -1;
        public int[] orders;
        public bool[] done;
        public float patience;
        public bool soothed, vip, regular, noble, gotDrink, drink, fries, gotFries;
        public int QuantityPercent => noble ? 0 : orders.Length == 3 ? 50 : orders.Length == 2 ? 25 : 0;
        public int QuantityBonus => (int)((price * (long)QuantityPercent + 50) / 100);
        internal double time;
        public float remaining => (float)time;
        public const float WarningRatio = .25f;
        public bool UpdateWarning(float secondsLeft, bool nobleActive = false)
        {
            if ((nobleActive && !noble) || remaining > patience * WarningRatio)
            {
                warningAt = -1;
                return false;
            }
            if (warningAt >= 0 && warningAt - secondsLeft < 2f) return false;
            warningAt = secondsLeft;
            return true;
        }
    }

    public sealed class DayService
    {
        public readonly List<DayGuest> queue = new List<DayGuest>(3);
        public int[] cells { get; private set; }
        public int GridSize { get; private set; }
        public float left => (float)seconds;
        public float assistLeft => (float)cooling;
        public float shortcutLeft => (float)shortcutCooling;
        public bool shortcutReady => !Ended && queue.Count > 0 && shortcutCooling <= 0;
        public int assists { get; private set; }
        public int streak { get; private set; }
        public readonly int day;
        public readonly TutorialProgress Progression;
        bool CanArrive => queue.Count < 3 && (!Progression.Guided || sequence < Progression.GuestLimit);
        public int quantityEarned, drinkEarned;
        // A completed recipe ticket stays with its owner until packing completes.
        public event Action<DayService> OrderReady;
        public event Action<DayGuest,int,bool> DishesCompleted;
        public bool AtCounter { get; private set; }
        public bool Filled { get; private set; }
        public bool DrinkServed => queue.Count>0 && queue[0].gotDrink;
        public bool NobleActive => queue.Count>0 && queue[0].noble;
        bool nobleVisited;
        public bool ServeDrink()
        {
            if (Ended || !Filled || queue.Count==0 || !queue[0].drink || queue[0].gotDrink) return false;
            Filled = false;
            queue[0].gotDrink = true;
            return true;
        }
        // Cash from the same order shares one breakdown, regardless of pickup order.
        sealed class Sale
        {
            public int food, promotion, streak, quantity, drink;
            public static int Take(ref int due, ref int paid)
            {
                int part = Math.Min(due, paid);
                due -= part;
                paid -= part;
                return part;
            }
        }
        readonly List<Sale> sales = new List<Sale>();
        readonly List<int> cash = new List<int>();
        public int CoinCount => cash.Count;
        static readonly int[] denominations = { 100, 10, 5, 1 };
        public static IEnumerable<int> Change(int amount)
        {
            // Bundle stacks of hundred-credit bills to keep large orders swipeable.
            if (amount>=600)
            {
                int bills=amount/100;
                for(int i=0;i<3;i++) yield return (bills/3+(i<bills%3?1:0))*100;
                amount%=100;
            }
            foreach (int value in denominations)
                while (amount >= value) { amount -= value; yield return value; }
        }
        public int PendingCash { get; private set; }
        public bool Collecting => PendingCash > 0;
        public int HoldingTask { get; private set; }
        public float Progress { get; private set; }
        public const int TrayCapacity = 5;
        public bool AutoSlice => !Progression.Guided && Progression.Fries && game.StationLevel(0)>=5;
        public bool AutoPour => !Progression.Guided && Progression.Drinks && game.StationLevel(2)>=5;
        public bool TapSlice => game.StationLevel(0)>=3;
        public bool AutoTray => !Progression.Guided && game.StationLevel(1)>=3;
        public bool TapPour => game.StationLevel(2)>=3;
        public bool AutoPack => !Progression.Guided && game.StationLevel(3)>=3;
        public bool Pouring => pourLeft>0 || HoldingTask==Pour;
        public bool Packing => packLeft>0 || HoldingTask==Pack;
        public float PourProgress => pourLeft>0 ? 1-(float)pourLeft/game.StationSeconds(2) : Progress;
        public float PackProgress => packLeft>0 ? 1-(float)packLeft/game.StationSeconds(3) : Progress;
        public event Action<int,bool> SideDelivered;
        public event Action TrayLoaded;
        double pourLeft, packLeft, trayDelay;

        public bool StartPour()
        {
            if(!Progression.Drinks || Ended || !TapPour || Filled || Pouring) return false;
            pourLeft=game.StationSeconds(2);
            return true;
        }

        public bool AutoServe => !Progression.Guided && game.autoServe;
        public bool CanPack => AtCounter && (!queue[0].drink || DrinkServed) &&
            (!queue[0].fries || queue[0].gotFries);

        // Only the current guest may receive finished stock.
        void Dispatch()
        {
            if(AutoServe)
            {
                if(ServeDrink()) SideDelivered?.Invoke(0,true);
                if(Fries>(trayDelay>0?1:0) && ServeFries()) SideDelivered?.Invoke(0,false);
            }
            if(AutoTray && trayDelay<=0 && TakeFries())
            {
                trayDelay=.38; // Reserve the portion until it lands on the tray.
                TrayLoaded?.Invoke();
            }
            // Refill after transfers, including the last portion moved onto a full tray.
            if(AutoSlice && fryTime<0) StartFrying();
            if(AutoPour && !Filled && !Pouring) StartPour();
            if(AutoPack && !Packing && CanPack) packLeft=game.StationSeconds(3);
        }

        double StationStep(double step)
        {
            if(pourLeft>0) step=Math.Min(step,pourLeft);
            if(packLeft>0) step=Math.Min(step,packLeft);
            if(trayDelay>0) step=Math.Min(step,trayDelay);
            if(AutoTray && fryTime>=0 && fryTime<ReadyTime) step=Math.Min(step,ReadyTime-fryTime);
            return step;
        }

        void AdvanceStations(double step)
        {
            trayDelay=Math.Max(0,trayDelay-step);
            if(pourLeft>0 && (pourLeft-=step)<=1e-6) { pourLeft=0; Filled=true; }
            if(packLeft>0 && (packLeft-=step)<=1e-6) { packLeft=0; FinishPacking(); }
            Dispatch();
        }
        public int FryerPortions { get; private set; }
        public float SliceTime => game.StationSeconds(0);
        public float CutTime => SliceTime + .64f;
        public float ReadyTime => CutTime + game.StationSeconds(1);
        public void CancelSlicing()
        {
            if (TapSlice || FryTime < 0 || FryTime >= SliceTime) return;
            fryTime = -1;
            FryerPortions = 0;
        }
        public int Fries { get; private set; }
        double fryTime = -1;
        public bool FryReady => fryTime + 1e-6 >= ReadyTime;
        public float FryTime => (float)fryTime;
        internal void AdvanceFryer(double dt)
        {
            if (fryTime >= 0 && !Ended && dt > 0) fryTime = Math.Min(ReadyTime, fryTime + dt);
        }
        public bool StartFrying()
        {
            if (!Progression.Fries || Ended || fryTime >= 0) return false;
            FryerPortions = game.FryBatchSize;
            fryTime = 0;
            return true;
        }
        public bool TakeFries()
        {
            if (Ended || !FryReady || Fries >= TrayCapacity) return false;
            Fries++;
            FryerPortions--;
            if (FryerPortions == 0) fryTime = -1;
            return true;
        }
        public bool ServeFries()
        {
            if (Ended || Fries==0 || queue.Count==0 || !queue[0].fries || queue[0].gotFries) return false;
            Fries--;
            queue[0].gotFries = true;
            return true;
        }

        public const int Pack = 1, Pour = 2;
        public int CounterPrice { get; private set; }
        int lockedStreakPercent;
        public int StreakPercent => AtCounter ? lockedStreakPercent : streak * streakPercentPerLayer;
        int StreakCoins(DayGuest guest) => (int)((guest.basePrice * (long)StreakPercent + 50) / 100);
        public void CancelHold() { HoldingTask = 0; Progress = 0; }

        public bool Hold(int task, float dt)
        {
            if (Ended || dt<0 || (task==Pack ? AutoPack || !CanPack : !Progression.Drinks || task!=Pour || Filled || TapPour)) return false;
            if (HoldingTask != task) { CancelHold(); HoldingTask = task; }
            float duration = game.StationSeconds(task == Pack ? 3 : 2);
            Progress += dt / duration;
            if (Progress < .99999f) return false;
            CancelHold();
            if (task == Pour) { Filled = true; return true; }

            FinishPacking();
            return true;
        }

        void FinishPacking()
        {
            int multiplier = NobleActive ? 2 : 1;
            var sale = new Sale { food=multiplier*queue[0].basePrice, promotion=multiplier*Math.Max(0,queue[0].price-queue[0].basePrice),
                streak=multiplier*StreakCoins(queue[0]), quantity=queue[0].QuantityBonus, drink=multiplier*DrinkTip(queue[0]) };
            foreach (int piece in Change(CounterPrice)) { cash.Add(piece); sales.Add(sale); }
            PendingCash += CounterPrice;
            dishesServed+=queue[0].orders.Length;
            if(NobleActive) noblesServed++;
            served++;
            if (streakPercentPerLayer > 0) streak = Math.Min(streak + 1, 5);
            AtCounter = false;
            queue.RemoveAt(0);
            if (Progression.Guided && served == Progression.GuestLimit)
            {
                if (!Collecting) Close(true);
                return;
            }
            if (!nobleVisited && day>=3 && served>=2 && seconds>=30) Arrive(true);
            else RefreshBoard();
        }

        // One visit per time window. A separate roll keeps ticket and board generation unchanged.
        readonly float[] visits;
        public int VisitCount => visits.Length;
        public int Visits { get; private set; }
        public float ThiefX { get; private set; }
        public bool ThiefVisible { get; private set; }
        public bool Fleeing { get; private set; }
        public bool FacingLeft { get; private set; }
        public bool DismissThief()
        {
            if (!ThiefVisible || Fleeing || Ended) return false;
            Fleeing = true;
            return true;
        }

        // Called after the service clock advances. Unlanded payments can't be taken.
        public float VacuumX { get; private set; }=65;
        public float VacuumY { get; private set; }
        public bool VacuumLeft { get; private set; }
        public float Suction { get; private set; }
        const float VacuumSpeedScale=5f/6f;
        public float PickupDelay => (127-17*game.VacuumLevel)/100f/VacuumSpeedScale;
        public bool VacuumSeeking => vacuumTarget>=0;
        int vacuumTarget=-1;
        bool patrolLeft;
        readonly Random vacuumRandom=new Random(Guid.NewGuid().GetHashCode());

        // Only lock onto settled cash. A swipe or theft invalidates the lock.
        public int MoveVacuum(float dt,Func<int,float> landedX,Func<int,float> offset)
        {
            int level=game.VacuumLevel;
            if(level==0 || Ended || dt<=0) return -1;
            Suction=Math.Max(0,Suction-dt);
            if(Suction>0) return -1;
            if(vacuumTarget>=0 && cash[vacuumTarget]==0) vacuumTarget=-1;
            if(vacuumTarget<0 && Collecting)
            {
                int count=0;
                for(int i=0;i<cash.Count;i++)
                    if(cash[i]>0 && landedX(i)>=0 && vacuumRandom.Next(++count)==0) vacuumTarget=i;
            }
            bool hunting=vacuumTarget>=0;
            float x=hunting?landedX(vacuumTarget):patrolLeft?65:655;
            float y=hunting?offset(vacuumTarget):0;
            float dx=x-VacuumX,dy=y-VacuumY;
            if(Math.Abs(dx)>1) VacuumLeft=dx<0;
            float distance=(float)Math.Sqrt(dx*dx+dy*dy);
            float travel=dt*VacuumSpeedScale*(hunting?50+70*level:45+10*level);
            float factor=distance<=travel?1:travel/distance;
            VacuumX+=dx*factor;
            VacuumY+=dy*factor;
            if(!hunting)
            {
                if(distance<=travel) patrolLeft=!patrolLeft;
                return -1;
            }
            if(distance>travel+25) return -1;
            int picked=vacuumTarget;
            vacuumTarget=-1;
            Suction=PickupDelay;
            return picked;
        }

        public int MoveThief(float dt, Func<int,float> landedX)
        {
            if (Ended || dt <= 0) return 0;
            float now = DurationSeconds - left;
            while (Visits < visits.Length && now >= visits[Visits])
            {
                ThiefX = Visits % 2 == 0 ? -40 : 760;
                ThiefVisible = true;
                Fleeing = false;
                Visits++;
            }
            if (!ThiefVisible) return 0;
            float age = now - visits[Visits-1];
            if (age >= 6) Fleeing = true;
            int target = -1, best = 0;
            float goal = Visits % 2 == 1 ? 760 : -40;
            if (Fleeing) goal = ThiefX < 360 ? -48 : 768;
            else for (int i=0; i<cash.Count; i++)
            {
                if (cash[i] <= best) continue;
                float x = landedX(i);
                if (x < 0) continue;
                best = cash[i];
                target = i;
                goal = x;
            }
            float distance = goal - ThiefX;
            if (distance != 0) FacingLeft = distance < 0;
            float travel = Math.Min(dt, age) * (Fleeing ? 530 : 146);
            ThiefX += Math.Sign(distance) * Math.Min(Math.Abs(distance), travel);
            if (Math.Abs(ThiefX-goal) > .1f) return 0;
            if (target < 0) ThiefVisible = false;
            else if (age >= 1.8f)
            {
                cash[target] = 0;
                PendingCash -= best;
                game.RecordTheft(best, System.DateTimeOffset.UtcNow.ToUnixTimeSeconds());
                Fleeing = true;
                return best;
            }
            return 0;
        }

        public int CoinValue(int i) => cash[i];
        public bool PickCoin(int i)
        {
            if (i < 0 || i >= CoinCount || cash[i] == 0) return false;
            int value = cash[i];
            cash[i] = 0;
            PendingCash -= value;
            game.coins += value;
            game.RecordRevenue(value, System.DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            earned += value;
            var sale = sales[i];
            Sale.Take(ref sale.food, ref value);
            promotionEarned += Sale.Take(ref sale.promotion, ref value);
            streakEarned += Sale.Take(ref sale.streak, ref value);
            quantityEarned += Sale.Take(ref sale.quantity, ref value);
            drinkEarned += Sale.Take(ref sale.drink, ref value);
            if (Progression.Guided && served == Progression.GuestLimit && !Collecting) Close(true);
            return true;
        }

        public bool Completed { get; private set; }
        internal void Close(bool completed = false)
        {
            if(ClosingGuests!=null) return;
            Completed = completed;
            seconds = 0;
            ThiefVisible = false;
            Fries = FryerPortions = 0;
            fryTime = -1;
            cash.Clear();
            sales.Clear();
            PendingCash = 0;
            ClosingGuests = queue.ToArray();
            queue.Clear();
            pourLeft=packLeft=trayDelay=0;
            AtCounter = Filled = false;
            CancelHold();
        }

        public bool Prioritize(DayGuest target)
        {
            if (NobleActive || AtCounter || Ended || day < 3 || queue.IndexOf(target) <= 0) return false;
            queue.Remove(target);
            queue.Insert(0, target);
            flyingTo = 0;
            RefreshBoard();
            return true;
        }

        int DrinkTip(DayGuest guest) => guest.drink && day >= 4 ? Math.Max(1, (guest.basePrice + 2) / 5) : 0;
        long Quote(DayGuest guest) => (guest.noble ? 2L : 1L) * (OrderValue(guest) + guest.QuantityBonus + DrinkTip(guest));
        long OrderValue(DayGuest guest) => (long)guest.price + StreakCoins(guest);
        public int NextPrice => AtCounter ? CounterPrice : queue.Count == 0 ? 0 : (int)Math.Min(
            int.MaxValue - (long)game.coins - PendingCash, Quote(queue[0]));
        public bool Ended => seconds <= 0;
        public DayGuest[] ClosingGuests { get; private set; }
        public int earned, served, lost, penalty, dishesServed, noblesServed;
        public int promotionRate => bonus;
        public int promotionEarned, streakEarned;
        public float flightDuration;
        public int flyingTo, flyingSlot;
        public float firstArrival = -1, shortcutAt = -1;
        public int shortcutGuest, shortcutSlot, shortcutDish;
        public int NetEarned => earned - penalty;

        readonly Diner game;
        readonly Random random;
        readonly Random boardRandom;
        readonly int[] boardPool;

        readonly int soothe, bonus, cooldown, welcome, tea, attract, streakPercentPerLayer, shortcutCooldown;
        readonly int[] menu;
        readonly int featured;
        readonly int[][] hints = new int[3][];
        readonly int[][] shortHints = new int[3][];
        public const int DurationSeconds = 150;
        double seconds = DurationSeconds, cooling, shortcutCooling, untilArrival;
        int sequence;

        public DayService(Diner game, int day, int soothe, int bonus, int cooldown, Random random)
            : this(game, day, new[] {
                new DaySkill(DaySkillKind.Soothe, soothe),
                new DaySkill(DaySkillKind.Promote, bonus),
                new DaySkill(DaySkillKind.Assist, cooldown)
            }, random) { }

        public DayService(Diner game, int day, DaySkill[] skills, Random random)
            : this(game, new TutorialProgress(day - 1), skills, random) { }

        public DayService(Diner game, TutorialProgress progression, DaySkill[] skills, Random random)
        {
            Progression = progression;
            int day = progression.Shift;
            this.game = game;
            this.day = day;
            this.random = random;
            var visitor = new Random(Guid.NewGuid().GetHashCode());
            visits = new float[progression.Guided ? 0 : visitor.Next(1,4)];
            float span = (float)DurationSeconds / Math.Max(1, visits.Length);
            for (int i=0; i<visits.Length; i++)
                visits[i] = span*i + 13 + (float)visitor.NextDouble()*(span-25);
            foreach (var skill in skills ?? Array.Empty<DaySkill>())
            {
                if (skill.power <= 0) continue;
                switch (skill.kind)
                {
                    case DaySkillKind.Soothe: soothe = skill.power; break;
                    case DaySkillKind.Promote: bonus = skill.power; break;
                    case DaySkillKind.Assist: cooldown = skill.power; break;
                    case DaySkillKind.Welcome: welcome = skill.power; break;
                    case DaySkillKind.Tea: tea = skill.power; break;
                    case DaySkillKind.Attract: attract = Math.Min(100, skill.power); break;
                    case DaySkillKind.Streak: streakPercentPerLayer = skill.power; break;
                    case DaySkillKind.Shortcut: shortcutCooldown = skill.power; break;
                }
            }
            // Allow time to see the opening ticket before the first automatic dish.
            cooling = cooldown > 0 ? Math.Min(5, cooldown) : double.PositiveInfinity;
            shortcutCooling = shortcutCooldown > 0 ? 0 : double.PositiveInfinity;
            untilArrival = 1 + random.NextDouble() * 1.5;

            menu = game.DayMenu();
            featured = Array.FindIndex(menu, index => game.dishes[index].id == game.lastDayDish);
            // Shuffling must not affect the arrival, order or patience rolls.
            boardRandom = new Random(unchecked(day * 1000003 + (int)(untilArrival * 100000000)));
            var pool = new List<int>();
            foreach (int dish in menu)
                foreach (var part in game.dishes[dish].ingredients)
                    if (!pool.Contains(part.index)) pool.Add(part.index);
            boardPool = pool.ToArray();

            // Keep a continuous ramen -> salad -> burger route for the opening lesson.
            GridSize = TargetSize();
            cells = new int[GridSize * GridSize];
            if (day == 1 && GridSize == 3)
            {
                string[] foods = { "cheese", "tomato", "flour", "lettuce", "beef", "egg",
                    "moon_potato_soup_ingredient", "noodles" };
                int[] pantry = Array.ConvertAll(foods, id => Array.FindIndex(game.foods, f => f.id == id));
                const string opening = "BNE" + "BLT" + "FCP";
                for (int i = 0; i < cells.Length; i++)
                    cells[i] = pantry["CTFLBEPN".IndexOf(opening[i])];
            }
            else Shuffle();
            if (Progression.Guided) Arrive();
        }

        void Arrive(bool noble=false)
        {
            var faces = new List<int> { 0, 1, 2, 3, 4 };
            foreach (var guest in queue) faces.Remove(guest.face);
            var options = new List<int>(menu);
            var orders = new int[Progression.Guided ? 1 : noble ? 3 : random.Next(1, 4)];
            long total = 0;
            for (int slot = 0; slot < orders.Length; slot++)
            {
                int pick = sequence == 0 && slot == 0 && featured >= 0 ? featured : random.Next(options.Count);
                if (slot==0 && !(sequence==0 && featured>=0) && options.Count>5 && random.Next(2)==0)
                    pick=random.Next(Math.Max(5,options.Count-5),options.Count);
                if (Progression.Guided) pick = sequence;
                orders[slot] = options[pick];
                options.RemoveAt(pick);
                total += game.DayDishPrice(orders[slot]);
            }
            int patience = 24 + 4 * orders.Length + random.Next(9) + welcome;
            bool vip = !noble && day >= 5 && sequence % 6 == 1;
            bool regular = !noble && day >= 3 && sequence % 6 == 2;
            if (noble) { nobleVisited=true; patience=55+welcome; }
            if (vip) { total *= 3; patience -= 12; }
            if (regular) patience += 20;
            if (sequence == 0) firstArrival = left;
            queue.Add(new DayGuest {
                arrivedAt = left, noble=noble, vip = vip, regular = regular,
                id = ++sequence, face = faces[random.Next(faces.Count)],
                orders = orders, done = new bool[orders.Length], patience = patience, time = patience,
                basePrice = (int)Math.Min(int.MaxValue, total),
                price = (int)Math.Min(int.MaxValue, (total * (100L + bonus) + 50) / 100)
            });
            var added = queue[queue.Count - 1];
            added.fries = Progression.Guided ? added.id == 3 : noble || added.id == 1 || added.id % 3 == 0;
            added.drink = Progression.Drinks && (noble || added.id == 1 || (added.id > 2 && (added.face + added.id + day) % 2 == 0));
            if (noble)
            {
                queue.RemoveAt(queue.Count-1);
                queue.Insert(0,added);
                RefreshBoard();
            }
            else if (queue.Count == 1)
            {
                if (GridSize != TargetSize()) RefreshBoard();
                else PrepareBoard();
            }
            untilArrival = (3 + random.NextDouble() * 4) * (100 - attract) / 100;
        }

        // Split long frames at each arrival, automatic dish and timeout. A full queue only holds
        // the arrival clock, never the patience of the customers already waiting.
        public void Tick(float dt, int drawingGuestId = 0)
        {
            const double epsilon = 0.00001;
            if (seconds <= 0 || dt <= 0) return;
            // A charged helper can act as soon as the player has lifted their finger.
            AutoAssist(drawingGuestId);
            Dispatch();
            double budget = dt;
            while (!Ended && budget > 0)
            {
                double step = StationStep(Math.Min(budget, seconds));
                if (CanArrive) step = Math.Min(step, untilArrival);
                if (queue.Count > 0 && cooling > 0) step = Math.Min(step, cooling > flightDuration + epsilon ? cooling - flightDuration : cooling);
                if (!Progression.Guided) foreach (var guest in queue) if (guest==queue[0] ? !AtCounter : !NobleActive) step = Math.Min(step, guest.time);
                budget -= step;
                AdvanceFryer(step);
                if (!Progression.Guided) seconds -= step;
                cooling = cooling <= step + epsilon ? 0 : cooling - step;
                shortcutCooling = shortcutCooling <= step + epsilon ? 0 : shortcutCooling - step;
                if (seconds <= epsilon)
                {
                    Close(true);
                    return;
                }
                if (CanArrive) untilArrival -= step;
                int lostBefore = lost;
                for (int i = queue.Count - 1; i >= 0; i--)
                {
                    var guest = queue[i];
                    if (Progression.Guided || (i==0 ? AtCounter : NobleActive)) continue;
                    guest.time -= step;
                    if (guest.time > epsilon) continue;
                    if (soothe > 0 && !guest.soothed)
                    {
                        guest.soothed = true;
                        guest.sootheAt = left;
                        guest.time = guest.patience * soothe / 100.0;
                    }
                    else
                    {
                        // The entire ticket is refunded at menu prices, excluding VIP and other bonuses.
                        long original = 0;
                        foreach (int dish in guest.orders) original += game.DayDishPrice(dish);
                        int fee = (int)Math.Min(Math.Max(0, game.coins), original);
                        game.coins -= fee;
                        penalty += fee;
                        queue.RemoveAt(i);
                        lost++;
                        if (i == 0) RefreshBoard();
                    }
                }
                if (lost != lostBefore) streak = 0;
                if (CanArrive && untilArrival <= epsilon) Arrive();
                AutoAssist(drawingGuestId);
                AdvanceStations(step);
            }
        }

        public bool Adjacent(int a, int b) => Math.Abs(a % GridSize - b % GridSize) + Math.Abs(a / GridSize - b / GridSize) == 1;

        // Portions represent ingredient types here, not quantities from the stockroom.
        static int IngredientBit(Portion[] parts, int food)
        {
            for (int i = 0; i < parts.Length; i++)
                if (parts[i].index == food) return 1 << i;
            return 0;
        }

        bool Matches(int dish, IList<int> path, int start, int length)
        {
            var parts = game.dishes[dish].ingredients;
            int used = 0;
            for (int i = start; i < start + length; i++)
            {
                int bit = IngredientBit(parts, cells[path[i]]);
                if (bit == 0 || (used & bit) != 0) return false;
                used |= bit;
            }
            return true;
        }

        // At most five cells per recipe. Search simple orthogonal paths, keeping
        // the largest number of existing ingredients without disturbing earlier routes.
        int[] FindRoute(int dish, ulong reserved, bool allowChanges)
        {
            var parts = game.dishes[dish].ingredients;
            var path = new int[parts.Length];
            int[] best = null;
            int bestCost = allowChanges ? parts.Length + 1 : 1;
            int keep = 0;
            ulong rewrite = 0;

            void Walk(int depth, ulong visited, int used, ulong changes, int cost)
            {
                if (cost >= bestCost) return;
                if (depth == path.Length)
                {
                    if (best == null) best = new int[path.Length];
                    Array.Copy(path, best, path.Length);
                    bestCost = cost;
                    keep = used;
                    rewrite = changes;
                    return;
                }
                for (int i = 0; i < cells.Length && bestCost > 0; i++)
                {
                    ulong tile = 1UL << i;
                    if ((visited & tile) != 0 || (depth > 0 && !Adjacent(path[depth - 1], i))) continue;
                    path[depth] = i;
                    int bit = IngredientBit(parts, cells[i]);
                    if (bit != 0 && (used & bit) == 0)
                        Walk(depth + 1, visited | tile, used | bit, changes, cost);
                    else if ((reserved & tile) == 0 && cost + 1 < bestCost)
                        Walk(depth + 1, visited | tile, used, changes | tile, cost + 1);
                }
            }

            Walk(0, 0, 0, 0, 0);
            if (best == null || bestCost == 0) return best;
            int missing = 0;
            foreach (int tile in best)
            {
                if ((rewrite & (1UL << tile)) == 0) continue;
                while ((keep & (1 << missing)) != 0) missing++;
                cells[tile] = parts[missing++].index;
            }
            return best;
        }

        int TargetSize()
        {
            // A challenge is a single deal, never a permanent increase in board size.
            int normal = day >= 3 && seconds <= 75 && served >= 3 ? 4 : 3;
            if (queue.Count == 0) return normal;
            int required = 0;
            foreach (int dish in queue[0].orders) required += game.dishes[dish].ingredients.Length;
            if (required > 9) normal = 4; // Up to three five-ingredient routes must fit.
            if (NobleActive) return day>=7 && day%2==1 ? 6 : 5;
            return normal;
        }

        void Shuffle()
        {
            // Deal complete shuffled sets so even a small pantry fills 36 plates.
            for (int i = 0; i < cells.Length; i++)
            {
                int start = i % boardPool.Length;
                int pick = boardRandom.Next(start, boardPool.Length);
                int tile = boardPool[pick];
                boardPool[pick] = boardPool[start];
                boardPool[start] = cells[i] = tile;
            }
        }

        void RefreshBoard()
        {
            var previous = cells;
            GridSize = TargetSize();
            cells = new int[GridSize * GridSize];
            Shuffle();
            PrepareBoard();
            if (previous.Length != cells.Length) return;
            for (int i = 0; i < cells.Length; i++)
                if (cells[i] != previous[i]) return;

            // A full 3x3 can have no spare tile. Rotate the board and its hints together.
            Array.Reverse(cells);
            if (queue.Count == 0) return;
            for (int i = 0; i < queue[0].orders.Length; i++)
            {
                ReverseRoute(hints[i]);
                if (shortcutCooldown > 0) ReverseRoute(shortHints[i]);
            }
            void ReverseRoute(int[] route)
            {
                for (int j = 0; j < route.Length; j++) route[j] = cells.Length - 1 - route[j];
            }
        }

        // On compatible two-course tickets, plant a shared endpoint in a randomly oriented snake.
        bool LinkPair(int[] orders)
        {
            if (day < 2 || orders.Length != 2) return false;
            var a = game.dishes[orders[0]].ingredients;
            var b = game.dishes[orders[1]].ingredients;
            int common = Array.FindIndex(a, p => IngredientBit(b, p.index) != 0);
            if (common < 0) return false;
            int bridge = a[common].index;
            int offset = boardRandom.Next(cells.Length - a.Length - b.Length + 2);
            bool transpose = boardRandom.Next(2) == 0;
            bool reverse = boardRandom.Next(2) == 0;
            int Place(int ingredient)
            {
                int row = offset / GridSize, col = offset++ % GridSize;
                if ((row & 1) != 0) col = GridSize - 1 - col;
                int tile = transpose ? col * GridSize + row : row * GridSize + col;
                if (reverse) tile = cells.Length - 1 - tile;
                cells[tile] = ingredient;
                return tile;
            }
            hints[0] = new int[a.Length];
            hints[1] = new int[b.Length];
            int n = 0;
            foreach (var part in a) if (part.index != bridge) hints[0][n++] = Place(part.index);
            hints[0][n] = hints[1][0] = Place(bridge);
            n = 1;
            foreach (var part in b) if (part.index != bridge) hints[1][n++] = Place(part.index);
            return true;
        }

        // Re-evaluate only when a customer reaches the front, never during a partial order.
        void PrepareBoard()
        {
            if (queue.Count == 0) return;
            var orders = queue[0].orders;
            ulong reserved = 0;
            bool linked = LinkPair(orders);
            for (int i = 0; !linked && i < orders.Length; i++)
            {
                hints[i] = FindRoute(orders[i], 0, false);
                if (hints[i] != null)
                    foreach (int tile in hints[i]) reserved |= 1UL << tile;
            }
            for (int i = 0; i < orders.Length; i++)
            {
                if (hints[i] != null) continue;
                hints[i] = FindRoute(orders[i], reserved, true);
                if (hints[i] == null)
                {
                    // TargetSize guarantees enough room for disjoint snake segments.
                    int offset = 0;
                    for (int j = 0; j < orders.Length; j++)
                    {
                        var parts = game.dishes[orders[j]].ingredients;
                        hints[j] = new int[parts.Length];
                        for (int k = 0; k < parts.Length; k++, offset++)
                        {
                            int row = offset / GridSize, col = offset % GridSize;
                            int tile = row * GridSize + (row % 2 == 0 ? col : GridSize - 1 - col);
                            hints[j][k] = tile;
                            cells[tile] = parts[k].index;
                        }
                    }
                    break;
                }
                foreach (int tile in hints[i]) reserved |= 1UL << tile;
            }
            if (shortcutCooldown == 0) return;
            for (int i = 0; i < orders.Length; i++)
            {
                // Prefer an unambiguous pair, e.g. not tomato + egg for salad and soup.
                var route = hints[i];
                int start = 0;
                while (start + 2 < route.Length &&
                    Array.Exists(orders, other => other != orders[i] && Matches(other, route, start, 2))) start++;
                shortHints[i] = new[] { route[start], route[start + 1] };
            }
        }

        public int[] Hint(int slot)
        {
            if (queue.Count == 0 || slot < 0 || slot >= queue[0].orders.Length || queue[0].done[slot]) return null;
            return shortcutReady ? shortHints[slot] : hints[slot];
        }

        public bool Submit(int guestId, IList<int> path, int preferredSlot = -1)
        {
            if (AtCounter || Ended || queue.Count == 0 || guestId != queue[0].id || path == null || path.Count < 2) return false;
            var guest = queue[0];
            if (path.Count > 1 + 4 * guest.orders.Length) return false;
            for (int i = 0; i < path.Count; i++)
                if (path[i] < 0 || path[i] >= cells.Length || (i > 0 && !Adjacent(path[i - 1], path[i]))) return false;

            if (path.Count == 2 && shortcutReady)
            {
                // Honor the selected recipe first. Otherwise serve a natural
                // two-ingredient recipe before spending a shortcut on a longer one.
                int slot = -1;
                for (int i = 0; i < guest.orders.Length; i++)
                {
                    if (guest.done[i] || !Matches(guest.orders[i], path, 0, 2)) continue;
                    if (i == preferredSlot) { slot = i; break; }
                    if (slot < 0 || game.dishes[guest.orders[i]].ingredients.Length == 2) slot = i;
                }
                if (slot < 0) return false;
                if (game.dishes[guest.orders[slot]].ingredients.Length > 2)
                {
                    shortcutCooling = shortcutCooldown;
                    shortcutAt = left;
                    shortcutSlot = slot;
                    shortcutGuest = guest.id;
                    shortcutDish = guest.orders[slot];
                }
                Serve(guest, 1 << slot);
                return true;
            }

            // Each complete recipe shares its last tile with the next. Try at
            // most six orderings and commit only if the entire stroke matches.
            int Chain(int start, int mask)
            {
                if (start == path.Count - 1) return mask;
                for (int choice = -1; choice < guest.orders.Length; choice++)
                {
                    int slot = choice < 0 ? preferredSlot : choice;
                    if (slot < 0 || slot >= guest.orders.Length || choice == preferredSlot && choice >= 0) continue;
                    if (guest.done[slot] || (mask & (1 << slot)) != 0) continue;
                    int dish = guest.orders[slot];
                    int length = game.dishes[dish].ingredients.Length;
                    if (start + length > path.Count || !Matches(dish, path, start, length)) continue;
                    int match = Chain(start + length - 1, mask | (1 << slot));
                    if (match != 0) return match;
                }
                return 0;
            }
            int result = Chain(0, 0);
            if (result == 0) return false;
            Serve(guest, result);
            return true;
        }

        void AutoAssist(int drawingGuestId)
        {
            if (AtCounter || queue.Count == 0 || queue[0].id == drawingGuestId)
            {
                flyingTo = 0;
                return;
            }
            if (cooling > flightDuration + .00001) return;
            var guest = queue[0];
            int slot = Array.IndexOf(guest.done, false);
            // Wind up during cooldown. Reacquire after a stroke or a departure.
            if (flightDuration > 0 && (flyingTo != guest.id || flyingSlot != slot))
            {
                flyingTo = guest.id;
                flyingSlot = slot;
                cooling = flightDuration;
                return;
            }
            if (cooling > 0) return;
            flyingTo = 0;
            Serve(guest, 1 << slot, true);
            assists++;
            cooling = cooldown;
        }

        void Serve(DayGuest guest, int mask, bool automatic = false)
        {
            int count = 0;
            for (int i = 0; i < guest.done.Length; i++)
            {
                if ((mask & (1 << i)) == 0) continue;
                guest.done[i] = true;
                count++;
            }
            DishesCompleted?.Invoke(guest, mask, automatic);
            // Apply tea before advancing the queue, including on the last dish.
            if (tea > 0)
                for (int i = 1; i < queue.Count; i++)
                {
                    var waiting = queue[i];
                    if (waiting.time < waiting.patience) waiting.teaAt = left;
                    waiting.time = Math.Min(waiting.patience, waiting.time + tea * count);
                }
            if (Array.IndexOf(guest.done, false) >= 0) return;
            CounterPrice = NextPrice;
            lockedStreakPercent = StreakPercent;
            AtCounter = true;
            flyingTo = 0;
            OrderReady?.Invoke(this);
        }

    }
}
