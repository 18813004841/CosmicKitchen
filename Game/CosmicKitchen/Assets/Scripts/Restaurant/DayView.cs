using System;
using System.Collections.Generic;
using UnityEngine;

namespace CosmicKitchen
{
    public sealed partial class RestaurantMainScene
    {
        // The game, hit testing and screen captures share the same safe-area layout.
        float CompactDay => Mathf.Clamp01((1280 - height) / 240);
        float ExtraDay => Math.Max(0, height - 1280);
        float DayPitch => 156 - CompactDay * 26;
        float BoardSize => DayPitch * 4 + 44;
        float SkillsTop => height - 112 + 20 * CompactDay;
        float BoardTop => SkillsTop - 18 - BoardSize - .14f * ExtraDay;
        float RecipeTop => BoardTop - 120 + 23 * CompactDay - .18f * ExtraDay;
        float CellX(int cell) => 360 + (cell % 4 - 1.5f) * DayPitch;
        float CellY(int cell) => BoardTop + 22 + (cell / 4 + .5f) * DayPitch;

        static readonly Color coffee = Hex(0x693615), caramel = Hex(0xc37830), butter = Hex(0xffefbb);
        static readonly Color deepSea = Hex(0x082e41), sea = Hex(0x135167);
        static readonly Color[] guestColors =
        {
            Hex(0xffe58d), Hex(0xb4f3ff), Hex(0xffc5c2), Hex(0x9ef1d6), Hex(0xe7c6ff)
        };
        static readonly Rect[] headCrops =
        {
            new Rect(99,52,320,278), new Rect(98,28,316,280), new Rect(139,50,234,212),
            new Rect(125,54,270,240), new Rect(88,25,336,284)
        };

        void DrawHelperPortrait(UnitSpec hero, float cx, float cy, float size)
        {
            float center = .5f, span = .56f;
            switch (hero.id)
            {
                case "Bobo": center = .45f; span = .49f; break;
                case "Luma": center = .42f; break;
                case "Jinjin": center = .63f; span = .5f; break;
                case "AuntGu": center = .54f; break;
                case "Rongqiu": center = .38f; span = .65f; break;
                case "Taoyu": center = .4f; span = .5f; break;
            }
            float uvHeight = span * .7f;
            ui.Portrait(Texture(hero.card), new Rect(center - span / 2, .9f - uvHeight, span, uvHeight), cx, cy, size);
        }

        void DayFrame(float x, float y, float w, float h, Color fill, float radius, bool light = false)
        {
            Box(x, y + 6, w, h, Tint(.18f,.06f,.02f,.5f), radius);
            Box(x, y, w, h, coffee, radius);
            Box(x + 2, y + 2, w - 4, h - 5, light ? caramel : Gold, radius - 2);
            Box(x + 5, y + 4, w - 10, h - 10, light ? Color.white : sea, radius - 4);
            Box(x + 6, y + 7, w - 12, h - 15, fill, radius - 6);
            if (!light)
            {
                ui.cardOpacity = .32f;
                Region("ButtonGlass", x + 6, y + 6, w - 12, h - 15, 0, 0, 1, 1);
                ui.cardOpacity = 1;
            }
        }

        void DayCircle(float x, float y, float r, Color fill)
            => Box(x - r, y - r, 2 * r, 2 * r, fill, r);

        void DayLine(float x, float y, float x2, float y2, float thickness, Color color)
        {
            float dx = x2 - x, dy = y2 - y, length = Mathf.Sqrt(dx * dx + dy * dy);
            if (length < .1f) return;
            float r = thickness * .5f;
            // RestaurantPanel anchors rectangles at their top left.
            ui.Box(x + r * (dy - dx) / length, y - r * (dx + dy) / length, length + thickness,
                thickness, color, r, round, -Mathf.Atan2(dy, dx) * Mathf.Rad2Deg);
        }

        void DrawDayGame()
        {
            if (service == null) { DrawDayLobby(); return; }
            DrawDayHeader();
            for (int i = 0; i < service.queue.Count; i++) DrawGuestTicket(service.queue[i], i);
            DrawDayPayments();
            DrawCurrentRecipe();
            DrawIngredientGrid();
            DrawSkillStrip();
            if (servicePaused)
            {
                float y = height / 2;
                Box(0, 0, 720, height, Tint(.01f,.05f,.12f,.73f));
                DayFrame(98, y - 148, 524, 296, deepSea, 38);
                Text(98, y - 112, 524, 64, "营业暂停", 36, Cream);
                Text(98, y - 54, 524, 39, "上下左右连食材，松手上菜", 24, Mint);
                Text(98, y - 13, 524, 38, "顾客超时离开，扣除整单金额的 20%", 21, butter);
                NightButton(y + 35, "继续营业", ServiceBack);
            }
        }

        void DrawDayHeader()
        {
            float y = 54 - CompactDay * 12;
            DayFrame(24, y - 28, 180, 56, deepSea, 28);
            Icon(Symbol.Sun, 54, y - 2, 74);
            Text(85, y - 29, 114, 56, $"第 {ServiceDay} 天", ServiceDay < 100 ? 27 : 21, Cream);
            DayFrame(227, y - 36, 226, 72, deepSea, 36);
            Box(262, y - 27, 16, 12, Gold, 4);
            DayCircle(270, y + 1, 22, caramel);
            DayCircle(270, y, 21, Gold);
            DayCircle(270, y, 17, Cream);
            DayLine(270, y, 270, y - 12, 4, coffee);
            DayLine(270, y, 280, y + 4, 4, coffee);
            int seconds = Mathf.CeilToInt(service.left);
            Text(293, y - 34, 149, 62, $"{seconds / 60:00}:{seconds % 60:00}", 43, seconds <= 10 ? Pink : butter);
            DayFrame(480, y - 28, 144, 56, deepSea, 28);
            Icon(Symbol.Coin, 505, y - 1, 60);
            string total = game.coins.ToString();
            Text(529, y - 30, 87, 56, total, Math.Min(30, 132 / total.Length), butter);
            DayFrame(638, y - 30, 60, 60, deepSea, 30);
            Box(656, y - 14, 9, 26, Gold, 5);
            Box(671, y - 14, 9, 26, Gold, 5);
            if (!servicePaused) HitBox(631, y - 37, 74, 74, ServiceBack);
        }

        void DrawDayPayments()
        {
            float y = 54 - CompactDay * 12;
            if (departureTime > 0)
            {
                float x = paymentTime > 0 ? 296 : 464;
                float top = y + 38 + 14 * departureTime;
                Badge(x, top, 174, 42, Hex(0x972d32));
                if (departureFee > 0)
                {
                    Icon(Symbol.Coin, x + 25, top + 21, 39);
                    Text(x + 47, top, 118, 41, $"超时 -{departureFee}", 22, Cream);
                }
                else Text(x, top, 174, 41, "顾客超时离开", 21, Cream);
            }
            if (paymentTime > 0)
            {
                float top = y + 37 + paymentTime * 20;
                Badge(485, top, 130, 43, deepSea);
                Icon(Symbol.Coin, 510, top + 21, 38);
                Text(531, top, 77, 42, "+" + payment, 24, Gold);
            }
        }

        void DrawGuestTicket(DayGuest guest, int position)
        {
            bool active = position == 0;
            float x = active ? 19 : 270 + (position - 1) * 220;
            float w = active ? 239 : 209;
            float top = 201 - 52 * CompactDay + .44f * ExtraDay + (active ? 0 : 11);
            float h = 155 - 39 * CompactDay + Mathf.Min(21, .15f * ExtraDay) - (active ? 0 : 11);
            float cx = x + w / 2;
            float size = (active ? 141 : 130) - 39 * CompactDay + Math.Min(28, ExtraDay * .15f);
            float cy = top - size * .24f;
            DayCircle(cx, cy, size / 2 + 5, coffee);
            DayCircle(cx, cy, size / 2 + 3, active ? Gold : Cream);
            DayCircle(cx, cy, size / 2, guestColors[guest.face]);
            var crop = headCrops[guest.face];
            float scale = size / crop.width;
            Region(guestFits[guest.face].south, cx - size / 2, cy - size / 2, size, scale * crop.height,
                crop.x / 512, crop.y / 512, crop.width / 512, crop.height / 512);
            if (active)
            {
                Box(x - 3, top - 3, w + 6, h + 6, Hex(0xffac27), 34);
                DayCircle(cx, top + h, 15, caramel);
            }
            DayFrame(x, top, w, h, active ? Hex(0xfff2cb) : Hex(0xfff6e0), 30, true);
            if (active)
            {
                Badge(cx - 66, top - 14, 132, 34, Gold);
                Box(cx - 64, top - 12, 128, 30, Hex(0xe35321), 15);
                Text(cx - 62, top - 15, 124, 34, "服务中", 22, Color.white);
                if (questionTime > 0)
                {
                    float bx = cx + size * .47f, by = cy - size * .24f - 4 * Mathf.Sin(questionTime * 9);
                    DayCircle(bx - 20, by + 25, 8, coffee);
                    DayCircle(bx - 20, by + 24, 6, butter);
                    DayCircle(bx, by, 30, coffee);
                    DayCircle(bx, by - 1, 27, butter);
                    Text(bx - 29, by - 34, 58, 60, "?", 46, coffee);
                }
            }

            int count = guest.orders.Length;
            float spacing = Math.Min(99, (w - 22) / count);
            float plate = Math.Min(spacing - 4, h - (active ? 62 : 51));
            for (int i = 0; i < count; i++)
            {
                float px = cx + spacing * (i - (count - 1) * .5f);
                float py = top + (h - (active ? 21 : 31)) * .5f;
                if (active && i == recipeSlot && count > 1) DayCircle(px, py, plate * .54f, Hex(0xffdc81));
                Image(game.dishes[guest.orders[i]].icon, px, py - plate / 2, plate, plate);
                if (guest.done[i])
                {
                    DayCircle(px, py, plate / 2, Tint(.08f,.25f,.24f,.48f));
                    DayLine(px - 12, py, px - 4, py + 9, 6, Cream);
                    DayLine(px - 4, py + 9, px + 13, py - 10, 6, Cream);
                }
                else if (active && !servicePaused)
                {
                    int slot = i;
                    HitBox(px - spacing / 2, top + 10, spacing, h - 45, () =>
                    {
                        if (FirstGuest == guest && stroke.Count == 0) { recipeSlot = slot; showRoute = false; }
                    });
                }
            }
            float bar = top + h - 29, ratio = guest.remaining / guest.patience;
            Color progress = ratio < .23f ? Hex(0xeb4943) : ratio < .48f ? Hex(0xfeb329) : Hex(0x65c647);
            Box(x + 22, bar - 9, w - 88, 18, coffee, 9);
            Box(x + 23, bar - 7, (w - 90) * ratio, 14, progress, 7);
            Box(x + 24, bar - 6, (w - 92) * ratio, 5, Tint(1,1,1,.37f), 3);
            DrawPatienceHeart(x + 28, bar, 10.5f, Hex(0x9b3836));
            DrawPatienceHeart(x + 28, bar, 8.1f, guest.soothed ? Mint : Hex(0xfb5b55));
            DayCircle(x + 20, bar - 6, 2.5f, Cream);
            Text(x + w - 65, bar - 19, 55, 36, Mathf.CeilToInt(guest.remaining) + "s", 22, coffee);
        }

        void DrawPatienceHeart(float x, float y, float r, Color color)
        {
            float half = r * .7071f;
            ui.Box(x, y - half * 1.5f, 2 * r, 2 * r, color, 1, round, -45);
            DayCircle(x - half, y - half * .5f, r, color);
            DayCircle(x + half, y - half * .5f, r, color);
        }

        void DrawCurrentRecipe()
        {
            float top = RecipeTop, h = 102 - 18 * CompactDay, cy = top + h / 2;
            DayFrame(20, top, 680, h, Hex(0xffefcf), 30, true);
            var guest = FirstGuest;
            if (guest == null)
            {
                Icon(Symbol.Dish, 155, cy, 72);
                Text(206, top, 370, h, "等待顾客入座…", 30, coffee);
                return;
            }
            var dish = game.dishes[guest.orders[recipeSlot]];
            Image(dish.icon, 75, cy - h * .385f, h * .77f, h * .77f);
            Text(123, cy - 39, 143, 44, dish.label, Math.Min(29, 140 / dish.label.Length), coffee, true);
            int done = 0;
            foreach (bool cooked in guest.done) if (cooked) done++;
            Text(124, cy + 2, 62, 34, $"{done} / {guest.orders.Length}", 21, coffee, true);
            Icon(Symbol.Coin, 198, cy + 20, 32);
            string price = service.NextPrice.ToString();
            Text(217, cy + 2, 48, 34, price, price.Length > 3 ? 18 : 21, coffee, true);
            Box(268, top + 16, 2, h - 32, Hex(0xe6b777), 1);
            int count = dish.ingredients.Length;
            bool shortcut = service.shortcutReady && count > 2;
            float start = 276;
            if (shortcut)
            {
                float w = count > 3 ? 60 : 98;
                Badge(281, cy - 31, w, 62, sea);
                Text(281, cy - 31, w, 60, count > 3 ? "任选\n两种" : "任选两种", 21, Mint);
                start = 285 + w;
            }
            float step = Math.Min(115, (599 - start) / count);
            float side = Math.Min(h * .67f, step * (shortcut ? .81f : .65f));
            for (int i = 0; i < count; i++)
            {
                float cx = (start + 599) / 2 + step * (i - (count - 1) * .5f);
                DayCircle(cx, cy, side * .56f, Hex(0xe9ba82));
                DayCircle(cx, cy + 2, side * .54f, Hex(0xffdfa5));
                Image(game.foods[dish.ingredients[i].index].icon, cx, cy - side * .43f, side * .86f, side * .86f);
                if (!shortcut && i > 0)
                    Text(cx - step / 2 - 15, top - 2, 30, h, "+", Math.Min(28, (int)(step * .28f)), caramel);
            }
            float b = h - 22;
            Box(605, top + 14, 81, b, caramel, 19);
            Box(605, top + 10, 81, b, Gold, 19);
            Region("ButtonGlass", 605, top + 10, 81, b, 0, 0, 1, 1);
            Icon(Symbol.Star, 646, cy - 13, b * .55f);
            Text(605, cy + 2, 81, 29, showRoute ? "收起" : "提示", 21, coffee);
            if (!servicePaused) HitBox(598, top, 96, h, () =>
            {
                if (FirstGuest == guest && stroke.Count == 0) showRoute = !showRoute;
            });
        }

        void DrawIngredientGrid()
        {
            float w = BoardSize, x = 360 - w / 2, y = BoardTop, pitch = DayPitch;
            Box(x, y + 9, w, w, Tint(.18f,.06f,.02f,.58f), 48);
            Box(x - 2, y - 2, w + 4, w + 4, caramel, 49);
            Box(x, y, w, w, butter, 48);
            Box(x + 3, y + 3, w - 6, w - 6, Hex(0x65d1c3), 45);
            Box(x + 6, y + 9, w - 12, w - 14, Hex(0x117875), 42);
            Box(x + 14, y + 14, w - 28, w - 28, Hex(0xecbb66), 34);
            Box(x + 17, y + 17, w - 34, w - 34, Hex(0x063d47), 31);
            for (int i = 0; i < 4; i++)
            {
                float a = i % 2 == 0 ? x + 23 : x + w - 23;
                float b = i < 2 ? y + 23 : y + w - 23;
                DayCircle(a, b, 8, coffee);
                DayCircle(a, b - 1, 6, Gold);
                DayCircle(a - 2, b - 3, 3, Cream);
                Box(CellX(i) - 2, CellY(0), 4, pitch * 3, Tint(.62f,.88f,.8f,.4f));
                Box(CellX(0), CellY(i * 4) - 2, pitch * 3, 4, Tint(.62f,.88f,.8f,.4f));
            }
            IList<int> path = stroke;
            if (showRoute && stroke.Count == 0) path = service.Hint(recipeSlot) ?? Array.Empty<int>();
            for (int i = 1; i < path.Count; i++)
                DrawConnection(CellX(path[i - 1]), CellY(path[i - 1]), CellX(path[i]), CellY(path[i]));
            if (stroke.Count > 0)
            {
                int last = stroke[stroke.Count - 1];
                var tip = Vector2.ClampMagnitude(new Vector2(pointerX - CellX(last), pointerY - CellY(last)), pitch * .61f);
                DrawConnection(CellX(last), CellY(last), CellX(last) + tip.x, CellY(last) + tip.y);
            }
            for (int cell = 0; cell < 16; cell++)
            {
                float cx = CellX(cell), cy = CellY(cell), r = pitch * .40f;
                int n = path.IndexOf(cell);
                if (n >= 0)
                {
                    DayCircle(cx, cy, r + 12, Tint(1,.78f,.08f,.20f));
                    DayCircle(cx, cy, r + 7, Hex(0xffbd10));
                    DayCircle(cx, cy, r + 2, butter);
                }
                else
                {
                    DayCircle(cx, cy + 6, r + 1, Tint(.02f,.08f,.13f,.65f));
                    DayCircle(cx, cy + 3, r, caramel);
                }
                Image("CabinPlate", cx, cy - r, 2 * r, 2 * r);
                float side = r * (n < 0 ? 1.38f : 1.48f);
                Image(game.foods[service.cells[cell]].icon, cx, cy - side / 2, side, side);
                if (n < 0) continue;
                float nx = cx + r * .76f, ny = cy - r * .76f;
                DayCircle(nx, ny, 21, coffee);
                DayCircle(nx, ny, 19, Cream);
                DayCircle(nx, ny, 16, Gold);
                Text(nx - 21, ny - 22, 42, 40, (n + 1).ToString(), 24, coffee);
                Glint(cx - r * .85f, cy - r * .82f, 33);
            }
        }

        void DrawConnection(float x, float y, float xx, float yy)
        {
            DayLine(x, y, xx, yy, 31, Tint(1,.75f,.06f,.2f));
            DayLine(x, y, xx, yy, 22, Hex(0xffad15));
            DayLine(x, y, xx, yy, 12, Gold);
            DayLine(x, y, xx, yy, 5, butter);
        }

        void DrawRecruitGoal(float y, float h)
        {
            float cy = y + h / 2;
            int cost = game.DrawPrice;
            bool affordable = game.coins >= cost;
            DayFrame(21, y, 678, h, deepSea, 27);
            Icon(Symbol.Hat, 74, cy - 1, h + 8);
            Text(116, cy - 24, 164, 44, "首位助手", 28, Cream, true);
            Icon(Symbol.Coin, 283, cy - 12, 43);
            Text(307, cy - 34, 161, 40, $"{Math.Min(game.coins, cost)} / {cost}", 24, butter, true);
            Box(266, cy + 10, 181, 14, Ink, 7);
            float progress = Mathf.Clamp01((float)game.coins / cost);
            if (progress > 0) Box(268, cy + 12, 177 * progress, 10, affordable ? Mint : Gold, 5);
            Text(459, cy - 24, 217, 44, affordable ? "打烊后可招募" : $"还差 {cost - game.coins} 金币", 24, affordable ? Mint : Gold);
        }

        void DrawSkillStrip()
        {
            float y = SkillsTop, h = 89 - CompactDay * 15;
            int count = 0;
            foreach (var hero in dayTeam) if (hero != null) count++;
            if (count == 0)
            {
                if (game.roster.Count == 0) DrawRecruitGoal(y, h);
                return;
            }
            int visible = 0;
            for (int i = 0; i < dayTeam.Length; i++)
            {
                if (dayTeam[i] == null) continue;
                float x = 252 + 231 * (visible++ - (count - 1) * .5f);
                var skill = servingSkills[i];
                bool shortcut = skill.kind == DaySkillKind.Shortcut;
                bool assist = skill.kind == DaySkillKind.Assist;
                float remaining = shortcut ? service.shortcutLeft : assist ? service.assistLeft : 0;
                bool justUsed = skill.timed && remaining > skill.power - 1.25f;
                bool ready = shortcut && service.shortcutReady;
                DayFrame(x, y, 216, h, justUsed ? Gold : ready ? Mint : deepSea, 27);
                float size = h - 6;
                DayCircle(x + 46, y + h / 2, size * .54f, Gold);
                DrawHelperPortrait(dayTeam[i].spec, x + 46, y + h / 2, size);
                string effect = skill.summary;
                if (justUsed) effect = assist ? "已代炒一道" : "两格完成";
                else if (remaining > 0) effect = assist ? $"{Mathf.CeilToInt(remaining)}秒后代炒" : $"冷却 {Mathf.CeilToInt(remaining)} 秒";
                else if (shortcut) effect = "两格成菜";
                else if (assist) effect = stroke.Count > 0 ? "松手后代炒" : "自动代炒";
                else if (skill.kind == DaySkillKind.Streak && service.streak > 0)
                    effect = $"本单 +{service.streak * skill.power}金";
                Text(x + 89, y + h / 2 - 34, 117, 37, skill.name, 27, ready || justUsed ? coffee : Cream);
                Text(x + 88, y + h / 2, 119, 32, effect, 19, ready || justUsed ? coffee : Mint);
            }
        }
    }
}
