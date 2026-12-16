using System;
using System.Collections.Generic;

namespace CosmicKitchen
{
    public sealed class DayGuest
    {
        public int id, face, price;
        public int[] orders;
        public bool[] done;
        public float patience;
        public bool soothed;
        internal double time;
        public float remaining => (float)time;
    }

    public sealed class DayService
    {
        public readonly List<DayGuest> queue = new List<DayGuest>(3);
        public readonly int[] cells = new int[16];
        public float left => (float)seconds;
        public float assistLeft => (float)cooling;
        public float shortcutLeft => (float)shortcutCooling;
        public bool shortcutReady => !Ended && queue.Count > 0 && shortcutCooling <= 0;
        public int assists { get; private set; }
        public int streak { get; private set; }
        long OrderValue(DayGuest guest) => guest.price + (long)streak * streakBonus;
        public int NextPrice => queue.Count == 0 ? 0 : (int)Math.Min(
            int.MaxValue - (long)game.coins, OrderValue(queue[0]));
        public bool Ended => seconds <= 0;
        public int earned, served, lost, penalty;
        public int NetEarned => earned - penalty;

        readonly Diner game;
        readonly Random random;
        readonly Random boardRandom;
        readonly int[] boardPool;
        readonly int[] previousCells = new int[16];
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

            // The last row allows ramen -> salad -> burger without backtracking.
            const string board = "CTFL" + "BETP" + "TNLB" + "LBCF";
            string[] foods = { "cheese", "tomato", "flour", "lettuce", "beef", "egg",
                "moon_potato_soup_ingredient", "noodles" };
            int[] pantry = Array.ConvertAll(foods, id => Array.FindIndex(game.foods, f => f.id == id));
            for (int i = 0; i < cells.Length; i++)
            {
                int tile = i;
                for (int turn = 0; turn < (day - 1) % 4; turn++)
                    tile = 12 - 4 * (tile % 4) + tile / 4;
                cells[i] = pantry["CTFLBEPN".IndexOf(board[tile])];
            }
            menu = game.DayMenu();
            featured = Array.FindIndex(menu, index => game.dishes[index].id == game.lastDayDish);
            // Shuffling must not affect the arrival, order or patience rolls.
            boardRandom = new Random(unchecked(day * 1000003 + (int)(untilArrival * 100000000)));
            var pool = new List<int>(cells);
            foreach (int dish in menu)
                foreach (var part in game.dishes[dish].ingredients)
                    if (!pool.Contains(part.index)) pool.Add(part.index);
            boardPool = pool.ToArray();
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
                total += game.dishes[orders[slot]].salePrice;
            }
            int patience = 24 + 4 * orders.Length + random.Next(9) + welcome;
            queue.Add(new DayGuest {
                id = ++sequence, face = faces[random.Next(faces.Count)],
                orders = orders, done = new bool[orders.Length], patience = patience, time = patience,
                price = (int)Math.Min(int.MaxValue, (total * (100L + bonus) + 50) / 100)
            });
            if (queue.Count == 1) PrepareBoard();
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
                if (queue.Count > 0 && cooling > 0) step = Math.Min(step, cooling);
                foreach (var guest in queue) step = Math.Min(step, guest.time);
                budget -= step;
                seconds -= step;
                cooling = cooling <= step + epsilon ? 0 : cooling - step;
                shortcutCooling = shortcutCooling <= step + epsilon ? 0 : shortcutCooling - step;
                if (seconds <= epsilon)
                {
                    seconds = 0;
                    queue.Clear();
                    return;
                }
                if (queue.Count < 3) untilArrival -= step;
                int lostBefore = lost;
                for (int i = queue.Count - 1; i >= 0; i--)
                {
                    var guest = queue[i];
                    guest.time -= step;
                    if (guest.time > epsilon) continue;
                    if (soothe > 0 && !guest.soothed)
                    {
                        guest.soothed = true;
                        guest.time = guest.patience * soothe / 100.0;
                    }
                    else
                    {
                        // Round each incomplete order to the nearest coin. A player never incurs debt.
                        int fee = (int)Math.Min(Math.Max(0, game.coins), (OrderValue(guest) + 2) / 5);
                        game.coins -= fee;
                        penalty += fee;
                        queue.RemoveAt(i);
                        if (i == 0) PrepareBoard();
                        lost++;
                    }
                }
                // Simultaneous departures all use the quote from before the streak broke.
                if (lost != lostBefore) streak = 0;
                if (queue.Count < 3 && untilArrival <= epsilon) Arrive();
                AutoAssist(drawingGuestId);
            }
        }

        static bool Adjacent(int a, int b) => Math.Abs(a % 4 - b % 4) + Math.Abs(a / 4 - b / 4) == 1;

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
        int[] FindRoute(int dish, int reserved, bool allowChanges)
        {
            var parts = game.dishes[dish].ingredients;
            var path = new int[parts.Length];
            int[] best = null;
            int bestCost = allowChanges ? parts.Length + 1 : 1;
            int keep = 0, rewrite = 0;

            void Walk(int depth, int visited, int used, int changes, int cost)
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
                    int tile = 1 << i;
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
                if ((rewrite & (1 << tile)) == 0) continue;
                while ((keep & (1 << missing)) != 0) missing++;
                cells[tile] = parts[missing++].index;
            }
            return best;
        }

        void RefreshBoard()
        {
            Array.Copy(cells, previousCells, cells.Length);
            for (int i = 0; i < cells.Length; i++)
            {
                int pick = boardRandom.Next(i, boardPool.Length);
                int tile = boardPool[pick];
                boardPool[pick] = boardPool[i];
                boardPool[i] = cells[i] = tile;
            }
            PrepareBoard();
            for (int i = 0; i < cells.Length; i++)
                if (cells[i] != previousCells[i]) return;

            // Even if repairing the routes recreated the old board, at most
            // three five-tile recipes are reserved, leaving a free tile to vary.
            int reserved = 0;
            if (queue.Count != 0)
                for (int i = 0; i < queue[0].orders.Length; i++)
                    foreach (int tile in hints[i]) reserved |= 1 << tile;
            int free = 0;
            while ((reserved & (1 << free)) != 0) free++;
            cells[free] = Array.Find(boardPool, tile => tile != cells[free]);
        }

        // Called only when a new customer reaches the front. A waiting arrival,
        // a partial order or an active drag cannot reshuffle this customer's board.
        void PrepareBoard()
        {
            if (queue.Count == 0) return;
            var orders = queue[0].orders;
            int reserved = 0;
            for (int i = 0; i < orders.Length; i++)
            {
                hints[i] = FindRoute(orders[i], 0, false);
                if (hints[i] != null)
                    foreach (int tile in hints[i]) reserved |= 1 << tile;
            }
            for (int i = 0; i < orders.Length; i++)
            {
                if (hints[i] != null) continue;
                hints[i] = FindRoute(orders[i], reserved, true);
                if (hints[i] == null)
                {
                    // Fragmented free space: three five-ingredient dishes still
                    // fit on disjoint segments of a single 16-cell snake.
                    int offset = 0;
                    for (int j = 0; j < orders.Length; j++)
                    {
                        var parts = game.dishes[orders[j]].ingredients;
                        hints[j] = new int[parts.Length];
                        for (int k = 0; k < parts.Length; k++, offset++)
                        {
                            int tile = (offset & 4) == 0 ? offset : offset ^ 3;
                            hints[j][k] = tile;
                            cells[tile] = parts[k].index;
                        }
                    }
                    break;
                }
                foreach (int tile in hints[i]) reserved |= 1 << tile;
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
                if (game.dishes[guest.orders[slot]].ingredients.Length > 2) shortcutCooling = shortcutCooldown;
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
            if (cooling > 0 || queue.Count == 0 || queue[0].id == drawingGuestId) return;
            var guest = queue[0];
            int slot = Array.IndexOf(guest.done, false);
            Serve(guest, 1 << slot);
            assists++;
            cooling = cooldown;
        }

        void Serve(DayGuest guest, int mask)
        {
            int count = 0;
            for (int i = 0; i < guest.done.Length; i++)
            {
                if ((mask & (1 << i)) == 0) continue;
                guest.done[i] = true;
                count++;
            }
            // Apply tea before advancing the queue, including on the last dish.
            if (tea > 0)
                for (int i = 1; i < queue.Count; i++)
                {
                    var waiting = queue[i];
                    waiting.time = Math.Min(waiting.patience, waiting.time + tea * count);
                }
            if (Array.IndexOf(guest.done, false) >= 0) return;
            int payment = NextPrice;
            game.coins += payment;
            earned += payment;
            served++;
            if (streakBonus > 0) streak = Math.Min(streak + 1, 5);
            queue.RemoveAt(0);
            RefreshBoard();
        }
    }
}
