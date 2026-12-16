#if !ORBIT_DESKTOP
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CosmicKitchen
{
    public sealed partial class RestaurantMainScene
    {
        // The batch player uses an isolated save and advances only on explicit ticks.
        IEnumerator DaySmoke()
        {
            yield return null;
            var frames = DaySmokeFrames();
            while (true)
            {
                try
                {
                    if (!frames.MoveNext()) break;
                }
                catch (Exception error)
                {
                    Debug.LogError("DAY SMOKE FAILED " + error);
                    Application.Quit(1);
                    yield break;
                }
                yield return null;
            }
            Debug.Log("DAY SMOKE PASS");
            Application.Quit();
        }

        IEnumerator DaySmokeFrames()
        {
            string[] args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-dayScreens");
            string directory = null;
            if (index >= 0)
            {
                if (index + 1 >= args.Length || args[index + 1].StartsWith("-"))
                    throw new ArgumentException("Missing -dayScreens output directory");
                if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                    throw new InvalidOperationException("Screenshots require a graphics device");
                directory = Directory.CreateDirectory(args[index + 1]).FullName;
            }
            foreach (string state in DaySmokeStates())
            {
                // Give LateUpdate a frame to rebuild the overlay canvas.
                yield return null;
                if (directory == null) continue;
                string file = Path.Combine(directory, state + ".png");
                CaptureDayScreen(file);
                Debug.Log("DAY SCREEN " + file);
            }
        }

        // With no window the back buffer can be black even with a real GPU.
        // Render the live canvas into an explicit target for the capture frame.
        void CaptureDayScreen(string file)
        {
            var canvas = safeRoot.GetComponentInParent<Canvas>().rootCanvas;
            int order = canvas.sortingOrder;
            float distance = canvas.planeDistance;
            var active = RenderTexture.active;
            var target = RenderTexture.GetTemporary(Screen.width, Screen.height, 24);
            var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            try
            {
                mainCamera.targetTexture = target;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = mainCamera;
                canvas.planeDistance = 1;
                canvas.sortingOrder = 1000;
                Canvas.ForceUpdateCanvases();
                mainCamera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                byte[] pixels = image.EncodeToPNG();
                if (pixels.Length < target.width * target.height / 20)
                    throw new InvalidOperationException("Empty render " + file);
                File.WriteAllBytes(file, pixels);
            }
            finally
            {
                RenderTexture.active = active;
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.planeDistance = distance;
                canvas.sortingOrder = order;
                canvas.worldCamera = null;
                mainCamera.targetTexture = null;
                RenderTexture.ReleaseTemporary(target);
                Destroy(image);
                Canvas.ForceUpdateCanvases();
            }
        }

        void TapDayButton(float x, float y)
        {
            var events = EventSystem.current;
            var touch = new PointerEventData(events) {
                position = new Vector2(left + x * scale, Screen.safeArea.yMax - y * scale)
            };
            var hits = new List<RaycastResult>();
            events.RaycastAll(touch, hits);
            if (hits.Count == 0 || !ExecuteEvents.Execute(hits[0].gameObject, touch, ExecuteEvents.pointerClickHandler))
                throw new InvalidOperationException($"No active button at {x}, {y}");
        }

        IEnumerable<string> DaySmokeStates()
        {
            void Check(bool ok, string label)
            {
                if (!ok) throw new InvalidOperationException(label);
            }
            void Drag(params int[] route)
            {
                Check(ServicePointerDown(CellX(route[0]), CellY(route[0])), "Finger down");
                for (int i = 1; i < route.Length; i++)
                    ServicePointerMove(CellX(route[i]), CellY(route[i]));
                Check(stroke.Count == route.Length, "Drag path");
            }
            void Release(int cell) => ServicePointerUp(CellX(cell), CellY(cell));
            bool SameBoard(int[] tiles)
            {
                for (int i = 0; i < tiles.Length; i++)
                    if (tiles[i] != service.cells[i]) return false;
                return true;
            }
            void FinishOrder()
            {
                var customer = FirstGuest;
                for (int i = 0; i < customer.orders.Length; i++)
                {
                    if (customer.done[i]) continue;
                    recipeSlot = i;
                    var pathToDish = service.Hint(i);
                    Check(pathToDish != null, "Every purchased recipe has a path");
                    Drag(pathToDish);
                    Release(pathToDish[pathToDish.Length - 1]);
                    Check(customer.done[i], "Complete the selected dish");
                }
                Check(customer != FirstGuest, "Paid and advanced to the next guest");
            }
            void CheckKitchen(bool lobby)
            {
                Check(restaurant.gameObject.activeInHierarchy && currentFloor == groundFloor &&
                    groundFloor.gameObject.activeInHierarchy && focus == 1 && groundFloor.kitchen, "Original first floor");
                Check(!groundFloor.overview.enabled && !groundFloor.door.enabled &&
                    !groundFloor.doorOpen.enabled && !roof.enabled && floors[1] == null, "No overview or upper floors");
                var expected = Texture($"Suite{game.floorStyles[0]}DayKitchen");
                Check(!night && (service == null) == lobby && groundFloor.detailWall.sprite.texture == expected &&
                    groundFloor.lip.sprite.texture == expected && groundFloor.rim.sprite.texture == expected,
                    "Daylight during service and in the lobby");
                Check(sky.enabled && sky.gameObject.activeInHierarchy &&
                    groundFloor.tables.Length == 3 && Array.TrueForAll(groundFloor.tables,
                        table => table.chair.enabled && table.chair.sprite == RoomSprites(game.floorStyles[0], true)[3]),
                    "Live sky, furniture and stools");
            }

            Check(service == null && nightPage == NightPage.Lobby && game.daysClosed == 0, "Night opening");
            Check(game.level == 1 && game.coins == 0 && game.roster.Count == 0 && ServiceDay == 1 &&
                Array.TrueForAll(dayTeam, hero => hero == null), "New restaurant starts alone");
            var opening = Read(path);
            Check(opening != null && opening.roster.Count == 0 && Array.TrueForAll(opening.dayCrew, string.IsNullOrEmpty),
                "No free helpers in initial save");
            yield return "Night";
            CheckKitchen(true);
            Check(!staffManager.firstChef.gameObject.activeInHierarchy, "Empty counter before recruitment");
            float side = 45 + (height - 1280) * .12f;
            float recruitTop = (height - 832) / 2, poolTop = (height - 980) / 2;
            float crewButtons = (height - 794) / 2 + 706;
            TapDayButton(648, side + 314);
            Check(nightPage == NightPage.Pool && crewPage == 0 && chosen == null && game.coins == 0,
                "Hero pool is directly accessible from a new restaurant");
            yield return "LobbyHeroPool";
            TapDayButton(635, poolTop + 51);
            Check(nightPage == NightPage.Lobby, "Close the hero pool to return to the restaurant");
            yield return "LobbyAfterPool";
            TapDayButton(648, side + 50);
            Check(nightPage == NightPage.Crew, "Side menu crew");
            yield return "Crew";
            TapDayButton(215, crewButtons);
            Check(nightPage == NightPage.Pool && crewPage == 0 && chosen == null, "Hero pool from the lineup");
            yield return "CrewHeroPool";
            ServiceBack();
            Check(nightPage == NightPage.Crew, "Back from the hero pool restores the lineup");
            yield return "CrewAfterPool";
            TapDayButton(505, crewButtons);
            Check(nightPage == NightPage.Recruit, "Recruit from crew");
            yield return "Recruit";
            RecruitDayHelper();
            Check(nightPage == NightPage.Recruit && game.coins == 0 && game.roster.Count == 0 && newHelper == null,
                "Cannot recruit without paying");
            TapDayButton(360, recruitTop + 538);
            Check(nightPage == NightPage.Pool && crewPage == 0 && chosen == null, "Open hero pool without coins");
            yield return "HeroPool";
            TapDayButton(603, poolTop + 829);
            Check(crewPage == 1 && chosen == null, "Second page of the hero pool");
            yield return "HeroPoolPage2";
            TapDayButton(117, poolTop + 829);
            Check(crewPage == 0, "Return to the first pool page");
            yield return "HeroPoolFirstPage";
            TapDayButton(153, poolTop + 340);
            var preview = chosen;
            Check(nightPage == NightPage.Pool && preview?.id == "Luma" && !game.roster.Contains(preview) &&
                Texture(preview.spec.card) != null && !game.EquipHelper(preview, 0), "Unowned card preview only");
            yield return "HeroPreview";
            TapDayButton(DetailCardX + DetailCardWidth / 2, poolTop + 245);
            AdvanceDayRecruitment(CardOpenTime);
            Check(zoomHero == preview && zoomTime >= CardOpenTime, "Enlarge the original illustrated card");
            yield return "HeroZoom";
            ServiceBack();
            AdvanceDayRecruitment(CardCloseTime + .01f);
            Check(zoomHero == null && chosen == preview, "Back first collapses the zoom");
            yield return "HeroZoomClosed";
            ServiceBack();
            Check(nightPage == NightPage.Pool && chosen == null && game.roster.Count == 0 &&
                Array.TrueForAll(dayTeam, hero => hero == null) && Read(path).roster.Count == 0,
                "Back returns to the pool without granting a hero");
            yield return "HeroPoolReturn";
            TapDayButton(360, poolTop + 908);
            Check(nightPage == NightPage.Recruit, "Recruit from the hero pool");
            yield return "PoolToRecruit";
            TapDayButton(620, recruitTop + 52);
            yield return "Lobby";
            float shopTop = (height - 996) / 2;
            TapDayButton(648, side + 446);
            Check(nightPage == NightPage.Shop && !game.OwnsDayDish(4), "Shop from side menu");
            yield return "ShopLocked";
            BuyShopDish(4);
            Check(game.coins == 0 && !game.OwnsDayDish(4), "No free recipe");
            TapDayButton(620, shopTop + 52);
            yield return "BeforeOpening";
            TapDayButton(360, height / 2);
            Check(service != null && service.left == 120 && service.queue.Count == 0, "New day");
            Check(!ServicePointerDown(CellX(0), CellY(0)), "No stroke before the first order");
            yield return "Opening";
            CheckKitchen(false);
            AdvanceService(17);
            Check(service.queue.Count == 3, "Three arrivals");
            Check(service.assists == 0 && !service.shortcutReady && recipeSlot == 0 &&
                Array.TrueForAll(servingSkills, skill => skill.power == 0), "Solo service without bonuses");
            var first = service.queue[0];
            var waiting = service.queue[1];
            float patience = waiting.remaining;
            int wallet = game.coins;
            Drag(1);
            Release(1);
            Check(questionTime == 0 && stroke.Count == 0, "Single tap");
            Drag(1, 2, 3);
            Release(3);
            Check(questionTime > 0 && !Array.Exists(first.done, done => done) && game.coins == wallet,
                "Invalid stroke must show a question and keep the order intact");
            AdvanceService(.25f);
            yield return "Question";
            AdvanceService(1.75f);
            Check(waiting.remaining < patience && questionTime <= 0, "Waiting customer and feedback timers");

            // Cook the ramen, salad and burger manually to earn the first coins.
            Drag(13, 9, 5, 6, 10, 11, 15);
            Check(!Array.Exists(first.done, done => done) && game.coins == wallet, "No serving before release");
            yield return "Day";
            var openingBoard = (int[])service.cells.Clone();
            Release(15);
            Check(!SameBoard(openingBoard), "Combined order refreshes the grid on payment");
            Check(service.served == 1 && service.queue[0] == waiting && game.coins == wallet + first.price,
                "Full order and payment on release");
            Check(game.coins < game.DrawPrice, "First order has no promotion bonus");
            yield return "FirstOrder";
            var secondBoard = (int[])service.cells.Clone();
            for (int i = 0; i < waiting.orders.Length; i++)
            {
                var recipe = service.Hint(i);
                Drag(recipe);
                Release(recipe[recipe.Length - 1]);
                if (i + 1 < waiting.orders.Length)
                {
                    Check(SameBoard(secondBoard), "Partial order keeps the same ingredients");
                    yield return "PartialOrder";
                }
            }
            Check(!SameBoard(secondBoard) && game.DrawPrice == 300 && game.coins < game.DrawPrice &&
                game.roster.Count == 0 && service.served == 2 && service.earned == first.price + waiting.price,
                "Only completing the second order refreshes the grid, still saving for the first hire");
            yield return "SecondOrder";

            ServiceBack();
            float remaining = service.left, cooldown = service.assistLeft;
            AdvanceService(5);
            Check(servicePaused && service.left == remaining && service.assistLeft == cooldown, "Pause");
            ServiceBack();
            Check(!servicePaused, "Resume");
            var departing = FirstGuest;
            int beforeFee = game.coins;
            AdvanceService(departing.remaining);
            Check(service.lost == 1 && service.penalty == (departing.price + 2) / 5 &&
                departureFee == service.penalty && game.coins == beforeFee - service.penalty &&
                Read(path).coins == game.coins && !service.queue.Contains(departing), "Visible and saved timeout fee");
            yield return "Penalty";
            // Play through the remaining tickets so the first hire is funded by real service earnings.
            bool reachedGoal = false;
            while (service.left > 10 || FirstGuest == null && service.left > 5)
            {
                if (FirstGuest != null) FinishOrder();
                if (!reachedGoal && game.coins >= game.DrawPrice)
                {
                    reachedGoal = true;
                    yield return "RecruitGoal";
                }
                AdvanceService(5);
            }
            Check(reachedGoal, "Earn enough to recruit");
            Drag(5, 6);
            var shift = service;
            AdvanceService(service.left);
            Release(10);
            Check(service == null && stroke.Count == 0 && game.daysClosed == 1 && game.lastServed == shift.served &&
                game.lastLost > 0 && game.lastEarned == shift.earned && game.lastPenalty == shift.penalty &&
                game.coins == wallet + shift.NetEarned, "Closing and daily totals");
            var saved = Read(path);
            Check(saved != null && saved.daysClosed == 1 && saved.coins == game.coins &&
                saved.lastEarned == shift.earned && saved.lastPenalty == shift.penalty, "Saved settlement");
            yield return "AfterClosing";
            TapDayButton(648, side + 578);
            Check(nightPage == NightPage.Report, "Ledger from side menu");
            yield return "Report";
            TapDayButton(360, (height - 609) / 2 + 520);
            yield return "Closed";
            CheckKitchen(true);
            TapDayButton(648, side + 314);
            Check(nightPage == NightPage.Pool && crewPage == 0 && chosen == null,
                "The hero pool stays accessible when the ledger appears");
            yield return "ClosedHeroPool";
            TapDayButton(360, poolTop + 908);
            Check(nightPage == NightPage.Recruit && game.coins == saved.coins, "Recruit from the lobby hero pool");
            yield return "RecruitAgain";
            TapDayButton(360, recruitTop + 663);
            var firstHire = newHelper;
            var firstDraw = draws;
            Check(nightPage == NightPage.Result && firstHire != null && firstDraw?.Length == 1 &&
                firstDraw[0].hero == firstHire && firstDraw[0].points == 0 && drawTime == 0 &&
                game.coins == saved.coins - game.DrawPrice, "Recruit and debit before the reveal");
            AdvanceDayRecruitment(.10f);
            RecruitDayHelper();
            Check(draws == firstDraw && drawTime > 0 && drawTime < TurnEdge && game.roster.Count == 1 &&
                game.coins == saved.coins - game.DrawPrice && Read(path).coins == game.coins,
                "Recruiting again during the flip cannot charge twice");
            yield return "RecruitBack";
            AdvanceDayRecruitment(.21f);
            Check(drawTime > TurnEdge && drawTime < DrawReady, "Card flips before the result controls appear");
            yield return "RecruitFlip";
            AdvanceDayRecruitment(.59f);
            Check(drawTime >= DrawReady && draws == firstDraw && newHelper == firstHire, "Reveal complete");
            yield return "Result";
            TapDayButton(596, height / 2 + 415);
            var lineup = Read(path);
            Check(nightPage == NightPage.Crew && lineup.roster.Count == 1 && game.roster.Count == 1 &&
                lineup.coins == game.coins && lineup.dayCrew[0] == firstHire.id && dayTeam[0] == firstHire &&
                string.IsNullOrEmpty(lineup.dayCrew[1]) && string.IsNullOrEmpty(lineup.dayCrew[2]) &&
                dayTeam[1] == null && dayTeam[2] == null && firstHire.id == "Luma",
                "Paid first hire goes in one slot only and persists");
            yield return "Lineup";
            TapDayButton(620, (height - 794) / 2 + 52);
            yield return "Ready";
            Check(staffManager.firstChef.gameObject.activeInHierarchy, "Hired chef visible");
            TapDayButton(360, height / 2);
            Check(ServiceDay == 2 && service.queue.Count == 0 && service.left == 120, "Second morning");
            AdvanceService(5);
            var next = FirstGuest;
            Check(next.done[0] && service.assistLeft == game.SkillFor(dayTeam[0]).power &&
                service.assists == 1 && recipeSlot == 1, "Automatic assist without a tap");
            yield return "SecondDay";

            // Start a valid recipe, let its owner time out and release over the next guest.
            int[] pending = service.Hint(1);
            Drag(pending);
            AdvanceService(next.remaining);
            Check(FirstGuest != next && !next.soothed && stroke.Count == 0 && !next.done[1],
                "No free soothing or extra dishes for an expired guest");
            int paid = service.earned;
            Release(pending[2]);
            Check(FirstGuest != next && stroke.Count == 0 && questionTime == 0 && service.earned == paid, "Expired drag");
            shift = service;
            AdvanceService(121);
            Check(service == null && game.daysClosed == 2 && game.lastEarned == shift.earned, "Second closing");
            // Exercise every helper with the isolated test save.
            var rng = new System.Random(42);
            game.coins = 200 * game.DrawPrice;
            while (game.roster.Count < 8 && game.coins >= game.DrawPrice) game.Draw(rng);
            Check(game.roster.Count == 8, "Full collection");
            foreach (var hero in game.roster) hero.points = 0;
            Employee Hero(string id) => game.roster.Find(hero => hero.id == id);
            Check(game.EquipHelper(Hero("AuntGu"), 0) && game.EquipHelper(Hero("Luma"), 1) &&
                game.EquipHelper(Hero("Yan"), 2), "Three hired assistants");
            yield return "OriginalCrew";
            int beforeRepeats = game.coins;
            TapDayButton(648, side + 182);
            Check(nightPage == NightPage.Recruit, "Recruit with a full lineup");
            yield return "RecruitFull";
            TapDayButton(360, recruitTop + 663);
            AdvanceDayRecruitment(.90f);
            var repeat = draws;
            int points = game.rules.points[firstHire.spec.quality];
            Check(nightPage == NightPage.Result && repeat?.Length == 1 && repeat[0].hero == firstHire &&
                repeat[0].points == points && firstHire.points == points && game.roster.Count == 8 &&
                game.coins == beforeRepeats - game.DrawPrice, "Duplicate grants points once");
            yield return "DuplicateResult";
            TapDayButton(360, height / 2 + 415);
            Check(nightPage == NightPage.Result && draws != repeat && drawTime == 0 &&
                draws[0].hero == firstHire && draws[0].points == points, "Repeat draw restarts the reveal");
            AdvanceDayRecruitment(.90f);
            var repeated = Read(path);
            Check(game.coins == beforeRepeats - 2 * game.DrawPrice && firstHire.points == 2 * points &&
                repeated.coins == game.coins && repeated.roster.Count == 8 &&
                repeated.roster.Find(hero => hero.id == firstHire.id).points == firstHire.points &&
                dayTeam[0] == Hero("AuntGu") && dayTeam[1] == firstHire && dayTeam[2] == Hero("Yan"),
                "Two paid repeats persist without changing the lineup");
            yield return "DuplicateAgain";
            TapDayButton(122, height / 2 + 415);
            Check(nightPage == NightPage.Recruit, "Return to recruitment after a repeat draw");
            yield return "RecruitReturned";
            TapDayButton(360, recruitTop + 538);
            Check(nightPage == NightPage.Pool && crewPage == 0 && newHelper == null, "Pool after recruitment");
            yield return "OwnedPool";
            TapDayButton(567, poolTop + 622);
            Check(chosen == Hero("Motuan") && !OnDayTeam(chosen), "View a real reserve from the pool");
            yield return "ReserveHero";
            TapDayButton(360, poolTop + 909);
            Check(nightPage == NightPage.Place && incomingHelper == Hero("Motuan"), "Place from the pool");
            yield return "PoolPlacement";
            ServiceBack();
            Check(nightPage == NightPage.Pool && chosen == Hero("Motuan") && dayTeam[0] == Hero("AuntGu"),
                "Cancel replacement without changing the team");
            yield return "ReserveHeroReturn";
            ServiceBack();
            Check(nightPage == NightPage.Pool && chosen == null, "Back to the owned hero pool");
            yield return "OwnedPoolReturn";
            ServiceBack();
            Check(nightPage == NightPage.Recruit && chosen == null, "Close hero details and pool");
            yield return "RecruitAfterPool";
            TapDayButton(620, recruitTop + 52);
            Check(nightPage == NightPage.Lobby, "Close recruitment");
            foreach (var hero in game.roster) hero.points = 0;
            game.coins = beforeRepeats;
            Save();
            yield return "CrewRestored";
            TapDayButton(648, side + 50);
            yield return "FullCrew";
            TapDayButton(171, (height - 794) / 2 + 248);
            Check(nightPage == NightPage.Swap, "Open reserves");
            yield return "Swap";
            var reserves = game.roster.FindAll(hero => !OnDayTeam(hero));
            Check(reserves.Count == 5, "Five reserves");
            int reserve = reserves.IndexOf(Hero("Motuan"));
            TapDayButton(360, (height - 990) / 2 + 173 + 128 * reserve);
            Check(nightPage == NightPage.Crew && dayTeam[0].id == "Motuan" && Read(path).dayCrew[0] == "Motuan",
                "Choose shortcut in the first slot");
            Check(game.EquipHelper(Hero("Jinjin"), 2), "Equip streak in third slot");
            yield return "ActiveCrew";
            TapDayButton(620, (height - 794) / 2 + 52);
            yield return "ActiveLobby";
            TapDayButton(360, height / 2);
            AdvanceService(2.5f);
            yield return "ActiveDay";
            Check(service.shortcutReady && service.Hint(0).Length == 2, "Automatic shortcut");
            TapDayButton(646, RecipeTop + 35);
            Check(showRoute, "Two-step route preview");
            yield return "Shortcut";
            var pair = service.Hint(0);
            var target = FirstGuest;
            Drag(pair);
            Check(!target.done[0] && service.shortcutLeft == 0, "Shortcut waits for release");
            Release(pair[1]);
            Check(target.done[0] && !service.shortcutReady && service.shortcutLeft == game.SkillFor(dayTeam[0]).power,
                "Shortcut cooked a dish");
            var route = service.Hint(1);
            Drag(route);
            AdvanceService(2.5f);
            Check(service.assistLeft == 0 && service.assists == 0 && !target.done[1] && stroke.Count == 3,
                "Automatic assist waits for release");
            Release(route[2]);
            Check(target.done[1] && !target.done[2], "Player stroke completes first");
            var beforeAutoBoard = (int[])service.cells.Clone();
            int beforeAssist = game.coins;
            AdvanceService(.1f);
            Check(!SameBoard(beforeAutoBoard) && service.assists == 1 && target.done[2] && service.assistLeft > 0 && service.shortcutLeft > 0 &&
                game.coins == beforeAssist + target.price && Read(path).coins == game.coins && paymentTime > 0,
                "Automatic last dish, payment, save and separate cooldowns");
            yield return "AutoPayment";
            AdvanceService(6);
            Check(service.streak == 1 && service.NextPrice == FirstGuest.price + game.SkillFor(dayTeam[2]).power,
                "Next order streak preview");
            yield return "Streak";
            AdvanceService(121);
            Check(game.EquipHelper(Hero("Rongqiu"), 0) && game.EquipHelper(Hero("Taoyu"), 1) &&
                game.EquipHelper(Hero("AuntGu"), 2), "Passive lineup");
            nightPage = NightPage.Crew;
            yield return "PassiveCrew";
            nightPage = NightPage.Lobby;
            yield return "PassiveLobby";
            BeginService();
            AdvanceService(17);
            yield return "PassiveDay";
            var rear = service.queue[1];
            float beforeTea = rear.remaining;
            var teaRoute = service.Hint(0);
            Drag(teaRoute);
            Release(teaRoute[2]);
            Check(rear.remaining > beforeTea && service.assists == 0 && !service.shortcutReady, "Passive effects");
            AdvanceService(121);
            Check(game.EquipHelper(Hero("Luma"), 2), "Move chef to third slot");
            yield return "MovedChef";
            Check(staffManager.firstChef.gameObject.activeInHierarchy, "Retained chef binding after swap");
            Debug.Log("DAY RECRUIT PASS empty start, solo service, paid first hire, saved lineup and automatic skill");
            Debug.Log("DAY SKILLS PASS 8 helpers, crew selection, automatic assist, shortcut and passive team");
            TapDayButton(648, side + 446);
            yield return "Shop";
            Check(nightPage == NightPage.Shop && shopDishes[0] == 4 && game.DayDishCost(4) == 130, "First purchasable recipe");
            int beforeShop = game.coins;
            TapDayButton(556, shopTop + 305);
            Check(game.OwnsDayDish(4) && game.coins == beforeShop - game.DayDishCost(4) &&
                game.lastDayDish == game.dishes[4].id && game.DayMenu().Length == 6, "Buy recipe with coins");
            BuyShopDish(4);
            var purchase = Read(path);
            Check(purchase.menu[4] && purchase.coins == game.coins && purchase.lastDayDish == game.lastDayDish &&
                purchase.coins == beforeShop - game.DayDishCost(4), "Reloaded a single charge");
            yield return "ShopPurchased";
            TapDayButton(620, shopTop + 52);
            yield return "ShopLobby";
            TapDayButton(360, height / 2);
            AdvanceService(2.5f);
            Check(FirstGuest.orders[0] == 4, "First guest tries the newest recipe");
            yield return "ShopOrder";
            TapDayButton(646, RecipeTop + 35);
            yield return "ShopRecipe";
            FinishOrder();
            AdvanceService(121);
            Check(string.IsNullOrEmpty(game.lastDayDish) && game.OwnsDayDish(4), "Permanent unlock, one opening feature");
            // Exercise the longest recipe on a paid, late-game menu.
            game.coins = game.DayDishCost(59);
            yield return "RichLobby";
            TapDayButton(648, side + 446);
            yield return "ShopReturn";
            TapDayButton(360, shopTop + 202);
            yield return "ShopPremium";
            TapDayButton(548, shopTop + 202);
            yield return "ShopSpecialty";
            for (int page = 1; page <= 3; page++)
            {
                TapDayButton(590, shopTop + 916);
                Check(shopCategory == 2 && shopPage == page, "Shop category and pages");
                yield return "ShopPage" + page;
            }
            TapDayButton(556, shopTop + 805);
            Check(game.OwnsDayDish(59) && game.coins == 0, "Last page exact funds");
            yield return "ShopFinalPurchase";
            TapDayButton(620, shopTop + 52);
            yield return "FinalLobby";
            TapDayButton(360, height / 2);
            AdvanceService(2.5f);
            Check(FirstGuest.orders[0] == 59 && service.Hint(0).Length == 5, "Five ingredient featured recipe");
            yield return "LongOrder";
            TapDayButton(646, RecipeTop + 35);
            yield return "LongRecipe";
            FinishOrder();
            AdvanceService(121);
            Debug.Log("DAY SHOP PASS penalties, saved ledger, shop, purchase, menu and five-ingredient service");
            int original = game.floorStyles[0];
            for (int style = 1; style < Diner.Styles.Length; style++)
            {
                game.floorStyles[0] = style;
                yield return "NightStyle" + style;
                CheckKitchen(true);
                BeginService();
                yield return "DayStyle" + style;
                CheckKitchen(false);
                AdvanceService(120);
            }
            game.floorStyles[0] = original;
            Debug.Log("DAY KITCHEN PASS " + Diner.Styles.Length + " original room styles in daylight");
        }
    }
}
#endif
