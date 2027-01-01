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
        float BoardSize => Mathf.Min(650, CounterTop-BoardTopReserve);
        float DayPitch => (BoardSize - 44) / service.GridSize;
        float RowPitch => DayPitch;
        float SkillsTop => height - 112 + 20 * CompactDay;
        float BoardTop => CounterTop - 16 - BoardSize - Mathf.Max(0, ExtraDay-180)*.34f;
        float OrderInset => 32;
        float OrderWidth => 720 - 2 * OrderInset;
        float TicketWidth => (OrderWidth - 26) / 3;
        float GuestCenter(int position) => 360 + (position - 1) * (TicketWidth + 13);
        // The grid stays anchored when the order expands upward.
        float BoardTopReserve => 503 - 81 * CompactDay + .31f * ExtraDay;
        float PatienceTop => 207 - 38 * CompactDay + .31f * ExtraDay - Mathf.Min(10, ExtraDay * .05f);
        float RecipeTop => PatienceTop + 30;
        float RecipeHeight => BoardTop - RecipeTop - 18;
        float OrderHeader => 58 - 12 * CompactDay + Mathf.Min(14, ExtraDay * .06f);
        IList<DayGuest> VisibleGuests => service.ClosingGuests ?? (IList<DayGuest>)service.queue;
        float OrderRowHeight => (RecipeHeight - OrderHeader - 10) / VisibleGuests[0].orders.Length;
        float CellX(int cell) => 360 + (cell % service.GridSize + .5f - service.GridSize / 2f) * DayPitch;
        float CellY(int cell) => BoardTop + 22 + (cell / service.GridSize + .5f) * RowPitch;

        static readonly Color coffee = Hex(0x693615), caramel = Hex(0xc37830), butter = Hex(0xffefbb);
        static readonly Color deepSea = Hex(0x082e41), sea = Hex(0x135167);
        // Match dayGuestNames to the shared 3 x 2 atlas. The last cell is the calendar sun.
        static readonly string[] dayGuestNames = { "音桃", "暮暮", "咔哒", "星芙", "绯萝" };
        static readonly Rect[] dayPortraits =
        {
            new Rect(0, 0, 512, 512), new Rect(1024, 0, 512, 512),
            new Rect(512, 512, 512, 512), new Rect(512, 0, 512, 512),
            new Rect(0, 512, 512, 512)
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
            if (SpringFestival)
            {
                // The festive atlases leave room beside narrow figures. Include collars and headdresses.
                side = r.height*.85f;
                offset = hero.id=="Jinjin" || hero.id=="Motuan" ? .075f : 0;
            }
            var face = new Rect(r.center.x-side/2, r.yMax-side-r.height*offset, side, side);
            ui.Portrait(portrait.texture, StaffUV(portrait,face), cx, cy, size);
        }

        void DayFrame(float x, float y, float w, float h, Color fill, float radius, bool light = false, float recharge = 0)
        {
            Box(x, y + 6, w, h, Tint(.18f,.06f,.02f,.5f), radius);
            Box(x, y, w, h, coffee, radius);
            Box(x + 2, y + 2, w - 4, h - 5, light ? caramel : Gold, radius - 2);
            Box(x + 5, y + 4, w - 10, h - 10, light ? Color.white : sea, radius - 4);
            Box(x + 6, y + 7, w - 12, h - 15, fill, radius - 6);
            if(recharge>0) ui.FillSkill(x+6,y+7,w-12,h-15,recharge,Hex(0x087963));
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

        string SlicePrompt => service.AutoSlice ? "自动切条" : service.TapSlice ? "点击土豆切条" : "按住土豆切条";

        const float DishTravel = .42f;
        readonly List<(DayGuest guest, int slot, Vector2 origin, float start)> dishFlights =
            new List<(DayGuest, int, Vector2, float)>(3);

        void LaunchDishes(DayGuest guest, int mask, bool automatic)
        {
            int cell = automatic || stroke.Count == 0 ? service.cells.Length / 2 : stroke[stroke.Count - 1];
            var origin = new Vector2(CellX(cell), CellY(cell));
            float start = cashClock;
            for (int slot = 0; slot < guest.orders.Length; slot++)
            {
                if ((mask & (1 << slot)) == 0) continue;
                dishFlights.Add((guest, slot, origin, start));
                start += .095f;
            }
        }

        void DrawDishFlights()
        {
            foreach (var flight in dishFlights)
            {
                float age = cashClock - flight.start;
                if (age < 0 || flight.guest != FirstGuest) continue;
                var target = new Vector2(OrderInset + 54, RecipeTop + OrderHeader + OrderRowHeight * (flight.slot + .5f));
                float t = Mathf.Clamp01(age / DishTravel);
                Vector2 Point(float u)
                {
                    float arc = 4 * u * (1 - u);
                    return Vector2.Lerp(flight.origin, target, u) + new Vector2(86, -62) * arc;
                }
                if (t < 1)
                {
                    for (int i = 5; i > 0; i--)
                    {
                        var trail = Point(Mathf.Max(0, t - i * .043f));
                        DayCircle(trail.x, trail.y, 18 - i * 3, Tint(1, .78f, .21f, .8f - i * .12f));
                    }
                    var p = Point(t);
                    float size = Mathf.Lerp(80, Mathf.Min(72, OrderRowHeight * .96f), t) + 20 * Mathf.Sin(t * Mathf.PI);
                    DayCircle(p.x, p.y, size * .52f, Gold);
                    DayCircle(p.x, p.y, size * .47f, butter);
                    Image(game.dishes[flight.guest.orders[flight.slot]].icon, p.x, p.y - size / 2, size, size);
                    Glint(p.x + size * .36f, p.y - size * .38f, 26);
                }
                else
                {
                    float fade = Mathf.Clamp01(1 - (age - DishTravel) / .16f);
                    for (int i = 0; i < 5; i++)
                    {
                        float a = i * Mathf.PI * .4f;
                        var p = target + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (48 - 22 * fade);
                        Glint(p.x, p.y, 28 * fade);
                    }
                }
            }
        }

        void DrawDayGame()
        {
            if (service == null) { DrawDayLobby(); return; }
            if (SpringFestival)
            {
                float skyHeight=RecipeTop+topInset+6;
                var skyArt=Texture("SpringSky");
                ui.Backdrop(skyArt,new Rect(0,-topInset,720,skyHeight),Color.white);
                ui.Lanterns(skyArt,-topInset,skyHeight,false);
                if (!servicePaused && !service.Ended && !Unlocking)
                    ui.Fireworks(-topInset,skyHeight,false);
            }
            DrawDayHeader();
            for (int i = 0; i < VisibleGuests.Count; i++) DrawGuestTicket(VisibleGuests[i], i);
            if (!service.Ended) DrawDayPayments();
            DrawDayOrder();
            DrawIngredientGrid();
            if (!service.Ended)
            {
                DrawCounter();
                DrawDishFlights();
            }
            if (Tutorial.Crew) DrawSkillStrip();
            if (service.NobleActive && !servicePaused) DrawNobleArrival();
            if (service.Ended) DrawDayReport();
            if (!servicePaused) DrawReceipts();
            else if (!service.Ended)
            {
                float y=DrawCrewClipboard("营业暂停",PauseHeight,CrewIcon.Check,pause:true);
                PaperTile(69,y+132,582,76,28);
                Text(79,y+140,166,55,"营业中",26,forest);
                Text(246,y+140,197,55,$"已接待 {service.served} 位",24,cocoa);
                CrewMark(CrewIcon.Coin,487,y+170,42);
                Text(507,y+140,132,55,service.earned.ToString("N0"),25,cocoa);
                AudioSwitch(69,y+226,"音效",effectsEnabled,ToggleEffects);
                AudioSwitch(367,y+226,"背景音乐",musicEnabled,ToggleMusic);
                y+=92;
                bool folk=SpringFestival && dayMusic && dayMusic.name==SpringDay;
                void Tip(int row,string title,string first,string second)
                {
                    float top=y+230+row*(folk?112:137);
                    float h=folk?102:122;
                    PaperTile(69,top,582,h,22);
                    if(row==0) Image(game.dishes[0].icon,132,top+h/2-42,84,84);
                    else if(row==2) CrewMark(CrewIcon.Coin,132,top+h/2,84);
                    else if (Tutorial.Fries) Equipment(23,91,top+h/2-42,83,84);
                    Text(194,top+(folk?0:6),442,39,title,26,forest,true);
                    Text(194,top+(folk?36:45),442,32,first,21,cocoa,true);
                    Text(194,top+(folk?65:78),442,32,second,21,cocoa,true);
                }
                Tip(0,"连线出餐","横竖连接食材，滑回上一格可撤销",Tutorial.Guided ? "完成后长按打包按钮" : "双份 +25%，三份 +50%，贵族 +100%");
                if (!Tutorial.Fries) Tip(1,"打包","做好餐点后，按住打包按钮","进度满后自动交给顾客");
                else Tip(1,"提前备餐",(service.AutoSlice?"自动切条，":service.TapSlice?"点击切条，":"按住切条，")+(service.AutoTray?"自动装盘":"点锅装盘")+"，"+(game.autoServe?"成品自动送餐":"点盘送餐"),
                    !Tutorial.Drinks ? "备好餐点后长按打包" : (service.AutoPour?"自动接饮料":service.TapPour?"点击接饮料":"长按接饮料")+(game.autoServe?"，自动递送":"，点按递送")+(service.AutoPack?"，自动打包":"，长按打包"));
                if (Tutorial.Guided) Tip(2,"收取金币","打包后横向滑动收取金币","收齐最后一单的金币后结算");
                else if (Tutorial.ShowHand) Tip(2,"记得收款","滑过钱币收款，点击小偷赶走它","超时按原价赔偿，打烊后散钱不计入");
                else Tip(2,"小心小偷","点击小偷就能赶走它","顾客超时离开，按整单菜品原价赔偿");
                if (folk)
                {
                    Text(60,y+561,600,24,"Folk_Chinese (loop) / PeriTune / CC BY 4.0",18,cocoa);
                    Text(60,y+585,600,24,"https://peritune.com/blog/2018/01/14/folk_chinese/",17,cocoa);
                    Text(60,y+609,600,24,"https://creativecommons.org/licenses/by/4.0/",17,cocoa);
                }
                Text(61,y+640,598,50,Tutorial.Guided?"本次营业不限时":
                    "贵族光临时优先服务，其他顾客暂停消耗耐心",21,forest);
                CrewButton(67,y+701,275,78,"回到餐厅",ReturnToDiner,false,29);
                CrewButton(357,y+701,296,78,"继续营业",ServiceBack,true,32);
                if (!string.IsNullOrEmpty(buildLabel)) Text(58,y+839,604,32,buildLabel,20,cocoa);
                Text(58,y+791,604,48,"提前离开保留已收金币，本次营业不计入进度",21,cocoa);
            }
        }

        const float PauseHeight=988;

        void AudioSwitch(float x,float y,string label,bool on,Action toggle)
        {
            HitBox(x,y,284,76,toggle);
            if(Holding(x,y,284,76))y+=3;
            PaperTile(x,y,284,76,24);
            Text(x+18,y,130,76,label,26,forest,true);
            float track=x+157;
            Box(track,y+12,110,52,on?Hex(0x397339):Hex(0x856348),26);
            Text(track+(on?5:49),y,56,76,on?"开":"关",23,paperWhite);
            Box(track+(on?63:5),y+17,42,42,paperWhite,21);
        }

        float DayHeaderY => headerCenter > 0 ? headerCenter : 54 - CompactDay * 12;
        float WalletX => InfoLeft + 211 * infoScale;

        void DrawDayHeader()
        {
            const float pause = 46;
            float y = DayHeaderY;
            var headerColor = SpringFestival ? Hex(0x972435) : deepSea;
            DayFrame(pause - 30, y - 30, 60, 60, headerColor, 30);
            Box(pause - 12, y - 14, 9, 26, Gold, 5);
            Box(pause + 3, y - 14, 9, 26, Gold, 5);
            if (!Unlocking && !servicePaused && !service.Ended) HitBox(pause - 37, Mathf.Max(0, y - 37), 74, 74, () =>
            {
                if (service != null) ServiceBack();
            });

            int seconds = Mathf.CeilToInt(service.left);
            bool guided = service.Progression.Guided;
            string time = guided ? "不限时" : $"{seconds / 60:00}:{seconds % 60:00}";
            string total = game.coins.ToString();
            float s = infoScale;
            DayFrame(InfoLeft, y - 30, InfoWidth * s, 60, headerColor, 30);
            Icon(Symbol.Sun, InfoLeft + 42 * s, y - 1, 52 * s);
            Text(InfoLeft + 68 * s, y - 31, 108 * s, 58, time, (int)(32 * s),
                !guided && seconds <= 10 ? Pink : butter);
            Box(InfoLeft + 181 * s, y - 17, 2, 32, Gold, 1);
            Icon(Symbol.Coin, WalletX, y - 1, 48 * s);
            Text(InfoLeft + 235 * s, y - 31, 64 * s, 58, total,
                (int)(Math.Min(32, 100f / total.Length) * s), butter);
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

        void DrawNobleArrival()
        {
            float age=FirstGuest.arrivedAt-service.left;
            if(age>=1.85f || stroke.Count>0) return;
            float y=height*.5f-48+38*Mathf.Pow(1-Mathf.Clamp01(age/.2f),2);
            ui.cardOpacity=Mathf.Clamp01((1.85f-age)/.25f);
            Box(74,y+13,572,94,Hex(0x401c61),23);
            Box(77,y+9,566,92,Gold,22);
            Box(82,y+14,556,82,Hex(0x642888),19);
            Box(116,y-4,488,118,nightGold,46);
            Box(121,y+1,478,108,Hex(0x42185f),42);
            Box(126,y+6,468,70,Hex(0x782ba0),35);
            Image(DukePortrait,360,y-126,126,126);
            Text(134,y+19,452,60,"贵 族 光 临",44,Hex(0x351444));
            Text(134,y+15,452,60,"贵 族 光 临",44,nightGold);
            Text(135,y+72,450,32,"金币 ×2   ·   其他顾客耐心冻结",21,Cream);
            for(int i=0;i<6;i++)
                Glint(i%2==0?98+i*16:622-(i-1)*16,y+42+22*Mathf.Sin(age*6+i),22+7*Mathf.Sin(age*8+i));
            ui.cardOpacity=1;
        }

        void DrawGuestTicket(DayGuest guest, int position)
        {
            bool active = position == 0;
            float w = TicketWidth, cx = GuestCenter(position), x = cx - w / 2;
            float top = PatienceTop;
            var crop = dayPortraits[guest.face];
            float available = top - (91 - 14 * CompactDay);
            float size = Mathf.Min(available, 158);
            float portraitWidth = size * crop.width / crop.height;
            float portraitTop = top + 5 - size;
            float shake = Mathf.Clamp01((guest.warningAt - service.left) / .68f);
            float dx = Mathf.Sin(shake * 6 * Mathf.PI) * 12 * (1 - shake);
            ui.Grayscale=service.NobleActive && !guest.noble;
            if (guest.noble) Image(DukePortrait,cx+dx,portraitTop,size,size);
            else Region(GuestAtlas, cx + dx - portraitWidth / 2, portraitTop, portraitWidth, size,
                crop.x / 1536, crop.y / 1024, crop.width / 1536, crop.height / 1024);

            // Keep the count off the face, including when a customer is nearly out of patience.
            float badgeX = x + w - 55, badgeY = portraitTop + 8;
            Box(badgeX, badgeY + 3, 58, 38, Hex(0x853f1d), 16);
            Box(badgeX, badgeY, 58, 37, coffee, 16);
            Box(badgeX + 2, badgeY + 2, 54, 33, active ? butter : Hex(0xfff9eb), 14);
            Text(badgeX, badgeY - 2, 58, 35, guest.orders.Length + "道", 22, coffee);
            if (guest.noble) { Badge(x+2,badgeY,53,36,Hex(0x682584)); Text(x+2,badgeY,53,34,"×2",22,Gold); }
            else if (guest.drink)
            {
                float cup = SpringFestival ? badgeX+24 : badgeX-28;
                float cupY = SpringFestival ? Mathf.Min(badgeY+45,top-39) : badgeY;
                Box(cup + 13,cupY - 5,5,18,sea,2);
                Box(cup,cupY + 8,24,28,coffee,6);
                Box(cup + 3,cupY + 11,18,22,Hex(0xff9235),4);
                Box(cup - 2,cupY + 6,28,7,Mint,3);
            }
            if (active && questionTime > 0)
            {
                float by = badgeY + 22 - 4 * Mathf.Sin(questionTime * 9);
                DayCircle(x + 27, by, 26, coffee);
                DayCircle(x + 27, by - 1, 23, butter);
                Text(x, by - 29, 54, 52, "?", 39, coffee);
            }

            if (service.day >= 3 && !service.NobleActive && !service.AtCounter && !active && !servicePaused && !service.Ended)
                HitBox(x, portraitTop, w, top + 23 - portraitTop, () =>
                {
                    if (stroke.Count == 0 && service.Prioritize(guest)) { ResetRecipe(); PlayCue(Cue.Cook); }
                });
            float age = guest.sootheAt - service.left;
            float refill = age < 0 ? 1 : Mathf.Clamp01((age - SkillFlight) / .32f);
            float shown = guest.remaining * refill;
            float ratio = Mathf.Clamp01(shown / guest.patience);
            Color progress = service.NobleActive && !active ? Hex(0x54cdec) : ratio <= DayGuest.WarningRatio ? Hex(0xeb4943) : ratio < .48f ? Hex(0xfeb329) : Hex(0x4dc76c);
            float barWidth = w - 28;
            Box(x+14,top+2,barWidth,18,coffee,9);
            Box(x+14,top,barWidth,18,active ? Gold : coffee,9);
            Box(x+16,top+2,barWidth-4,14,Hex(0x74391b),7);
            Box(x+18,top+4,barWidth-8,10,Hex(0xf4d4a2),5);
            float filled = (barWidth-8)*ratio;
            if (filled > 0)
            {
                Box(x+18,top+4,filled,10,progress,5);
                Box(x+18,top+4,filled,3,Tint(1,1,1,.38f),2);
            }
            ui.Grayscale=false;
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
            var guest = service.left <= 0 || VisibleGuests.Count == 0 ? null : VisibleGuests[0];
            Box(x, top + 8, w, h, Tint(.19f,.06f,.03f,.46f), 30);
            Box(x, top + 5, w, h, Hex(0x803617), 30);
            DayFrame(x, top, w, h, Hex(0xfff8e7), 30, true);
            if (guest == null)
            {
                if (SpringFestival) Ornament(Fortune,181,top+h/2-43,125);
                else Icon(Symbol.Dish, 222, top + h / 2, 75);
                Text(253, top, 271, h, service.Ended ? "今日已打烊" : Tutorial.Guided && service.Collecting ? "收齐金币后结算" : "等待顾客入座…", 30, coffee);
                DrawOrderIndicator(null, x, cy);
                return;
            }

            Color band = Hex(0xffe4ae);
            Box(x + 6, top + 7, w - 12, header - 7, band, 22);
            Box(x + 6, cy, w - 12, top + header - cy, band);
            int done = 0;
            foreach (bool cooked in guest.done) if (cooked) done++;
            Text(x + 202, cy - 22, 65, 40, $"{done} / {guest.orders.Length}", 24, Hex(0x995733));
            if (!service.AtCounter && service.shortcutReady && game.dishes[guest.orders[recipeSlot]].ingredients.Length > 2)
            {
                Badge(332, cy - 16, 85, 32, sea);
                Text(332, cy - 19, 85, 32, "任选两种", 19, Mint);
            }
            else if (guest.QuantityPercent > 0 && !service.AtCounter)
            {
                Badge(316, cy - 16, 82, 32, sea);
                Text(316, cy - 19, 82, 34, "+" + guest.QuantityPercent + "%", 21, Mint);
            }
            if(service.AtCounter)
            {
                Text(right-263,cy-22,138,41,guest.fries && !guest.gotFries ?
                    (service.Fries>0 ? (game.autoServe?"自动送餐":"点盘送薯条") : service.FryTime<0 ? SlicePrompt :
                    !service.FryReady ? "油炸中" : service.AutoTray?"自动装盘":"点锅取薯条") :
                    guest.drink && !service.DrinkServed ? service.Filled ? (game.autoServe?"自动送餐":"点击递饮料") : (service.Pouring || service.AutoPour)?"接饮料中":service.TapPour?"点击接饮料":"长按接饮料" : service.AutoPack?"自动打包":"长按打包",23,sea);
            }
            else if (Tutorial.GuestLimit != 1)
            {
                float button = Math.Min(38, header - 13), hintX = right - 233;
                Box(hintX, cy - button / 2 + 3, 94, button, caramel, 15);
                Box(hintX, cy - button / 2, 94, button, Gold, 15);
                Region("ButtonGlass", hintX, cy - button / 2, 94, button, 0, 0, 1, 1);
                Icon(Symbol.Star, hintX + 21, cy, 32);
                Text(hintX + 37, cy - 21, 50, 36, showRoute ? "收起" : "提示", 22, coffee);
                if (!servicePaused && !service.Ended) HitBox(hintX - 7, top, 108, header, () =>
                {
                    if (FirstGuest == guest && stroke.Count == 0) showRoute = !showRoute;
                });

            }
            string price = service.Ended ? "打烊" : "+" + service.NextPrice;
            Icon(Symbol.Coin, right - 107, cy, 44);
            Text(right - 86, cy - 23, 69, 40, price, Math.Min(27, 106 / price.Length), Hex(0x984819));
            float row = OrderRowHeight;
            for (int i = 0; i < guest.orders.Length; i++)
                DrawOrderDish(guest, i, top + header + row * i, row);
            float extras = ExtrasWidth(guest);
            if (extras > 0)
            {
                float divider=right-extras-6;
                float center=top+(header+h)/2-15;
                float side=Mathf.Min(64,h-header-36);
                Box(divider,top+header+4,2,h-header-15,Hex(0xe8bd80));
                if (guest.fries)
                {
                    float fx=divider+41;
                    ui.cardOpacity = guest.gotFries ? ServedOrderOpacity : 1;
                    Equipment(23,fx-side/2,center-side/2,side,side);
                    ui.cardOpacity = 1;
                    if (guest.gotFries) DrawOrderCheck(fx,center+side/2+15,39,true);
                }
                if (guest.drink)
                {
                    float dx=right-43;
                    ui.cardOpacity = guest.gotDrink ? ServedOrderOpacity : 1;
                    Region("CitrusSoda",dx-side/2,center-side/2,side,side,
                        1718f/2016,892f/1008,100f/2016,100f/1008);
                    ui.cardOpacity = 1;
                    if (guest.gotDrink) DrawOrderCheck(dx,center+side/2+15,39,true);
                }
            }
            DrawOrderIndicator(guest, x, cy);
        }

        const float ServedOrderOpacity = .53f;

        void DrawOrderDish(DayGuest guest, int slot, float y, float h)
        {
            var dish = game.dishes[guest.orders[slot]];
            bool served = guest.done[slot], selected = slot == recipeSlot;
            float width=OrderWidth-ExtrasWidth(guest);
            float checkX = OrderInset + width - 33;
            float cy = y + h / 2;
            if (selected && (showRoute || guest.orders.Length > 1))
                Box(OrderInset + 15, y + 3, width - 30, h - 5, showRoute ? Hex(0xffe498) : Hex(0xffefc8), 13);
            ui.Picture(orderDivider, new Rect(0, 0, 58, 1), OrderInset + 22, y, width - 44, 1.5f);

            float size = Math.Min(72, h * .96f);
            if (served) ui.cardOpacity = ServedOrderOpacity;
            Image(dish.icon, OrderInset + 54, cy - size / 2, size, size);
            Text(OrderInset + 93, y - 4, 146, h, dish.label, Math.Min(31, 146 / dish.label.Length), coffee, true);
            float start = OrderInset + 100 + Mathf.Clamp(dish.label.Length * 31, 112, 146);
            float step = Mathf.Min(72, (checkX - 23 - start) / dish.ingredients.Length);
            float side = Math.Min(step - 3, h * .91f);
            for (int i = 0; i < dish.ingredients.Length; i++)
            {
                float x = start + step * (i+.5f);
                DayCircle(x, cy, side * .51f, Hex(0xdeb787));
                DayCircle(x, cy + 1.5f, side * .5f, Hex(0xf6e1bb));
                Image(game.foods[dish.ingredients[i].index].icon, x, cy - side / 2, side, side);
            }
            ui.cardOpacity = 1;
            DrawOrderCheck(checkX, cy, h, served);
            if (served) return;
            if (!servicePaused && !service.Ended) HitBox(OrderInset + 10, y, width - 20, h, () =>
            {
                if (FirstGuest != guest || guest.done[slot] || stroke.Count != 0) return;
                recipeSlot = slot;
                showRoute = false;
            });
        }

        void DrawOrderCheck(float checkX, float cy, float h, bool served)
        {
            float r = Math.Min(18, h * .33f);
            if (served)
            {
                DayCircle(checkX, cy, r, Hex(0x279c68));
                DayLine(checkX - r * .55f, cy, checkX - r * .13f, cy + r * .43f, 4, Color.white);
                DayLine(checkX - r * .13f, cy + r * .43f, checkX + r * .55f, cy - r * .41f, 4, Color.white);
                return;
            }
            Image("OrderPending", checkX, cy - r, 2 * r, 2 * r);
        }

        void DrawReceipts()
        {
            var wallet = new Vector2(WalletX, DayHeaderY - 1);
            foreach (var item in receipts)
            {
                float t = Mathf.Clamp01((cashClock-item.start)/.34f);
                if (t>=1) { Glint(wallet.x,wallet.y,44); continue; }
                var p = Vector2.Lerp(item.origin,wallet,t*t);
                p.y -= 70*Mathf.Sin(t*Mathf.PI);
                DrawMoney(p,item.value,.78f-.32f*t);
            }
        }

        void DrawCash()
        {
            for (int i=0; i<drops.Count; i++)
            {
                int value = service.CoinValue(i);
                float age = cashClock - drops[i].start;
                if (value==0 || age<0) continue;
                DrawMoney(CashPoint(i),value,Mathf.Lerp(.37f,.76f,Mathf.Clamp01(age/.16f)));
            }
        }

        void DrawMoney(Vector2 p, int value, float k)
        {
            if (value>=100)
            {
                float w=94*k,h=49*k,x=p.x-w/2,y=p.y-h/2;
                Box(x,y+5,w,h,Tint(.18f,.03f,.05f,.5f),6);
                Box(x,y,w,h,Hex(0x842449),6);
                Box(x+3,y+3,w-6,h-6,Hex(0xffb7ac),4);
                Box(x+6,y+6,w-12,h-12,Hex(0xf37982),4);
                DayCircle(p.x,p.y,18*k,Hex(0xffbda1));
                for(int side=-1;side<=1;side+=2)
                    Glint(p.x+side*33*k,p.y,14*k);
                Text(x,y-2,w,h,value.ToString(),Mathf.RoundToInt((value>9999?16:22)*k),Hex(0x7a1432));
                return;
            }
            float r=(value==10 ? 27 : value==5 ? 24 : 21)*k;
            Color rim=value==10 ? Hex(0xa95504) : value==5 ? Hex(0x486482) : Hex(0x973d1c);
            Color metal=value==10 ? Gold : value==5 ? Hex(0xd5eeff) : Hex(0xf6a473);
            DayCircle(p.x,p.y+5,r,Tint(.18f,.07f,.01f,.52f));
            DayCircle(p.x,p.y+2,r,rim);
            DayCircle(p.x,p.y,r,rim);
            DayCircle(p.x,p.y,r-2*k,Cream);
            DayCircle(p.x,p.y,r-4*k,metal);
            DayCircle(p.x,p.y,r-6*k,rim);
            DayCircle(p.x,p.y,r-7*k,metal);
            Text(p.x-r,p.y-r-2,2*r,2*r,value.ToString(),Mathf.RoundToInt(23*k),value==5 ? deepSea : coffee);
            Glint(p.x-r*.58f,p.y-r*.68f,12*k);
        }

        static float ExtrasWidth(DayGuest guest) => (guest.fries ? 78 : 0) + (guest.drink ? 78 : 0);
        void Equipment(int tile, float x, float y, float w, float h)
        {
            Region("CounterAtlas", x, y, w, h, tile%8/8f, tile/8/4f, .125f, .25f);
        }

        void DrawPotatoShower(float elapsed,float scale)
        {
            // Keep the launch silhouette close to the potato, then fan out into the basket.
            for(int i=0;i<16;i++)
            {
                float flight=.39f+.025f*(i%4);
                float local=elapsed-i*.0115f;
                float u=Mathf.Clamp01(local/flight);
                float endX=410+i*23%66, endY=39+i*7%13;
                float x=Mathf.Lerp(535+(i%5)*10,endX,u)+(i*29%55-27)*4*u*(1-u);
                float y=Mathf.Lerp(-60+i*19%34,endY,u*u)-(26+i*17%36)*4*u*(1-u);
                float impact=local-flight;
                // The first sticks settle in the oil while the rest are still airborne.
                float sink=Mathf.Clamp01(impact/.20f);
                if(sink<1)
                {
                    float degrees=Mathf.Lerp(-16+i*11%33,(i%2==0?1:-1)*(240+i*19%56),u);
                    float a=degrees*Mathf.Deg2Rad, c=Mathf.Cos(a), s=Mathf.Sin(a);
                    float h=(32+i*7%16)*(1-sink), w=9-3*sink;
                    float px=360+(x-300)*scale, py=CounterTop+(y+sink*6)*scale;
                    void Layer(float left,float top,float width,float height,Color color)
                    {
                        ui.Box(px+(left*c-top*s)*scale,py+(left*s+top*c)*scale,
                            width*scale,height*scale,color,2*scale,round,-degrees);
                    }
                    ui.cardOpacity=1-sink;
                    Layer(-w/2,-h/2,w,h,Hex(0xc76a13));
                    Layer(-w/2+1,-h/2+1,w-2,h*.91f,Hex(i%3==0?0xffbe32u:0xffda58u));
                    Layer(-w/2+1,-h/2+1,2,h*.81f,Hex(0xfff6bc));
                    ui.cardOpacity=1;
                }
                if(impact>=0 && impact<.29f)
                {
                    float v=impact/.29f;
                    float sx=360+(endX-300+(i%2==0?1:-1)*v*17)*scale;
                    float sy=CounterTop+(endY-(13+i*11%24)*4*v*(1-v))*scale;
                    DayCircle(sx,sy,scale*(1-v)*5,Gold);
                    DayCircle(sx-scale,sy-scale,scale*(1-v)*2.6f,Cream);
                }
            }
        }

        void DrawTutorialHand(float x, float y, float time, bool swipe = false, bool hold = false, bool? flipHand = null)
        {
            float cycle = Mathf.Repeat(time, hold ? 1.8f : 1.1f);
            float lift = swipe ? 0 : 1 - Mathf.SmoothStep(0, 1, cycle / .32f)
                + Mathf.SmoothStep(0, 1, (cycle - (hold ? 1.48f : .78f)) / .32f);
            float pulse = Mathf.Repeat(time * 1.4f, 1);
            DayCircle(x,y,18+23*pulse,Tint(1,.8f,.08f,.55f*(1-pulse)));
            DayCircle(x,y,15,Cream);
            DayCircle(x,y,10,Gold);
            float size = .92f + .12f * lift;
            bool flip = flipHand ?? (x > 600);
            Region("TutorialHand",x-(flip ? 90 : 30)*size,y-14*size-15*lift,
                120*size,128*size,flip ? 1 : 0,0,flip ? -1 : 1,1);
        }

        void DrawCashSwipe()
        {
            // The centre line crosses every pickup radius even at the maximum scatter offset.
            float leftmost = 720, rightmost = 0, landedAt = 0;
            for (int i = 0; i < drops.Count; i++)
            {
                if (service.CoinValue(i) == 0) continue;
                float x = LandedX(i);
                if (x < 0) return;
                leftmost = Mathf.Min(leftmost, x);
                rightmost = Mathf.Max(rightmost, x);
                landedAt = Mathf.Max(landedAt, drops[i].start + .62f);
            }
            if (leftmost > rightmost) return;
            float start = Mathf.Max(24, leftmost - 72);
            float end = Mathf.Min(696, rightmost + 72);
            float duration = Mathf.Clamp((end - start) / 360, .8f, 1.8f);
            float idle = TutorialIdle - (Tutorial.Shift == 3 ? TutorialProgress.IdleSeconds : 0);
            float t = Mathf.Repeat(Mathf.Min(idle, cashClock - landedAt), duration + .45f);
            if (t > duration) return;
            DrawTutorialHand(Mathf.SmoothStep(start, end, t / duration), RecipeTop, t, swipe:true, flipHand:start > 100 && end > 630);
        }

        void DrawCounter()
        {
            float scale = CounterScale;
            float X(float x) => 360+(x-300)*scale;
            float Y(float y) => CounterTop+y*scale;
            void Panel(float x,float y,float w,float h,Color color,float r=10)
                => Box(X(x),Y(y),w*scale,h*scale,color,r*scale);
            void Tile(int tile,float x,float y,float w,float h)
                => Equipment(tile,X(x),Y(y),w*scale,h*scale);
            int pulseTarget = pulseAction switch
            {
                TutorialAction.Drink => DayService.Pour,
                TutorialAction.Slice => PotatoTap,
                TutorialAction.Take => FryerTap,
                TutorialAction.Serve => TrayTap,
                TutorialAction.Pack => DayService.Pack,
                _ => 0
            };
            void PressTile(int tile,float x,float y,float w,float h,int task)
            {
                if (Unlocking && !servicePaused)
                {
                    int slot = unlocking == FeatureUnlock.Drinks && task == DayService.Pour ? 0 :
                        unlocking == FeatureUnlock.Fries && task >= TrayTap ? task - TrayTap : -1;
                    if (slot >= 0)
                    {
                        unlockTiles[slot] = tile;
                        unlockTargets[slot] = new Rect(X(x),Y(y),w*scale,h*scale);
                        return;
                    }
                }
                float press = pressedCounterTask==task || service.HoldingTask==task ? .94f : 1f;
                float cycles = Mathf.Repeat(cashClock - pulseStart, 3f) / .38f;
                if (task == pulseTarget && cycles < 3 && !pressed && !servicePaused && TutorialIdle >= TutorialProgress.WeakIdleSeconds)
                    press += .08f * (1 - Mathf.Cos(2 * Mathf.PI * cycles));
                float dw=w*scale*press, dh=h*scale*press;
                Equipment(tile,X(x)+(w*scale-dw)/2,Y(y)+(h*scale-dh)/2,dw,dh);
            }
            Panel(0,3,600,116,coffee,26);
            Panel(0,0,600,116,Gold,26);
            Panel(4,4,592,108,SpringFestival ? butter : Mint,23);
            Panel(7,7,586,102,SpringFestival ? Hex(0x9e2020) : Hex(0x006762),20);
            if (Tutorial.Drinks) Panel(232,16,3,84,Hex(0x4cac99),1);
            PressTile(26,15,13,92,94,DayService.Pack);
            float p = service.PourProgress;
            int drink = service.Filled ? 15 : service.Pouring ? 1 + (int)(13*p) : 0;
            if (Tutorial.Drinks) PressTile(drink,125,1,103,112,DayService.Pour);
            if (service.Pouring)
            {
                // Keep the stream, rising fill and hold progress visible above the machine and finger.
                Panel(121,-150,112,137,deepSea,18);
                Panel(125,-146,104,129,Hex(0x0a7774),15);
                Tile(drink,128,-143,98,111);
                Panel(135,-25,84,9,coffee,5);
                if(p>.01f) Panel(137,-23,80*p,5,Mint,3);
                DayCircle(X(218),Y(-137),5*scale,Cream);
            }
            if (Tutorial.Fries) PressTile(16+service.Fries,239,7,134,101,TrayTap);
            float t=service.FryTime;
            bool ready=service.FryReady;
            float bounce = 3*Mathf.Sin(cashClock*9);
            if (Tutorial.Fries) PressTile(ready?25:24,379,ready && service.Fries<DayService.TrayCapacity ? 3+bounce : 3,147,109,FryerTap);
            if (ready)
            {
                Panel(409,79,70,28,deepSea,12);
                Text(X(409),Y(77),70*scale,28*scale,service.FryerPortions+"包",Mathf.RoundToInt(21*scale),Cream);
            }
            if (t<0) { if (Tutorial.Fries) PressTile(22,526,26,57,82,PotatoTap); }
            else if (t<service.SliceTime)
            {
                float phase=.68f*t/service.SliceTime;
                float cy=67-110*Mathf.Sin(Mathf.Min(1,phase/.08f)*1.57f);
                float strike=ChopPhase(t);
                float beat=strike-Mathf.Floor(strike);
                Tile(22,522,cy-46+3*Mathf.Sin(strike*6.28f),64,92);
                if (beat<.82f)
                {
                    ui.cardOpacity=Mathf.Sin(beat/.82f*Mathf.PI);
                    Tile((int)strike%2==0?27:28,492,cy-57+beat*29,120,78);
                    ui.cardOpacity=1;
                }
            }
            else if (t>=service.CutTime && !ready)
            {
                Tile(30,400,36+bounce,86,21);
                float progress=(t-service.CutTime)/(service.ReadyTime-service.CutTime);
                Panel(394,89,102,12,coffee,6);
                if(progress>.02f) Panel(396,91,98*progress,8,Mint,4);
            }
            if(t>=service.SliceTime && t<service.CutTime+.30f)
                DrawPotatoShower(t-service.SliceTime,scale);
            void Fly(float start,float from,float tx,float ty)
            {
                float u=(cashClock-start)/.36f;
                if(u<0 || u>=1) return;
                Equipment(23,Mathf.Lerp(X(from),tx,u)-26,Mathf.Lerp(Y(54),ty,u)-26-65*Mathf.Sin(u*Mathf.PI),52,52);
            }
            if (FirstGuest!=null)
            {
                float u=(cashClock-serveDrinkFlight)/.4f;
                if(u>=0 && u<1)
                {
                    float tx=720-OrderInset-43, ty=RecipeTop+(RecipeHeight+OrderHeader)/2-12;
                    if(drinkTarget>0) { tx=GuestCenter(drinkTarget); ty=PatienceTop-40; }
                    float cx=Mathf.Lerp(X(176),tx,u), cy=Mathf.Lerp(Y(51),ty,u)-62*Mathf.Sin(u*Mathf.PI);
                    Region("CitrusSoda",cx-20,cy-28,40,56,1718f/2016,892f/1008,100f/2016,100f/1008);
                }
            }
            Fly(trayFlight,445,X(305),Y(55));
            if(friesTarget>0) Fly(serveFlight,305,GuestCenter(friesTarget),PatienceTop-40);
            else if(FirstGuest!=null) Fly(serveFlight,305,720-OrderInset-ExtrasWidth(FirstGuest)+36,RecipeTop+(RecipeHeight+OrderHeader)/2-14);
            if (service.Collecting) DrawCash();
            if(game.VacuumLevel>0 && !service.Ended)
            {
                float x=service.VacuumX, y=RecipeTop+service.VacuumY;
                for(int n=0;n<vacuumTrail.Count;n++)
                {
                    Vector3 dot=vacuumTrail[n];
                    float fade=1-(cashClock-dot.z)/.34f;
                    float ty=RecipeTop+dot.y;
                    DayCircle(dot.x,ty,10*fade,Tint(.10f,.94f,1,.34f*fade));
                    DayCircle(dot.x,ty,5*fade,Tint(.78f,1,1,.95f*fade));
                    if(n%3==0) DayCircle(dot.x,ty-10,3*fade,Tint(1,.83f,.31f,fade));
                }
                float age=service.PickupDelay-service.Suction;
                float pulse=service.Suction>0?Mathf.Clamp01(1-age/.2f):0;
                float pop=pulse*Mathf.Cos(age*28);
                float w=80+pop*6,h=58-pop*5;
                float dir=service.VacuumLeft?-1:1;
                Box(x-32,y+15,64,10,Tint(.22f,.09f,.03f,.24f),5);
                Region("CoinVacuum",x-w/2,y-h+20+1.3f*Mathf.Sin(cashClock*16),w,h,
                    service.VacuumLeft?1:0,0,dir,1);
                if(service.VacuumSeeking)
                {
                    for(int n=-1;n<=1;n++)
                    {
                        float flow=Mathf.Repeat(cashClock*4+n*.35f,1);
                        float width=6+7*flow;
                        Box(x+dir*(54-23*flow)-width/2,y+15+n*(11-8*flow),width,3,
                            Tint(.72f,1,1,Mathf.Sin(flow*Mathf.PI)),1.5f);
                    }
                }
                if(pulse>0) Text(x-18,y-82+20*pulse,36,34,"✦",27,Tint(1,.84f,.15f,pulse));
            }
            if (service.ThiefVisible)
            {
                float step = Mathf.Abs(Mathf.Sin(cashClock*12));
                float x = service.ThiefX;
                float y = RecipeTop-95-step*6;
                Region("CounterAtlas",x-45,y,90,84+step*3,
                    service.FacingLeft ? 1 : .875f,.75f,service.FacingLeft ? -.125f : .125f,.25f);
                if (!service.Fleeing) Text(x-20,y-36,40,39,"！",32,Gold);
            }
            var action = CurrentGuide;
            string guide = action==TutorialAction.Slice && service.TapSlice ? SlicePrompt : TutorialProgress.Guide(action);
            if (guide != null)
            {
                float top = Tutorial.Fries ? SkillsTop + 9 : Y(33);
                float x = Tutorial.Fries ? 140 : 186;
                Badge(x,top,440,49,deepSea);
                Text(x,top-2,440,49,guide,25,butter);
                if (action == TutorialAction.Collect) DrawCashSwipe();
                else if (service.AtCounter && action != TutorialAction.Wait)
                {
                    float target = action == TutorialAction.Pack ? 61 : action == TutorialAction.Serve ? 305 :
                        action == TutorialAction.Slice ? 555 : 450;
                    DrawTutorialHand(X(target), Y(48), TutorialIdle,
                        hold: action == TutorialAction.Pack || (action == TutorialAction.Slice && !service.TapSlice));
                }
            }
            else if (cashClock < noticeUntil)
            {
                Badge(135,CounterTop-58,450,45,deepSea);
                Text(135,CounterTop-62,450,45,counterNotice,23,Cream);
            }
            if(!service.Packing) return;
            p=service.PackProgress;
            // Move the parcel by its centre so shrinking it cannot pull it down into the rim.
            float Phase(float start,float end)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(start,end,p));
            float lift=Phase(.53f,.72f), bag=Phase(.60f,.76f), drop=Phase(.735f,.915f);
            float close=Phase(.90f,.97f);
            float settle=Mathf.Sin(Mathf.PI*Mathf.InverseLerp(.895f,.99f,p));
            const float center=135;
            float side=265-116*lift-31*drop;
            float baseY=-122.5f-44*lift+126*drop+side/2;
            float bw=138*bag,bh=141*bag*(1-.075f*settle);
            if(bag>0 && close<1)
            {
                Panel(center-bw*.385f,5-bh*.87f,bw*.77f,bh*.22f,caramel,10);
                Panel(center-bw*.36f,5-bh*.845f,bw*.72f,bh*.17f,Hex(0x773919),8);
            }
            float fold=Mathf.Min(1,p/.56f);
            void Fold(int index)
            {
                Region("PaperFold",X(center-side/2),Y(baseY-side),side*scale,side*scale,
                    (index%8)/8f,(index/8)/8f,.125f,.125f);
            }
            int frame=Mathf.RoundToInt(fold*31);
            if(drop<1) Fold(frame);
            float fall=Mathf.Clamp01((fold-.065f)/.18f);
            float tuck=Mathf.SmoothStep(0,1,Mathf.Clamp01((fold-.635f)/.19f));
            if (fold>.065f && tuck<.7f)
            {
                float size=111*Mathf.Clamp01(fall*3)*(1-.55f*tuck);
                float cy=baseY-side+(109+116*fall*fall+41*tuck)*side/449;
                Image(game.dishes[FirstGuest.orders[0]].icon,X(center),Y(cy-size/2),size*scale,size*scale);
            }
            if(drop<1) Fold(frame+32);
            if (bag>0)
            {
                float cut=.24f*(1-close);
                Region("CounterAtlas",X(center-bw/2),Y(5-bh*(1-cut)),bw*scale,bh*(1-cut)*scale,
                    .25f,.75f+.25f*cut,.125f,.25f*(1-cut));
                if(close>0) { Glint(X(67),Y(-104),25*close); Glint(X(202),Y(-118),34*close); }
            }
        }

        void DrawIngredientGrid()
        {
            float w = BoardSize, x = 360 - w / 2, y = BoardTop, pitch = DayPitch;
            Box(x, y + 9, w, w, Tint(.18f,.06f,.02f,.58f), 48);
            Box(x - 2, y - 2, w + 4, w + 4, caramel, 49);
            Box(x, y, w, w, butter, 48);
            Box(x + 3, y + 3, w - 6, w - 6, SpringFestival ? Hex(0xffac43) : Hex(0x65d1c3), 45);
            Box(x + 6, y + 9, w - 12, w - 14, SpringFestival ? Hex(0xd42918) : Hex(0x117875), 42);
            Box(x + 14, y + 14, w - 28, w - 28, Hex(0xecbb66), 34);
            Box(x + 17, y + 17, w - 34, w - 34, SpringFestival ? Hex(0x661626) : Hex(0x063d47), 31);
            for (int i = 0; i < 4; i++)
            {
                float a = i % 2 == 0 ? x + 23 : x + w - 23;
                float b = i < 2 ? y + 23 : y + w - 23;
                DayCircle(a, b, 8, coffee);
                DayCircle(a, b - 1, 6, Gold);
                DayCircle(a - 2, b - 3, 3, Cream);
            }
            float span = pitch * (service.GridSize - 1);
            var gridLine = SpringFestival ? Tint(1,.77f,.4f,.46f) : Tint(.62f,.88f,.8f,.4f);
            for (int i = 0; i < service.GridSize; i++)
            {
                Box(CellX(i) - 2, CellY(0), 4, RowPitch * (service.GridSize - 1), gridLine);
                Box(CellX(0), CellY(i * service.GridSize) - 2, span, 4, gridLine);
            }
            IList<int> path = stroke;
            bool demonstrate = CurrentGuide == TutorialAction.Swipe;
            if (!service.AtCounter && (showRoute || demonstrate) && stroke.Count == 0) path = service.Hint(recipeSlot) ?? Array.Empty<int>();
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
                float cx = CellX(cell), cy = CellY(cell), r = RowPitch * .40f;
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
                float touch = n >= 0 && cell==feedbackCell ? Mathf.Clamp01((feedbackUntil-Time.unscaledTime)/.18f) : 0;
                float pulse = 1 + .15f*Mathf.Sin((1-touch)*Mathf.PI);
                float side = r * (n < 0 ? 1.38f : 1.48f) * pulse;
                Image(game.foods[service.cells[cell]].icon, cx, cy - side / 2, side, side);
                if (n < 0) continue;
                float nx = cx + r * .76f, ny = cy - r * .76f;
                DayCircle(nx, ny, 21, coffee);
                DayCircle(nx, ny, 19, Cream);
                DayCircle(nx, ny, 16, Gold);
                Text(nx - 21, ny - 22, 42, 40, (n + 1).ToString(), 24, coffee);
                Glint(cx - r * .85f, cy - r * .82f, 33);
            }
            if (demonstrate && path.Count > 1)
            {
                float elapsed = TutorialIdle - (Tutorial.Shift >= 2 ? TutorialProgress.IdleSeconds : 0);
                float phase = Mathf.Repeat(elapsed * 1.45f, path.Count);
                int i = Mathf.FloorToInt(phase);
                int a = path[i], b = path[Math.Min(i + 1, path.Count - 1)];
                float dotX = Mathf.Lerp(CellX(a), CellX(b), phase-i);
                float dotY = Mathf.Lerp(CellY(a), CellY(b), phase-i);
                DrawTutorialHand(dotX, dotY, elapsed, swipe:true);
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

        const float SkillFlight = .82f;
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
                Text(x + 62, y - 25, 140, 42, owner.noble ? "公爵 ×2" : dayGuestNames[owner.face] + "的订单", 27, coffee, true);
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
                    float top=Mathf.Max(100,PatienceTop-81);
                    Box(cx-87,top,174,52,deepSea,25);
                    Text(cx-87,top-3,174,52,"来客加速",26,Cream);
                }
                SkillTrail(y,cx,Mathf.Max(126,PatienceTop-55),elapsed,active.kind);
                return;
            }
            for (int j=0;j<service.queue.Count;j++)
            {
                var guest=service.queue[j];
                float age=(active.kind==DaySkillKind.Tea?guest.teaAt:active.kind==DaySkillKind.Welcome?guest.arrivedAt:guest.sootheAt)-service.left;
                float cx=GuestCenter(j), cy=PatienceTop-52+14*CompactDay;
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
                bool ready = skill.timed && remaining<=0;
                float total=assist && service.assists==0 ? Mathf.Min(5,skill.power) : skill.power;
                float charge=skill.timed && total>0 ? Mathf.Clamp01(1-remaining/total) : 0;
                DayFrame(x,y,216,h,ready?Mint:deepSea,27,recharge:ready?0:charge);
                float size = h - 6;
                DayCircle(x + 46, y + h / 2, size * .54f, Gold);
                DrawHelperPortrait(dayTeam[i].spec, x + 46, y + h / 2, size);
                string effect = skill.summary;
                if (assist && service.flyingTo != 0) effect = "代炒中";
                else if (justUsed) effect = assist ? "已代炒一道" : "两格完成";
                else if (remaining > 0) effect = assist ? $"{Mathf.CeilToInt(remaining)}秒后代炒" : $"冷却 {Mathf.CeilToInt(remaining)} 秒";
                else if (shortcut) effect = "两格成菜";
                else if (assist) effect = stroke.Count > 0 ? "松手后代炒" : "自动代炒";
                else if (skill.kind == DaySkillKind.Streak && service.StreakPercent > 0)
                    effect = $"本单 +{service.StreakPercent}%";
                float center=y+h/2;
                Text(x + 89, center - 33, 117, 37, skill.name, 27, ready ? coffee : justUsed ? Gold : Cream);
                Text(x + 88, center, 119, 29, effect, 19, ready ? coffee : Mint);
            }
        }
    }
}
