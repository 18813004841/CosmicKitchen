using System;
using System.Collections.Generic;
using QFramework;
using UnityEngine;

namespace CosmicKitchen
{
    public sealed class RestaurantConfiguration : IUtility
    {
        private const string Prefix = "RestaurantConfig/";

        internal T Read<T>(string table) where T : class
        {
            var asset = Resources.Load<TextAsset>(Prefix + table);
            if (asset == null)
                throw new InvalidOperationException($"Missing configuration table: {Prefix}{table}");

            return JsonUtility.FromJson<T>(asset.text)
                ?? throw new InvalidOperationException($"Empty configuration table: {Prefix}{table}");
        }

        internal static Sprite LoadSprite(string key)
        {
            return Resources.Load<Sprite>(key)
                ?? throw new InvalidOperationException($"Missing restaurant sprite: {key}");
        }

        internal void Validate()
        {
            var dining = Read<DiningTable>("DiningAreas");
            if (dining.rows == null || dining.rows.Length != 12)
                throw new InvalidOperationException("DiningAreas must have 12 rows.");

            var ids = new HashSet<int>();
            var prices = new HashSet<int>();
            foreach (var row in dining.rows)
            {
                if (row.id <= 0 || !ids.Add(row.id) || row.unlockPrice < 0 || !prices.Add(row.unlockPrice) ||
                    row.requiredLevel < 1 || (row.unlockPrice == 0 && row.requiredLevel != 1) ||
                    row.chairOffsets == null ||
                    row.chairOffsets.Length != 4)
                    throw new InvalidOperationException($"Invalid dining area: {row.id}.");

                LoadSprite(row.tableSprite);
                foreach (var offset in row.chairOffsets)
                    LoadSprite(DiningAreas.ChairSpritePath(row, offset));
            }
            if (!prices.Contains(0))
                throw new InvalidOperationException("DiningAreas must include a free starting area.");

            var orderedPrices = new List<int>(prices);
            orderedPrices.Sort();
            var previousTotal = 0L;
            for (var i = 1; i < orderedPrices.Count; i++)
            {
                var price = orderedPrices[i];
                if (price <= previousTotal)
                    throw new InvalidOperationException($"Dining area price {price} must exceed the previous areas' total ({previousTotal}).");
                previousTotal += price;
            }

            var scene = Read<SceneTable>("Restaurant");
            LoadSprite(scene.shell.sprite);
            LoadSprite(scene.diningFloor.sprite);
            LoadSprite(scene.kitchenFloor.sprite);
            LoadSprite(scene.counter.sprite);
            if (Resources.Load<Texture2D>(scene.starfield.sprite) == null)
                throw new InvalidOperationException($"Missing starfield: {scene.starfield.sprite}");

            var hud = Read<ScenePiece>("TopBar");
            LoadSprite(hud.sprite);
            var avatar = Read<HudAvatar>("Avatar");
            LoadSprite(avatar.background);
            LoadSprite(avatar.frame);
            LoadSprite(avatar.portrait);
            var coins = Read<HudCoins>("Coins");
            LoadSprite(coins.background);
            LoadSprite(coins.icon);
            foreach (var tile in Read<HudFunctions>("TopFunctions").rows)
            {
                var function = Read<HudFunction>(tile.table);
                LoadSprite(function.icon);
                LoadSprite(tile.background);
            }

            var orders = Read<OrdersTable>("Orders");
            LoadSprite(orders.background);
        }
    }

    [Serializable] internal sealed class ScenePiece
    {
        public string sprite;
        public Vector2 position;
        public Vector2 size;
    }

    [Serializable] internal sealed class SceneTable
    {
        public int decorationBonus;
        public ScenePiece shell;
        public ScenePiece starfield;
        public ScenePiece diningFloor;
        public ScenePiece kitchenFloor;
        public ScenePiece counter;
    }

    [Serializable] internal sealed class DiningTable { public DiningArea[] rows; }

    [Serializable] internal sealed class EconomyTable
    {
        public double gameMinutesPerSecond;
        public int waiterDailyWage;
        public int chefDailyWage;
        public int wagePerBonusPoint;
        public int timeoutPenaltyPercent;
        public int maxTimeoutPenalty;
        public int[] levelExperience;
    }

    [Serializable] internal sealed class DiningArea
    {
        public int id;
        public int unlockPrice;
        public int requiredLevel;
        public Vector2 position;
        public string tableSprite;
        public Vector2 tableSize;
        public string chairSprite;
        public Vector2 chairSize;
        public Vector2[] chairOffsets;
    }

    [Serializable] internal sealed class HudAvatar
    {
        public string portrait;
        public string background;
        public string frame;
        public Vector2 position;
        public Vector2 size;
    }

    [Serializable] internal sealed class HudCoins
    {
        public string background;
        public string icon;
        public Vector2 position;
        public Vector2 size;
        public int initialAmount;
    }

    [Serializable] internal sealed class HudFunctions { public HudTile[] rows; }

    [Serializable] internal sealed class HudTile
    {
        public string table;
        public string background;
        public Vector2 position;
        public Vector2 size;
    }

    [Serializable] internal sealed class HudFunction
    {
        public string label;
        public string icon;
        public string[] entries;
    }

    internal enum DishCategory
    {
        HomeStyle,
        Specialty,
        Premium
    }

    [Serializable] internal sealed class MenuTable { public DishRow[] rows; }

    [Serializable] internal sealed class DishRow
    {
        public string id;
        public string label;
        public string category;
        public string icon;
        public int salePrice;
        public int cookSeconds;
        public int orderChance;
        public int experience;
        public int unlockPrice;
        public int requiredLevel;
        public bool startsUnlocked;
        public RecipeIngredient[] ingredients;

        internal DishCategory Category => Enum.Parse<DishCategory>(category);
    }

    [Serializable] internal sealed class RecipeIngredient
    {
        public string ingredientId;
        public int quantity;
    }

    [Serializable] internal sealed class IngredientTable { public Ingredient[] rows; }

    internal sealed class RestaurantMenu
    {
        private readonly Dictionary<string, Ingredient> ingredients = new Dictionary<string, Ingredient>();
        private readonly Dictionary<string, DishRow> dishesById = new Dictionary<string, DishRow>();
        private readonly Dictionary<DishRow, HashSet<DishRow>> prerequisites =
            new Dictionary<DishRow, HashSet<DishRow>>();
        private readonly Dictionary<DishCategory, List<DishRow>> dishes =
            new Dictionary<DishCategory, List<DishRow>>
            {
                { DishCategory.HomeStyle, new List<DishRow>() },
                { DishCategory.Specialty, new List<DishRow>() },
                { DishCategory.Premium, new List<DishRow>() }
            };

        internal RestaurantMenu(RestaurantConfiguration config)
        {
            var ingredientTable = config.Read<IngredientTable>("Ingredients");
            var menu = config.Read<MenuTable>("Menu");
            if (ingredientTable.rows == null || menu.rows == null)
                throw new InvalidOperationException("Ingredients and Menu must define rows.");

            Ingredients = ingredientTable.rows;
            foreach (var ingredient in ingredientTable.rows)
            {
                if (ingredient == null || string.IsNullOrWhiteSpace(ingredient.Id) ||
                    string.IsNullOrWhiteSpace(ingredient.Label) || string.IsNullOrWhiteSpace(ingredient.IconPath) ||
                    ingredient.SalePrice < 0 || ingredient.InitialStock < 0 || !ingredients.TryAdd(ingredient.Id, ingredient))
                    throw new InvalidOperationException($"Invalid ingredient: {ingredient?.Id}.");

                RestaurantConfiguration.LoadSprite(ingredient.IconPath);
            }

            foreach (var dish in menu.rows)
            {
                if (dish == null || string.IsNullOrWhiteSpace(dish.id) || !dishesById.TryAdd(dish.id, dish) ||
                    string.IsNullOrWhiteSpace(dish.label) || dish.salePrice < 0 || dish.cookSeconds <= 0 ||
                    dish.orderChance < 0 || dish.orderChance > 100 || dish.experience < 0 || dish.unlockPrice < 0 ||
                    dish.requiredLevel < 1 ||
                    !Enum.TryParse<DishCategory>(dish.category, out var category) ||
                    category.ToString() != dish.category || dish.ingredients == null || dish.ingredients.Length == 0)
                    throw new InvalidOperationException($"Invalid dish: {dish?.id}.");

                RestaurantConfiguration.LoadSprite(dish.icon);
                var recipeIngredients = new HashSet<string>();
                foreach (var item in dish.ingredients)
                {
                    if (item == null || item.quantity <= 0 || string.IsNullOrWhiteSpace(item.ingredientId) ||
                        !ingredients.ContainsKey(item.ingredientId) || !recipeIngredients.Add(item.ingredientId))
                        throw new InvalidOperationException($"Invalid ingredient in dish: {dish.id}.");
                }

                dishes[category].Add(dish);
                if (dish.startsUnlocked)
                {
                    if (StarterDish != null)
                        throw new InvalidOperationException("Menu must define exactly one starting dish.");
                    StarterDish = dish;
                }
            }
            if (StarterDish == null)
                throw new InvalidOperationException("Menu must define a starting dish.");

            foreach (var ingredient in Ingredients)
            {
                if (string.IsNullOrWhiteSpace(ingredient.UnlockDishId) ||
                    !TryGetDish(ingredient.UnlockDishId, out var source) ||
                    !Array.Exists(source.ingredients, item => item.ingredientId == ingredient.Id))
                    throw new InvalidOperationException($"Invalid unlock source for ingredient: {ingredient.Id}.");
            }

            // Each dependency must appear earlier in the catalog so the unlock graph is acyclic.
            foreach (var dish in menu.rows)
            {
                var required = new HashSet<DishRow>();
                foreach (var item in dish.ingredients)
                {
                    var source = UnlockSource(GetIngredient(item.ingredientId));
                    if (source == dish || source.startsUnlocked)
                        continue;
                    if (dish.startsUnlocked || source.requiredLevel > dish.requiredLevel ||
                        !prerequisites.ContainsKey(source))
                        throw new InvalidOperationException($"Invalid prerequisite {source.id} for dish: {dish.id}.");
                    required.Add(source);
                }
                prerequisites.Add(dish, required);
            }
        }

        internal DishRow StarterDish { get; }

        internal IReadOnlyList<DishRow> Dishes(DishCategory category) => dishes[category];

        internal IReadOnlyList<Ingredient> Ingredients { get; private set; }

        internal bool TryGetDish(string id, out DishRow dish) => dishesById.TryGetValue(id, out dish);

        internal static int ListingLimit(DishCategory category)
        {
            switch (category)
            {
                case DishCategory.HomeStyle: return 8;
                case DishCategory.Specialty: return 3;
                case DishCategory.Premium: return 5;
                default: throw new ArgumentOutOfRangeException(nameof(category));
            }
        }

        internal Ingredient GetIngredient(string id) => ingredients[id];

        internal DishRow UnlockSource(Ingredient ingredient) => dishesById[ingredient.UnlockDishId];

        internal IReadOnlyCollection<DishRow> Prerequisites(DishRow dish) => prerequisites[dish];

        internal long Cost(DishRow dish)
        {
            var total = 0L;
            foreach (var item in dish.ingredients)
                total += (long)GetIngredient(item.ingredientId).SalePrice * item.quantity;
            return total;
        }
    }

    [Serializable] internal sealed class OrdersTable
    {
        public string background;
        public Vector2 firstPosition;
        public Vector2 size;
        public float spacing;
    }
}
