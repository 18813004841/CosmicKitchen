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
        float FestivalHeight => service != null && service.day >= 2 ? 52 : 0;
        float BoardSize => 592 - FestivalHeight * .55f - 80 * CompactDay + Mathf.Min(76, ExtraDay * .3f);
        float DayPitch => (BoardSize - 44) / service.GridSize;
        float SkillsTop => height - 112 + 20 * CompactDay;
        float BoardTop => SkillsTop - 18 - BoardSize - .14f * ExtraDay;
        float OrderInset => 60 - Mathf.Min(28, ExtraDay * .1f);
        float OrderWidth => 720 - 2 * OrderInset;
        float TicketWidth => (OrderWidth - 26) / 3;
        float GuestCenter(int position) => 360 + (position - 1) * (TicketWidth + 13);
        float RecipeTop => 292 + FestivalHeight * .65f - 67 * CompactDay + .31f * ExtraDay;
        float RecipeHeight => BoardTop - RecipeTop - 18;
        float OrderHeader => 58 - 12 * CompactDay + Mathf.Min(14, ExtraDay * .06f);
        IList<DayGuest> VisibleGuests => service.ClosingGuests ?? (IList<DayGuest>)service.queue;
        float OrderRowHeight => (RecipeHeight - OrderHeader - 10) / VisibleGuests[0].orders.Length;
        float CellX(int cell) => 360 + (cell % service.GridSize + .5f - service.GridSize / 2f) * DayPitch;
        float CellY(int cell) => BoardTop + 22 + (cell / service.GridSize + .5f) * DayPitch;

        static readonly Color coffee = Hex(0x693615), caramel = Hex(0xc37830), butter = Hex(0xffefbb);
        static readonly Color deepSea = Hex(0x082e41), sea = Hex(0x135167);
        // Same cast order as guestFits. The portraits share the six-cell web atlas.
        static readonly string[] dayGuestNames = { "露玛", "阿焰", "金金", "波波", "顾姨" };
        static readonly Rect[] dayPortraits =
        {
            new Rect(22, 9, 490, 475), new Rect(997, 40, 523, 437),
            new Rect(540, 513, 440, 486), new Rect(530, 24, 433, 455),
            new Rect(33, 531, 477, 466)
        };

        // Reuse the lobby's slices so portraits follow the same art and import scale.
        static Rect StaffUV(Sprite portrait, Rect pixels)
        {
            var atlas = portrait.texture;
            return new Rect(pixels.x/atlas.width, pixels.y/atlas.height,
                pixels.width/atlas.width, pixels.height/atlas.height);
        }

        void DrawHelperPortrait(UnitSpec hero, float cx, float cy, float size)
        {
            var portrait = lobbyPortraits[hero.id];
            var r = portrait.rect;
            float side = Mathf.Min(r.width, r.height*.74f);
            float offset = hero.id=="Motuan" ? .14f : .015f;
            var face = new Rect(r.center.x-side/2, r.yMax-side-r.height*offset, side, side);
            ui.Portrait(portrait.texture, StaffUV(portrait,face), cx, cy, size);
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
            for (int i = 0; i < VisibleGuests.Count; i++) DrawGuestTicket(VisibleGuests[i], i);
            if (!service.Ended) { DrawFestival(); DrawDayPayments(); }
            DrawDayOrder();
            DrawIngredientGrid();
            DrawSkillStrip();
            if (service.Ended) DrawDayReport();
            else if (servicePaused)
            {
                float y = height / 2;
                Box(0, 0, 720, height, Tint(.01f,.05f,.12f,.73f));
                DayFrame(68, y - 257, 584, 474, deepSea, 38);
                Text(76, y - 236, 568, 51, "营业暂停", 34, Gold);
                Text(76, y - 183, 568, 40, "上下左右连食材，松手上菜", 24, Cream);
                Text(76, y - 142, 568, 40, "顾客超时离开，扣除订单金额的 20%", 22, butter);
                Text(76, y - 101, 568, 40, "第2天起 · 一笔双菜 +25%，三菜 +60%", 22, Mint);
                Text(76, y - 60, 568, 40, "蓄满狂热 · 收入翻倍，耐心暂停", 22, Cream);
                Text(76, y - 19, 568, 40, "第3天起 · 点顾客换桌，慢客等得久", 22, Mint);
                Text(76, y + 22, 568, 40, "厨房设备 · 购买饮料机后可随餐卖汽水", 22, Cream);
                Text(76, y + 63, 568, 40, "第5天起 · 富豪付三倍，等候时间短", 22, Mint);
                NightButton(y + 112, "继续营业", ServiceBack);
            }
        }

        void DrawDayHeader()
        {
            float y = 54 - CompactDay * 12;
            DayFrame(24, y - 28, 180, 56, deepSea, 28);
            Icon(Symbol.Sun, 54, y - 2, 74);
            int day = service.Ended ? game.daysClosed : ServiceDay;
            Text(85, y - 29, 114, 56, $"第 {day} 天", day < 100 ? 27 : 21, Cream);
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
            if (!servicePaused && !service.Ended) HitBox(631, y - 37, 74, 74, () =>
            {
                if (service != null) ServiceBack();
            });
        }

        void DrawFestival()
        {
            if (FestivalHeight == 0) return;
            float y = 94 - 12 * CompactDay;
            bool hot = service.fever > 0;
            Box(26, y, 668, 47, hot ? Hex(0xad3924) : deepSea, 20);
            Box(39, y + 34, 170, 6, sea, 3);
            Box(39, y + 34, hot ? 170 * (float)service.fever / service.FeverSeconds : 1.7f * service.energy, 6, hot ? Gold : Mint, 3);
            Text(30, y - 2, 188, 36, hot ? $"狂热 ×{(game.Gear(5)>=3?"2.5":"2")}  {Mathf.CeilToInt((float)service.fever)}s" : $"狂热 {service.energy}%", 22, Gold);
            string info = service.left > service.flashUntil ? service.flash : service.News;
            Text(218, y - 1, game.Gear(1)==0 ? 458 : 283, 45, info, 21, Cream);
            if (game.Gear(1)==0) return;
            bool idle = service.cups < service.Capacity && service.brewing <= 0;
            Box(506, y + 3, 184, 41, idle ? Gold : Mint, 17);
            string label = service.cups == service.Capacity ? $"待售 {service.cups}杯" : idle ? (service.ready ? "再制一杯" : "制作汽水") :
                (service.ready ? "存1杯 " : service.Automatic ? "自动 " : "制饮 ") + Mathf.CeilToInt((float)service.brewing) + "s";
            Text(506, y, 184, 45, label, 23, coffee);
            if (idle && !servicePaused) HitBox(504, y, 190, 48, () => { if (service.Brew()) Sound(1); });
        }

        void DrawDayPayments()
        {
            float y = 54 - CompactDay * 12 + FestivalHeight;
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
            float w = TicketWidth, cx = GuestCenter(position), x = cx - w / 2;
            float h = 66 - CompactDay * 7 + Mathf.Min(10, ExtraDay * .05f);
            float top = RecipeTop - h - 19 + 3 * CompactDay;
            var crop = dayPortraits[guest.face];
            float available = top - (91 + FestivalHeight - 14 * CompactDay);
            float size = Mathf.Min(available, 158);
            float portraitWidth = size * crop.width / crop.height;
            float portraitTop = top + 5 - size;
            float shake = Mathf.Clamp01((guest.warningAt - service.left) / .68f);
            float dx = Mathf.Sin(shake * 6 * Mathf.PI) * 12 * (1 - shake);
            Region("DayGuests", cx + dx - portraitWidth / 2, portraitTop, portraitWidth, size,
                crop.x / 1536, crop.y / 1024, crop.width / 1536, crop.height / 1024);

            // Keep the count off the face, including when a customer is nearly out of patience.
            float badgeX = x + w - 55, badgeY = portraitTop + 8;
            Box(badgeX, badgeY + 3, 58, 38, Hex(0x853f1d), 16);
            Box(badgeX, badgeY, 58, 37, coffee, 16);
            Box(badgeX + 2, badgeY + 2, 54, 33, active ? butter : Hex(0xfff9eb), 14);
            Text(badgeX, badgeY - 2, 58, 35, guest.orders.Length + "道", 22, coffee);
            if (active && questionTime > 0)
            {
                float by = badgeY + 22 - 4 * Mathf.Sin(questionTime * 9);
                DayCircle(x + 27, by, 26, coffee);
                DayCircle(x + 27, by - 1, 23, butter);
                Text(x, by - 29, 54, 52, "?", 39, coffee);
            }

            if (service.day >= 3 && !active && !servicePaused && !service.Ended)
                HitBox(x, portraitTop, w, top + h - portraitTop, () =>
                {
                    if (stroke.Count == 0 && service.Prioritize(guest)) { ResetRecipe(); Sound(1); }
                });
            Color fill = active ? Hex(0xffd461) : Hex(0xfff1d9);
            Box(x, top + 5, w, h, Hex(0x893e1d), 19);
            Box(x, top, w, h, coffee, 19);
            Box(x + 2, top + 2, w - 4, h - 5, active ? Hex(0xffad27) : Hex(0xf7cf9f), 17);
            Box(x + 3, top + 2, w - 6, h - 8, Color.white, 16);
            Box(x + 3, top + 5, w - 6, h - 11, fill, 15);
            Region("ButtonGlass", x + 3, top + 3, w - 6, h - 9, 0, 0, 1, 1);
            if (active)
            {
                ui.Box(cx, top + h - 14, 20, 20, coffee, 2, round, -45);
                ui.Box(cx, top + h - 14, 17, 17, fill, 2, round, -45);
            }
            float bar = top + h - 18 + 2 * CompactDay;
            float age = guest.sootheAt - service.left;
            float refill = age < 0 ? 1 : Mathf.Clamp01((age - SkillFlight) / .32f);
            float shown = guest.remaining * refill;
            float ratio = Mathf.Clamp01(shown / guest.patience);
            Color progress = ratio <= WarningRatio ? Hex(0xeb4943) : ratio < .48f ? Hex(0xfeb329) : Hex(0x4dc76c);
            Text(x + 16, top - 3, w - 96, bar - top - 7, guest.vip ? "富豪×3" : guest.regular ? "慢客" : dayGuestNames[guest.face], guest.vip ? 21 : 25, coffee, true);
            Text(x + w - 78, top - 3, 71, bar - top - 7, Mathf.CeilToInt(shown) + "s", 24,
                ratio <= WarningRatio ? Hex(0xb52c24) : Hex(0x88502d));
            Box(x + 24, bar - 8, w - 41, 15, coffee, 8);
            Box(x + 25, bar - 6.5f, w - 43, 12, Hex(0xf2c994), 6);
            Box(x + 25, bar - 6.5f, (w - 43) * ratio, 12, progress, 6);
            Box(x + 26, bar - 6, (w - 45) * ratio, 4, Tint(1,1,1,.37f), 2);
            DrawPatienceHeart(x + 24, bar, 8, Hex(0x993d37));
            DrawPatienceHeart(x + 24, bar, 6.5f, guest.soothed && refill > 0 ? Mint : Hex(0xff676b));
            DayCircle(x + 18, bar - 5, 2.2f, Cream);
        }

        void DrawPatienceHeart(float x, float y, float r, Color color)
        {
            float half = r * .7071f;
            ui.Box(x, y - half * 1.5f, 2 * r, 2 * r, color, 1, round, -45);
            DayCircle(x - half, y - half * .5f, r, color);
            DayCircle(x + half, y - half * .5f, r, color);
        }

        void DrawDayOrder()
        {
            float x = OrderInset, w = OrderWidth, right = x + w;
            float top = RecipeTop, h = RecipeHeight;
            float header = OrderHeader, cy = top + header / 2 + 3;
            var guest = VisibleGuests.Count == 0 ? null : VisibleGuests[0];
            Box(x, top + 8, w, h, Tint(.19f,.06f,.03f,.46f), 30);
            Box(x, top + 5, w, h, Hex(0x803617), 30);
            DayFrame(x, top, w, h, Hex(0xfff8e7), 30, true);
            if (guest == null)
            {
                Icon(Symbol.Dish, 222, top + h / 2, 75);
                Text(253, top, 271, h, service.Ended ? "今日已打烊" : "等待顾客入座…", 30, coffee);
                DrawOrderIndicator(null, x, cy);
                return;
            }

            Color band = Hex(0xffe4ae);
            Box(x + 6, top + 7, w - 12, header - 7, band, 22);
            Box(x + 6, cy, w - 12, top + header - cy, band);
            int done = 0;
            foreach (bool cooked in guest.done) if (cooked) done++;
            Text(x + 202, cy - 22, 65, 40, $"{done} / {guest.orders.Length}", 24, Hex(0x995733));
            if (service.shortcutReady && game.dishes[guest.orders[recipeSlot]].ingredients.Length > 2)
            {
                Badge(332, cy - 16, 85, 32, sea);
                Text(332, cy - 19, 85, 32, "任选两种", 19, Mint);
            }
            float button = Math.Min(38, header - 13), hintX = right - 233;
            Box(hintX, cy - button / 2 + 3, 94, button, caramel, 15);
            Box(hintX, cy - button / 2, 94, button, Gold, 15);
            Region("ButtonGlass", hintX, cy - button / 2, 94, button, 0, 0, 1, 1);
            Icon(Symbol.Star, hintX + 21, cy, 32);
            Text(hintX + 37, cy - 21, 50, 36, showRoute ? "收起" : "提示", 22, coffee);
            if (!servicePaused && !service.Ended) HitBox(hintX - 7, top, 108, header, () =>
            {
                if (FirstGuest == guest && stroke.Count == 0) { showRoute = !showRoute; if(showRoute) service.hintCount++; }
            });

            string price = service.Ended ? "打烊" : "+" + service.NextPrice;
            Icon(Symbol.Coin, right - 107, cy, 44);
            Text(right - 86, cy - 23, 69, 40, price, Math.Min(27, 106 / price.Length), Hex(0x984819));
            float row = OrderRowHeight;
            for (int i = 0; i < guest.orders.Length; i++)
                DrawOrderDish(guest, i, top + header + row * i, row);
            DrawOrderIndicator(guest, x, cy);
        }

        void DrawOrderDish(DayGuest guest, int slot, float y, float h)
        {
            var dish = game.dishes[guest.orders[slot]];
            bool served = guest.done[slot], selected = slot == recipeSlot;
            float checkX = 720 - OrderInset - 43;
            float cy = y + h / 2;
            if (selected && (showRoute || guest.orders.Length > 1))
                Box(OrderInset + 15, y + 3, OrderWidth - 30, h - 5, showRoute ? Hex(0xffe498) : Hex(0xffefc8), 13);
            ui.Picture(orderDivider, new Rect(0, 0, 58, 1), OrderInset + 22, y, OrderWidth - 44, 1.5f);

            float size = Math.Min(69, h * .97f);
            if (served) ui.cardOpacity = .53f;
            Image(dish.icon, OrderInset + 54, cy - size / 2, size, size);
            Text(OrderInset + 95, y - 4, 168, h, dish.label, Math.Min(26, 168 / dish.label.Length), coffee, true);
            float step = Mathf.Clamp(h * .95f, 44, (checkX - 380) / 4.5f);
            float side = Math.Min(step - 5, h * .82f);
            for (int i = 0; i < dish.ingredients.Length; i++)
            {
                float x = 351 + step * i;
                DayCircle(x, cy, side * .51f, Hex(0xdeb787));
                DayCircle(x, cy + 1.5f, side * .5f, Hex(0xf6e1bb));
                Image(game.foods[dish.ingredients[i].index].icon, x, cy - side / 2, side, side);
            }
            ui.cardOpacity = 1;
            float r = Math.Min(18, h * .33f);
            if (served)
            {
                DayCircle(checkX, cy, r, Hex(0x279c68));
                DayLine(checkX - r * .55f, cy, checkX - r * .13f, cy + r * .43f, 4, Color.white);
                DayLine(checkX - r * .13f, cy + r * .43f, checkX + r * .55f, cy - r * .41f, 4, Color.white);
                return;
            }
            Image("OrderPending", checkX, cy - r, 2 * r, 2 * r);
            if (!servicePaused && !service.Ended) HitBox(OrderInset + 10, y, OrderWidth - 20, h, () =>
            {
                if (FirstGuest != guest || guest.done[slot] || stroke.Count != 0) return;
                recipeSlot = slot;
                showRoute = false;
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
            }
            float span = pitch * (service.GridSize - 1);
            for (int i = 0; i < service.GridSize; i++)
            {
                Box(CellX(i) - 2, CellY(0), 4, span, Tint(.62f,.88f,.8f,.4f));
                Box(CellX(0), CellY(i * service.GridSize) - 2, span, 4, Tint(.62f,.88f,.8f,.4f));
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
            for (int cell = 0; cell < service.cells.Length; cell++)
            {
                float cx = CellX(cell), cy = CellY(cell), r = pitch * .40f;
                int n = path.IndexOf(cell);
                if(n<0 && (cell==service.Wild || service.Lit(recipeSlot,cell,stroke)))
                    DayCircle(cx,cy,r+7,cell==service.Wild?Hex(0xfb84f4):Mint);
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
                if(cell==service.Wild || service.Bridge(cell))
                {
                    DayCircle(cx-r*.63f,cy-r*.66f,17,cell==service.Wild?Hex(0xaa38ae):sea);
                    Text(cx-r*.63f-17,cy-r*.66f-19,34,35,cell==service.Wild?"万":"连",21,Cream);
                }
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
            bool pinned = game.wishId>0;
            int cost = pinned ? game.GearCost(game.wishId-1) : game.DrawPrice;
            bool affordable = game.coins >= cost;
            DayFrame(21, y, 678, h, deepSea, 27);
            Icon(Symbol.Hat, 74, cy - 1, h + 8);
            Text(116, cy - 24, 164, 44, pinned ? Diner.GearNames[game.wishId-1] : "首位助手", pinned ? 23 : 28, Cream, true);
            Icon(Symbol.Coin, 283, cy - 12, 43);
            Text(307, cy - 34, 161, 40, $"{Math.Min(game.coins, cost)} / {cost}", 24, butter, true);
            Box(266, cy + 10, 181, 14, Ink, 7);
            float progress = Mathf.Clamp01((float)game.coins / cost);
            if (progress > 0) Box(268, cy + 12, 177 * progress, 10, affordable ? Mint : Gold, 5);
            Text(459, cy - 24, 217, 44, affordable ? (pinned?"打烊后可买":"打烊后可招募") : $"还差 {cost - game.coins} 金币", 24, affordable ? Mint : Gold);
        }

        const float SkillFlight = .82f, WarningRatio = .25f;
        const float RevealTime = .3f, BannerTime = 1.13f;

        void SkillBust(UnitSpec hero, float cx, float bottom, float size)
        {
            var portrait = lobbyPortraits[hero.id];
            var r = portrait.rect;
            float h = size * 1.1f, w = h * r.width / r.height;
            var uv = StaffUV(portrait,r);
            float opacity = ui.cardOpacity;
            ui.cardOpacity = opacity * .32f;
            ui.Picture(portrait.texture,uv,cx-w/2+size*.022f,bottom-h+3,w,h,true);
            ui.cardOpacity = opacity;
            ui.Picture(portrait.texture,uv,cx-w/2,bottom-h,w,h);
        }

        Color SkillColor(DaySkillKind kind)
        {
            switch (kind)
            {
                case DaySkillKind.Soothe: return Hex(0xff90b8);
                case DaySkillKind.Welcome: return Hex(0xffb577);
                case DaySkillKind.Shortcut: return Hex(0xc6a3ff);
                case DaySkillKind.Attract: return Hex(0x7edfff);
                case DaySkillKind.Tea: return Mint;
                default: return Gold;
            }
        }

        void DrawSkillBanner(int i, float age, float y)
        {
            var hero = dayTeam[i].spec;
            var skill = servingSkills[i];
            Color trim = SkillColor(skill.kind);
            float enter = Mathf.Clamp01(age / .21f), exit = Mathf.Clamp01((age - .9f) / .23f);
            // Only the title changes. The order count, price and hint button stay in place.
            float x = OrderInset + 5 - (OrderInset+210) * ((1-enter)*(1-enter) + exit*exit);
            float h = OrderHeader - 6;
            Box(x,y-h/2,193,h,trim,20);
            Box(x+3,y-h/2+3,187,h-6,nightInk,17);
            SkillBust(hero,x+33,y+h/2-2,(h+12)/1.1f);
            Text(x+63,y-19,54,34,hero.name,21,Cream);
            Text(x+116,y-22,70,40,skill.name,28,trim);
        }

        void SkillTrail(float y, float tx, float ty, float age, DaySkillKind kind)
        {
            if (age < RevealTime || age > BannerTime) return;
            Color trim = SkillColor(kind);
            float t = Mathf.Clamp01((age-RevealTime)/(SkillFlight-RevealTime));
            float fade = 1 - Mathf.Clamp01((age-SkillFlight)/(BannerTime-SkillFlight));
            float radius = 41 + 16*(1-fade);
            for (int n=0; n<6; n++)
            {
                float angle = n*Mathf.PI/3 + t*2;
                Glint(tx+Mathf.Cos(angle)*radius,ty+Mathf.Sin(angle)*radius-11,23*fade);
            }
            if (age > SkillFlight) return;
            float sourceX = OrderInset + 38;
            bool dish = kind==DaySkillKind.Assist || kind==DaySkillKind.Shortcut;
            for (int n=16; n>=0; n--)
            {
                float p = t - n*.022f;
                if (p < 0) continue;
                float q = 1-p;
                float controlX = dish ? -10 : (sourceX+tx)*.5f;
                float controlY = dish ? (y+ty)*.5f : ty-32;
                float a = q*q*sourceX + 2*q*p*controlX + p*p*tx;
                float b = q*q*y + 2*q*p*controlY + p*p*ty;
                float scale = .5f+.35f*p;
                DayCircle(a,b,(16-.84f*n)*scale,trim);
                DayCircle(a,b,(8-.43f*n)*scale,Cream);
                if (n%4==0) Glint(a+scale*(n%8==0?22:-22),b-9,(25-n)*scale);
                if (n!=0) continue;
                Image(RecruitArt+"Halo",a,b-60*scale,120*scale,120*scale);
                DayCircle(a,b,29*scale,trim);
                DayCircle(a,b,24*scale,Cream);
                if (kind==DaySkillKind.Soothe || kind==DaySkillKind.Tea) DrawPatienceHeart(a,b,11*scale,kind==DaySkillKind.Tea?Hex(0x009679):Pink);
                else Icon(kind==DaySkillKind.Attract?Symbol.Rocket:kind==DaySkillKind.Welcome?Symbol.Sun:Symbol.Star,a,b,46*scale);
            }
        }

        void DrawOrderIndicator(DayGuest owner, float x, float y)
        {
            int lead = -1, priority = 0;
            float elapsed = 0;
            void Offer(int index, float age, int rank)
            {
                if (age<0 || age>BannerTime || rank<=priority) return;
                lead=index;
                priority=rank;
                elapsed=age;
            }
            for (int i=0; !service.Ended && i<servingSkills.Length; i++)
            {
                if (dayTeam[i]==null) continue;
                var skill=servingSkills[i];
                switch (skill.kind)
                {
                    case DaySkillKind.Assist:
                        if (service.flyingTo==FirstGuest?.id) Offer(i,SkillFlight-service.assistLeft,5);
                        break;
                    case DaySkillKind.Shortcut: Offer(i,service.shortcutAt-service.left,4); break;
                    case DaySkillKind.Attract: Offer(i,service.firstArrival-service.left-1.18f,1); break;
                    default:
                        foreach (var guest in service.queue)
                        {
                            if (skill.kind==DaySkillKind.Soothe) Offer(i,guest.sootheAt-service.left,6);
                            if (skill.kind==DaySkillKind.Welcome) Offer(i,guest.arrivedAt-service.left,2);
                            if (skill.kind==DaySkillKind.Tea) Offer(i,guest.teaAt-service.left,3);
                        }
                        break;
                }
            }
            if (lead<0)
            {
                if (owner==null) return;
                Image("OrderPaw", x + 39, y - 16, 32, 31);
                Text(x + 62, y - 25, 140, 42, dayGuestNames[owner.face] + "的订单", 27, coffee, true);
                return;
            }
            var active = servingSkills[lead];
            DrawSkillBanner(lead,elapsed,y);
            if (active.kind==DaySkillKind.Assist || active.kind==DaySkillKind.Shortcut)
            {
                bool auto=active.kind==DaySkillKind.Assist;
                int slot=auto?service.flyingSlot:service.shortcutSlot;
                bool paid=!auto && FirstGuest?.id!=service.shortcutGuest;
                float ty=paid?RecipeTop+RecipeHeight/2:RecipeTop+OrderHeader+OrderRowHeight*(slot+.5f);
                float tx=paid?360:OrderInset+54;
                if (paid)
                {
                    DayCircle(tx,ty,45,deepSea);
                    Image(game.dishes[service.shortcutDish].icon,tx,ty-37,74,74);
                }
                SkillTrail(y,tx,ty,elapsed,active.kind);
                return;
            }
            if (active.kind==DaySkillKind.Attract)
            {
                float cx=GuestCenter(1);
                if (service.queue.Count<2)
                {
                    float top=Mathf.Max(100,RecipeTop-166);
                    Box(cx-87,top,174,52,deepSea,25);
                    Text(cx-87,top-3,174,52,"来客加速",26,Cream);
                }
                SkillTrail(y,cx,Mathf.Max(126,RecipeTop-140),elapsed,active.kind);
                return;
            }
            for (int j=0;j<service.queue.Count;j++)
            {
                var guest=service.queue[j];
                float age=(active.kind==DaySkillKind.Tea?guest.teaAt:active.kind==DaySkillKind.Welcome?guest.arrivedAt:guest.sootheAt)-service.left;
                float cx=GuestCenter(j), cy=RecipeTop-137+25*CompactDay;
                SkillTrail(y,cx,cy,age,active.kind);
                if (active.kind==DaySkillKind.Soothe && age>=SkillFlight && age<BannerTime)
                {
                    Box(cx-81,cy-21,162,42,deepSea,18);
                    Text(cx-81,cy-24,162,42,$"耐心 +{active.power}%",24,Mint);
                }
            }
        }

        float SkillStripHeight => 89 - CompactDay * 15;

        void DrawSkillStrip()
        {
            float y = SkillsTop, h = SkillStripHeight;
            int count = 0;
            foreach (var hero in dayTeam) if (hero != null) count++;
            if (count == 0)
            {
                if (game.roster.Count == 0 || game.wishId>0) DrawRecruitGoal(y, h);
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
                if (assist && service.flyingTo != 0) effect = "代炒中";
                else if (justUsed) effect = assist ? "已代炒一道" : "两格完成";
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
