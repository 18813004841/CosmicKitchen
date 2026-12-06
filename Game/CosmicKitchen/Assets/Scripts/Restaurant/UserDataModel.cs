using System;
using System.Collections.Generic;
using System.Linq;
using QFramework;
using UnityEngine;

namespace CosmicKitchen
{
    public sealed class UserDataModel : AbstractModel
    {
        private const string SaveKey = "CosmicKitchen.Player.v1";
        private const double MinutesPerDay = 24 * 60;
        private static readonly string[] FormerStarterDishes = { "burger", "pizza", "ramen", "salad" };
        private static readonly string[] FormerIngredientIds = { "flour", "beef", "lettuce", "tomato", "cheese", "egg" };
        private const int FormerStartingStock = 12;
        internal const int AutoShoppingPrice = 10;
        private const int AutoShoppingTarget = 10;
        private EconomyTable economy;
        private PlayerData data;
        private StaffMember recruitmentCandidate;

        public string Portrait => data.portrait;
        public int Coins => data.coins;
        public int Level => data.level;
        public int Experience => data.experience;
        public int ExperienceToNextLevel => ExperienceRequiredAt(Level);
        public event Action Changed;
        internal RestaurantMenu Menu { get; private set; }
        internal const int StaffLimitPerRole = 4;
        internal IReadOnlyList<StaffMember> Staff => data.staff;
        internal int ClockMinute => (int)data.gameMinute;
        internal bool AutoShoppingUnlocked => data.autoShoppingUnlocked;
        internal CharacterRow WaiterType { get; private set; }
        internal CharacterRow ChefType { get; private set; }
        internal DiningTable Dining { get; private set; }
        private DiningArea[] expansionOrder;
        private CharacterRow[] characterRows;
        internal int UnlockedDiningCount => data.diningAreaIds.Count;
        internal DiningArea NextDiningArea => UnlockedDiningCount < expansionOrder.Length
            ? expansionOrder[UnlockedDiningCount] : null;

        protected override void OnInit()
        {
            var config = this.GetUtility<RestaurantConfiguration>();
            economy = config.Read<EconomyTable>("Economy");
            if (!(economy.gameMinutesPerSecond > 0 && economy.gameMinutesPerSecond <= 24 * 60) ||
                economy.waiterDailyWage <= 0 || economy.chefDailyWage <= 0 || economy.wagePerBonusPoint <= 0 ||
                economy.timeoutPenaltyPercent <= 0 || economy.timeoutPenaltyPercent > 100 ||
                economy.maxTimeoutPenalty <= 0 ||
                economy.levelExperience == null || economy.levelExperience.Length == 0 ||
                Array.Exists(economy.levelExperience, required => required <= 0))
                throw new InvalidOperationException("Invalid restaurant economy configuration.");
            Menu = new RestaurantMenu(config);
            Dining = config.Read<DiningTable>("DiningAreas");
            expansionOrder = (DiningArea[])Dining.rows.Clone();
            Array.Sort(expansionOrder, (left, right) => left.unlockPrice.CompareTo(right.unlockPrice));
            var characters = config.Read<RestaurantCharacterTable>("Characters");
            characterRows = characters.rows;
            WaiterType = Array.Find(characters.rows, row => row.isWaiter && row.id == characters.defaultWaiterId)
                ?? throw new InvalidOperationException("Missing waiter configuration.");
            ChefType = Array.Find(characters.rows, row => row.isChef && row.id == characters.defaultChefId)
                ?? throw new InvalidOperationException("Missing chef configuration.");
            data = CreateOpeningData(config);

            if (!PlayerPrefs.HasKey(SaveKey))
            {
                PrepareStaff(data);
                Write(data);
                return;
            }

            var openingMigrated = false;
            var ingredientUnlocksMigrated = false;
            var cookingRecovered = false;
            try
            {
                var saved = JsonUtility.FromJson<PlayerData>(PlayerPrefs.GetString(SaveKey));
                if (saved != null && !string.IsNullOrWhiteSpace(saved.portrait)
                    && Resources.Load<Sprite>(saved.portrait) != null)
                {
                    openingMigrated = !saved.singleDishStart;
                    if (openingMigrated)
                        MigrateFormerOpening(saved);
                    ingredientUnlocksMigrated = PrepareMenuState(saved);
                    PrepareStock(saved, formerDefaults: openingMigrated);
                    cookingRecovered = RestorePlayerIngredients(saved);
                    saved.experience = Math.Clamp(saved.experience, 0, ExperienceRequiredAt(saved.level) - 1);
                    saved.gameMinute = Math.Clamp(saved.gameMinute, 0, MinutesPerDay - .001);
                    data = saved;
                }
                else
                    Debug.LogWarning("Invalid restaurant save. Starting with the configured player defaults.");
            }
            catch (ArgumentException exception)
            {
                Debug.LogWarning($"Could not read restaurant save: {exception.Message}");
            }

            var staffChanged = PrepareStaff(data);
            foreach (var member in data.staff)
            {
                var bonus = StaffType(member).alien ? Math.Clamp(member.bonusPercent, 0, 25) : 0;
                staffChanged |= bonus != member.bonusPercent;
                member.bonusPercent = bonus;
            }
            var diningChanged = PrepareDiningAreas(data);
            if (staffChanged || diningChanged || openingMigrated || ingredientUnlocksMigrated || cookingRecovered)
                Write(data);
        }

        private PlayerData CreateOpeningData(RestaurantConfiguration config)
        {
            var opening = new PlayerData
            {
                portrait = config.Read<HudAvatar>("Avatar").portrait,
                coins = config.Read<HudCoins>("Coins").initialAmount,
                singleDishStart = true
            };
            PrepareMenuState(opening);
            PrepareStock(opening, newGame: true);
            PrepareDiningAreas(opening);
            return opening;
        }

        internal void ResetProgress()
        {
            var opening = CreateOpeningData(this.GetUtility<RestaurantConfiguration>());
            PrepareStaff(opening);
            Write(opening);
            data = opening;
            recruitmentCandidate = null;
        }

        private static void MigrateFormerOpening(PlayerData player)
        {
            player.unlockedDishes ??= new List<string>();
            foreach (var dishId in FormerStarterDishes)
                if (!player.unlockedDishes.Contains(dishId))
                    player.unlockedDishes.Add(dishId);
            if (!player.menuInitialized)
            {
                player.listedDishes = new List<string>(FormerStarterDishes);
                player.menuInitialized = true;
            }
            player.singleDishStart = true;
        }

        internal bool IsDiningAreaUnlocked(int areaId) => data.diningAreaIds.Contains(areaId);

        internal bool TryUnlockDiningArea(int areaId)
        {
            var area = NextDiningArea;
            if (area == null || area.id != areaId || Level < area.requiredLevel || Coins < area.unlockPrice)
                return false;

            var next = data.Copy();
            next.coins -= area.unlockPrice;
            next.diningAreaIds = new List<int>(data.diningAreaIds) { area.id };
            Commit(next);
            return true;
        }

        private bool PrepareDiningAreas(PlayerData player)
        {
            var saved = player.diningAreaIds;
            var unlocked = new List<int> { expansionOrder[0].id };
            for (var i = 1; i < expansionOrder.Length && saved != null && saved.Contains(expansionOrder[i].id); i++)
                unlocked.Add(expansionOrder[i].id);
            player.diningAreaIds = unlocked;
            return saved == null || saved.Count != unlocked.Count || !saved.Contains(unlocked[0]);
        }

        internal int StaffCount(bool chef)
        {
            var count = 0;
            foreach (var member in data.staff)
                if (member.chef == chef)
                    count++;
            return count;
        }

        internal int DailyWage(StaffMember member) =>
            (member.chef ? economy.chefDailyWage : economy.waiterDailyWage) +
            economy.wagePerBonusPoint * Math.Clamp(member.bonusPercent, 0, 25);

        internal void AdvanceClock(float seconds)
        {
            var minute = data.gameMinute + seconds * economy.gameMinutesPerSecond;
            if (minute < MinutesPerDay)
            {
                data.gameMinute = minute;
                return;
            }

            var dailyPayroll = data.staff.Sum(DailyWage);
            var days = Math.Floor(minute / MinutesPerDay);
            var next = data.Copy();
            next.gameMinute = minute % MinutesPerDay;
            next.coins -= (int)Math.Min(Math.Max(0, Coins), dailyPayroll * days);
            Commit(next);
        }

        internal void SaveClock() => Write(data);

        internal CharacterRow StaffType(StaffMember member) =>
            Array.Find(characterRows, row => row.id == member.characterId &&
                (member.chef ? row.isChef : row.isWaiter)) ?? (member.chef ? ChefType : WaiterType);

        internal StaffMember DrawStaffCandidate(bool chef)
        {
            if (StaffCount(chef) >= StaffLimitPerRole)
                return null;

            var candidates = Array.FindAll(characterRows, row => chef ? row.isChef : row.isWaiter);
            var character = candidates[UnityEngine.Random.Range(0, candidates.Length)];
            var member = NewStaff(chef, data.staff);
            member.characterId = character.id;
            member.bonusPercent = StaffMember.RollBonus(UnityEngine.Random.Range(0, 100));
            return recruitmentCandidate = member;
        }

        internal void DiscardStaffCandidate() => recruitmentCandidate = null;

        internal bool CanHire(StaffMember candidate) => candidate != null && candidate == recruitmentCandidate &&
            StaffCount(candidate.chef) < StaffLimitPerRole && Coins >= DailyWage(candidate);

        internal bool TryHire(StaffMember candidate)
        {
            if (!CanHire(candidate))
                return false;
            var next = data.Copy();
            next.coins -= DailyWage(candidate);
            next.staff = new List<StaffMember>(data.staff) { candidate };
            recruitmentCandidate = null;
            Commit(next);
            return true;
        }

        internal bool TryDismiss(StaffMember member)
        {
            if (!data.staff.Contains(member) || (!member.chef && StaffCount(false) <= 1))
                return false;
            var next = data.Copy();
            next.staff = new List<StaffMember>(data.staff);
            next.staff.Remove(member);
            Commit(next);
            return true;
        }

        private static bool PrepareStaff(PlayerData player)
        {
            player.staff ??= new List<StaffMember>();
            var seen = new HashSet<string>();
            var waiters = 0;
            var chefs = 0;
            var removed = player.staff.RemoveAll(member =>
            {
                if (member == null || string.IsNullOrWhiteSpace(member.name) ||
                    (member.chef ? chefs : waiters) >= StaffLimitPerRole || !seen.Add(member.name))
                    return true;
                if (member.chef)
                    chefs++;
                else
                    waiters++;
                return false;
            });
            if (waiters > 0)
                return removed > 0;
            player.staff.Add(NewStaff(false, player.staff));
            return true;
        }

        private static StaffMember NewStaff(bool chef, List<StaffMember> roster)
        {
            var index = UnityEngine.Random.Range(0, StaffNames.Count);
            var name = StaffNames.Get(index);
            while (roster.Exists(member => member.name == name ||
                member.name.EndsWith(" · " + name, StringComparison.Ordinal)))
            {
                index = (index + 1) % StaffNames.Count;
                name = StaffNames.Get(index);
            }
            return new StaffMember { name = name, chef = chef };
        }

        public void Save(string portrait, int coins)
        {
            if (string.IsNullOrWhiteSpace(portrait))
                throw new ArgumentException("A portrait resource key is required.", nameof(portrait));

            RestaurantConfiguration.LoadSprite(portrait);
            var next = data.Copy();
            next.portrait = portrait;
            next.coins = coins;
            Commit(next);
        }

        public void SetLevel(int level)
        {
            if (level < 1)
                throw new ArgumentOutOfRangeException(nameof(level));
            if (level == Level)
                return;

            var next = data.Copy();
            next.level = level;
            next.experience = Math.Min(next.experience, ExperienceRequiredAt(level) - 1);
            Commit(next);
        }

        private int ExperienceRequiredAt(int level) =>
            economy.levelExperience[Math.Clamp(level - 1, 0, economy.levelExperience.Length - 1)];

        internal int SettleOrder(DishRow dish, bool served)
        {
            if (Coins < 0)
                return 0;

            var next = data.Copy();
            if (served)
            {
                next.coins = (int)Math.Min(int.MaxValue, (long)Coins + dish.salePrice);
                if (Level < int.MaxValue && dish.experience > 0)
                {
                    var total = (long)Experience + dish.experience;
                    while (next.level < economy.levelExperience.Length && total >= ExperienceRequiredAt(next.level))
                    {
                        total -= ExperienceRequiredAt(next.level);
                        next.level++;
                    }

                    var required = ExperienceRequiredAt(next.level);
                    next.level = (int)Math.Min(int.MaxValue, (long)next.level + total / required);
                    next.experience = next.level == int.MaxValue ? 0 : (int)(total % required);
                }
            }
            else
            {
                var penalty = Math.Min(economy.maxTimeoutPenalty,
                    (dish.salePrice * (long)economy.timeoutPenaltyPercent + 99L) / 100L);
                next.coins = (int)(Coins - penalty);
            }

            var delta = next.coins - Coins;
            if (delta != 0 || next.level != Level || next.experience != Experience)
                Commit(next);
            return delta;
        }

        internal bool IsUnlocked(DishRow dish) => dish.startsUnlocked || data.unlockedDishes.Contains(dish.id);

        internal bool IsIngredientUnlocked(Ingredient ingredient) => IsUnlocked(Menu.UnlockSource(ingredient));

        internal int Stock(Ingredient ingredient) => data.stock.Find(item => item.id == ingredient.Id).quantity;

        internal DishRow EmergencySupplyDish()
        {
            DishRow cheapestDish = null;
            var lowestCost = long.MaxValue;
            foreach (DishCategory category in Enum.GetValues(typeof(DishCategory)))
            {
                foreach (var dish in Menu.Dishes(category))
                {
                    if (!IsUnlocked(dish))
                        continue;

                    var missingCost = 0L;
                    foreach (var item in dish.ingredients)
                    {
                        var ingredient = Menu.GetIngredient(item.ingredientId);
                        missingCost += (long)Math.Max(0, item.quantity - Stock(ingredient)) * ingredient.SalePrice;
                    }

                    if (missingCost <= Coins)
                        return null;
                    if (missingCost < lowestCost)
                    {
                        lowestCost = missingCost;
                        cheapestDish = dish;
                    }
                }
            }
            return cheapestDish;
        }

        internal bool TryClaimEmergencySupplies(out DishRow dish)
        {
            dish = EmergencySupplyDish();
            if (dish == null)
                return false;

            var next = CopyStock();
            foreach (var item in dish.ingredients)
            {
                var stock = next.stock.Find(entry => entry.id == item.ingredientId);
                stock.quantity = Math.Max(stock.quantity, item.quantity);
            }

            Commit(next);
            return true;
        }

        internal bool TryUnlockAutoShopping()
        {
            if (AutoShoppingUnlocked || Coins < AutoShoppingPrice)
                return false;
            var next = data.Copy();
            next.coins -= AutoShoppingPrice;
            next.autoShoppingUnlocked = true;
            Commit(next);
            return true;
        }

        internal void ReplenishIfShort()
        {
            if (!AutoShoppingUnlocked)
                return;

            var requirements = Enum.GetValues(typeof(DishCategory)).Cast<DishCategory>()
                .SelectMany(Menu.Dishes).Where(IsListed).SelectMany(dish => dish.ingredients).ToArray();
            // Preview ingredients can still return to the pantry if the player cancels.
            if (!requirements.Any(item => Stock(Menu.GetIngredient(item.ingredientId)) +
                ReservedPlayerIngredients(item.ingredientId) < item.quantity))
                return;

            var ingredients = requirements.Select(item => Menu.GetIngredient(item.ingredientId)).Distinct()
                .Where(IsIngredientUnlocked)
                .Select(ingredient => (Ingredient: ingredient, Stock: Stock(ingredient)))
                .Where(item => item.Stock < AutoShoppingTarget)
                .OrderBy(item => item.Stock).ThenBy(item => item.Ingredient.Id, StringComparer.Ordinal);
            var basket = new Dictionary<Ingredient, int>();
            var remainingCoins = Coins;
            foreach (var item in ingredients)
            {
                var quantity = AutoShoppingTarget - item.Stock;
                var price = (long)item.Ingredient.SalePrice * quantity;
                if (price > remainingCoins)
                    continue;
                basket.Add(item.Ingredient, quantity);
                remainingCoins -= (int)price;
            }
            TryPurchase(basket);
        }

        internal bool TryPurchase(IReadOnlyDictionary<Ingredient, int> quantities)
        {
            if (quantities.Count == 0)
                return false;
            var remainingCoins = Coins;
            var next = CopyStock();
            foreach (var order in quantities)
            {
                var stock = next.stock.Find(item => item.id == order.Key.Id);
                if (stock == null)
                    return false;
                var ingredient = Menu.GetIngredient(order.Key.Id);
                var quantity = order.Value;
                var cost = (long)ingredient.SalePrice * quantity;
                if (!IsIngredientUnlocked(ingredient) ||
                    quantity <= 0 || cost > remainingCoins ||
                    quantity > int.MaxValue - stock.quantity - ReservedPlayerIngredients(ingredient.Id))
                    return false;

                remainingCoins -= (int)cost;
                stock.quantity += quantity;
            }

            next.coins = remainingCoins;
            Commit(next);
            return true;
        }

        internal bool HasIngredients(DishRow dish)
        {
            foreach (var item in dish.ingredients)
            {
                var ingredient = Menu.GetIngredient(item.ingredientId);
                if (!IsIngredientUnlocked(ingredient) || Stock(ingredient) < item.quantity)
                    return false;
            }
            return true;
        }

        internal int ReservedPlayerIngredients(string id) =>
            data.playerIngredients?.Find(item => item.id == id)?.quantity ?? 0;

        internal bool TryReservePlayerIngredient(Ingredient ingredient)
        {
            if (!IsIngredientUnlocked(ingredient) || Stock(ingredient) <= 0)
                return false;

            var next = CopyStock();
            next.stock.Find(item => item.id == ingredient.Id).quantity--;
            next.playerIngredients = data.playerIngredients?.ConvertAll(item => new StockEntry
            {
                id = item.id, quantity = item.quantity
            }) ?? new List<StockEntry>();
            var reserved = next.playerIngredients.Find(item => item.id == ingredient.Id);
            if (reserved == null)
                next.playerIngredients.Add(new StockEntry { id = ingredient.Id, quantity = 1 });
            else
                reserved.quantity++;
            Commit(next);
            return true;
        }

        internal void FinishPlayerIngredients(bool refund)
        {
            if (data.playerIngredients == null || data.playerIngredients.Count == 0)
                return;

            var next = refund ? CopyStock() : data.Copy();
            if (refund)
                RestorePlayerIngredients(next);
            else
                next.playerIngredients = null;
            Commit(next);
        }

        private static bool RestorePlayerIngredients(PlayerData player)
        {
            if (player.playerIngredients == null || player.playerIngredients.Count == 0)
                return false;
            foreach (var item in player.playerIngredients)
            {
                if (item == null || item.quantity <= 0)
                    continue;
                var stock = player.stock.Find(entry => entry.id == item.id);
                if (stock != null)
                    stock.quantity = (int)Math.Min(int.MaxValue, (long)stock.quantity + item.quantity);
            }
            player.playerIngredients = null;
            return true;
        }

        internal bool TryUseIngredients(DishRow dish)
        {
            if (!HasIngredients(dish))
                return false;

            var next = CopyStock();
            foreach (var ingredient in dish.ingredients)
            {
                var stock = next.stock.Find(item => item.id == ingredient.ingredientId);
                if (stock.quantity < ingredient.quantity)
                    return false;

                stock.quantity -= ingredient.quantity;
            }

            Commit(next);
            return true;
        }

        private PlayerData CopyStock()
        {
            var next = data.Copy();
            next.stock = data.stock.ConvertAll(item => new StockEntry { id = item.id, quantity = item.quantity });
            return next;
        }

        private void PrepareStock(PlayerData player, bool newGame = false, bool formerDefaults = false)
        {
            var previous = player.stock;
            player.stock = new List<StockEntry>();
            foreach (var ingredient in Menu.Ingredients)
            {
                var saved = previous?.Find(item => item != null && item.id == ingredient.Id && item.quantity >= 0);
                var starterItem = newGame
                    ? Array.Find(Menu.StarterDish.ingredients, item => item.ingredientId == ingredient.Id)
                    : null;
                var fallback = formerDefaults && Array.IndexOf(FormerIngredientIds, ingredient.Id) >= 0
                    ? FormerStartingStock : ingredient.InitialStock;
                player.stock.Add(new StockEntry
                {
                    id = ingredient.Id,
                    quantity = saved?.quantity ?? (newGame ? starterItem?.quantity ?? 0 : fallback)
                });
            }
        }

        internal bool IsListed(DishRow dish) => IsUnlocked(dish) && data.listedDishes.Contains(dish.id);

        internal int ListedCount(DishCategory category)
        {
            var count = 0;
            foreach (var dish in Menu.Dishes(category))
            {
                if (IsListed(dish))
                    count++;
            }
            return count;
        }

        internal bool TryUnlock(DishRow dish)
        {
            if (IsUnlocked(dish) || Level < dish.requiredLevel || Coins < dish.unlockPrice)
                return false;
            foreach (var prerequisite in Menu.Prerequisites(dish))
                if (!IsUnlocked(prerequisite))
                    return false;

            var next = data.Copy();
            next.coins -= dish.unlockPrice;
            next.unlockedDishes = new List<string>(data.unlockedDishes) { dish.id };
            Commit(next);
            return true;
        }

        internal bool TrySetListed(DishRow dish, bool listed)
        {
            if (!IsUnlocked(dish) || IsListed(dish) == listed ||
                (listed && ListedCount(dish.Category) >= RestaurantMenu.ListingLimit(dish.Category)))
                return false;

            var next = data.Copy();
            next.listedDishes = new List<string>(data.listedDishes);
            if (listed)
                next.listedDishes.Add(dish.id);
            else
                next.listedDishes.Remove(dish.id);
            Commit(next);
            return true;
        }

        private bool PrepareMenuState(PlayerData player)
        {
            player.level = Math.Max(1, player.level);
            player.unlockedDishes ??= new List<string>();
            var previousUnlockCount = player.unlockedDishes.Count;
            // Older saves could unlock a dish before its ingredient sources.
            for (var i = 0; i < player.unlockedDishes.Count; i++)
            {
                if (!Menu.TryGetDish(player.unlockedDishes[i], out var dish))
                    continue;
                foreach (var prerequisite in Menu.Prerequisites(dish))
                    if (!player.unlockedDishes.Contains(prerequisite.id))
                        player.unlockedDishes.Add(prerequisite.id);
            }
            var previousListings = player.menuInitialized ? player.listedDishes : null;
            player.listedDishes = new List<string>();
            player.menuInitialized = true;
            foreach (DishCategory category in Enum.GetValues(typeof(DishCategory)))
            {
                var count = 0;
                foreach (var dish in Menu.Dishes(category))
                {
                    if (count == RestaurantMenu.ListingLimit(category))
                        break;
                    var unlocked = dish.startsUnlocked || player.unlockedDishes.Contains(dish.id);
                    var listed = previousListings?.Contains(dish.id) ?? dish.startsUnlocked;
                    if (!unlocked || !listed)
                        continue;

                    player.listedDishes.Add(dish.id);
                    count++;
                }
            }
            return player.unlockedDishes.Count != previousUnlockCount;
        }

        private void Commit(PlayerData next)
        {
            Write(next);
            data = next;
            Changed?.Invoke();
        }

        private static void Write(PlayerData value)
        {
            PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(value));
            PlayerPrefs.Save();
        }

        [Serializable]
        private sealed class PlayerData
        {
            public string portrait;
            public int coins;
            public int level;
            public int experience;
            public double gameMinute;
            public bool autoShoppingUnlocked;
            public bool menuInitialized;
            public bool singleDishStart;
            public List<string> unlockedDishes;
            public List<string> listedDishes;
            public List<StockEntry> stock;
            public List<StockEntry> playerIngredients;
            public List<StaffMember> staff;
            public List<int> diningAreaIds;

            internal PlayerData Copy() => (PlayerData)MemberwiseClone();
        }

        [Serializable]
        private sealed class StockEntry
        {
            public string id;
            public int quantity;
        }
    }

    [Serializable]
    internal sealed class StaffMember
    {
        public string name;
        public bool chef;
        public string characterId;
        public int bonusPercent;

        internal float SpeedMultiplier => 1f + bonusPercent / 100f;

        internal static int RollBonus(int roll)
        {
            if (roll < 72) return UnityEngine.Random.Range(3, 7);
            if (roll < 94) return UnityEngine.Random.Range(7, 12);
            if (roll < 99) return UnityEngine.Random.Range(12, 18);
            return UnityEngine.Random.Range(18, 26);
        }
    }

    internal static class StaffNames
    {
        private static readonly string[] Surnames = "赵 钱 孙 李 周 吴 郑 王 冯 陈 褚 卫 蒋 沈 韩 杨 朱 秦 尤 许 何 吕 施 张 孔".Split(' ');
        private static readonly string[] Male = "宇航 明远 承泽 修文 景行 昊然 子谦 书恒 云帆 俊杰 启铭 立诚 星野 嘉树 远舟 逸飞 博文 砚青 知行 旭东".Split(' ');
        private static readonly string[] Female = "若宁 清禾 雅琴 雨桐 知夏 晓岚 诗瑶 婉清 星月 静宜 思雨 沐晴 语柔 安然 梦溪 舒兰 嘉仪 夕瑶 青柠 映雪".Split(' ');

        internal static int Count => Surnames.Length * (Male.Length + Female.Length);

        internal static string Get(int index)
        {
            var namesPerSurname = Male.Length + Female.Length;
            var given = index % namesPerSurname;
            return Surnames[index / namesPerSurname] + (given < Male.Length ? Male[given] : Female[given - Male.Length]);
        }
    }
}
