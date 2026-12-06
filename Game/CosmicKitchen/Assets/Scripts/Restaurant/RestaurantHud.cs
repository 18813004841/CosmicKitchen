using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CosmicKitchen
{
    internal static class RestaurantUi
    {
        internal static readonly Color Surface = new Color32(24, 31, 48, 255);
        internal static readonly Color Raised = new Color32(37, 47, 66, 255);
        internal static readonly Color Brass = new Color32(206, 167, 101, 255);
        internal static readonly Color Amber = new Color32(255, 190, 79, 255);
        internal static readonly Color Jade = new Color32(155, 224, 182, 255);
        internal static readonly Color Coral = new Color32(255, 147, 132, 255);
        private static Sprite plateSprite;
        private static Sprite gearSprite;

        internal static Image Plate(Transform parent, string name, Vector2 center, Vector2 size, Color color)
        {
            var image = Rect(parent, name, center, size).gameObject.AddComponent<Image>();
            if (plateSprite == null)
                plateSprite = CreatePlateSprite();
            image.sprite = plateSprite;
            image.type = Image.Type.Sliced;
            image.color = color;
            image.raycastTarget = false;
            var border = image.gameObject.AddComponent<Outline>();
            border.effectColor = Brass;
            border.effectDistance = new Vector2(2, -2);
            border.useGraphicAlpha = false;
            return image;
        }

        private static Sprite CreatePlateSprite()
        {
            const int size = 32;
            const int radius = 12;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color32[size * size];
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var dx = Mathf.Max(0, Mathf.Abs(x + .5f - size * .5f) - (size * .5f - radius));
                var dy = Mathf.Max(0, Mathf.Abs(y + .5f - size * .5f) - (size * .5f - radius));
                var alpha = Mathf.Clamp01(radius + .5f - Mathf.Sqrt(dx * dx + dy * dy));
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(255 * alpha));
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            var sprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 100f, 0,
                SpriteMeshType.FullRect, Vector4.one * radius);
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }

        internal static void SettingsIcon(Transform parent, Vector2 center)
        {
            if (gearSprite == null)
            {
                const int size = 48;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
                    { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
                var pixels = new Color32[size * size];
                for (var y = 0; y < size; y++)
                for (var x = 0; x < size; x++)
                {
                    var offset = new Vector2(x + .5f, y + .5f) - Vector2.one * (size * .5f);
                    var radius = offset.magnitude;
                    var angle = Mathf.Atan2(offset.y, offset.x);
                    var edge = 17f + 5f * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0, .45f, Mathf.Cos(angle * 8f)));
                    var alpha = Mathf.Clamp01(Mathf.Min(edge + .5f - radius, radius - 8f));
                    pixels[y * size + x] = new Color32(255, 236, 189, (byte)(alpha * 255));
                }
                texture.SetPixels32(pixels);
                texture.Apply(false, true);
                gearSprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(.5f, .5f));
                gearSprite.hideFlags = HideFlags.HideAndDontSave;
            }

            var image = Rect(parent, "Gear", center, new Vector2(33, 33)).gameObject.AddComponent<Image>();
            image.sprite = gearSprite;
            image.raycastTarget = false;
        }

        internal static Button Action(Transform parent, Font font, string label, Vector2 center, Vector2 size,
            bool primary = false, int fontSize = 28)
        {
            var image = Plate(parent, label, center, size, primary ? Amber : Raised);
            var text = Label(image.transform, "Label", font, label, size * .5f, size - new Vector2(10, 0), fontSize);
            if (primary)
            {
                text.color = Surface;
                text.GetComponent<Outline>().enabled = false;
            }
            return MakeButton(image);
        }

        internal static RectTransform Rect(Transform parent, string name, Vector2 center, Vector2 size)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            var parentSize = ((RectTransform)parent).rect.size;
            if (parent is RectTransform parentRect && parent.GetComponent<Canvas>() == null)
                parentSize = parentRect.sizeDelta;
            else
                parentSize = ScreenLayout.PortraitSize;

            rect.anchoredPosition = new Vector2(center.x - parentSize.x * .5f, parentSize.y * .5f - center.y);
            rect.sizeDelta = size;
            return rect;
        }

        internal static RectTransform Backdrop(Transform canvas, string name, Color color)
        {
            var rect = Rect(canvas, name, Vector2.zero, Vector2.zero);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            rect.gameObject.AddComponent<Image>().color = color;
            return rect;
        }

        internal static Image Art(Transform parent, string name, string key, Vector2 center, Vector2 size,
            bool keepAspect = false)
        {
            var image = Rect(parent, name, center, size).gameObject.AddComponent<Image>();
            image.sprite = RestaurantConfiguration.LoadSprite(key);
            image.preserveAspect = keepAspect;
            image.raycastTarget = false;
            return image;
        }

        internal static Text Label(Transform parent, string name, Font font, string value, Vector2 center,
            Vector2 size, int fontSize)
        {
            var text = Rect(parent, name, center, size).gameObject.AddComponent<Text>();
            text.font = font;
            text.text = value;
            text.fontSize = fontSize;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = new Color32(255, 236, 189, 255);
            text.raycastTarget = false;
            var outline = text.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color32(12, 17, 28, 255);
            outline.effectDistance = new Vector2(1, -1);
            return text;
        }

        internal static Button MakeButton(Graphic target)
        {
            target.raycastTarget = true;
            var button = target.gameObject.AddComponent<Button>();
            button.targetGraphic = target;
            return button;
        }
    }

    internal sealed class RestaurantHud
    {
        private const string SoundPreference = "CosmicKitchen.SoundEnabled";
        private readonly RectTransform viewport;
        private readonly Font font;
        private readonly UserDataModel user;
        private readonly System.Func<bool> restartGame;
        private readonly System.Func<bool> isPaused;
        private readonly System.Action<bool> setPaused;
        private readonly Image portrait;
        private readonly Text coins;
        private readonly Text level;
        private readonly Text prosperity;
        private readonly RectTransform clockFace;
        private readonly Text clock;
        private int shownClockMinute = -1;
        private readonly Text serviceStatus;
        private readonly IngredientShop shop;
        private readonly RestaurantCharacterManager characters;
        private GameObject panel;
        private RectTransform panelContent;
        private Text bankBalance;
        private DishCategory? openMenuCategory;
        private RectTransform menuContent;
        private bool staffOpen;
        private StaffMember staffCandidate;
        private Button confirmHire;
        private Text hireStatus;
        private bool pantryOpen;
        private RectTransform pantryContent;
        private System.Action openServiceFix;
        private readonly List<(Ingredient Ingredient, int Number, Image Icon)> recipeSlots = new();
        private readonly List<(Ingredient Ingredient, Button Button, Text Stock)> materialChoices = new();
        private RestaurantVisit manualOrder;
        private Button manualCook;
        private HoldCookInput manualHold;
        private Text manualStatus;
        private RectTransform manualProgress;

        internal RestaurantHud(RectTransform viewport, RectTransform header, RestaurantConfiguration config, UserDataModel user, Font font,
            RestaurantCharacterManager characters, System.Func<bool> restartGame, System.Func<bool> isPaused,
            System.Action<bool> setPaused)
        {
            this.viewport = viewport;
            this.user = user;
            this.font = font;
            this.characters = characters;
            this.restartGame = restartGame;
            this.isPaused = isPaused;
            this.setPaused = setPaused;
            shop = new IngredientShop(viewport, user, font, config.Read<HudCoins>("Coins").icon);
            AudioListener.volume = PlayerPrefs.GetInt(SoundPreference, 1);

            RestaurantUi.Plate(header, "Top Bar", new Vector2(540, 97), new Vector2(1052, 176),
                RestaurantUi.Surface);

            clockFace = RestaurantUi.Rect(viewport, "Window Clock", Vector2.zero, new Vector2(148, 54));
            clockFace.SetSiblingIndex(header.GetSiblingIndex());
            var clockBackground = clockFace.gameObject.AddComponent<Image>();
            clockBackground.color = new Color32(7, 22, 39, 214);
            clockBackground.raycastTarget = false;
            clock = RestaurantUi.Label(clockFace, "Time", font, "", new Vector2(74, 27),
                new Vector2(144, 52), 40);
            clock.fontStyle = FontStyle.Bold;
            clock.color = new Color32(132, 245, 255, 255);
            clock.GetComponent<Outline>().effectColor = new Color32(8, 64, 80, 255);
            ShowClock(user.ClockMinute);

            var avatar = config.Read<HudAvatar>("Avatar");
            var avatarSize = new Vector2(108, 108);
            var avatarRoot = RestaurantUi.Rect(header, "Avatar", new Vector2(86, 74), avatarSize);
            var center = avatarSize * .5f;
            RestaurantUi.Art(avatarRoot, "Background", avatar.background, center, avatarSize);
            portrait = RestaurantUi.Art(avatarRoot, "Portrait", user.Portrait, center, avatarSize * .88f, true);
            RestaurantUi.Art(avatarRoot, "Frame", avatar.frame, center, avatarSize);
            level = RestaurantUi.Label(header, "Player Level", font, "", new Vector2(202, 48), new Vector2(112, 54), 34);
            level.fontStyle = FontStyle.Bold;

            var currency = config.Read<HudCoins>("Coins");
            var currencyRoot = RestaurantUi.Plate(header, "Coins", new Vector2(379, 48),
                new Vector2(214, 54), RestaurantUi.Raised).rectTransform;
            RestaurantUi.Art(currencyRoot, "Coin", currency.icon, new Vector2(29, 27), new Vector2(43, 43), true);
            coins = RestaurantUi.Label(currencyRoot, "Amount", font, "", new Vector2(130, 27), new Vector2(157, 52), 33);
            prosperity = RestaurantUi.Label(header, "Prosperity", font, "",
                new Vector2(601, 48), new Vector2(204, 38), 27);
            var settings = RestaurantUi.Plate(header, "Settings Button", new Vector2(964, 48),
                new Vector2(165, 54), RestaurantUi.Raised);
            RestaurantUi.SettingsIcon(settings.transform, new Vector2(39, 27));
            RestaurantUi.Label(settings.transform, "Label", font, "设置", new Vector2(103, 27),
                new Vector2(96, 52), 28);
            RestaurantUi.MakeButton(settings).onClick.AddListener(ShowSettings);
            var notice = RestaurantUi.Rect(viewport, "Service Status", new Vector2(540, 452), new Vector2(492, 60));
            var noticeBackground = notice.gameObject.AddComponent<Image>();
            noticeBackground.color = RestaurantUi.Surface;
            serviceStatus = RestaurantUi.Label(notice, "Message", font, "", new Vector2(246, 30),
                new Vector2(476, 56), 26);
            RestaurantUi.MakeButton(noticeBackground).onClick.AddListener(() => openServiceFix?.Invoke());
            notice.gameObject.SetActive(false);

            var tileIndex = 0;
            foreach (var tile in config.Read<HudFunctions>("TopFunctions").rows)
            {
                var function = config.Read<HudFunction>(tile.table);
                var size = new Vector2(162, 78);
                var image = RestaurantUi.Plate(header, function.label,
                    new Vector2(224 + 183 * tileIndex++, 132), size, RestaurantUi.Raised);
                RestaurantUi.Art(image.transform, "Icon", function.icon,
                    new Vector2(81, 24), new Vector2(49, 43), true);
                RestaurantUi.Label(image.transform, "Label", font, function.label,
                    new Vector2(81, 59), new Vector2(150, 33), 27);
                var button = RestaurantUi.MakeButton(image);
                if (tile.table == "Menu")
                    button.onClick.AddListener(() => ShowMenu(DishCategory.HomeStyle));
                else if (tile.table == "Shop")
                    button.onClick.AddListener(OpenShop);
                else if (tile.table == "Staff")
                    button.onClick.AddListener(ShowStaff);
                else if (tile.table == "Ingredients")
                    button.onClick.AddListener(ShowPantry);
                else
                    button.onClick.AddListener(() => ShowFunction(function, tile.table == "Bank"));
            }
        }

        internal void ShowProsperity(int score) => prosperity.text = $"繁荣度 {score}";

        internal void ShowClock(int minute)
        {
            if (shownClockMinute == minute)
                return;

            shownClockMinute = minute;
            clock.text = $"{minute / 60:00}:{minute % 60:00}";
        }

        internal void PositionClock(Camera camera)
        {
            var point = camera.WorldToScreenPoint(RestaurantWorld.ClockPosition);
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(viewport, point, null, out var local))
                clockFace.anchoredPosition = local;
        }

        internal void FitScreen(Rect safe)
        {
            if (panelContent != null)
                ScreenLayout.Fit(panelContent, safe);
            shop.FitScreen(safe);
        }

        internal void ShowServiceStatus()
        {
            serviceStatus.transform.parent.gameObject.SetActive(!characters.HasChef || !characters.CanCookListedDish);
            if (!characters.HasListedDishes)
            {
                serviceStatus.text = "暂无上架菜品 · 前往菜单";
                openServiceFix = () => ShowMenu(DishCategory.HomeStyle);
            }
            else if (!characters.CanCookListedDish)
            {
                serviceStatus.text = "食材不足，订单可能超时 · 前往补货";
                openServiceFix = () => ShowShortage(FindShortage());
            }
            else if (!characters.HasChef)
            {
                serviceStatus.text = "点击订单亲自制作 · 或招募厨师";
                openServiceFix = ShowStaff;
                serviceStatus.color = RestaurantUi.Jade;
                return;
            }
            serviceStatus.color = RestaurantUi.Coral;
        }

        internal void TickCooking()
        {
            if (manualOrder == null)
                return;
            if (manualOrder.Stage != VisitStage.PlayerPreparing)
            {
                ClosePanel();
                return;
            }

            if (manualHold.Held && manualCook.interactable)
                characters.AdvancePlayerCooking(manualOrder, Time.deltaTime);
            if (manualOrder.Stage != VisitStage.PlayerPreparing)
            {
                ClosePanel();
                return;
            }

            var progress = characters.PlayerProgress;
            manualProgress.anchorMax = new Vector2(progress, 1f);
            manualStatus.text = manualCook.interactable
                ? $"{progress:P0} · 预计长按 {manualOrder.CookDuration:0.0} 秒"
                : "点击下方食材，填满所需材料格";
        }

        private void ShowPlayerCooking(RestaurantVisit order)
        {
            if (!characters.TryClaimPlayerOrder(order))
                return;

            var slotCount = order.Dish.ingredients.Sum(item => item.quantity);
            var recipeRows = (slotCount + 5) / 6;
            var ingredientTop = 265 + recipeRows * 117;
            var height = ingredientTop + 708;
            var sheet = OpenPanel("玩家制作", new Vector2(928, height));
            manualOrder = order;
            RestaurantUi.Label(sheet, "Title", font, "玩家制作", new Vector2(464, 55), new Vector2(410, 65), 43);
            AddCloseButton(sheet, new Vector2(812, 55), new Vector2(168, 70));
            RestaurantUi.Art(sheet, "Order Dish", order.Dish.icon, new Vector2(348, 142), new Vector2(92, 92), true);
            RestaurantUi.Label(sheet, "Dish Name", font, order.Dish.label, new Vector2(552, 142), new Vector2(290, 70), 37);
            RestaurantUi.Label(sheet, "Recipe Title", font, "所需食材", new Vector2(464, 211), new Vector2(410, 45), 31);

            var index = 0;
            foreach (var item in order.Dish.ingredients)
            {
                var ingredient = user.Menu.GetIngredient(item.ingredientId);
                for (var unit = 1; unit <= item.quantity; unit++)
                {
                    var tile = RestaurantUi.Plate(sheet, "Recipe Slot", new Vector2(105 + 143 * (index % 6),
                        275 + 117 * (index / 6)), new Vector2(124, 106), RestaurantUi.Raised);
                    var icon = RestaurantUi.Art(tile.transform, "Recipe Silhouette", ingredient.IconPath,
                        new Vector2(62, 43), new Vector2(67, 67), true);
                    RestaurantUi.Label(tile.transform, "Name", font, ingredient.Label, new Vector2(62, 87),
                        new Vector2(118, 32), 22);
                    recipeSlots.Add((ingredient, unit, icon));
                    index++;
                }
            }

            RestaurantUi.Label(sheet, "Inventory Title", font, "食材库", new Vector2(464, ingredientTop),
                new Vector2(410, 47), 31);
            AddPlayerIngredientList(sheet, ingredientTop + 298);

            var track = RestaurantUi.Plate(sheet, "Cooking Track", new Vector2(464, ingredientTop + 576),
                new Vector2(864, 18), RestaurantUi.Raised).rectTransform;
            manualProgress = RestaurantUi.Rect(track, "Cooking Fill", Vector2.zero, Vector2.zero);
            manualProgress.anchorMin = Vector2.zero;
            manualProgress.anchorMax = Vector2.up;
            manualProgress.offsetMin = manualProgress.offsetMax = Vector2.zero;
            var fill = manualProgress.gameObject.AddComponent<Image>();
            fill.color = RestaurantUi.Amber;
            fill.raycastTarget = false;
            manualStatus = RestaurantUi.Label(sheet, "Cooking Status", font, "", new Vector2(464, ingredientTop + 549),
                new Vector2(820, 44), 28);
            manualCook = RestaurantUi.Action(sheet, font, "长按制作", new Vector2(464, ingredientTop + 638),
                new Vector2(864, 96), true, 38);
            manualHold = manualCook.gameObject.AddComponent<HoldCookInput>();
            RefreshPlayerMaterials();
        }

        private void AddPlayerIngredientList(RectTransform sheet, float centerY)
        {
            const int columns = 5;
            const int width = 864;
            const int height = 490;
            const int rowHeight = 135;
            var list = RestaurantUi.Rect(sheet, "Player Ingredient List", new Vector2(464, centerY), new Vector2(width, height));
            list.gameObject.AddComponent<RectMask2D>();
            var background = list.gameObject.AddComponent<Image>();
            background.color = RestaurantUi.Surface;
            var scroll = list.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = list;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            var ingredients = user.Menu.Ingredients.OrderByDescending(ingredient =>
                System.Array.Exists(manualOrder.Dish.ingredients, item => item.ingredientId == ingredient.Id)).ToArray();
            var rows = (ingredients.Length + columns - 1) / columns;
            var content = RestaurantUi.Rect(list, "Inventory Items", Vector2.zero,
                new Vector2(width, Mathf.Max(height, rows * rowHeight + 12)));
            content.anchorMin = content.anchorMax = new Vector2(.5f, 1f);
            content.pivot = new Vector2(.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            scroll.content = content;

            for (var i = 0; i < ingredients.Length; i++)
            {
                var ingredient = ingredients[i];
                var tile = RestaurantUi.Plate(content, ingredient.Id, new Vector2(86 + 172 * (i % columns),
                    70 + rowHeight * (i / columns)), new Vector2(154, 121), RestaurantUi.Raised);
                var button = RestaurantUi.MakeButton(tile);
                RestaurantUi.Art(tile.transform, "Ingredient Icon", ingredient.IconPath, new Vector2(77, 47),
                    new Vector2(67, 67), true);
                RestaurantUi.Label(tile.transform, "Name", font, ingredient.Label, new Vector2(77, 102),
                    new Vector2(147, 33), 23);
                var stock = RestaurantUi.Label(tile.transform, "Stock", font, "", new Vector2(105, 78),
                    new Vector2(91, 31), 22);
                button.onClick.AddListener(() =>
                {
                    if (characters.TryAddPlayerIngredient(manualOrder, ingredient))
                        RefreshPlayerMaterials();
                });
                materialChoices.Add((ingredient, button, stock));
            }
        }

        private void RefreshPlayerMaterials()
        {
            if (manualOrder == null)
                return;
            foreach (var slot in recipeSlots)
                slot.Icon.color = user.ReservedPlayerIngredients(slot.Ingredient.Id) >= slot.Number
                    ? Color.white : new Color32(15, 20, 32, 220);

            foreach (var choice in materialChoices)
            {
                var available = user.IsIngredientUnlocked(choice.Ingredient);
                var stock = user.Stock(choice.Ingredient);
                choice.Stock.text = available ? $"×{stock}" : "未解锁";
                var required = System.Array.Find(manualOrder.Dish.ingredients,
                    item => item.ingredientId == choice.Ingredient.Id);
                choice.Button.interactable = available && stock > 0 && required != null &&
                    user.ReservedPlayerIngredients(choice.Ingredient.Id) < required.quantity;
            }
            manualCook.interactable = characters.IsPlayerRecipeFilled(manualOrder);
            manualStatus.text = manualCook.interactable
                ? $"长按制作 · {manualOrder.CookDuration:0.0} 秒"
                : "点击下方食材，填满所需材料格";
        }

        private DishRow FindShortage()
        {
            foreach (var order in characters.Orders)
                if (order.Stage == VisitStage.Queued && !user.HasIngredients(order.Dish))
                    return order.Dish;
            foreach (DishCategory category in System.Enum.GetValues(typeof(DishCategory)))
                foreach (var dish in user.Menu.Dishes(category))
                    if (user.IsListed(dish) && !user.HasIngredients(dish))
                        return dish;
            return null;
        }

        internal void InspectOrder(RestaurantVisit order)
        {
            if (order?.Stage == VisitStage.Queued)
                ShowPlayerCooking(order);
        }

        private void ShowShortage(DishRow dish)
        {
            if (dish == null)
                return;
            var height = 272 + dish.ingredients.Length * 50;
            var sheet = OpenPanel("食材不足", new Vector2(630, height), new Vector2(680, 740));
            RestaurantUi.Label(sheet, "Title", font, "食材不足", new Vector2(315, 48), new Vector2(350, 64), 43)
                .color = RestaurantUi.Coral;
            AddCloseButton(sheet, new Vector2(552, 48), new Vector2(120, 52));
            RestaurantUi.Art(sheet, "Dish", dish.icon, new Vector2(204, 120), new Vector2(84, 84), true);
            RestaurantUi.Label(sheet, "Dish Name", font, dish.label, new Vector2(378, 120), new Vector2(250, 63), 33);
            for (var i = 0; i < dish.ingredients.Length; i++)
            {
                var item = dish.ingredients[i];
                var ingredient = user.Menu.GetIngredient(item.ingredientId);
                var stock = user.Stock(ingredient);
                var y = 190 + i * 50;
                RestaurantUi.Art(sheet, ingredient.Id, ingredient.IconPath, new Vector2(94, y), new Vector2(45, 45), true);
                MenuLabel(sheet, ingredient.Id, $"{ingredient.Label} ×{item.quantity}", 134, y, 230, 49, 28);
                RestaurantUi.Label(sheet, "Stock", font, stock < item.quantity ? $"缺 {item.quantity - stock}" : $"库存 {stock}",
                    new Vector2(473, y), new Vector2(190, 46), 27).color =
                    stock < item.quantity ? RestaurantUi.Coral : RestaurantUi.Jade;
            }
            RestaurantUi.Action(sheet, font, "前往补货", new Vector2(315, height - 48), new Vector2(286, 65), true)
                .onClick.AddListener(OpenShop);
        }

        private void OpenShop()
        {
            ClosePanel();
            shop.Open();
        }

        private void ShowSettings()
        {
            var sheet = OpenPanel("设置", new Vector2(640, 438));
            RestaurantUi.Label(sheet, "Title", font, "设置", new Vector2(320, 55), new Vector2(320, 66), 43);
            var close = RestaurantUi.Action(sheet, font, "关闭", new Vector2(543, 55), new Vector2(130, 55));
            close.onClick.AddListener(ClosePanel);
            var pause = RestaurantUi.Action(sheet, font, "暂停游戏", new Vector2(320, 150), new Vector2(412, 78), true);
            var pauseLabel = pause.GetComponentInChildren<Text>();
            void UpdatePauseControls()
            {
                var paused = isPaused();
                pauseLabel.text = paused ? "继续游戏" : "暂停游戏";
                close.interactable = !paused;
            }
            UpdatePauseControls();
            pause.onClick.AddListener(() =>
            {
                setPaused(!isPaused());
                UpdatePauseControls();
            });
            var toggle = RestaurantUi.Action(sheet, font, "", new Vector2(320, 252), new Vector2(412, 70));
            var label = toggle.GetComponentInChildren<Text>();
            label.text = AudioListener.volume > 0 ? "游戏声音：开启" : "游戏声音：关闭";
            toggle.onClick.AddListener(() =>
            {
                var enabled = AudioListener.volume == 0;
                AudioListener.volume = enabled ? 1f : 0f;
                PlayerPrefs.SetInt(SoundPreference, enabled ? 1 : 0);
                PlayerPrefs.Save();
                label.text = enabled ? "游戏声音：开启" : "游戏声音：关闭";
            });
            var restart = RestaurantUi.Action(sheet, font, "重新开始游戏", new Vector2(320, 352), new Vector2(412, 70));
            restart.GetComponentInChildren<Text>().color = RestaurantUi.Coral;
            restart.onClick.AddListener(ShowRestartConfirmation);
        }

        internal void ShowGameOver()
        {
            shop.Close();
            var sheet = OpenPanel("游戏失败", new Vector2(760, 430));
            var title = RestaurantUi.Label(sheet, "Title", font, "游戏失败",
                new Vector2(380, 65), new Vector2(670, 76), 48);
            title.color = RestaurantUi.Coral;
            RestaurantUi.Label(sheet, "Final Balance", font, $"金币余额 {user.Coins:N0}",
                new Vector2(380, 165), new Vector2(630, 78), 39);
            var status = RestaurantUi.Label(sheet, "Restart Status", font, "",
                new Vector2(380, 238), new Vector2(630, 48), 27);
            var restart = RestaurantUi.Action(sheet, font, "重新开始游戏",
                new Vector2(380, 338), new Vector2(432, 76), true, 34);
            restart.onClick.AddListener(() =>
            {
                var started = restartGame();
                restart.interactable = !started;
                status.text = started ? "正在重新开始…" : "重新开始失败，请重试";
            });
        }

        private void ShowRestartConfirmation()
        {
            var sheet = OpenPanel("重新开始确认", new Vector2(760, 414));
            RestaurantUi.Label(sheet, "Title", font, "重新开始游戏？", new Vector2(380, 62), new Vector2(650, 70), 42);
            RestaurantUi.Label(sheet, "Warning", font, "当前的金币、食材、员工和解锁进度将被重置。",
                new Vector2(380, 160), new Vector2(645, 100), 31);
            var status = RestaurantUi.Label(sheet, "Restart Status", font, "", new Vector2(380, 248),
                new Vector2(640, 45), 27);
            var cancel = RestaurantUi.Action(sheet, font, "取消", new Vector2(205, 333), new Vector2(250, 68));
            cancel.onClick.AddListener(ShowSettings);
            var confirm = RestaurantUi.Action(sheet, font, "确认重新开始", new Vector2(555, 333), new Vector2(290, 68), true);
            confirm.onClick.AddListener(() =>
            {
                if (restartGame())
                {
                    cancel.interactable = false;
                    confirm.interactable = false;
                    status.text = "正在重新开始…";
                }
                else
                {
                    status.text = "重新开始失败，请重试";
                    status.color = RestaurantUi.Coral;
                }
            });
        }

        internal void RefreshUser()
        {
            level.text = $"Lv. {user.Level}";
            portrait.sprite = RestaurantConfiguration.LoadSprite(user.Portrait);
            coins.text = user.Coins.ToString("N0", CultureInfo.InvariantCulture);
            shop.Refresh();
            RefreshPlayerMaterials();
            if (bankBalance != null)
                bankBalance.text = coins.text;
            if (openMenuCategory.HasValue && menuContent != null)
                ShowMenu(openMenuCategory.Value, menuContent.anchoredPosition.y);
            if (staffOpen)
                ShowStaff();
            if (staffCandidate != null)
                RefreshStaffCandidate();
            if (pantryOpen)
                ShowPantryAt(pantryContent.anchoredPosition.y);
        }

        private void ShowStaff()
        {
            var sheet = OpenPanel("员工", new Vector2(928, 1036));
            staffOpen = true;
            RestaurantUi.Label(sheet, "Title", font, "在岗员工", new Vector2(464, 56), new Vector2(400, 70), 46);
            AddCloseButton(sheet, new Vector2(816, 56), new Vector2(142, 58));
            var feedback = RestaurantUi.Label(sheet, "Staff Status", font, "每晚 00:00 扣除在岗员工工资", new Vector2(464, 986),
                new Vector2(860, 52), 28);
            ShowStaffSection(sheet, false, 148, feedback);
            ShowStaffSection(sheet, true, 562, feedback);
        }

        private void ShowStaffSection(RectTransform sheet, bool chef, float top, Text feedback)
        {
            var role = chef ? "厨师" : "服务员";
            var count = user.StaffCount(chef);
            RestaurantUi.Plate(sheet, role + "区域", new Vector2(464, top + 169), new Vector2(876, 389), RestaurantUi.Raised);
            MenuLabel(sheet, role, $"{role} {count}/{UserDataModel.StaffLimitPerRole}", 34, top, 495, 54, 28);
            var hire = AddMenuButton(sheet, "招募", new Vector2(782, top), new Vector2(202, 54), true);
            hire.interactable = count < UserDataModel.StaffLimitPerRole;
            hire.onClick.AddListener(() => ShowStaffCandidate(chef));
            var index = 0;
            foreach (var member in user.Staff)
            {
                if (member.chef != chef)
                    continue;
                var center = new Vector2(464, top + 76 + 75 * index);
                var card = RestaurantUi.Plate(sheet, member.name, center, new Vector2(828, 65),
                    RestaurantUi.Surface).rectTransform;
                var roleType = user.StaffType(member);
                RestaurantUi.Art(card, "Staff Avatar", roleType.avatar, new Vector2(45, 36), new Vector2(60, 60), true);
                MenuLabel(card, "Staff Name", member.name, 89, 33, 333, 54, 27);
                var attribute = chef ? "烹饪速度" : "服务速度";
                MenuLabel(card, "Staff Bonus", $"{attribute} +{member.bonusPercent}%", 360, 18, 286, 32, 24);
                MenuLabel(card, "Daily Wage", $"{user.DailyWage(member)} 金币/天", 360, 47, 286, 32, 23);
                var protectedWaiter = !chef && count == 1;
                var dismiss = AddMenuButton(card, protectedWaiter ? "留任" : "解雇",
                    new Vector2(749, 33), new Vector2(115, 45));
                dismiss.GetComponentInChildren<Text>().color = protectedWaiter ? RestaurantUi.Jade : RestaurantUi.Coral;
                dismiss.interactable = !protectedWaiter;
                dismiss.onClick.AddListener(() =>
                {
                    if (characters.IsStaffBusy(member))
                        feedback.text = "员工正在服务，请等当前订单完成";
                    else
                        user.TryDismiss(member);
                });
                index++;
            }
            for (; index < UserDataModel.StaffLimitPerRole; index++)
                MenuLabel(sheet, "Empty Staff", count == 0 && index == 0 && chef
                    ? "空缺 · 可亲自制作或招募厨师" : "空缺", 132, top + 76 + 75 * index, 610, 56, 26);
        }

        private void ShowStaffCandidate(bool chef)
        {
            if (user.StaffCount(chef) >= UserDataModel.StaffLimitPerRole)
                return;
            var sheet = OpenPanel("招募候选人", new Vector2(760, 602));
            var candidate = user.DrawStaffCandidate(chef);
            staffCandidate = candidate;
            var role = chef ? "厨师" : "服务员";
            var attribute = chef ? "烹饪速度" : "服务速度";
            RestaurantUi.Label(sheet, "Title", font, $"招募{role}", new Vector2(380, 60), new Vector2(560, 76), 44);
            RestaurantUi.Art(sheet, "Staff Avatar", user.StaffType(candidate).avatar, new Vector2(380, 174),
                new Vector2(136, 136), true);
            RestaurantUi.Label(sheet, "Staff Name", font, candidate.name, new Vector2(380, 271),
                new Vector2(620, 60), 38);
            RestaurantUi.Label(sheet, "Staff Bonus", font, $"{attribute} +{candidate.bonusPercent}%",
                new Vector2(380, 330), new Vector2(550, 48), 30);
            RestaurantUi.Label(sheet, "Daily Wage", font, $"日薪 {user.DailyWage(candidate)} 金币 · 雇佣时支付首日",
                new Vector2(380, 389), new Vector2(680, 48), 28);
            hireStatus = RestaurantUi.Label(sheet, "Hire Status", font, "", new Vector2(380, 453),
                new Vector2(680, 44), 27);
            AddMenuButton(sheet, "放弃", new Vector2(204, 533), new Vector2(266, 66)).onClick.AddListener(ShowStaff);
            confirmHire = AddMenuButton(sheet, "确认雇佣", new Vector2(552, 533), new Vector2(266, 66), true);
            confirmHire.onClick.AddListener(() =>
            {
                if (user.TryHire(candidate))
                    ShowStaff();
            });
            RefreshStaffCandidate();
        }

        private void RefreshStaffCandidate()
        {
            confirmHire.interactable = user.CanHire(staffCandidate);
            hireStatus.text = user.Coins < user.DailyWage(staffCandidate)
                ? $"金币不足 · 当前 {user.Coins:N0} 金币" : $"当前 {user.Coins:N0} 金币";
        }

        private void ShowPantry() => ShowPantryAt(0);

        private void ShowPantryAt(float scrollOffset)
        {
            var ingredients = user.Menu.Ingredients.Where(user.IsIngredientUnlocked).ToArray();
            var contentHeight = ((ingredients.Length + 2) / 3) * 210;
            var viewHeight = Mathf.Min(840, contentHeight);
            var height = 194 + viewHeight;
            var sheet = OpenPanel("食材库", new Vector2(928, height));
            pantryOpen = true;
            RestaurantUi.Label(sheet, "Title", font, "食材库", new Vector2(464, 57), new Vector2(400, 70), 46);
            AddCloseButton(sheet, new Vector2(816, 57), new Vector2(142, 58));
            var shopButton = AddMenuButton(sheet, "前往商店", new Vector2(464, height - 47), new Vector2(262, 62), true);
            shopButton.onClick.AddListener(OpenShop);
            var viewport = RestaurantUi.Rect(sheet, "Ingredient Viewport", new Vector2(464, 91 + viewHeight * .5f),
                new Vector2(928, viewHeight));
            viewport.gameObject.AddComponent<Image>().color = RestaurantUi.Surface;
            viewport.gameObject.AddComponent<RectMask2D>();
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 64;
            pantryContent = RestaurantUi.Rect(viewport, "Ingredients", Vector2.zero, new Vector2(928, contentHeight));
            pantryContent.anchorMin = pantryContent.anchorMax = new Vector2(.5f, 1);
            pantryContent.pivot = new Vector2(.5f, 1);
            scroll.content = pantryContent;
            pantryContent.anchoredPosition = new Vector2(0, Mathf.Clamp(scrollOffset, 0, contentHeight - viewHeight));
            for (var i = 0; i < ingredients.Length; i++)
            {
                var ingredient = ingredients[i];
                var stock = user.Stock(ingredient);
                var slot = RestaurantUi.Plate(pantryContent, ingredient.Id, new Vector2(162 + 302 * (i % 3),
                    105 + 210 * (i / 3)), new Vector2(268, 188), RestaurantUi.Raised).rectTransform;
                RestaurantUi.Label(slot, "Ingredient Name", font, ingredient.Label, new Vector2(134, 30),
                    new Vector2(230, 45), 30);
                RestaurantUi.Art(slot, "Ingredient Icon", ingredient.IconPath, new Vector2(134, 94),
                    new Vector2(102, 90), true);
                RestaurantUi.Label(slot, "Stock", font, stock == 0 ? "缺货" : $"×{stock}",
                    new Vector2(134, 155), new Vector2(195, 43), 28).color = stock == 0 ? RestaurantUi.Coral : RestaurantUi.Jade;
            }
        }

        internal void ShowDiningPurchase(DiningArea area)
        {
            if (user.NextDiningArea != area)
                return;

            var sheet = OpenPanel("购买桌椅区域", new Vector2(750, 442));
            RestaurantUi.Label(sheet, "Title", font, "购买桌椅区域", new Vector2(375, 66), new Vector2(680, 70), 43);
            RestaurantUi.Label(sheet, "Purchase Detail", font,
                $"花费 {area.unlockPrice:N0} 金币，解锁 1 张桌子和 {area.chairOffsets.Length} 个座位？\n繁荣度 +{RestaurantCharacterManager.ProsperityPerExpansion}",
                new Vector2(375, 163), new Vector2(682, 94), 31);
            var levelMet = user.Level >= area.requiredLevel;
            var feedback = RestaurantUi.Label(sheet, "Balance", font,
                levelMet ? $"当前余额 {user.Coins:N0} 金币" : $"需要达到 Lv.{area.requiredLevel}",
                new Vector2(375, 253), new Vector2(670, 54), 28);
            AddMenuButton(sheet, "取消", new Vector2(210, 352), new Vector2(252, 72)).onClick.AddListener(ClosePanel);
            var confirm = AddMenuButton(sheet, "确认购买", new Vector2(540, 352), new Vector2(252, 72), true);
            confirm.interactable = levelMet;
            confirm.onClick.AddListener(() =>
            {
                if (user.TryUnlockDiningArea(area.id))
                    ClosePanel();
                else
                    feedback.text = user.Level < area.requiredLevel ? $"需要达到 Lv.{area.requiredLevel}" : "金币不足，无法购买";
            });
        }

        private RectTransform OpenPanel(string name, Vector2 size, Vector2? position = null)
        {
            ClosePanel();

            var overlay = RestaurantUi.Backdrop(viewport.parent, "Function Overlay", new Color32(0, 0, 0, 145));
            panel = overlay.gameObject;
            panelContent = RestaurantUi.Rect(overlay, "Dialog Layout", Vector2.zero, ScreenLayout.PortraitSize);
            panelContent.anchoredPosition = Vector2.zero;

            return RestaurantUi.Plate(panelContent, name, position ?? new Vector2(540, 900), size,
                RestaurantUi.Surface).rectTransform;
        }

        private void ShowMenu(DishCategory category, float scrollOffset = 0)
        {
            const float listWidth = 888;
            const float listHeight = 862;
            const float gap = 16;
            var menu = user.Menu;
            var dishes = menu.Dishes(category);
            var limit = RestaurantMenu.ListingLimit(category);
            var listedCount = user.ListedCount(category);
            var sheet = OpenPanel("菜单", new Vector2(952, 1090));
            openMenuCategory = category;
            RestaurantUi.Label(sheet, "Title", font, "菜单", new Vector2(476, 55),
                new Vector2(340, 60), 44);
            AddCloseButton(sheet, new Vector2(834, 62), new Vector2(140, 58));

            AddMenuTab(sheet, category, DishCategory.HomeStyle, "家常菜", 176);
            AddMenuTab(sheet, category, DishCategory.Premium, "精品菜", 476);
            AddMenuTab(sheet, category, DishCategory.Specialty, "特色菜", 776);
            MenuLabel(sheet, "Listing Capacity", $"已上架 {listedCount}/{limit}", 36, 170, 280, 40, 27);
            var progress = $"Lv.{user.Level}   经验 {user.Experience:N0}/{user.ExperienceToNextLevel:N0}";
            var level = RestaurantUi.Label(sheet, "Player Level", font, progress, new Vector2(696, 170),
                new Vector2(440, 40), 27);
            level.alignment = TextAnchor.MiddleRight;

            var listSize = new Vector2(listWidth, listHeight);
            var list = RestaurantUi.Rect(sheet, "Dish List", new Vector2(476, 631), listSize);
            list.gameObject.AddComponent<Image>().color = RestaurantUi.Surface;
            list.gameObject.AddComponent<RectMask2D>();
            var scroll = list.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = list;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 64;

            var content = RestaurantUi.Rect(list, "Dishes", listSize * .5f, listSize);
            content.anchorMin = content.anchorMax = new Vector2(.5f, 1);
            content.pivot = new Vector2(.5f, 1);
            content.anchoredPosition = Vector2.zero;
            scroll.content = content;
            menuContent = content;

            const int ingredientsPerLine = 3;
            var height = gap;
            foreach (var dish in dishes)
                height += DishRowHeight(dish, ingredientsPerLine) + gap;

            content.sizeDelta = new Vector2(listWidth, Mathf.Max(height, listHeight));
            content.anchoredPosition = new Vector2(0, Mathf.Clamp(scrollOffset, 0, content.sizeDelta.y - listHeight));
            var top = gap;
            foreach (var dish in dishes)
            {
                var rowHeight = DishRowHeight(dish, ingredientsPerLine);
                var row = RestaurantUi.Rect(content, dish.id, new Vector2(listWidth * .5f, top + rowHeight * .5f),
                    new Vector2(listWidth - 2 * gap, rowHeight));
                RestaurantUi.Plate(row, "Dish Card", row.sizeDelta * .5f, row.sizeDelta, RestaurantUi.Raised);
                top += rowHeight + gap;

                var artwork = RestaurantUi.Art(row, "Dish", dish.icon, new Vector2(100, 101),
                    new Vector2(148, 148), true);
                MenuLabel(row, "Name", dish.label, 200, 39, 460, 49, 38);
                var unlocked = user.IsUnlocked(dish);
                if (!unlocked)
                {
                    artwork.color = Color.black;
                    MenuLabel(row, "Unlock Requirements", $"解锁条件  Lv.{dish.requiredLevel}  ·  {dish.unlockPrice} 金币",
                        200, 90, 460, 42, 26);
                    var missing = menu.Prerequisites(dish).Where(prerequisite => !user.IsUnlocked(prerequisite)).ToArray();
                    var levelMet = user.Level >= dish.requiredLevel;
                    var affordable = user.Coins >= dish.unlockPrice;
                    var canUnlock = levelMet && affordable && missing.Length == 0;
                    var unlockLabel = !levelMet ? "等级不足" : missing.Length > 0 ? "前置未解锁" : !affordable ? "金币不足" : "解锁";
                    var unlock = AddMenuButton(row, unlockLabel, new Vector2(746, 75), new Vector2(174, 58), canUnlock);
                    unlock.interactable = canUnlock;
                    unlock.onClick.AddListener(() => user.TryUnlock(dish));
                    var detail = missing.Length == 0
                        ? $"售价 {dish.salePrice} 金币   成本 {menu.Cost(dish)} 金币"
                        : $"先解锁 {string.Join("、", missing.Select(prerequisite => prerequisite.label))}";
                    MenuLabel(row, "Unlock Details", detail, 200, 129, 635, 42, 24);
                }
                else
                {
                    var isListed = user.IsListed(dish);
                    var listButton = AddMenuButton(row, isListed ? "下架" : "上架",
                        new Vector2(746, 75), new Vector2(174, 58), !isListed);
                    listButton.interactable = isListed || listedCount < limit;
                    var status = isListed ? "已上架" : listedCount >= limit ? "上架已满" : "未上架";
                    RestaurantUi.Label(row, "Listing Status", font, status, new Vector2(746, 124),
                        new Vector2(174, 34), 24);
                    listButton.onClick.AddListener(() => user.TrySetListed(dish, !isListed));

                    MenuLabel(row, "Price", $"售价 {dish.salePrice} 金币   成本 {menu.Cost(dish)} 金币",
                        200, 88, 460, 42, 28);
                    MenuLabel(row, "Timing", $"制作 {dish.cookSeconds} 秒  ·  点单权重 {dish.orderChance}  ·  +{dish.experience} 经验",
                        200, 129, 460, 42, 24);
                }

                for (var i = 0; i < dish.ingredients.Length; i++)
                {
                    var item = dish.ingredients[i];
                    var ingredient = menu.GetIngredient(item.ingredientId);
                    var x = 200 + 211 * (i % ingredientsPerLine);
                    var y = 179 + 66 * (i / ingredientsPerLine);
                    RestaurantUi.Art(row, ingredient.Id, ingredient.IconPath, new Vector2(x + 25, y),
                        new Vector2(50, 50), true);
                    MenuLabel(row, "Ingredient", $"{ingredient.Label} ×{item.quantity}", x + 56, y - 11, 150, 30, 21);
                    var price = $"{ingredient.SalePrice} 金币/份";
                    if (!unlocked && menu.UnlockSource(ingredient) == dish)
                        price += " · 随菜解锁";
                    if (unlocked && user.Stock(ingredient) < item.quantity)
                        price += " · 缺货";
                    MenuLabel(row, "Ingredient Price", price, x + 56, y + 12, 150, 26, 17);
                }
            }
        }

        private int DishRowHeight(DishRow dish, int ingredientsPerLine)
        {
            var lines = (dish.ingredients.Length + ingredientsPerLine - 1) / ingredientsPerLine;
            return 148 + 66 * lines;
        }

        private void AddMenuTab(Transform sheet, DishCategory active, DishCategory category, string label, float x)
        {
            var button = AddMenuButton(sheet, label, new Vector2(x, 112), new Vector2(280, 52), active == category);
            if (active != category)
                button.onClick.AddListener(() => ShowMenu(category));
        }

        private Button AddMenuButton(Transform parent, string label, Vector2 center, Vector2 size, bool primary = false) =>
            RestaurantUi.Action(parent, font, label, center, size, primary);

        private void MenuLabel(RectTransform parent, string name, string value, float left, float y,
            float width, float height, int fontSize)
        {
            var label = RestaurantUi.Label(parent, name, font, value, new Vector2(left + width * .5f, y),
                new Vector2(width, height), fontSize);
            label.alignment = TextAnchor.MiddleLeft;
        }

        private void ShowFunction(HudFunction definition, bool showsBalance)
        {
            var sheet = OpenPanel(definition.label, new Vector2(650, 460));
            RestaurantUi.Art(sheet, "Icon", definition.icon, new Vector2(325, 75), new Vector2(85, 76), true);
            RestaurantUi.Label(sheet, "Title", font, definition.label, new Vector2(325, 148), new Vector2(580, 60), 42);
            RestaurantUi.Label(sheet, "Contents", font, string.Join("   ", definition.entries),
                new Vector2(325, 230), new Vector2(580, 70), 34);

            if (showsBalance)
                bankBalance = RestaurantUi.Label(sheet, "Balance", font, coins.text, new Vector2(325, 288),
                    new Vector2(580, 54), 42);

            AddCloseButton(sheet, new Vector2(325, 375), new Vector2(200, 60));
        }

        private void AddCloseButton(RectTransform sheet, Vector2 center, Vector2 size)
        {
            RestaurantUi.Action(sheet, font, "关闭", center, size).onClick.AddListener(ClosePanel);
        }

        private void ClosePanel()
        {
            var cancelledOrder = manualOrder;
            manualOrder = null;
            recipeSlots.Clear();
            materialChoices.Clear();
            if (panel != null)
            {
                panel.SetActive(false);
                Object.Destroy(panel);
            }

            panel = null;
            panelContent = null;
            bankBalance = null;
            openMenuCategory = null;
            menuContent = null;
            staffOpen = false;
            if (staffCandidate != null)
                user.DiscardStaffCandidate();
            staffCandidate = null;
            confirmHire = null;
            hireStatus = null;
            pantryOpen = false;
            pantryContent = null;
            if (cancelledOrder != null)
                characters.CancelPlayerCooking(cancelledOrder);
        }
    }

    internal sealed class HoldCookInput : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        private int? pointer;
        internal bool Held => pointer.HasValue;

        public void OnPointerDown(PointerEventData eventData)
        {
            if (!Held && eventData.button == PointerEventData.InputButton.Left && GetComponent<Button>().interactable)
                pointer = eventData.pointerId;
        }

        public void OnPointerUp(PointerEventData eventData) => Release(eventData.pointerId);
        public void OnPointerExit(PointerEventData eventData) => Release(eventData.pointerId);

        private void Release(int pointerId)
        {
            if (pointer == pointerId)
                pointer = null;
        }

        private void OnDisable() => pointer = null;
    }

    internal sealed class DiningExpansion
    {
        private readonly Transform dining;
        private readonly RectTransform viewport;
        private readonly Camera camera;
        private readonly UserDataModel user;
        private readonly List<Marker> markers = new();

        internal DiningExpansion(Transform dining, RectTransform viewport, Camera camera, UserDataModel user,
            Font font, System.Action<DiningArea> onPurchase)
        {
            this.dining = dining;
            this.viewport = viewport;
            this.camera = camera;
            this.user = user;
            foreach (var area in user.Dining.rows)
            {
                var root = RestaurantUi.Rect(viewport, $"Dining Expansion {area.id}", Vector2.zero, new Vector2(196, 108));
                var background = root.gameObject.AddComponent<Image>();
                var border = root.gameObject.AddComponent<Outline>();
                border.effectDistance = new Vector2(2, 2);
                border.effectColor = new Color32(169, 95, 49, 200);
                var button = RestaurantUi.MakeButton(background);
                var title = RestaurantUi.Label(root, "Action", font, "", new Vector2(98, 30),
                    new Vector2(184, 47), 27);
                var price = RestaurantUi.Label(root, "Price", font, $"{area.unlockPrice:N0} 金币", new Vector2(98, 75),
                    new Vector2(184, 43), 25);
                button.onClick.AddListener(() => onPurchase(area));
                markers.Add(new Marker { Area = area, Button = button, Title = title, Price = price, Background = background });
            }
        }

        internal void Refresh()
        {
            foreach (var marker in markers)
            {
                if (user.IsDiningAreaUnlocked(marker.Area.id))
                {
                    marker.Button.gameObject.SetActive(false);
                    if (!marker.FurnitureBuilt)
                    {
                        DiningAreas.Build(dining, marker.Area);
                        marker.FurnitureBuilt = true;
                    }
                    continue;
                }

                var next = user.NextDiningArea == marker.Area;
                marker.Button.interactable = next;
                marker.Title.text = next && user.Level >= marker.Area.requiredLevel
                    ? "购买餐位" : $"Lv.{marker.Area.requiredLevel} 开放";
                marker.Background.color = next ? new Color32(139, 68, 32, 255) : new Color32(68, 30, 37, 225);
                marker.Price.color = next ? new Color32(255, 226, 156, 255) : new Color32(219, 174, 157, 255);
            }
            PositionMarkers();
        }

        internal void PositionMarkers()
        {
            foreach (var marker in markers)
            {
                if (marker.FurnitureBuilt)
                    continue;
                var point = camera.WorldToScreenPoint(RestaurantWorld.WorldPosition(marker.Area.position));
                RectTransformUtility.ScreenPointToLocalPointInRectangle(viewport, point, null, out var local);
                ((RectTransform)marker.Button.transform).anchoredPosition = local;
            }
        }

        private sealed class Marker
        {
            internal DiningArea Area;
            internal Button Button;
            internal Text Title;
            internal Text Price;
            internal Image Background;
            internal bool FurnitureBuilt;
        }
    }

    internal sealed class RestaurantOrders
    {
        private readonly (Image Background, Image Dish, Text Status, Button Button, RectTransform Progress)[] slots;
        private readonly RestaurantVisit[] visits;
        private readonly RectTransform content;
        private readonly RectTransform rail;
        private readonly Vector2 railPosition;
        private readonly ScrollRect scroll;
        private readonly float spacing;

        internal RestaurantOrders(RectTransform viewport, OrdersTable table, Font font, int maxOrders,
            System.Action<RestaurantVisit> inspect)
        {
            slots = new (Image, Image, Text, Button, RectTransform)[maxOrders];
            visits = new RestaurantVisit[maxOrders];
            spacing = Mathf.Max(table.spacing, table.size.y + 14);
            var size = new Vector2(Mathf.Max(98f, table.size.x), table.size.y);
            var railSize = new Vector2(size.x + 8, 1500f - table.firstPosition.y + table.size.y * .5f);
            rail = RestaurantUi.Rect(viewport, "Orders Rail",
                new Vector2(table.firstPosition.x, 1500 - railSize.y * .5f), railSize);
            railPosition = rail.anchoredPosition;
            rail.gameObject.AddComponent<RectMask2D>();
            rail.gameObject.AddComponent<Image>().color = Color.clear;
            scroll = rail.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = rail;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = spacing * .5f;
            content = RestaurantUi.Rect(rail, "Orders", Vector2.zero, railSize);
            content.anchorMin = content.anchorMax = new Vector2(.5f, 1);
            content.pivot = new Vector2(.5f, 1);
            content.anchoredPosition = Vector2.zero;
            scroll.content = content;
            for (var i = 0; i < slots.Length; i++)
            {
                var index = i;
                var position = new Vector2(railSize.x * .5f, 6 + size.y * .5f + i * spacing);
                var background = RestaurantUi.Plate(content, "Order Slot", position, size, RestaurantUi.Surface);
                background.rectTransform.anchorMin = background.rectTransform.anchorMax = new Vector2(.5f, 1);
                background.rectTransform.anchoredPosition = new Vector2(0, -position.y);
                var button = RestaurantUi.MakeButton(background);
                button.onClick.AddListener(() => inspect(visits[index]));
                var dish = RestaurantUi.Rect(background.transform, "Dish",
                    new Vector2(size.x * .5f, size.y * .34f), new Vector2(60, size.y * .6f))
                    .gameObject.AddComponent<Image>();
                dish.preserveAspect = true;
                dish.raycastTarget = false;
                var status = RestaurantUi.Label(background.transform, "Status", font, "",
                    new Vector2(size.x * .5f, size.y * .75f), new Vector2(size.x, 24), 20);
                var progress = RestaurantUi.Rect(background.transform, "Progress",
                    new Vector2(10, size.y - 5), new Vector2(0, 5));
                progress.pivot = new Vector2(0, .5f);
                var fill = progress.gameObject.AddComponent<Image>();
                fill.color = RestaurantUi.Amber;
                fill.raycastTarget = false;
                slots[i] = (background, dish, status, button, progress);
                background.gameObject.SetActive(false);
            }
        }

        internal void FitScreen(Rect safe)
        {
            var half = rail.sizeDelta * .5f;
            rail.anchoredPosition = new Vector2(
                safe.width >= rail.sizeDelta.x ? Mathf.Clamp(railPosition.x, safe.xMin + half.x, safe.xMax - half.x) : safe.center.x,
                safe.height >= rail.sizeDelta.y ? Mathf.Clamp(railPosition.y, safe.yMin + half.y, safe.yMax - half.y) : safe.center.y);
        }

        internal void Refresh(IReadOnlyList<RestaurantVisit> orders, UserDataModel user)
        {
            var index = 0;
            foreach (var order in orders)
                if (order.Stage == VisitStage.Queued)
                    Show(index++, order, "排队中", user.HasIngredients(order.Dish) ? Color.white : RestaurantUi.Coral);

            foreach (var order in orders)
            {
                switch (order.Stage)
                {
                    case VisitStage.PlayerPreparing: Show(index++, order, "玩家备料", RestaurantUi.Amber); break;
                    case VisitStage.Cooking: Show(index++, order, "制作中", RestaurantUi.Amber); break;
                    case VisitStage.Ready: Show(index++, order, "待取餐", RestaurantUi.Jade); break;
                    case VisitStage.Delivering: Show(index++, order, "上菜中", RestaurantUi.Jade); break;
                }
            }

            var shown = Mathf.Min(index, slots.Length);
            rail.gameObject.SetActive(shown > 0);
            var height = Mathf.Max(rail.sizeDelta.y, shown * spacing);
            if (!Mathf.Approximately(content.sizeDelta.y, height))
            {
                content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
                var offset = content.anchoredPosition;
                offset.y = Mathf.Clamp(offset.y, 0, height - rail.sizeDelta.y);
                content.anchoredPosition = offset;
                scroll.StopMovement();
            }
            for (; index < slots.Length; index++)
            {
                visits[index] = null;
                slots[index].Background.gameObject.SetActive(false);
            }
        }

        internal void Tick()
        {
            for (var i = 0; i < slots.Length; i++)
            {
                var visit = visits[i];
                if (visit?.Stage != VisitStage.Cooking)
                    continue;
                var progress = Mathf.Clamp01(1f - (visit.CookFinish - Time.time) / Mathf.Max(.01f, visit.CookDuration));
                slots[i].Progress.sizeDelta = new Vector2((slots[i].Background.rectTransform.sizeDelta.x - 20f) * progress, 5);
            }
        }

        private void Show(int index, RestaurantVisit order, string status, Color color)
        {
            if (index >= slots.Length)
                return;
            var slot = slots[index];
            visits[index] = order;
            slot.Dish.sprite = RestaurantConfiguration.LoadSprite(order.Dish.icon);
            slot.Status.text = status;
            slot.Status.color = color;
            slot.Button.interactable = order.Stage == VisitStage.Queued;
            slot.Progress.gameObject.SetActive(order.Stage == VisitStage.Cooking);
            slot.Background.gameObject.SetActive(true);
        }
    }
}
