using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CosmicKitchen
{
    internal sealed class IngredientShop
    {
        private const int MaxQuantity = 100;
        private const string InsufficientFunds = "金币不足，请减少购买数量";
        private readonly RectTransform viewport;
        private readonly UserDataModel user;
        private readonly Font font;
        private readonly string coinIcon;
        private readonly Dictionary<Ingredient, int> quantities = new Dictionary<Ingredient, int>();
        private readonly List<ShopRow> rows = new List<ShopRow>();
        private RectTransform page;
        private GameObject confirmation;
        private RectTransform confirmationSheet;
        private Text balance;
        private Text total;
        private Text status;
        private Button buy;
        private Button emergencySupplies;
        private Button autoShopping;
        private Text autoShoppingLabel;
        private bool listedFirst = true;

        internal IngredientShop(RectTransform viewport, UserDataModel user, Font font, string coinIcon)
        {
            this.viewport = viewport;
            this.user = user;
            this.font = font;
            this.coinIcon = coinIcon;
        }

        internal void Open()
        {
            Close();
            quantities.Clear();
            Build();
        }

        internal void Close()
        {
            CloseConfirmation();
            if (page != null)
            {
                var backdrop = page.parent.gameObject;
                backdrop.SetActive(false);
                UnityEngine.Object.Destroy(backdrop);
                page = null;
            }
            rows.Clear();
        }

        private void Build()
        {
            var bleed = RestaurantUi.Backdrop(viewport.parent, "Shop Backdrop", new Color32(8, 13, 23, 218));
            var pageHeight = ScreenLayout.PortraitSize.y;
            page = RestaurantUi.Rect(bleed, "Ingredient Shop", Vector2.zero, ScreenLayout.PortraitSize);
            page.anchoredPosition = Vector2.zero;

            var header = Panel(page, "Header", 540, 82, 1052, 145);
            ButtonAt(header, "返回", 94, 72, 132, 84, 34).onClick.AddListener(Close);
            Label(header, "Title", "食材商店", 526, 72, 470, 100, 58);
            RestaurantUi.Art(header, "Coin", coinIcon, new Vector2(820, 72), new Vector2(58, 58), true);
            balance = Label(header, "Balance", "", 938, 72, 172, 70, 37);

            var sort = ButtonAt(page, listedFirst ? "上架用料优先 ▾" : "默认顺序 ▾", 191, 215, 326, 78, 29);
            sort.onClick.AddListener(() =>
            {
                listedFirst = !listedFirst;
                Close();
                Build();
            });
            ButtonAt(page, "按菜单备 3 份", 511, 215, 272, 78, 28).onClick.AddListener(PrepareMenuStock);
            Label(page, "Dish Column", "可制作的上架菜品", 846, 215, 340, 76, 31);

            autoShopping = ButtonAt(page, "自动补货", 216, 300, 376, 65, 28, true);
            autoShoppingLabel = autoShopping.GetComponentInChildren<Text>();
            autoShopping.onClick.AddListener(UnlockAutoShopping);
            Label(page, "Auto Shopping Detail", "上架菜缺料时自动采购 · 补至 10 份", 730, 300, 635, 58, 27);

            // The shop grows between its fixed top controls and bottom checkout.
            for (var i = 0; i < page.childCount; i++)
            {
                var control = (RectTransform)page.GetChild(i);
                control.anchorMin = control.anchorMax = new Vector2(.5f, 1f);
                control.anchoredPosition -= Vector2.up * (pageHeight * .5f);
            }
            BuildList(pageHeight - 560f);

            var footer = Panel(page, "Checkout", 540, pageHeight - 87f, 1052, 151);
            footer.anchorMin = footer.anchorMax = new Vector2(.5f, 0f);
            footer.anchoredPosition = new Vector2(0f, 87f);
            Label(footer, "Total Caption", "合计", 110, 78, 138, 70, 38);
            RestaurantUi.Art(footer, "Coin", coinIcon, new Vector2(216, 78), new Vector2(54, 54), true);
            total = Label(footer, "Total", "", 340, 78, 174, 76, 40);
            status = Label(page, "Purchase Status", "", 540, pageHeight - 188f, 956, 46, 30);
            status.rectTransform.anchorMin = status.rectTransform.anchorMax = new Vector2(.5f, 0f);
            status.rectTransform.anchoredPosition = new Vector2(0f, 188f);
            buy = ButtonAt(footer, "购买", 812, 76, 400, 100, 44, true);
            buy.onClick.AddListener(ShowConfirmation);
            emergencySupplies = ButtonAt(footer, "领取应急食材", 812, 76, 400, 100, 40, true);
            emergencySupplies.onClick.AddListener(ClaimEmergencySupplies);
            Refresh();
        }

        internal void FitScreen(Rect safe)
        {
            if (page == null)
                return;

            var size = ScreenLayout.PortraitSize;
            var scale = Mathf.Min(1f, Mathf.Min(safe.width / size.x, safe.height / size.y));
            if (scale <= 0f)
                return;

            page.localScale = new Vector3(scale, scale, 1f);
            page.anchoredPosition = safe.center;
            page.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, safe.height / scale);
            if (confirmationSheet != null)
                ScreenLayout.Fit(confirmationSheet, safe);
        }

        private void BuildList(float listHeight)
        {
            const int listWidth = 1008;
            const int rowHeight = 260;
            const int dividerHeight = 60;
            var listCenter = 344f + listHeight * .5f;
            var list = RestaurantUi.Rect(page, "Ingredient List", new Vector2(526, listCenter),
                new Vector2(listWidth, listHeight));
            list.gameObject.AddComponent<RectMask2D>();
            list.gameObject.AddComponent<Image>().color = RestaurantUi.Surface;
            var scroll = list.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = list;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 68;

            var ingredients = user.Menu.Ingredients.Where(user.IsIngredientUnlocked).ToList();
            var names = ingredients.ToDictionary(ingredient => ingredient.Id, _ => new List<string>());
            foreach (DishCategory category in Enum.GetValues(typeof(DishCategory)))
            {
                foreach (var dish in user.Menu.Dishes(category).Where(user.IsListed))
                    foreach (var id in dish.ingredients.Select(item => item.ingredientId).Distinct())
                        names[id].Add(dish.label);
            }

            var listedIngredientCount = ingredients.Count(item => names[item.Id].Count > 0);
            var showDivider = listedFirst && listedIngredientCount > 0 && listedIngredientCount < ingredients.Count;
            var ordered = listedFirst ? ingredients.OrderByDescending(item => names[item.Id].Count > 0) : ingredients.AsEnumerable();
            var height = ingredients.Count * rowHeight + 12 + (showDivider ? dividerHeight : 0);
            var content = RestaurantUi.Rect(list, "Rows", new Vector2(listWidth / 2f, 0), new Vector2(listWidth, height));
            content.anchorMin = content.anchorMax = new Vector2(.5f, 1);
            content.pivot = new Vector2(.5f, 1);
            content.anchoredPosition = Vector2.zero;
            scroll.content = content;

            var top = 6f;
            var index = 0;
            foreach (var ingredient in ordered)
            {
                if (showDivider && index == listedIngredientCount)
                {
                    Label(content, "Other Ingredients", "其他食材", 504, top + dividerHeight / 2f, 400, dividerHeight, 31);
                    top += dividerHeight;
                }

                AddRow(content, ingredient, names[ingredient.Id], top + rowHeight / 2f);
                top += rowHeight;
                index++;
            }

            var track = RestaurantUi.Rect(page, "Scroll Track", new Vector2(1047, listCenter), new Vector2(18, listHeight));
            track.gameObject.AddComponent<Image>().color = new Color32(94, 46, 36, 255);
            var bar = track.gameObject.AddComponent<Scrollbar>();
            var slidingArea = RestaurantUi.Rect(track, "Sliding Area", new Vector2(9, listHeight / 2f),
                new Vector2(14, listHeight - 8));
            var handle = RestaurantUi.Rect(slidingArea, "Handle", new Vector2(7, 60), new Vector2(14, 120));
            var grip = handle.gameObject.AddComponent<Image>();
            grip.color = new Color32(250, 175, 62, 255);
            handle.sizeDelta = Vector2.zero;
            handle.anchoredPosition = Vector2.zero;
            bar.targetGraphic = grip;
            bar.handleRect = handle;
            bar.direction = Scrollbar.Direction.BottomToTop;
            list.anchorMin = track.anchorMin = new Vector2(.5f, 0f);
            list.anchorMax = track.anchorMax = new Vector2(.5f, 1f);
            list.sizeDelta = new Vector2(listWidth, -560f);
            track.sizeDelta = new Vector2(18f, -560f);
            slidingArea.anchorMin = new Vector2(.5f, 0f);
            slidingArea.anchorMax = new Vector2(.5f, 1f);
            slidingArea.sizeDelta = new Vector2(14f, -8f);
            scroll.verticalScrollbar = bar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            scroll.verticalNormalizedPosition = 1;
        }

        private void AddRow(RectTransform content, Ingredient ingredient, List<string> dishes, float y)
        {
            var row = Panel(content, ingredient.Id, 504, y, 988, 226);
            RestaurantUi.Art(row, "Ingredient", ingredient.IconPath, new Vector2(94, 113),
                new Vector2(140, 140), true);
            var name = Label(row, "Name", ingredient.Label, 248, 65, 166, 56, 39);
            name.resizeTextForBestFit = true;
            name.resizeTextMinSize = 22;
            name.resizeTextMaxSize = 39;
            RestaurantUi.Art(row, "Coin", coinIcon, new Vector2(191, 115), new Vector2(40, 40), true);
            Label(row, "Unit Price", ingredient.SalePrice.ToString(), 260, 115, 106, 49, 31);
            var stock = Label(row, "Stock", "", 248, 167, 176, 55, 30);
            var inputRect = RestaurantUi.Rect(row, "Quantity Input", new Vector2(495, 70), new Vector2(124, 58));
            var inputBackground = inputRect.gameObject.AddComponent<Image>();
            inputBackground.color = RestaurantUi.Surface;
            var quantity = inputRect.gameObject.AddComponent<InputField>();
            quantity.targetGraphic = inputBackground;
            quantity.textComponent = Label(inputRect, "Quantity", "", 62, 29, 112, 52, 35);
            quantity.contentType = InputField.ContentType.IntegerNumber;
            quantity.characterLimit = 3;

            var sliderRect = RestaurantUi.Rect(row, "Quantity Slider", new Vector2(495, 144), new Vector2(280, 54));
            var hitArea = sliderRect.gameObject.AddComponent<Image>();
            hitArea.color = Color.clear;
            var slider = sliderRect.gameObject.AddComponent<Slider>();
            slider.maxValue = MaxQuantity;
            slider.wholeNumbers = true;
            var track = RestaurantUi.Rect(sliderRect, "Track", new Vector2(140, 27), new Vector2(250, 13));
            track.gameObject.AddComponent<Image>().color = RestaurantUi.Brass;
            var handleArea = RestaurantUi.Rect(sliderRect, "Handle Area", new Vector2(140, 27), new Vector2(242, 54));
            var handle = RestaurantUi.Rect(handleArea, "Handle", new Vector2(0, 27), new Vector2(30, 42));
            handle.anchoredPosition = Vector2.zero;
            handle.sizeDelta = new Vector2(30, -12);
            var handleImage = handle.gameObject.AddComponent<Image>();
            handleImage.color = new Color32(252, 190, 78, 255);
            slider.handleRect = handle;
            slider.targetGraphic = handleImage;
            Label(row, "Minimum", "0", 372, 190, 48, 30, 22);
            Label(row, "Maximum", "100", 618, 190, 50, 30, 22);

            ButtonAt(row, "−", 390, 70, 65, 58, 32).onClick.AddListener(() =>
            {
                quantities.TryGetValue(ingredient, out var current);
                SetQuantity(ingredient, current - 1);
            });
            ButtonAt(row, "+", 600, 70, 65, 58, 32, true).onClick.AddListener(() =>
            {
                quantities.TryGetValue(ingredient, out var current);
                SetQuantity(ingredient, current + 1);
            });
            slider.onValueChanged.AddListener(value => SetQuantity(ingredient, Mathf.RoundToInt(value)));
            quantity.onValueChanged.AddListener(value =>
            {
                if (int.TryParse(value, out var parsed))
                    SetQuantity(ingredient, parsed);
            });
            quantity.onEndEdit.AddListener(value =>
            {
                var selected = int.TryParse(value, out var parsed) ? Mathf.Clamp(parsed, 0, MaxQuantity) : 0;
                SetQuantity(ingredient, selected);
                quantity.SetTextWithoutNotify(selected.ToString());
            });
            var dishNames = Label(row, "Listed Dishes", dishes.Count > 0 ? string.Join("、", dishes) : "—",
                802, 113, 326, 186, 34);
            dishNames.resizeTextForBestFit = true;
            dishNames.resizeTextMinSize = 22;
            dishNames.resizeTextMaxSize = 34;
            rows.Add(new ShopRow { Ingredient = ingredient, Stock = stock, Quantity = quantity, Slider = slider });
        }

        private void SetQuantity(Ingredient ingredient, int value)
        {
            var next = Mathf.Clamp(value, 0, MaxQuantity);
            if (next == 0)
                quantities.Remove(ingredient);
            else
                quantities[ingredient] = next;
            status.text = "";
            Refresh();
        }

        private void PrepareMenuStock()
        {
            var recipes = Enum.GetValues(typeof(DishCategory)).Cast<DishCategory>()
                .SelectMany(user.Menu.Dishes).Where(user.IsListed)
                .Where(dish => dish.ingredients.All(item => user.IsIngredientUnlocked(user.Menu.GetIngredient(item.ingredientId))))
                .OrderBy(user.Menu.Cost).ToArray();
            quantities.Clear();
            var reserved = new Dictionary<Ingredient, int>();
            var remaining = (long)user.Coins;
            var completed = 0;
            for (var serving = 0; serving < 3; serving++)
            {
                foreach (var dish in recipes)
                {
                    var additions = new List<(Ingredient Ingredient, int Required, int Missing)>();
                    var cost = 0L;
                    foreach (var item in dish.ingredients)
                    {
                        var ingredient = user.Menu.GetIngredient(item.ingredientId);
                        reserved.TryGetValue(ingredient, out var prior);
                        quantities.TryGetValue(ingredient, out var planned);
                        var required = prior + item.quantity;
                        var missing = Mathf.Max(0, required - user.Stock(ingredient) - planned);
                        additions.Add((ingredient, required, missing));
                        cost += (long)ingredient.SalePrice * missing;
                    }
                    if (cost > remaining || additions.Any(item =>
                        quantities.GetValueOrDefault(item.Ingredient) + item.Missing > MaxQuantity))
                        continue;
                    remaining -= cost;
                    completed++;
                    foreach (var item in additions)
                    {
                        reserved[item.Ingredient] = item.Required;
                        if (item.Missing > 0)
                            quantities[item.Ingredient] = quantities.GetValueOrDefault(item.Ingredient) + item.Missing;
                    }
                }
            }
            status.text = recipes.Length == 0 ? "没有可备料的上架菜品" : quantities.Count > 0
                ? $"已选补货清单，可备 {completed} 份" : completed > 0 ? "现有库存已足够备料" : "金币不足，无法备齐一份";
            Refresh();
        }

        private void Purchase(Dictionary<Ingredient, int> basket)
        {
            if (confirmation == null)
                return;
            CloseConfirmation();
            if (user.TryPurchase(basket))
            {
                quantities.Clear();
                status.text = "购买成功";
            }
            else
                status.text = "购买失败，请检查金币或库存";
            Refresh();
        }

        private void UnlockAutoShopping()
        {
            if (user.AutoShoppingUnlocked)
                return;
            status.text = user.TryUnlockAutoShopping()
                ? "已开启自动补货"
                : $"金币不足，解锁需 {UserDataModel.AutoShoppingPrice} 金币";
        }

        private void ShowConfirmation()
        {
            if (page == null || confirmation != null || !buy.interactable)
                return;

            EventSystem.current?.SetSelectedGameObject(null);
            if (!buy.interactable)
                return;
            var basket = new Dictionary<Ingredient, int>(quantities);
            var overlay = RestaurantUi.Backdrop(page.parent, "Purchase Confirmation Overlay", new Color32(0, 0, 0, 170));
            confirmation = overlay.gameObject;
            var lines = basket.OrderBy(item => item.Key.Label).ToArray();
            var height = Mathf.Min(250 + lines.Length * 48, ScreenLayout.PortraitSize.y - 60);
            var sheet = Panel(overlay, "确认购买", 0f, 0f, 704, height);
            confirmationSheet = sheet;
            sheet.anchoredPosition = Vector2.zero;
            Label(sheet, "Title", "确认购买", 352, 49, 450, 63, 44);
            var listHeight = height - 237;
            var list = RestaurantUi.Rect(sheet, "Purchase Items", new Vector2(352, 90 + listHeight * .5f),
                new Vector2(620, listHeight));
            list.gameObject.AddComponent<RectMask2D>();
            list.gameObject.AddComponent<Image>().color = RestaurantUi.Surface;
            var scroll = list.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = list;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            var content = RestaurantUi.Rect(list, "Items", Vector2.zero, new Vector2(620, lines.Length * 48));
            content.anchorMin = content.anchorMax = new Vector2(.5f, 1);
            content.pivot = new Vector2(.5f, 1);
            content.anchoredPosition = Vector2.zero;
            scroll.content = content;
            for (var i = 0; i < lines.Length; i++)
            {
                var item = lines[i];
                var y = 24 + i * 48;
                RestaurantUi.Art(content, "Ingredient", item.Key.IconPath, new Vector2(53, y), new Vector2(40, 40), true);
                var itemName = Label(content, "Item", $"{item.Key.Label} ×{item.Value}", 195, y, 220, 46, 28);
                itemName.resizeTextForBestFit = true;
                itemName.resizeTextMinSize = 20;
                itemName.resizeTextMaxSize = 28;
                Label(content, "Subtotal", $"{(long)item.Key.SalePrice * item.Value:N0}", 500, y, 154, 46, 28);
            }
            Label(sheet, "Total", $"合计  {lines.Sum(item => (long)item.Key.SalePrice * item.Value):N0} 金币",
                352, height - 111, 620, 60, 37).color = RestaurantUi.Amber;
            var cancel = ButtonAt(sheet, "取消", 191, height - 44, 260, 62, 32);
            var confirm = ButtonAt(sheet, "确认购买", 513, height - 44, 260, 62, 32, true);
            cancel.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnRight = confirm };
            confirm.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = cancel };
            cancel.onClick.AddListener(CloseConfirmation);
            confirm.onClick.AddListener(() => Purchase(basket));
            cancel.Select();
        }

        private void CloseConfirmation()
        {
            if (confirmation == null)
                return;
            confirmation.SetActive(false);
            UnityEngine.Object.Destroy(confirmation);
            confirmation = null;
            confirmationSheet = null;
        }

        internal void Refresh()
        {
            if (page == null)
                return;

            var cost = quantities.Sum(item => (long)item.Key.SalePrice * item.Value);
            balance.text = user.Coins.ToString("N0");
            total.text = cost.ToString("N0");
            autoShopping.interactable = !user.AutoShoppingUnlocked;
            autoShoppingLabel.text = user.AutoShoppingUnlocked ? "自动补货已开启" :
                $"解锁自动补货 · {UserDataModel.AutoShoppingPrice} 金币";
            buy.interactable = quantities.Count > 0 && cost <= user.Coins;
            if (cost > user.Coins)
                status.text = InsufficientFunds;
            else if (status.text == InsufficientFunds)
                status.text = "";
            var emergencyDish = user.EmergencySupplyDish();
            buy.gameObject.SetActive(emergencyDish == null);
            emergencySupplies.gameObject.SetActive(emergencyDish != null);
            if (emergencyDish != null)
                status.text = $"金币不足以补齐一道菜，可领取一份{emergencyDish.label}的缺料";
            foreach (var row in rows)
            {
                var stock = user.Stock(row.Ingredient);
                quantities.TryGetValue(row.Ingredient, out var quantity);
                row.Stock.text = $"剩余 {stock}";
                row.Stock.color = stock > 0 ? RestaurantUi.Jade : RestaurantUi.Coral;
                row.Slider.SetValueWithoutNotify(quantity);
                if (!row.Quantity.isFocused)
                    row.Quantity.SetTextWithoutNotify(quantity.ToString());
            }
        }

        private void ClaimEmergencySupplies()
        {
            if (!user.TryClaimEmergencySupplies(out var dish))
                return;

            quantities.Clear();
            status.text = user.IsListed(dish) ? $"已补齐{dish.label}的缺料" : $"已补齐{dish.label}的缺料，请到菜单上架";
            Refresh();
        }

        private static RectTransform Panel(Transform parent, string name, float x, float y, float width, float height)
        {
            return RestaurantUi.Plate(parent, name, new Vector2(x, y), new Vector2(width, height),
                RestaurantUi.Raised).rectTransform;
        }

        private Button ButtonAt(Transform parent, string value, float x, float y, float width, float height, int fontSize,
            bool primary = false)
        {
            return RestaurantUi.Action(parent, font, value, new Vector2(x, y), new Vector2(width, height), primary, fontSize);
        }

        private Text Label(Transform parent, string name, string value, float x, float y, float width, float height, int size)
        {
            return RestaurantUi.Label(parent, name, font, value, new Vector2(x, y), new Vector2(width, height), size);
        }

        private sealed class ShopRow
        {
            internal Ingredient Ingredient;
            internal Text Stock;
            internal InputField Quantity;
            internal Slider Slider;
        }
    }
}
