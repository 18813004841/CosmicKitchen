using System;
using System.Collections.Generic;
using UnityEngine;

namespace CosmicKitchen
{
    internal enum VisitStage { Arriving, WantsOrder, Ordering, Queued, PlayerPreparing, Cooking, Ready, Delivering, Leaving }

    internal sealed class RestaurantVisit
    {
        internal int TableId;
        internal int SeatIndex;
        internal bool SeatReleased;
        internal Vector2 SeatOffset;
        internal DishRow Dish;
        internal RestaurantCharacter Guest;
        internal VisitStage Stage;
        internal float Deadline;
        internal float WaitDuration;
        internal float CookFinish;
        internal float CookDuration;
        internal float ChefMayClaimAt;
    }

    internal sealed class RestaurantCharacterManager
    {
        internal const int ProsperityPerExpansion = 3;
        private const float OrderWaitSeconds = 85f;
        private const float MealWaitMultiplier = 2f;
        private const float MealGraceSeconds = 85f;
        private const float ArrivalRollInterval = 2f;
        private readonly Transform parent;
        private readonly RestaurantRouteManager routes;
        private readonly DiningArea[] dining;
        private readonly UserDataModel user;
        private readonly int decorationBonus;
        private int unlockedSeats;
        private readonly int counterSlot;
        private readonly List<CharacterDefinition> guestTypes = new();
        private readonly List<DishRow> listedDishes = new();
        private readonly List<RestaurantVisit> visits = new();
        // Appending here preserves order placement time within each status group.
        private readonly List<RestaurantVisit> orders = new();
        private readonly Sprite bubble;
        private readonly Sprite waitBar;
        private readonly Font floatingFont;
        private readonly Dictionary<string, CharacterDefinition> staffTypes = new();
        private readonly List<Worker> workers = new();
        private float nextArrivalRoll;
        private RestaurantVisit playerOrder;
        private float playerElapsed;
        private readonly List<RestaurantVisit> playerDishes = new();
        private float playerPickupAllowedAt;
        private GameObject playerCounterDish;
        private int PlayerCounterSlot => (counterSlot + 1) % RestaurantRouteManager.CounterSlotCount;

        internal int Prosperity { get; private set; }
        internal bool HasListedDishes => listedDishes.Count > 0;
        internal bool CanCookListedDish => listedDishes.Exists(user.HasIngredients);
        internal bool HasChef => workers.Exists(worker => worker.Member.chef);
        internal float ArrivalChance
        {
            get
            {
                var demand = Mathf.Lerp(.065f, .16f, Prosperity / 100f)
                    + .03f * Mathf.InverseLerp(4f, dining.Length * 4f, unlockedSeats);
                var serviceTeams = Mathf.Min(user.StaffCount(false), Mathf.Max(1, user.StaffCount(true)));
                return Mathf.Min(demand, .09f + .027f * serviceTeams);
            }
        }
        internal IReadOnlyList<RestaurantVisit> Orders => orders;
        internal RestaurantVisit PlayerOrder => playerOrder;
        internal float PlayerProgress => playerOrder == null ? 0f : Mathf.Clamp01(playerElapsed / playerOrder.CookDuration);
        internal event Action OrdersChanged;

        internal bool TryClaimPlayerOrder(RestaurantVisit order)
        {
            if (playerOrder != null || order == null || order.Stage != VisitStage.Queued ||
                Time.time >= order.Deadline || !orders.Contains(order))
                return false;

            playerOrder = order;
            playerElapsed = 0f;
            order.Stage = VisitStage.PlayerPreparing;
            order.CookDuration = order.Dish.cookSeconds * .5f / (1f + .08f * (user.Level - 1));
            OrdersChanged?.Invoke();
            return true;
        }

        internal bool TryAddPlayerIngredient(RestaurantVisit order, Ingredient ingredient)
        {
            if (order != playerOrder || order?.Stage != VisitStage.PlayerPreparing)
                return false;
            var required = Array.Find(order.Dish.ingredients, item => item.ingredientId == ingredient.Id);
            return required != null && user.ReservedPlayerIngredients(ingredient.Id) < required.quantity &&
                user.TryReservePlayerIngredient(ingredient);
        }

        internal bool IsPlayerRecipeFilled(RestaurantVisit order)
        {
            if (order != playerOrder || order?.Stage != VisitStage.PlayerPreparing)
                return false;
            foreach (var item in order.Dish.ingredients)
                if (user.ReservedPlayerIngredients(item.ingredientId) < item.quantity)
                    return false;
            return true;
        }

        internal void AdvancePlayerCooking(RestaurantVisit order, float seconds)
        {
            if (seconds <= 0f || !IsPlayerRecipeFilled(order) || Time.time >= order.Deadline)
                return;

            playerElapsed += seconds;
            if (playerElapsed < order.CookDuration)
                return;

            order.Stage = VisitStage.Ready;
            playerOrder = null;
            playerElapsed = 0f;
            playerDishes.Add(order);
            if (playerDishes.Count == 1)
                ShowNextPlayerDish();
            user.FinishPlayerIngredients(refund: false);
            OrdersChanged?.Invoke();
        }

        internal void CancelPlayerCooking(RestaurantVisit order)
        {
            if (order != playerOrder || order?.Stage != VisitStage.PlayerPreparing)
                return;

            playerOrder = null;
            playerElapsed = 0f;
            order.Stage = VisitStage.Queued;
            order.ChefMayClaimAt = Time.time;
            user.FinishPlayerIngredients(refund: true);
            OrdersChanged?.Invoke();
        }

        internal RestaurantCharacterManager(Transform parent, RestaurantRouteManager routes,
            RestaurantCharacterTable table, DiningTable dining, SceneTable scene, UserDataModel user,
            string bubbleSprite, Font floatingFont)
        {
            this.parent = parent;
            this.routes = routes;
            this.dining = dining.rows;
            this.user = user;
            bubble = RestaurantConfiguration.LoadSprite(bubbleSprite);
            waitBar = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), new Vector2(.5f, .5f), 1f);
            parent.gameObject.AddComponent<RuntimeSpriteOwner>().Initialize(waitBar);
            this.floatingFont = floatingFont;

            decorationBonus = scene.decorationBonus;

            foreach (var row in table.rows)
            {
                if (!row.isWaiter && !row.isChef)
                    guestTypes.Add(new CharacterDefinition(row));
                else
                    staffTypes.Add(row.id, new CharacterDefinition(row));
            }

            counterSlot = table.counterSlot;
            if (guestTypes.Count == 0 || !routes.TryGetChefStation(counterSlot, out _))
                throw new InvalidOperationException("Invalid default restaurant staff or customer configuration.");

            RefreshStaff();
            RefreshProsperity();
        }

        internal void RefreshStaff()
        {
            for (var i = workers.Count - 1; i >= 0; i--)
            {
                var worker = workers[i];
                if (ContainsStaff(worker.Member))
                    continue;
                workers.RemoveAt(i);
                UnityEngine.Object.Destroy(worker.Actor.gameObject);
            }

            foreach (var member in user.Staff)
            {
                if (workers.Exists(worker => worker.Member == member))
                    continue;
                var slot = counterSlot;
                while (workers.Exists(worker => worker.Slot == slot && worker.Member.chef == member.chef))
                    slot = (slot + 2) % RestaurantRouteManager.CounterSlotCount;

                var definition = staffTypes[user.StaffType(member).id];
                var actor = Spawn(definition.Row.name);
                workers.Add(new Worker { Member = member, Actor = actor, Slot = slot });
                if (member.chef)
                {
                    routes.TryGetChefStation(slot, out var station);
                    actor.BeginKitchenWork(definition, station, false, member.SpeedMultiplier, null);
                }
                else
                    actor.BeginWaiter(definition, routes.WaiterEntranceStop(slot), member.SpeedMultiplier);
            }
        }

        private bool ContainsStaff(StaffMember member)
        {
            foreach (var employee in user.Staff)
                if (employee == member)
                    return true;
            return false;
        }

        internal bool IsStaffBusy(StaffMember member)
        {
            var worker = workers.Find(entry => entry.Member == member);
            return worker?.Order != null || (member.chef && user.StaffCount(true) == 1 &&
                visits.Exists(visit => visit.Stage != VisitStage.Leaving));
        }

        internal void RefreshProsperity()
        {
            listedDishes.Clear();
            var categoryCount = 0;
            foreach (DishCategory category in Enum.GetValues(typeof(DishCategory)))
            {
                var previousCount = listedDishes.Count;
                foreach (var dish in user.Menu.Dishes(category))
                    if (user.IsListed(dish))
                        listedDishes.Add(dish);
                if (listedDishes.Count > previousCount)
                    categoryCount++;
            }

            unlockedSeats = 0;
            var furnitureStyles = new HashSet<string>();
            foreach (var area in dining)
            {
                if (!user.IsDiningAreaUnlocked(area.id))
                    continue;
                unlockedSeats += area.chairOffsets.Length;
                furnitureStyles.Add(area.tableSprite);
                furnitureStyles.Add(area.chairSprite);
            }
            var expansionBonus = 1 + (user.UnlockedDiningCount - 1) * ProsperityPerExpansion;
            Prosperity = Mathf.Max(0, 5 * listedDishes.Count + 5 * categoryCount + expansionBonus
                + 2 * furnitureStyles.Count + decorationBonus + 8 * workers.Count);
        }

        internal void Tick()
        {
            var now = Time.time;
            foreach (var visit in visits)
            {
                if (visit.Stage == VisitStage.Arriving || visit.Stage == VisitStage.Leaving ||
                    float.IsPositiveInfinity(visit.Deadline))
                    continue;
                if (now >= visit.Deadline)
                {
                    EndVisit(visit, false);
                    if (user.Coins < 0)
                        return;
                }
                else
                    visit.Guest.SetWaitProgress((visit.Deadline - now) / visit.WaitDuration);
            }

            foreach (var worker in workers)
            {
                if (worker.Member.chef)
                    UpdateKitchen(worker, now);
                else if (worker.Order == null)
                    DispatchWaiter(worker);
            }

            if (now >= nextArrivalRoll)
            {
                nextArrivalRoll = now + ArrivalRollInterval;
                if (listedDishes.Count > 0 && UnityEngine.Random.value < ArrivalChance)
                    TrySpawnGuest();
            }
        }

        private bool TrySpawnGuest()
        {
            if (listedDishes.Count == 0 || unlockedSeats == 0)
                return false;

            var firstTable = UnityEngine.Random.Range(0, dining.Length);
            for (var i = 0; i < dining.Length; i++)
            {
                var table = dining[(firstTable + i) % dining.Length];
                if (!user.IsDiningAreaUnlocked(table.id))
                    continue;

                var guestType = guestTypes[UnityEngine.Random.Range(0, guestTypes.Count)];
                var seat = FindOpenSeat(table);
                if (seat < 0 || !routes.TryPlanGuest(table.id, seat, guestType.Row.seatAnchorOffset,
                    null, out var route))
                    continue;

                var visit = new RestaurantVisit
                {
                    TableId = table.id, SeatIndex = seat, SeatOffset = route.SeatOffset, Dish = PickDish()
                };
                visit.Guest = Spawn(guestType.Row.name);
                visits.Add(visit);
                var chairOrder = RestaurantWorld.DepthOrder(
                    RestaurantWorld.WorldPosition(table.position + route.SeatOffset));
                visit.Guest.BeginVisit(guestType, route.Waypoints, route.SeatOffset, chairOrder, () =>
                {
                    visit.WaitDuration = OrderWaitSeconds;
                    visit.Deadline = Time.time + visit.WaitDuration;
                    visit.Stage = VisitStage.WantsOrder;
                    visit.Guest.ShowOrderBubble(bubble, RestaurantConfiguration.LoadSprite(visit.Dish.icon), waitBar);
                }, () => visit.SeatReleased = true, () => visits.Remove(visit));
                return true;
            }

            return false;
        }

        private int FindOpenSeat(DiningArea table)
        {
            var count = table.chairOffsets.Length;
            var first = UnityEngine.Random.Range(0, count);
            for (var i = 0; i < count; i++)
            {
                var index = (first + i) % count;
                if (!visits.Exists(visit => !visit.SeatReleased && visit.TableId == table.id && visit.SeatIndex == index))
                    return index;
            }
            return -1;
        }

        private DishRow PickDish()
        {
            var total = 0;
            foreach (var dish in listedDishes)
                total += dish.orderChance;

            if (total == 0)
                return listedDishes[UnityEngine.Random.Range(0, listedDishes.Count)];

            var choice = UnityEngine.Random.Range(0, total);
            foreach (var dish in listedDishes)
            {
                choice -= dish.orderChance;
                if (choice < 0)
                    return dish;
            }
            throw new InvalidOperationException("Could not select a listed dish.");
        }

        private void DispatchWaiter(Worker waiter)
        {
            var start = RestaurantWorld.DesignPosition(waiter.Actor.transform.position);
            Worker station = null;
            var playerPickup = playerDishes.Count > 0 && playerDishes[0].Stage == VisitStage.Ready &&
                Time.time >= playerPickupAllowedAt ? playerDishes[0] : null;
            // All pickup stops share the counter aisle, so only the horizontal distance varies.
            var counterApproach = routes.WaiterCounterApproachX(start);
            var pickupDistance = playerPickup == null ? float.PositiveInfinity :
                Mathf.Abs(counterApproach - routes.WaiterCounterStop(PlayerCounterSlot).x);
            foreach (var worker in workers)
            {
                if (!worker.Member.chef || worker.Order?.Stage != VisitStage.Ready ||
                    Time.time < worker.PickupAllowedAt)
                    continue;
                var distance = Mathf.Abs(counterApproach - routes.WaiterCounterStop(worker.Slot).x);
                if (distance >= pickupDistance)
                    continue;
                pickupDistance = distance;
                station = worker;
                playerPickup = null;
            }
            var ready = playerPickup ?? station?.Order;
            List<Vector2> pickupRoute = null;
            List<Vector2> tableRoute;
            var visit = ready;
            if (ready == null)
                visit = NextGuestToOrder(start, out tableRoute);
            else
            {
                var slot = station?.Slot ?? PlayerCounterSlot;
                pickupRoute = routes.PlanWaiterPickup(start, slot);
                tableRoute = routes.PlanWaiterTable(routes.WaiterCounterStop(slot), visit.TableId, visit.SeatOffset);
            }
            if (visit == null)
            {
                var entrance = routes.WaiterEntranceStop(waiter.Slot);
                if (!waiter.Actor.IsReturningToEntrance && (start - entrance).sqrMagnitude >= .01f)
                    waiter.Actor.ReturnWaiterToEntrance(routes.PlanWaiterReturn(start, entrance));
                return;
            }

            waiter.Order = visit;
            Sprite dish = null;
            if (ready != null)
            {
                dish = RestaurantConfiguration.LoadSprite(visit.Dish.icon);
                visit.Stage = VisitStage.Delivering;
                OrdersChanged?.Invoke();
            }

            Func<bool> beginInteraction = ready == null ? () => BeginTakingOrder(visit) : () => BeginServing(visit);
            waiter.Actor.RunWaiterJob(pickupRoute, tableRoute, dish, () =>
            {
                if (visit.Stage == VisitStage.Leaving)
                    return false;
                if (visit == playerPickup)
                    RemovePlayerDish(visit);
                else if (station != null)
                    ClearKitchenOrder(station);
                return true;
            }, beginInteraction, () =>
            {
                if (visit.Stage == VisitStage.Leaving)
                    return;
                if (Time.time >= visit.Deadline)
                {
                    EndVisit(visit, false);
                    return;
                }
                if (ready != null)
                {
                    EndVisit(visit, true);
                    return;
                }

                visit.Stage = VisitStage.Queued;
                visit.ChefMayClaimAt = Time.time + 6f;
                visit.WaitDuration = MealGraceSeconds + MealWaitMultiplier * visit.Dish.cookSeconds;
                visit.Deadline = Time.time + visit.WaitDuration;
                visit.Guest.SetWaitProgress(1f);
                orders.Add(visit);
                OrdersChanged?.Invoke();
            }, () => waiter.Order = null);
        }

        private bool BeginServing(RestaurantVisit visit)
        {
            if (visit.Stage != VisitStage.Delivering)
                return false;
            if (Time.time >= visit.Deadline)
            {
                EndVisit(visit, false);
                return false;
            }
            visit.Deadline = float.PositiveInfinity;
            return true;
        }

        private bool BeginTakingOrder(RestaurantVisit visit)
        {
            if (visit.Stage != VisitStage.WantsOrder)
                return false;
            if (Time.time >= visit.Deadline)
            {
                EndVisit(visit, false);
                return false;
            }

            visit.Stage = VisitStage.Ordering;
            visit.Deadline = float.PositiveInfinity;
            return true;
        }

        private RestaurantVisit NextGuestToOrder(Vector2 start, out List<Vector2> route)
        {
            route = null;
            RestaurantVisit next = null;
            var bestDistance = float.PositiveInfinity;
            foreach (var visit in visits)
            {
                if (visit.Stage != VisitStage.WantsOrder ||
                    workers.Exists(worker => !worker.Member.chef && worker.Order == visit))
                    continue;
                var candidate = routes.PlanWaiterTable(start, visit.TableId, visit.SeatOffset);
                var distance = 0f;
                var previous = start;
                foreach (var point in candidate)
                {
                    distance += Vector2.Distance(previous, point);
                    previous = point;
                }
                if (next != null && (distance > bestDistance ||
                    (distance == bestDistance && visit.Deadline >= next.Deadline)))
                    continue;
                bestDistance = distance;
                next = visit;
                route = candidate;
            }
            return next;
        }

        private void UpdateKitchen(Worker chef, float now)
        {
            if (chef.Order == null)
            {
                foreach (var order in orders)
                {
                    if (order.Stage != VisitStage.Queued || now < order.ChefMayClaimAt || !user.TryUseIngredients(order.Dish))
                        continue;

                    chef.Order = order;
                    break;
                }

                if (chef.Order == null)
                    return;
                chef.Order.Stage = VisitStage.Cooking;
                chef.Order.CookDuration = chef.Order.Dish.cookSeconds / chef.Member.SpeedMultiplier;
                chef.Order.CookFinish = now + chef.Order.CookDuration;
                chef.Actor.SetCooking(true);
                OrdersChanged?.Invoke();
            }
            else if (chef.Order.Stage == VisitStage.Cooking && now >= chef.Order.CookFinish)
            {
                chef.Actor.SetCooking(false);
                chef.Order.Stage = VisitStage.Ready;
                chef.PickupAllowedAt = now + .5f;
                chef.CounterDish = RestaurantWorld.Place(parent, "Ready Dish",
                    RestaurantConfiguration.LoadSprite(chef.Order.Dish.icon),
                    routes.CounterSlot(chef.Slot), new Vector2(43, 43), routes.CounterOrder + 2).gameObject;
                OrdersChanged?.Invoke();
            }
        }

        private void EndVisit(RestaurantVisit visit, bool served)
        {
            var refundPlayerIngredients = playerOrder == visit;
            if (refundPlayerIngredients)
            {
                playerOrder = null;
                playerElapsed = 0f;
            }
            RemovePlayerDish(visit);
            foreach (var worker in workers)
            {
                if (worker.Order != visit)
                    continue;
                if (worker.Member.chef)
                {
                    if (visit.Stage == VisitStage.Cooking)
                        worker.Actor.SetCooking(false);
                    ClearKitchenOrder(worker);
                }
                else if (visit.Stage == VisitStage.Delivering)
                    worker.Actor.DropDish();
            }

            visit.Stage = VisitStage.Leaving;
            visit.Guest.FinishVisit(served);
            if (refundPlayerIngredients)
                user.FinishPlayerIngredients(refund: true);
            if (orders.Remove(visit))
                OrdersChanged?.Invoke();
            var delta = user.SettleOrder(visit.Dish, served);
            visit.Guest.ShowCoinChange(floatingFont, delta, served);
        }

        private void RemovePlayerDish(RestaurantVisit visit)
        {
            var index = playerDishes.IndexOf(visit);
            if (index < 0)
                return;
            playerDishes.RemoveAt(index);
            if (index == 0)
                ShowNextPlayerDish();
        }

        private void ShowNextPlayerDish()
        {
            if (playerCounterDish != null)
                UnityEngine.Object.Destroy(playerCounterDish);
            playerCounterDish = null;
            if (playerDishes.Count == 0)
                return;

            playerPickupAllowedAt = Time.time + .5f;
            playerCounterDish = RestaurantWorld.Place(parent, "Player Ready Dish",
                RestaurantConfiguration.LoadSprite(playerDishes[0].Dish.icon), routes.CounterSlot(PlayerCounterSlot),
                new Vector2(43, 43), routes.CounterOrder + 2).gameObject;
        }

        private static void ClearKitchenOrder(Worker chef)
        {
            chef.Order = null;
            if (chef.CounterDish != null)
                UnityEngine.Object.Destroy(chef.CounterDish);
            chef.CounterDish = null;
        }

        private sealed class Worker
        {
            internal StaffMember Member;
            internal RestaurantCharacter Actor;
            internal int Slot;
            internal RestaurantVisit Order;
            internal GameObject CounterDish;
            internal float PickupAllowedAt;
        }

        private RestaurantCharacter Spawn(string name)
        {
            var actor = new GameObject(name, typeof(SpriteRenderer));
            actor.transform.SetParent(parent, false);
            actor.transform.localScale = Vector3.one * RestaurantCharacter.Scale;
            return actor.AddComponent<RestaurantCharacter>();
        }
    }

    internal sealed class CharacterDefinition
    {
        internal CharacterRow Row { get; }
        private readonly Dictionary<string, Sprite[]> frames = new();

        internal CharacterDefinition(CharacterRow row)
        {
            Row = row;
            if (string.IsNullOrWhiteSpace(row.id) || string.IsNullOrWhiteSpace(row.name) ||
                row.idleFps <= 0 || (row.isWaiter && row.isChef))
                throw new InvalidOperationException($"Invalid restaurant character: {row.id}");

            if (row.alien)
            {
                LoadAlienFrames();
                return;
            }

            if (row.isChef)
            {
                if (row.cookFps <= 0)
                    throw new InvalidOperationException($"Invalid chef cooking frame rate: {row.id}");

                LoadFrames("IdleNorth");
                LoadFrames("CookNorth");
                return;
            }

            if (row.walkSpeed <= 0 || row.walkFps <= 0 ||
                (!row.isWaiter && (row.transitionFps <= 0 || row.eatFps <= 0 || row.mealCycles < 1)))
                throw new InvalidOperationException($"Invalid restaurant character: {row.id}");

            LoadFrames("IdleSouth");
            LoadFrames("WalkEast");
            LoadVerticalWalk("Walk");
            if (row.isWaiter)
            {
                LoadFrames("IdleNorth");
                LoadFrames("CarryIdleSouth");
                LoadFrames("CarryWalkEast");
                LoadVerticalWalk("CarryWalk");
            }
            else
            {
                foreach (var action in new[] { "SitDownEast", "SitDownWest", "EatNorth", "EatSouth", "EatEast", "EatWest" })
                    LoadFrames(action);
            }
        }

        private void LoadAlienFrames()
        {
            Sprite Load(string pose) => RestaurantConfiguration.LoadSprite($"{Row.animationFolder}/{pose}");
            var south = Load("South");
            var east = Load("East");
            var north = Load("North");
            frames["IdleSouth"] = new[] { south };
            frames["IdleNorth"] = new[] { north };
            frames["StandSouth"] = new[] { south };
            frames["StandEast"] = new[] { east };
            frames["StandNorth"] = new[] { north };

            if (!Row.isChef)
            {
                foreach (var direction in new[] { "South", "East", "North" })
                {
                    var passing = frames["Stand" + direction][0];
                    var contactA = Load($"Walk{direction}A");
                    var contactB = Load($"Walk{direction}B");
                    var cycle = new[] { contactA, passing, contactB, passing };
                    frames["Walk" + direction] = cycle;
                    if (Row.isWaiter)
                        frames["CarryWalk" + direction] = cycle;
                }
            }

            if (Row.isChef)
            {
                var stir = Load("Stir");
                frames["CookNorth"] = new[] { Load("Prep"), stir, stir };
            }
            else if (Row.isWaiter)
            {
                frames["CarryIdleSouth"] = new[] { south };
                frames["TakeOrderNorth"] = new[] { Load("Order") };
                frames["ServeEast"] = new[] { Load("Serve") };
            }
            else
            {
                var seated = Load("Sit");
                var bite = Load("Bite");
                frames["SitDownEast"] = new[] { east, east };
                frames["SitDownWest"] = frames["SitDownEast"];
                frames["EatEast"] = new[] { seated, bite, bite, seated };
                frames["EatWest"] = frames["EatEast"];
                frames["EatNorth"] = new[] { north, north, north, north };
                frames["EatSouth"] = new[] { south, south, south, south };
            }
        }

        private void LoadVerticalWalk(string action)
        {
            var path = $"{Row.animationFolder}/{Row.name}_{action}Vertical";
            var sprites = Resources.LoadAll<Sprite>(path);
            foreach (var direction in new[] { "North", "South" })
            {
                var clip = Array.FindAll(sprites, sprite => sprite.name.StartsWith(direction, StringComparison.Ordinal));
                if (clip.Length < 2)
                    throw new InvalidOperationException($"Missing {direction} walking frames: {path}");
                Array.Sort(clip, (a, b) => StringComparer.Ordinal.Compare(a.name, b.name));
                frames.Add(action + direction, clip);
            }
        }

        private void LoadFrames(string action)
        {
            var path = $"{Row.animationFolder}/{Row.name}_{action}";
            var sprites = Resources.LoadAll<Sprite>(path);
            if (sprites.Length == 0)
                throw new InvalidOperationException($"Missing restaurant character frames: {path}");

            Array.Sort(sprites, (a, b) => StringComparer.Ordinal.Compare(a.name, b.name));
            frames.Add(action, sprites);
        }

        internal Sprite[] Frames(string action) => frames[action];
    }

    [Serializable]
    internal sealed class RestaurantCharacterTable
    {
        public CharacterRow[] rows;
        public string defaultWaiterId;
        public string defaultChefId;
        public int counterSlot;
    }

    [Serializable]
    internal sealed class CharacterRow
    {
        public string id;
        public string name;
        public string displayName;
        public string animationFolder;
        public bool alien;
        public string motion;
        public string avatar;
        public string portrait;
        public bool isWaiter;
        public bool isChef;
        public float walkSpeed;
        public float idleFps;
        public float walkFps;
        public float transitionFps;
        public float eatFps;
        public float cookFps;
        public int mealCycles;
        public Vector2 seatAnchorOffset;
    }

}
