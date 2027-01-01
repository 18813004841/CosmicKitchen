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
            var viewport = mainCamera.rect;
            var active = RenderTexture.active;
            var target = RenderTexture.GetTemporary(Screen.width, Screen.height, 24);
            var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            try
            {
                mainCamera.targetTexture = target;
                // The overlay canvas spans the display, including any side gutters.
                mainCamera.rect = new Rect(0,0,1,1);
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
                mainCamera.rect = viewport;
                RenderTexture.ReleaseTemporary(target);
                Destroy(image);
                Canvas.ForceUpdateCanvases();
            }
        }

        bool TryTapDayButton(float x, float y)
        {
            var events = EventSystem.current;
            var touch = new PointerEventData(events) {
                position = new Vector2(left + x * scale, GameViewport.SafeArea.yMax - y * scale)
            };
            var hits = new List<RaycastResult>();
            events.RaycastAll(touch, hits);
            return hits.Count > 0 && ExecuteEvents.Execute(hits[0].gameObject, touch, ExecuteEvents.pointerClickHandler);
        }

        void TapDayButton(float x, float y)
        {
            if (!TryTapDayButton(x,y))
                throw new InvalidOperationException($"No active button at {x}, {y}");
        }

        IEnumerable<string> DaySmokeStates()
        {
            void Check(bool ok, string label)
            {
                if (!ok) throw new InvalidOperationException(label);
            }
            void CloseReport()
            {
                Check(service?.Ended == true && nightPage == NightPage.Report, "Automatic daily settlement");
                LobbyBack();
                Check(service==null, "Report confirmation recorded the shift");
            }
            void TapOrderHint() => TapDayButton(495, RecipeTop + OrderHeader / 2);
            void TapOrderRow(int slot) => TapDayButton(350, RecipeTop + OrderHeader + (slot + .5f) * OrderRowHeight);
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
                if (tiles.Length != service.cells.Length) return false;
                for (int i = 0; i < tiles.Length; i++)
                    if (tiles[i] != service.cells[i]) return false;
                return true;
            }
            void CollectOrder()
            {
                Check(service.AtCounter && !service.Collecting,"Ready for manual delivery");
                if (FirstGuest.fries)
                {
                    if (service.Fries == 0)
                    {
                        if (service.FryTime < 0) Check(service.StartFrying(),"Start potato");
                        service.AdvanceFryer(service.ReadyTime);
                        Check(service.TakeFries(),"Take a portion");
                    }
                    Check(service.ServeFries(),"Serve fries");
                }
                foreach(int cx in FirstGuest.drink ? new[]{175,175,60} : new[]{60})
                {
                    if (service.Collecting) break;
                    float x=360+(cx-300)*CounterScale, y=CounterTop+58*CounterScale;
                    Check(ServicePointerDown(x,y),"Press counter");
                    if(counterTask!=0) service.Hold(counterTask,2f);
                    ServicePointerUp(x,y);
                }
                ResetRecipe();
                Check(service.Collecting,"All requested items completed");
                ScatterCash();
                cashClock += 1;
                for(int i=0;i<service.CoinCount;i++)
                {
                    if (service.CoinValue(i)==0) continue;
                    var point=CashPoint(i);
                    float x=point.x, y=point.y;
                    ServicePointerDown(x,y);
                    ServicePointerUp(x,y);
                }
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
                CollectOrder();
                Check(customer != FirstGuest, "Paid and advanced to the next guest");
            }
            void CheckKitchen(bool lobby)
            {
                Check(restaurant.gameObject.activeInHierarchy && groundFloor.gameObject.activeInHierarchy, "Original first floor");

                var expected = Texture("Suite0DayKitchen");
                Check((service == null) == lobby && groundFloor.detailWall.sprite.texture == expected &&
                    groundFloor.lip.sprite.texture == expected && groundFloor.rim.sprite.texture == expected,
                    "Daylight during service and in the lobby");
                Check(lobbyObjects.activeInHierarchy == lobby, "Lobby props hidden during service");
                Check(sky.enabled && sky.gameObject.activeInHierarchy &&
                    groundFloor.tables.Length == 3 && Array.TrueForAll(groundFloor.tables,
                        table => table.chair.enabled && table.chair.sprite.texture == Texture("CabinStools")),
                    "Live sky, furniture and stools");
            }

            Check(service == null && nightPage == NightPage.Lobby && game.daysClosed == 0, "Night opening");
            Check(!ServicePointerDown(360,450), "Lobby gestures bypass the order and cash handlers");
            ServicePointerMove(361,451);
            ServicePointerUp(361,451);
            Check(game.coins == 0 && game.roster.Count == 0 && ServiceDay == 1 &&
                Array.TrueForAll(dayTeam, hero => hero == null), "New restaurant starts alone");
            var opening = Read(path);
            Check(opening != null && opening.roster.Count == 0 && Array.TrueForAll(opening.dayCrew, string.IsNullOrEmpty),
                "No free helpers in initial save");
            yield return "Night";
            CheckKitchen(true);
            Check(Array.TrueForAll(lobbyStaff, actor => !actor.enabled), "Empty counter before recruitment");
            var stableHit = openSign.bounds;
            float restingWidth = openSign.art.bounds.size.x;
            var safeTop = GameViewport.SafeArea.yMax;
            var pointer = new Vector2(left+stableHit.center.x*scale,safeTop-stableHit.center.y*scale);
            TrackServicePointer(pointer,safeTop,true,false);
            yield return "LobbyPress";
            float pressedWidth = openSign.art.bounds.size.x;
            Check(pressedWidth<restingWidth && pressedWidth>restingWidth*.93f && openSign.bounds==stableHit,
                "Pressed artwork shrinks independently of the hit area");
            TrackServicePointer(pointer,safeTop,false,true);
            yield return "LobbyRelease";
            Check(openSign.art.bounds.size.x>pressedWidth,"Sign springs back on release");
            void TapProp(LobbyProp prop)
            {
                Check(nightPage == NightPage.Lobby && lobbyObjects.activeInHierarchy && prop.bounds.width>0,
                    "Visible lobby prop");
                TapDayButton(prop.bounds.center.x,prop.bounds.center.y);
            }
            TapProp(till);
            Check(nightPage==NightPage.Report,"Empty ledger");
            yield return "EmptyLedger";
            TapDayButton(622,(height-360)/2+55);
            yield return "BackFromLedger";
            nightPage=NightPage.Stations;
            yield return "Stations";
            LobbyBack();
            yield return "BackFromStations";
            float recruitTop = (height - RecruitHeight) / 2, poolTop = (height - 980) / 2;
            float crewButtons = (height - 874) / 2 + 786;
            TapProp(dormSign);
            Check(nightPage == NightPage.Pool && crewPage == 0 && chosen == null && game.coins == 0,
                "Dormitory is directly accessible from a new restaurant");
            yield return "LobbyDormitory";
            TapDayButton(635, poolTop + 51);
            Check(nightPage == NightPage.Lobby, "Close the dormitory to return to the restaurant");
            yield return "LobbyAfterPool";
            TapProp(dormSign);
            yield return "DormTabs";
            TapDayButton(360,(height-(game.roster.Count>0 && game.roster.Count<=3?684:980))/2+154);
            Check(nightPage == NightPage.Crew, "Counter schedule");
            yield return "Crew";
            TapDayButton(215, crewButtons);
            Check(nightPage == NightPage.Pool && crewPage == 0 && chosen == null, "Dormitory from the lineup");
            yield return "CrewDormitory";
            ServiceBack();
            Check(nightPage == NightPage.Crew, "Back from the dormitory restores the lineup");
            yield return "CrewAfterPool";
            TapDayButton(505, crewButtons);
            Check(nightPage == NightPage.Recruit, "Recruit from crew");
            yield return "Recruit";
            RecruitDayHelper();
            Check(nightPage == NightPage.Recruit && game.coins == 0 && game.roster.Count == 0 && newHelper == null,
                "Cannot recruit without paying");
            TapDayButton(190, recruitTop + 838);
            Check(nightPage == NightPage.Pool && crewPage == 0 && chosen == null, "Open dormitory without coins");
            yield return "Dormitory";
            Check(!TryTapDayButton(153, poolTop + 340) && !TryTapDayButton(603, poolTop + 829),
                "Empty dormitory has no card or next-page targets");
            Check(game.roster.Count == 0 && Array.TrueForAll(dayTeam, hero => hero == null) &&
                Read(path).roster.Count == 0, "No unowned heroes in the dormitory");
            TapDayButton(360, poolTop + 908);
            Check(nightPage == NightPage.Recruit, "Recruit from the dormitory");
            yield return "PoolToRecruit";
            TapDayButton(620, recruitTop + 52);
            yield return "Lobby";
            float shopTop = (height - 996) / 2;
            TapProp(menuBoard);
            Check(nightPage == NightPage.Shop && !game.OwnsDayDish(4), "Menu from the floor easel");
            yield return "ShopLocked";
            BuyShopDish(4);
            Check(game.coins == 0 && !game.OwnsDayDish(4), "No free recipe");
            TapDayButton(620, shopTop + 52);
            yield return "BeforeOpening";
            TapProp(openSign);
            Check(service != null && service.left == DayService.DurationSeconds && service.queue.Count == 0, "New day");
            Check(!ServicePointerDown(CellX(0), CellY(0)), "No stroke before the first order");
            Check(Resources.Load<AudioClip>("BounceBean-Full-Loop")?.length > 119, "Full day music imported");
            var homeTrack=HomeTrack();
            dayMusic=ServiceTrack();
            Check(homeTrack && homeTrack.name==(SpringFestival ? SpringHome : "PicnicOrbit"),"Lobby soundtrack");
            if(SpringFestival) Check(homeTrack.length>66 && homeTrack.length<67,"Spring piano recording");
            Check(dayMusic && dayMusic.samples>0 && dayMusic.name==
                (SpringFestival ? SpringDay : "BounceBean-Full-Loop"),"Service soundtrack");
            if(SpringFestival) Check(dayMusic.length>65 && dayMusic.length<66,"Spring service loop");
            foreach(string cueName in Enum.GetNames(typeof(Cue)))
                Check(Resources.Load<AudioClip>(cueName)?.samples > 0, "Sound imported: " + cueName);
            Check(Texture(GuestAtlas) && Texture(DukePortrait) && Texture("OrderPaw") && Texture("OrderPending"), "Day order artwork");
            yield return "Opening";
            CheckKitchen(false);
            AdvanceService(17);
            Check(service.queue.Count == 3, "Three arrivals");
            Check(service.assists == 0 && !service.shortcutReady && recipeSlot == 0 &&
                Array.TrueForAll(servingSkills, skill => skill.power == 0), "Solo service without bonuses");
            var first = service.queue[0];
            var waiting = service.queue[1];
            var grayShader = Resources.Load<Shader>("KitchenGrayscale");
            Check(grayShader && (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null ||
                grayShader.isSupported), "Guest and side order grayscale shader");
            first.noble = true;
            yield return "NobleWaiting";
            first.gotFries = true;
            yield return "NobleFriesDelivered";
            first.gotDrink = true;
            yield return "NobleBothDelivered";
            first.noble = first.gotFries = first.gotDrink = false;
            yield return "GuestsRestored";
            if (SpringFestival)
            {
                int[] faces={first.face,waiting.face,service.queue[2].face};
                first.face=0; waiting.face=1; service.queue[2].face=2;
                yield return "SpringGuestsA";
                first.face=3; waiting.face=4; service.queue[2].face=0;
                yield return "SpringGuestsB";
                first.face=faces[0]; waiting.face=faces[1]; service.queue[2].face=faces[2];
            }
            float patience = waiting.remaining;
            int wallet = game.coins;
            Drag(1);
            Release(1);
            Check(questionTime == 0 && stroke.Count == 0, "Single tap");
            Drag(1, 4, 3);
            Release(3);
            Check(questionTime > 0 && !Array.Exists(first.done, done => done) && game.coins == wallet,
                "Invalid stroke must show a question and keep the order intact");
            AdvanceService(.25f);
            yield return "Question";
            AdvanceService(1.75f);
            Check(waiting.remaining < patience && questionTime <= 0, "Waiting customer and feedback timers");

            yield return "OrderList";
            void TapStation(float cx, float hold=0)
            {
                float x=360+(cx-300)*CounterScale, y=CounterTop+58*CounterScale;
                Check(ServicePointerDown(x,y),"Tap equipment");
                if(hold>0)service.AdvanceFryer(hold);
                ServicePointerUp(x,y);
            }
            TapStation(550);
            Check(service.FryTime<0, "Releasing early cancels slicing");
            TapStation(550,service.SliceTime);
            service.AdvanceFryer(service.ReadyTime);
            TapStation(445);
            Check(service.Fries==1 && service.FryerPortions==2,"One tap takes one of three portions");
            yield return "FriesBatch";
            TapOrderRow(2);
            Check(recipeSlot == 2 && !showRoute, "Select the last dish on the ticket");
            TapOrderHint();
            Check(showRoute && service.Hint(recipeSlot) != null, "Hint for selected dish");
            yield return "OrderHint";
            TapOrderRow(0);
            Check(recipeSlot == 0 && !showRoute, "Selecting a different row clears the old hint");

            // Cook the ramen, salad and burger manually to earn the first coins.
            Drag(0, 1, 2, 5, 4, 3, 6);
            Check(!Array.Exists(first.done, done => done) && game.coins == wallet, "No serving before release");
            yield return "Day";
            var openingBoard = (int[])service.cells.Clone();
            Release(6);
            Check(dishFlights.Count == 3, "One flight per dish");
            AdvanceService(.24f);
            yield return "DishFlight";
            CollectOrder();
            Check(!SameBoard(openingBoard), "Combined order refreshes the grid on payment");
            Check(service.served == 1 && service.queue[0] == waiting && game.coins == wallet + first.price + first.QuantityBonus,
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
                    Check(recipeSlot == i + 1 && waiting.done[i], "Advance to the next unfinished row");
                    yield return "PartialOrder";
                }
            }
            CollectOrder();
            Check(!SameBoard(secondBoard) && game.DrawPrice == 500 && game.coins < game.DrawPrice &&
                game.roster.Count == 0 && service.served == 2 && service.earned == first.price + first.QuantityBonus + waiting.price + waiting.QuantityBonus,
                "Only completing the second order refreshes the grid, still saving for the first hire");
            yield return "SecondOrder";

            ServiceBack();
            float remaining = service.left, cooldown = service.assistLeft;
            AdvanceService(5);
            Check(servicePaused && service.left == remaining && service.assistLeft == cooldown, "Pause");
            yield return "Paused";
            float audioY=(height-PauseHeight)/2+264;
            bool hadEffects=effectsEnabled, hadMusic=musicEnabled;
            TapDayButton(280,audioY);
            Check(effectsEnabled!=hadEffects && musicEnabled==hadMusic && servicePaused,"Toggle effects independently");
            TapDayButton(578,audioY);
            Check(effectsEnabled!=hadEffects && musicEnabled!=hadMusic && servicePaused,"Toggle music independently");
            TapDayButton(150,audioY);
            TapDayButton(450,audioY);
            Check(effectsEnabled==hadEffects && musicEnabled==hadMusic && servicePaused,"Restore audio from labels");
            ServiceBack();
            Check(!servicePaused, "Resume");
            var departing = FirstGuest;
            int beforeFee = game.coins;
            AdvanceService(departing.remaining);
            Check(service.lost == 1 && service.penalty == Math.Min(beforeFee,departing.basePrice) &&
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
            Drag(0, 1);
            var shift = service;
            AdvanceService(service.left);
            Release(shift.GridSize + 1);
            Check(service?.Ended == true && nightPage == NightPage.Report && stroke.Count == 0 &&
                game.daysClosed == 0 && ReportServed == shift.served && ReportLost == shift.lost &&
                ReportLost > 0 && ReportEarned == shift.earned && ReportPenalty == shift.penalty &&
                game.coins == wallet + shift.NetEarned, "Closing and daily totals");
            var saved = Read(path);
            Check(saved != null && saved.daysClosed == 0 && saved.coins == game.coins, "Unconfirmed settlement");
            Check(reportTime==0, "Receipt starts at the first frame");
            for (int frame=0; frame<30; frame++)
            {
                yield return $"Receipt-{frame:00}";
                AdvanceService(.04f);
            }
            AdvanceService(.01f);
            Check(reportTime==ReportDuration && game.coins==saved.coins && game.daysClosed==0,
                "Receipt animation leaves saved totals unchanged");
            yield return "AfterClosing";
            BeginService();
            AdvanceService(DayService.DurationSeconds+1);
            Check(service?.Ended == true && nightPage == NightPage.Report && game.daysClosed == 0,
                "Cannot start another shift through the settlement");
            CheckKitchen(false);
            Check(!ServicePointerDown(CellX(0), CellY(0)), "Settlement blocks the board");
            TapDayButton(360, ReportTop + ReportBonusHeight + 655);
            Check(service == null && nightPage == NightPage.Lobby, "Return to restaurant after closing");
            saved = Read(path);
            Check(saved.daysClosed == 1 && saved.lastServed == shift.served && saved.lastLost == shift.lost,"Saved settlement");
            yield return "AfterSettlement";
            TapProp(trophyCase);
            Check(nightPage==NightPage.Awards && game.CanClaim(0),"First opening medal");
            yield return "Achievements";
            float journal=Mathf.Min(height-24,1220);
            TapDayButton(590,(height-journal)/2+181);
            Check(chestPreview && !game.ChestReady,"Preview locked chest");
            yield return "ChestPreview";
            TurnAwards(1);
            TapDayButton(360,height/2+235);
            Check(!chestPreview && awardPage==0 && game.coins==saved.coins,"Dismiss without reward or page turn");
            yield return "ChestDismissed";
            TapDayButton(607,(height+journal)/2-62);
            yield return "MoreMedals";
            TapDayButton(607,(height+journal)/2-62);
            Check(awardPage==2,"Reach rank medals");
            yield return "RankMedals";
            ServiceBack();
            yield return "CloseMedals";
            TapProp(friendSign);
            Check(friendsOpen, "Lobby trophy opens friend board");
            yield return "FriendBoard";
            TapDayButton(649,height/2-405);
            Check(!friendsOpen && nightPage==NightPage.Lobby,"Close friend board to lobby");
            yield return "AfterFriendBoard";
            TapProp(till);
            Check(nightPage == NightPage.Report && game.daysClosed == 1 && game.coins == saved.coins &&
                game.lastEarned == shift.earned && game.lastPenalty == shift.penalty,
                "Review from the cash register does not charge or pay twice");
            yield return "Report";
            float reportBackY=ReportTop+ReportBonusHeight+622;
            bool stacked=reportBackY+160<=height;
            TapDayButton(stacked?360:227,reportBackY+(stacked?115:33));
            Check(friendsOpen,"Ledger opens friend board");
            yield return "LedgerFriendBoard";
            TapDayButton(649,height/2-405);
            Check(!friendsOpen && nightPage==NightPage.Report && game.daysClosed==1 &&
                game.coins==saved.coins,"Friend board preserves ledger and balance");
            yield return "LedgerRestored";
            TapDayButton(360, ReportTop + ReportBonusHeight + 655);
            Check(nightPage == NightPage.Lobby, "Dismiss the ledger");
            yield return "Closed";
            CheckKitchen(true);
            TapProp(dormSign);
            Check(nightPage == NightPage.Pool && crewPage == 0 && chosen == null,
                "The dormitory stays accessible when the ledger appears");
            yield return "ClosedDormitory";
            TapDayButton(360, poolTop + 908);
            Check(nightPage == NightPage.Recruit && game.coins == saved.coins, "Recruit from the lobby dormitory");
            yield return "RecruitAgain";
            TapDayButton(206, recruitTop + 663);
            var firstHire = newHelper;
            var firstDraw = draws;
            Check(nightPage == NightPage.Result && firstHire != null && firstDraw?.Length == 1 &&
                firstDraw[0].hero == firstHire && firstDraw[0].points == 0 && DrawGrade == 0 &&
                game.DayGrade(firstHire) == 0 && drawTime == 0 &&
                game.coins == saved.coins - game.DrawPrice, "Recruit and debit before the reveal");
            AdvanceDayRecruitment(.10f);
            RecruitDayHelper();
            Check(draws == firstDraw && drawTime > 0 && drawTime < TurnEdge && game.roster.Count == 1 &&
                game.coins == saved.coins - game.DrawPrice && Read(path).coins == game.coins,
                "Recruiting again during the flip cannot charge twice");
            yield return "RecruitBack";
            AdvanceDayRecruitment(.39f);
            Check(drawTime > TurnEdge && drawTime < DrawReady, "Card flips before the result controls appear");
            yield return "RecruitFlip";
            AdvanceDayRecruitment(.41f);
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
            TapDayButton(215, crewButtons);
            yield return "OneResident";
            Check(!TryTapDayButton(153, height / 2) && !TryTapDayButton(567, height / 2),
                "Only the recruited employee has a touch target");
            TapDayButton(360, height / 2);
            Check(chosen == firstHire, "First employee centered in the dormitory");
            yield return "OnlyHero";
            TapDayButton(670, poolTop + 275);
            Check(chosen == firstHire && zoomHero == null, "Single resident arrow cannot open the card");
            ServiceBack();
            ServiceBack();
            yield return "ReturnToLineup";
            TapDayButton(620, (height - 874) / 2 + 52);
            yield return "Ready";
            Check(lobbyStaff[0].sprite == lobbyPortraits["Luma"], "Hired chef visible");
            TapProp(openSign);
            Check(ServiceDay == 2 && service.queue.Count == 0 && service.left == DayService.DurationSeconds, "Second morning");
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
            AdvanceService(DayService.DurationSeconds+1);
            Check(service?.Ended == true && nightPage == NightPage.Report && game.daysClosed == 1 &&
                ReportEarned == shift.earned && ReportLost == shift.lost && ReportPenalty == shift.penalty,
                "Second closing replaces the previous report");
            AdvanceService(.35f);
            yield return "ReceiptSkip";
            TapDayButton(360,height/2);
            Check(reportTime==ReportDuration && service?.Ended==true,"Tap reveals totals without leaving the board");
            yield return "SecondSettlement";
            ServiceBack();
            Check(nightPage == NightPage.Lobby, "Back from settlement");
            // Exercise every helper with the isolated test save.
            var rng = new System.Random(42);
            game.coins = 200 * game.DrawPrice;
            while (game.roster.Count < 8 && game.coins >= game.DrawPrice) game.Draw(rng);
            Check(game.roster.Count == 8 && game.roster.TrueForAll(hero => game.DayGrade(hero) == 0),
                "All eight helpers start at common quality");
            foreach (var hero in game.roster) hero.dayPoints = 0;
            Employee Hero(string id) => game.roster.Find(hero => hero.id == id);
            Check(game.EquipHelper(Hero("AuntGu"), 0) && game.EquipHelper(Hero("Luma"), 1) &&
                game.EquipHelper(Hero("Yan"), 2), "Three hired assistants");
            if (SpringFestival)
            {
                foreach (var id in new[]{"Luma","Yan","Jinjin","Bobo"})
                    Check(lobbyPortraits[id].texture==Texture(StaffAtlasA),"Spring staff portrait "+id);
                foreach (var id in new[]{"AuntGu","Motuan","Rongqiu","Taoyu"})
                    Check(lobbyPortraits[id].texture==Texture(StaffAtlasB),"Spring staff portrait "+id);
            }
            yield return "OriginalCrew";
            int beforeRepeats = game.coins;
            TapProp(dormSign);
            yield return "DormTabs";
            TapDayButton(562,(height-(game.roster.Count>0 && game.roster.Count<=3?684:980))/2+154);
            Check(nightPage == NightPage.Recruit, "Recruit with a full lineup");
            yield return "RecruitFull";
            TapDayButton(206, recruitTop + 663);
            AdvanceDayRecruitment(.90f);
            var repeat = draws;
            Check(nightPage == NightPage.Result && repeat?.Length == 1 && repeat[0].hero == firstHire &&
                repeat[0].points == 1 && firstHire.dayPoints == 1 && game.roster.Count == 8 &&
                game.coins == beforeRepeats - game.DrawPrice, "Duplicate grants points once");
            yield return "DuplicateResult";
            TapDayButton(360, height / 2 + 415);
            Check(nightPage == NightPage.Result && draws != repeat && drawTime == 0 &&
                draws[0].hero == firstHire && draws[0].points == 1, "Repeat draw restarts the reveal");
            AdvanceDayRecruitment(.90f);
            var repeated = Read(path);
            Check(game.coins == beforeRepeats - 2 * game.DrawPrice && firstHire.dayPoints == 2 &&
                repeated.coins == game.coins && repeated.roster.Count == 8 &&
                repeated.roster.Find(hero => hero.id == firstHire.id).dayPoints == firstHire.dayPoints &&
                dayTeam[0] == Hero("AuntGu") && dayTeam[1] == firstHire && dayTeam[2] == Hero("Yan"),
                "Two paid repeats persist without changing the lineup");
            yield return "DuplicateAgain";
            for (int i = 2; i < game.RequiredShards(firstHire); i++)
            {
                RecruitDayHelper();
                AdvanceDayRecruitment(.90f);
            }
            Check(firstHire.dayPoints == 10 && game.DayGrade(firstHire) == 0 &&
                game.coins == beforeRepeats - 10 * game.DrawPrice, "Ten duplicates await manual upgrade");
            yield return "UpgradeDraw";
            TapDayButton(596, height / 2 + 415);
            Check(nightPage == NightPage.Pool && chosen == firstHire && draws == null, "Open upgrade from duplicate");
            int upgradeCost = game.DayUpgradeCost(firstHire), beforeUpgrade = game.coins;
            game.coins = upgradeCost - 1;
            yield return "UpgradeShort";
            Check(!game.CanUpgradeDayHero(firstHire), "Short by one coin");
            game.coins = beforeUpgrade;
            yield return "UpgradeReady";
            TapDayButton(50, poolTop + 275);
            Check(chosen == Hero("Taoyu") && crewPage == 1 && zoomHero == null, "Previous wraps to last resident");
            yield return "UpgradeLastHero";
            TapDayButton(670, poolTop + 275);
            Check(chosen == firstHire && crewPage == 0 && game.coins == beforeUpgrade, "Next wraps without spending");
            // Cycle all festival portraits before capturing the first hero again.
            if(SpringFestival)
            {
                for(int i=0;i<8;i++)
                {
                    yield return "SpringUpgrade"+chosen.id;
                    TapDayButton(670,poolTop+275);
                }
                Check(chosen==firstHire,"Spring card carousel wraps");
            }
            yield return "UpgradeFirstHero";
            TapDayButton(475, poolTop + 909);
            var upgraded = Read(path);
            var trained = upgraded.roster.Find(hero => hero.id == firstHire.id);
            Check(upgraded.coins == beforeUpgrade - upgradeCost && trained.dayPoints == 0 &&
                trained.dayLevel == 2 && game.DaySkills()[1].power == 35, "Paid upgrade saved with stronger skill");
            yield return "UpgradePaid";
            int paidLevel = firstHire.dayLevel;
            firstHire.dayLevel = game.rules.qualityNames.Length;
            yield return "UpgradeMax";
            Check(game.DayUpgradeCost(firstHire) == 0 && !game.CanUpgradeDayHero(firstHire), "Final grade");
            firstHire.dayLevel = paidLevel;
            TapDayButton(DetailCardX + DetailCardWidth / 2, poolTop + 245);
            AdvanceDayRecruitment(CardOpenTime);
            Check(zoomHero == firstHire && zoomTime >= CardOpenTime, "Enlarge the upgraded hero card");
            if(SpringFestival)
            {
                for(int i=0;i<8;i++)
                {
                    yield return "SpringZoom"+chosen.id;
                    TapDayButton(670,height/2-24);
                }
                Check(zoomHero==firstHire,"Spring zoom carousel wraps");
            }
            yield return "HeroZoom";
            TapDayButton(670, height / 2 - 24);
            Check(chosen == Hero("Yan") && zoomHero == chosen && !zoomClosing, "Next card stays enlarged");
            yield return "HeroZoomNext";
            TapDayButton(50, height / 2 - 24);
            Check(zoomHero == firstHire && chosen == firstHire && !zoomClosing, "Previous card stays enlarged");
            yield return "HeroZoomPrevious";
            TapDayButton(50, height / 2 - 24);
            yield return "HeroZoomLast";
            TapDayButton(360, height / 2);
            AdvanceDayRecruitment(CardCloseTime + .01f);
            Check(zoomHero == null && chosen == Hero("Taoyu") && crewPage == 1, "Collapse keeps browsed hero");
            yield return "UpgradeAfterZoom";
            TapDayButton(670, poolTop + 275);
            yield return "UpgradeBeforeBack";
            TapDayButton(360, poolTop + 245);
            AdvanceDayRecruitment(CardOpenTime);
            yield return "HeroZoomBack";
            ServiceBack();
            AdvanceDayRecruitment(CardCloseTime + .01f);
            Check(zoomHero == null && chosen == firstHire, "Back first collapses the zoom");
            yield return "HeroZoomClosed";
            ServiceBack();
            yield return "UpgradedPool";
            ServiceBack();
            yield return "UpgradeReturned";
            TapDayButton(206, recruitTop + 663);
            AdvanceDayRecruitment(.90f);
            Check(DrawGrade == 0 && newHelper == firstHire && game.DayGrade(firstHire) == 1 &&
                firstHire.dayPoints == 1, "Repeat shows a common card without resetting upgraded hero");
            yield return "UpgradedDuplicate";
            TapDayButton(122, height / 2 + 415);
            Check(nightPage == NightPage.Recruit, "Return to recruitment after a repeat draw");
            yield return "RecruitReturned";
            TapDayButton(190, recruitTop + 838);
            Check(nightPage == NightPage.Pool && crewPage == 0 && newHelper == null, "Pool after recruitment");
            yield return "OwnedPool";
            TapDayButton(603, poolTop + 829);
            Check(crewPage == 1 && chosen == null, "Second page of the full dormitory");
            yield return "DormitoryPage2";
            TapDayButton(117, poolTop + 829);
            Check(crewPage == 0, "Return to the first dormitory page");
            yield return "DormitoryFirstPage";
            TapDayButton(567, poolTop + 622);
            Check(chosen == Hero("Motuan") && !OnDayTeam(chosen), "View a real reserve from the pool");
            yield return "ReserveHero";
            TapDayButton(180, poolTop + 909);
            Check(nightPage == NightPage.Place && incomingHelper == Hero("Motuan"), "Place from the pool");
            yield return "PoolPlacement";
            ServiceBack();
            Check(nightPage == NightPage.Pool && chosen == Hero("Motuan") && dayTeam[0] == Hero("AuntGu"),
                "Cancel replacement without changing the team");
            yield return "ReserveHeroReturn";
            ServiceBack();
            Check(nightPage == NightPage.Pool && chosen == null, "Back to the owned dormitory");
            yield return "OwnedPoolReturn";
            ServiceBack();
            Check(nightPage == NightPage.Recruit && chosen == null, "Close hero details and pool");
            yield return "RecruitAfterPool";
            int batchBalance=game.coins;
            TapDayButton(510,recruitTop+667);
            Check(nightPage==NightPage.Result && draws?.Length==10 &&
                Read(path).coins==batchBalance-10*game.DrawPrice,"Ten helpers charged once before animation");
            var batch=draws;
            AdvanceDayRecruitment(.23f);
            RecruitDayHelper(10);
            Check(draws==batch,"No additional draw during batch flip");
            yield return "BatchFlip";
            for(int i=0;i<batch.Length;i++)
            {
                if(batch[i].points!=0) continue;
                Check(drawIndex==i && newHelper==batch[i].hero,"Only new partners appear in draw order");
                AdvanceDayRecruitment(.65f);
                RecruitDayHelper(10);
                Check(draws==batch && drawIndex==i,"Cannot pay again while showing a new partner");
                AdvanceDayRecruitment(2.4f);
            }
            Check(DrawSummary && game.coins==batchBalance-10*game.DrawPrice,"One charge for all reveals");
            AdvanceDayRecruitment(.8f);
            yield return "BatchResults";
            TapDayButton(232,(height-BatchHeight)/2+218);
            Check(batchFocus==1 && draws==batch,"Inspect skill without another draw");
            yield return "BatchSkill";
            TapDayButton(504,(height-BatchHeight)/2+786);
            Check(draws!=batch && draws?.Length==10 && game.coins==batchBalance-20*game.DrawPrice,
                "Repeat ten draws from summary");
            if(RevealingBatch) ServiceBack();
            Check(DrawSummary,"Back skips to the summary");
            ServiceBack();
            Check(nightPage==NightPage.Recruit && draws==null,"Leave batch summary");
            yield return "RecruitAfterBatch";
            TapDayButton(620, recruitTop + 52);
            Check(nightPage == NightPage.Lobby, "Close recruitment");
            foreach (var hero in game.roster) hero.dayPoints = 0;
            game.coins = beforeRepeats;
            Save();
            yield return "CrewRestored";
            TapProp(dormSign);
            yield return "DormTabs";
            TapDayButton(360,(height-(game.roster.Count>0 && game.roster.Count<=3?684:980))/2+154);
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
            TapDayButton(620, (height - 874) / 2 + 52);
            yield return "ActiveLobby";
            TapProp(openSign);
            AdvanceService(2.5f);
            yield return "ActiveDay";
            Check(service.shortcutReady && service.Hint(0).Length == 2, "Automatic shortcut");
            TapOrderHint();
            Check(showRoute, "Two-step route preview");
            yield return "Shortcut";
            var pair = service.Hint(0);
            var target = FirstGuest;
            Drag(pair);
            Check(!target.done[0] && service.shortcutLeft == 0, "Shortcut waits for release");
            Release(pair[1]);
            Check(target.done[0] && !service.shortcutReady && service.shortcutLeft == game.SkillFor(dayTeam[0]).power,
                "Shortcut cooked a dish");
            AdvanceService(.62f);
            yield return "ShortcutFlight";
            var route = service.Hint(1);
            Drag(route);
            AdvanceService(1.88f);
            Check(service.assistLeft == 0 && service.assists == 0 && !target.done[1] && stroke.Count == 3,
                "Automatic assist waits for release");
            Release(route[2]);
            Check(target.done[1] && !target.done[2], "Player stroke completes first");
            var beforeAutoBoard = (int[])service.cells.Clone();
            int beforeAssist = game.coins;
            AdvanceService(.21f);
            yield return "AssistReveal";
            AdvanceService(.41f);
            Check(service.flyingTo == target.id && !target.done[2], "Assist travels before serving");
            yield return "AssistFlight";
            AdvanceService(.18f);
            yield return "AssistHit";
            AdvanceService(.12f);
            int due=service.CounterPrice;
            CollectOrder();
            Check(!SameBoard(beforeAutoBoard) && service.assists == 1 && target.done[2] && service.assistLeft > 0 && service.shortcutLeft > 0 &&
                game.coins == beforeAssist + due && Read(path).coins == game.coins && paymentTime > 0,
                "Automatic last dish, payment, save and separate cooldowns");
            yield return "AutoPayment";
            AdvanceService(6);
            Check(service.streak == 1 && service.NextPrice == FirstGuest.price + FirstGuest.QuantityBonus + (FirstGuest.basePrice * game.SkillFor(dayTeam[2]).power + 50) / 100 + (FirstGuest.drink && service.day>=4?(FirstGuest.basePrice+2)/5:0),
                "Next order streak preview");
            yield return "Streak";
            AdvanceService(DayService.DurationSeconds+1);
            CloseReport();
            Check(game.EquipHelper(Hero("Rongqiu"), 0) && game.EquipHelper(Hero("Taoyu"), 1) &&
                game.EquipHelper(Hero("AuntGu"), 2), "Passive lineup");
            nightPage = NightPage.Crew;
            yield return "PassiveCrew";
            nightPage = NightPage.Lobby;
            yield return "PassiveLobby";
            BeginService();
            while (FirstGuest==null) AdvanceService(.05f);
            AdvanceService(.62f-(service.firstArrival-service.left));
            yield return "WelcomeFlight";
            AdvanceService(1.18f);
            yield return "AttractFlight";
            AdvanceService(service.left-103);
            yield return "PassiveDay";
            var rear = service.queue[1];
            float beforeTea = rear.remaining;
            var teaRoute = service.Hint(0);
            Drag(teaRoute);
            Release(teaRoute[2]);
            Check(rear.remaining > beforeTea && service.assists == 0 && !service.shortcutReady, "Passive effects");
            AdvanceService(.62f);
            yield return "TeaFlight";
            // The first guest can change during the tea animation.
            int teaSlot = recipeSlot;
            var duringTea = service.Hint(teaSlot);
            var teaGuest = FirstGuest;
            Check(duringTea != null && !teaGuest.done[teaSlot], "Pending dish during tea");
            Drag(duringTea);
            yield return "TeaStroke";
            Release(duringTea[duringTea.Length - 1]);
            Check(teaGuest.done[teaSlot], "Can connect ingredients during tea");
            AdvanceService(DayService.DurationSeconds+1);
            CloseReport();
            Check(game.EquipHelper(Hero("Luma"), 2), "Move chef to third slot");
            yield return "MovedChef";
            Check(lobbyStaff[2].sprite == lobbyPortraits["Luma"], "Retained chef binding after swap");
            Debug.Log("DAY RECRUIT PASS empty start, solo service, paid first hire, saved lineup and automatic skill");
            Debug.Log("DAY SKILLS PASS 8 helpers, crew selection, automatic assist, shortcut and passive team");
            TapProp(menuBoard);
            yield return "Shop";
            Check(nightPage == NightPage.Shop && shopDishes[0] == 4 && game.DayDishCost(4) == 1200 &&
                game.DayDishPrice(4) == 60, "First purchasable recipe");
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
            TapProp(openSign);
            AdvanceService(2.5f);
            Check(FirstGuest.orders[0] == 4, "First guest tries the newest recipe");
            yield return "ShopOrder";
            TapOrderHint();
            yield return "ShopRecipe";
            FinishOrder();
            AdvanceService(DayService.DurationSeconds+1);
            CloseReport();
            Check(string.IsNullOrEmpty(game.lastDayDish) && game.OwnsDayDish(4), "Permanent unlock, one opening feature");
            // Exercise the longest recipe on a paid, late-game menu.
            game.coins = game.DayDishCost(59);
            yield return "RichLobby";
            TapProp(menuBoard);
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
            TapProp(openSign);
            AdvanceService(2.5f);
            Check(FirstGuest.orders[0] == 59 && service.Hint(0).Length == 5, "Five ingredient featured recipe");
            yield return "LongOrder";
            TapOrderHint();
            yield return "LongRecipe";
            FinishOrder();
            AdvanceService(DayService.DurationSeconds+1);
            CloseReport();
            Debug.Log("DAY SHOP PASS penalties, saved ledger, shop, purchase, menu and five-ingredient service");
            yield return "ShopSettlementLobby";
            CheckKitchen(true);

            // Check both optional income rows against the two real tickets and the wallet.
            Check(game.EquipHelper(Hero("Yan"), 0) && game.EquipHelper(Hero("Jinjin"), 2),
                "Equip promotion and streak for the daily report");
            int openingBalance = game.coins;
            BeginService();
            AdvanceService(17);
            shift = service;
            if (SpringFestival) yield return "SpringPromotion";
            int baseSales = service.queue[0].basePrice + service.queue[1].basePrice;
            FinishOrder();
            FinishOrder();
            AdvanceService(DayService.DurationSeconds+1);
            AdvanceService(ReportDuration);
            yield return "BonusSettlement";
            CloseReport();
            Check(game.lastServed == 2 && game.lastPromotion > 0 && game.lastStreak > 0 &&
                game.lastEarned == baseSales + game.lastPromotion + game.lastStreak + shift.quantityEarned + shift.drinkEarned &&
                game.coins == openingBalance + game.lastEarned - game.lastPenalty,
                "Bonuses included once in daily income");
            Check(game.EquipHelper(Hero("Bobo"),0),"Equip soothing helper");
            BeginService();
            AdvanceService(2.5f);
            AdvanceService(FirstGuest.remaining - FirstGuest.patience*.21f);
            yield return "PatienceWarning";
            AdvanceService(FirstGuest.remaining+.62f);
            Check(FirstGuest.soothed,"Soothe at zero");
            yield return "SootheFlight";
            AdvanceService(.41f);
            yield return "SootheHit";
            AdvanceService(.25f);
            yield return "SootheRecovered";
            AdvanceService(DayService.DurationSeconds+1);
            CloseReport();

            foreach(var lineupIds in new[] {
                new[] { "Bobo", "Yan", "Jinjin" },
                new[] { "Rongqiu", "Taoyu", "AuntGu" },
                new[] { "Motuan", "Luma", "Jinjin" }
            })
            {
                for(int i=0;i<lineupIds.Length;i++)
                    Check(dayTeam[i]?.id == lineupIds[i] || game.EquipHelper(Hero(lineupIds[i]),i),
                        "Place " + lineupIds[i]);
                yield return "LobbyWith" + lineupIds[0];
                for(int i=0;i<lineupIds.Length;i++)
                    Check(lobbyStaff[i].sprite == lobbyPortraits[lineupIds[i]], "Portrait " + lineupIds[i]);
            }

            yield return "TrophyLobby";
            TapProp(trophyCase);
            yield return "AwardRewards";
            int balance=game.coins;
            int medalId=awardOrder[0];
            float awardTop=(height-journal)/2;
            TapDayButton(204,awardTop+255+(journal-352)/3-43);
            Check(Read(path).coins==balance+Diner.Awards[medalId].reward && !game.CanClaim(medalId),"Claim medal and save");
            yield return "AwardClaimed";
            Check(game.ChestReady,"Milestone reached");
            TapDayButton(586,awardTop+175);
            Check(chestPreview && game.NextChest==1 && game.coins==balance+Diner.Awards[medalId].reward,"Preview before payout");
            yield return "ChestReady";
            TapDayButton(360,height/2+235);
            Check(!chestPreview && Read(path).NextChest==2 && game.coins==balance+Diner.Awards[medalId].reward+10000,"Claim milestone and save");
            yield return "ChestClaimed";
            ServiceBack();

            // Start a second, isolated fixture so the ten-pull has both new hires and duplicates.
            game.roster.Clear();
            dayTeam=game.BindDayCrew();
            game.coins=game.DrawPrice*10;
            nightPage=NightPage.Recruit;
            RecruitDayHelper(10);
            Check(RevealingBatch && game.coins==0 && game.roster.Count>=2,"Fresh ten-pull");
            AdvanceDayRecruitment(.28f);
            yield return "PartnerBack";
            AdvanceDayRecruitment(.14f);
            yield return "PartnerTurning";
            AdvanceDayRecruitment(.39f);
            yield return "PartnerFront";
            int shown=drawIndex;
            TapDayButton(360,height/2+375);
            Check(RevealingBatch && drawIndex>shown && newHelper!=draws[shown].hero,"Next unique partner");
            AdvanceDayRecruitment(.83f);
            yield return "NextPartner";
            ServiceBack();
            AdvanceDayRecruitment(.8f);
            Check(DrawSummary && game.coins==0 && Read(path).roster.Count==game.roster.Count,"Skip preserves rewards");
            yield return "PartnerSummary";

            draws=null;
            nightPage=NightPage.Stations;
            game.coins=Diner.MenuEditorCost;
            for(int i=0;i<game.dishes.Length && game.ListedCount()<11;i++) game.menu[i]=true;
            float editorY=(height-Mathf.Min(1050,height-16))/2+945;
            yield return "MenuEditor";
            TapDayButton(535,editorY);
            Check(game.menuEditor && game.coins==0 && Read(path).menuEditor,"Buy menu editor");
            yield return "MenuEditorOwned";
            TapDayButton(535,editorY);
            Check(nightPage==NightPage.Shop && game.ListedCount()==11,"Manage menu");
            yield return "EditableMenu";
            TapDayButton(560,shopTop+317);
            Check(game.ListedCount()==10 && !game.Listed(4) && Read(path).unlistedDishes[4],"Remove dish and save");
            yield return "MenuMinimum";
            Check(!TryTapDayButton(560,shopTop+442) && game.ListedCount()==10,"Disable further removals");
            TapDayButton(560,shopTop+317);
            Check(game.ListedCount()==11 && game.Listed(4) && !Read(path).unlistedDishes[4],"Restore dish and save");
            yield return "MenuRestored";
        }
    }
}
