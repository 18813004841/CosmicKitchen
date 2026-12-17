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
        public bool soothed, vip, regular;
        public int chainTip, diagonals;
        internal double time;
        public float remaining => (float)time;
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
        public readonly int festival;
        public int energy, chainEarned, drinkEarned, feverEarned;
        public double fever, brewing;
        public int cups, drinks, hintCount, misses, diagonalAttempts;
        public bool ready => cups > 0;
        public int Capacity => game.Gear(1) >= 3 ? 2 : 1;
        public int FeverSeconds => game.Gear(5) >= 2 ? 13 : 10;
        public bool Unlimited => game.Gear(4) == 4 || fever > 0 && game.Gear(5) >= 5;
        public int Wild => queue.Count > 0 && ((game.Gear(3) > 0 && (queue[0].id - 1) % (6 - game.Gear(3)) == 0) ||
            (fever > 0 && game.Gear(5) >= 4)) ? (queue[0].id * 7 + 1) % cells.Length : -1;
        double robot;
        public int robotSales;
        public bool Diagonal(int a, int b) => Math.Abs(a % GridSize - b % GridSize) == 1 && Math.Abs(a / GridSize - b / GridSize) == 1;
        public bool CanLink(IList<int> line, int cell)
        {
            int last = line[line.Count - 1];
            if (Adjacent(last, cell)) return true;
            if (!Diagonal(last, cell)) return false;
            if (Unlimited || line.Count > 1 && line[line.Count - 2] == cell) return true;
            int used = queue[0].diagonals;
            for (int i = 1; i < line.Count; i++) if (Diagonal(line[i - 1], line[i])) used++;
            return used < game.Gear(4);
        }
        public bool Lit(int slot, int cell, IList<int> line)
        {
            int lens = game.Gear(0);
            if (lens == 0 || queue.Count == 0 || slot < 0) return false;
            if (lens >= 3 && line.Count > 0 && !CanLink(line, cell)) return false;
            if (cell == Wild) return true;
            int food = cells[cell];
            if (lens >= 2) foreach (int step in line) if (step != Wild && cells[step] == food) return false;
            return IngredientBit(game.dishes[queue[0].orders[slot]].ingredients, food) != 0;
        }
        public bool Bridge(int cell) => game.Gear(0) >= 4 && queue.Count > 0 && queue[0].orders.Length == 2 &&
            !queue[0].done[0] && !queue[0].done[1] && hints[0][hints[0].Length - 1] == cell && hints[1][0] == cell;
        public string flash;
        public float flashUntil;
        static readonly string[] Headlines = new[] { "一笔双菜 +25% · 三菜 +60%", "慢享日 · 耐心 +6秒", "星火节 · 蓄能加倍", "汽水节 · 饮品双倍" };
        public string News => Headlines[festival];
        public bool Automatic => game.Gear(1) >= 4;
        public bool Brew()
        {
            if (Ended || game.Gear(1) == 0 || cups >= Capacity || brewing > 0) return false;
            brewing = game.Gear(1) >= 2 ? 3 : 5;
            return true;
        }

        public bool Prioritize(DayGuest target)
        {
            if (Ended || day < 3 || queue.IndexOf(target) <= 0) return false;
            queue.Remove(target);
            queue.Insert(0, target);
            flyingTo = 0;
            RefreshBoard();
            return true;
        }

        int DrinkTip(DayGuest guest) => ready ? Math.Max(1, (guest.basePrice * (game.Gear(1) >= 5 ? 35 : 20) + 50) / 100) * (festival == 3 ? 2 : 1) : 0;
        long Quote(DayGuest guest) => (OrderValue(guest) + guest.chainTip + DrinkTip(guest)) * (fever > 0 ? (game.Gear(5) >= 3 ? 5 : 4) : 2) / 2;
        long OrderValue(DayGuest guest) => guest.price + (long)streak * streakBonus;
        public int NextPrice => queue.Count == 0 ? 0 : (int)Math.Min(
            int.MaxValue - (long)game.coins, Quote(queue[0]));
        public bool Ended => seconds <= 0;
        public DayGuest[] ClosingGuests { get; private set; }
        public int earned, served, lost, penalty;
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
        int fiveAt = -1, lostAtFive;
        bool sixDealt;
        readonly int soothe, bonus, cooldown, welcome, tea, attract, streakBonus, shortcutCooldown;
        readonly int[] menu;
        readonly int featured;
        readonly int[][] hints = new int[3][];
        readonly int[][] shortHints = new int[3][];
        double seconds = 120, cooling, shortcutCooling, untilArrival;
        int sequence;

        public DayService(Diner game, int day, int soothe, int bonus, int cooldown, Random random)
            : this(game, day, new[] {
                new DaySkill(DaySkillKind.Soothe, soothe),
                new DaySkill(DaySkillKind.Promote, bonus),
                new DaySkill(DaySkillKind.Assist, cooldown)
            }, random) { }

        public DayService(Diner game, int day, DaySkill[] skills, Random random)
        {
            this.game = game;
            this.day = day;
            // Separate daily roll so events never perturb the opening tutorial or ticket RNG.
            festival = day < 3 ? 0 : new Random(day * 7919).Next(1, game.Gear(1) == 0 ? 3 : 4);
            robot = game.Gear(6) == 0 ? double.PositiveInfinity : 35 - 5 * game.Gear(6);
            if (Automatic) Brew();
            if (day >= 3) { flash = "点顾客换桌 · 双菜 +25%"; flashUntil = 116; }
            this.random = random;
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
                    case DaySkillKind.Streak: streakBonus = skill.power; break;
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
        }

        void Arrive()
        {
            var faces = new List<int> { 0, 1, 2, 3, 4 };
            foreach (var guest in queue) faces.Remove(guest.face);
            var options = new List<int>(menu);
            var orders = new int[random.Next(1, 4)];
            long total = 0;
            for (int slot = 0; slot < orders.Length; slot++)
            {
                int pick = sequence == 0 && slot == 0 && featured >= 0 ? featured : random.Next(options.Count);
                orders[slot] = options[pick];
                options.RemoveAt(pick);
                total += game.DayDishPrice(orders[slot]);
            }
            int patience = 24 + 4 * orders.Length + random.Next(9) + welcome;
            bool vip = day >= 5 && sequence % 6 == 1;
            bool regular = day >= 3 && sequence % 6 == 2;
            if (vip) { total *= 3; patience -= 12; }
            if (regular) patience += 20;
            if (festival == 1) patience += 6;
            if (sequence == 0) firstArrival = left;
            queue.Add(new DayGuest {
                arrivedAt = left, vip = vip, regular = regular,
                id = ++sequence, face = faces[random.Next(faces.Count)],
                orders = orders, done = new bool[orders.Length], patience = patience, time = patience,
                basePrice = (int)Math.Min(int.MaxValue, total),
                price = (int)Math.Min(int.MaxValue, (total * (100L + bonus) + 50) / 100)
            });
            if (queue.Count == 1)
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
            if (Ended || dt <= 0) return;
            // A charged helper can act as soon as the player has lifted their finger.
            AutoAssist(drawingGuestId);
            double budget = dt;
            while (!Ended && budget > 0)
            {
                double step = Math.Min(budget, seconds);
                if (queue.Count < 3) step = Math.Min(step, untilArrival);
                if (queue.Count > 0 && cooling > 0) step = Math.Min(step, cooling > flightDuration + epsilon ? cooling - flightDuration : cooling);
                bool frozen = fever > 0;
                if (frozen) step = Math.Min(step, fever);
                else foreach (var guest in queue) step = Math.Min(step, guest.time);
                if (brewing > 0) step = Math.Min(step, brewing / (frozen ? 2 : 1));
                if (robot > 0) step = Math.Min(step, robot);
                robot = Math.Max(0, robot - step);
                budget -= step;
                fever = fever <= step + epsilon ? 0 : fever - step;
                if (brewing > 0)
                {
                    brewing -= step * (frozen ? 2 : 1);
                    if (brewing <= epsilon) { brewing = 0; cups++; if (Automatic) Brew(); }
                }
                seconds -= step;
                cooling = cooling <= step + epsilon ? 0 : cooling - step;
                shortcutCooling = shortcutCooling <= step + epsilon ? 0 : shortcutCooling - step;
                if (seconds <= epsilon)
                {
                    seconds = 0;
                    ClosingGuests = queue.ToArray();
                    queue.Clear();
                    return;
                }
                if (queue.Count < 3) untilArrival -= step;
                int lostBefore = lost;
                for (int i = queue.Count - 1; i >= 0; i--)
                {
                    var guest = queue[i];
                    if (!frozen) guest.time -= step;
                    if (guest.time > epsilon) continue;
                    if (soothe > 0 && !guest.soothed)
                    {
                        guest.soothed = true;
                        guest.sootheAt = left;
                        guest.time = guest.patience * soothe / 100.0;
                    }
                    else
                    {
                        // Round each incomplete order to the nearest coin. A player never incurs debt.
                        int fee = (int)Math.Min(Math.Max(0, game.coins), (OrderValue(guest) + 2) / 5);
                        game.coins -= fee;
                        penalty += fee;
                        queue.RemoveAt(i);
                        lost++;
                        if (i == 0) RefreshBoard();
                    }
                }
                // Simultaneous departures all use the quote from before the streak broke.
                if (lost != lostBefore) streak = 0;
                if (queue.Count < 3 && untilArrival <= epsilon) Arrive();
                if (robot <= epsilon)
                {
                    int index = queue.Count > 1 ? queue.FindIndex(1, g => g.orders.Length == 1) : -1;
                    if (index > 0)
                    {
                        var waiting = queue[index];
                        waiting.done[0] = true;
                        Checkout(waiting);
                        queue.RemoveAt(index);
                        robotSales++;
                        robot = 35 - 5 * game.Gear(6);
                        flash = "机器人已送餐";
                        flashUntil = left - 2;
                    }
                }
                AutoAssist(drawingGuestId);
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
                if (path[i] == Wild)
                {
                    for (int j = start; j < i; j++) if (path[j] == Wild) return false;
                    continue;
                }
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
            if (day < 7 || seconds > 60 || seconds < 15 || served - lost < 6) return normal;
            if (fiveAt < 0) return 5;
            if (day >= 15 && seconds <= 30 && !sixDealt && served >= fiveAt + 4 && lost == lostAtFive)
                return 6;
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
            // Count only actual deals, including switching tables, never size probes or empty queues.
            if (GridSize == 5) { fiveAt = served; lostAtFive = lost; }
            if (GridSize == 6) sixDealt = true;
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
            if (Ended || queue.Count == 0 || guestId != queue[0].id || path == null || path.Count < 2) return false;
            var guest = queue[0];
            if (path.Count > 1 + 4 * guest.orders.Length) return false;
            int diagonals = 0;
            for (int i = 0; i < path.Count; i++)
            {
                if (path[i] < 0 || path[i] >= cells.Length) return false;
                if (i == 0 || Adjacent(path[i-1], path[i])) continue;
                if (!Diagonal(path[i-1], path[i])) return false;
                diagonals++;
            }
            if (!Unlimited && guest.diagonals + diagonals > game.Gear(4)) return false;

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
                if (!Unlimited) guest.diagonals += diagonals;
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
            if (!Unlimited) guest.diagonals += diagonals;
            Serve(guest, result);
            return true;
        }

        void AutoAssist(int drawingGuestId)
        {
            if (queue.Count == 0 || queue[0].id == drawingGuestId)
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
            if (!automatic && day >= 2)
            {
                if (count >= 2)
                {
                    int value = 0;
                    for (int i = 0; i < guest.orders.Length; i++)
                        if ((mask & (1 << i)) != 0) value += game.DayDishPrice(guest.orders[i]);
                    guest.chainTip = (value * (count == 3 ? 60 : 25) + 50) / 100;
                    flash = count + " 菜连做 +" + guest.chainTip + " 金";
                    flashUntil = left - 2;
                }
                if (fever <= 0)
                {
                    energy += (count == 1 ? 5 : count == 2 ? 30 : 55) * (festival == 2 ? 2 : 1) * (game.Gear(5) >= 1 ? 6 : 5) / 5;
                    if (energy >= 100) { energy = 0; fever = FeverSeconds; }
                }
            }
            // Apply tea before advancing the queue, including on the last dish.
            if (tea > 0)
                for (int i = 1; i < queue.Count; i++)
                {
                    var waiting = queue[i];
                    if (waiting.time < waiting.patience) waiting.teaAt = left;
                    waiting.time = Math.Min(waiting.patience, waiting.time + tea * count);
                }
            if (Array.IndexOf(guest.done, false) >= 0) return;
            Checkout(guest);
            queue.RemoveAt(0);
            RefreshBoard();
        }

        void Checkout(DayGuest guest)
        {
            int payment = (int)Math.Min(int.MaxValue - (long)game.coins, Quote(guest));
            game.coins += payment;
            earned += payment;
            promotionEarned += Math.Max(0, Math.Min(payment, guest.price) - guest.basePrice);
            int extra = Math.Max(0, payment - guest.price);
            int streakPay = Math.Min(extra, streak * streakBonus);
            streakEarned += streakPay;
            extra -= streakPay;
            int chainPay = Math.Min(extra, guest.chainTip);
            chainEarned += chainPay;
            int drinkPay = Math.Min(extra - chainPay, DrinkTip(guest));
            drinkEarned += drinkPay;
            feverEarned += extra - chainPay - drinkPay;
            if (ready)
            {
                cups--; drinks++;
                if (Automatic) Brew();
            }
            served++;
            if (streakBonus > 0) streak = Math.Min(streak + 1, 5);
        }
    }
}
