using System;
using System.Collections.Generic;
using UnityEngine;

namespace CosmicKitchen
{
    public sealed partial class RestaurantMainScene
    {
        DayService service;
        DaySkill[] servingSkills;
        readonly List<int> stroke = new List<int>(16);
        bool servicePaused, showRoute, missedCell;
        int strokeGuest, recipeSlot, payment, departureFee, finger = -1;
        float questionTime, paymentTime, departureTime, pointerX, pointerY;
        DayGuest FirstGuest => service != null && service.queue.Count > 0 ? service.queue[0] : null;

        float lastTutorialInput;
        float pulseStart;
        TutorialAction pulseAction;
        void UpdateIdlePulse()
        {
            var action = pressed || counterTask != 0 || stroke.Count > 0
                ? TutorialAction.None : Tutorial.WeakAction(service, TutorialIdle);
            if (action == pulseAction) return;
            pulseAction = action;
            pulseStart = cashClock;
        }

        float TutorialIdle => cashClock - lastTutorialInput;
        TutorialAction CurrentGuide => Unlocking || servicePaused || pressed || counterTask != 0 || stroke.Count > 0
            ? TutorialAction.None : Tutorial.NextAction(service, TutorialIdle);

        void BeginService()
        {
            if (service != null || nightPage != NightPage.Lobby) return;
            servingSkills = Tutorial.Crew ? game.DaySkills() : new DaySkill[dayTeam.Length];
            service = new DayService(game, Tutorial, servingSkills,
                daySmoke ? new System.Random(246) : new System.Random());
            service.flightDuration = SkillFlight;
            dishFlights.Clear();
            service.DishesCompleted += LaunchDishes;
            service.TrayLoaded+=()=>{ trayFlight=cashClock; PlayCue(Cue.FriesLift); };
            service.SideDelivered+=(slot,drink)=>{
                if(drink) { drinkTarget=slot; serveDrinkFlight=cashClock; }
                else { friesTarget=slot; serveFlight=cashClock; }
                PlayCue(Cue.ServeOrder);
            };
            vacuumTrail.Clear();
            drops.Clear();
            receipts.Clear();
            cashClock = noticeUntil = coinLanding = 0;
            friesTarget=drinkTarget=0;
            trayFlight = serveFlight = serveDrinkFlight = -1;
            pulseAction = TutorialAction.None;
            servicePaused = false;
            paymentTime = departureTime = 0;
            ResetRecipe();
            if (game.pendingCounterUnlock)
            {
                game.pendingCounterUnlock = false;
                StartUnlock(Tutorial.NewFeature);
                Save();
            }
        }

        void ResetRecipe()
        {
            if (Tutorial.ShowHand || cashClock == 0) lastTutorialInput = cashClock;
            bool sweeping = counterTask < 0 && service.Collecting;
            if (counterTask != DayService.Pour && counterTask != PotatoTap) CancelServiceStroke();
            if (sweeping) counterTask = -1;
            showRoute = false;
            questionTime = 0;
            recipeSlot = FirstGuest == null ? 0 : Math.Max(0, Array.IndexOf(FirstGuest.done, false));
        }

        void AdvanceService(float dt)
        {
            if (service == null || servicePaused) return;
            cashClock += dt;
            for (int i = dishFlights.Count - 1; i >= 0; i--)
                if (cashClock - dishFlights[i].start >= DishTravel + .16f || dishFlights[i].guest != FirstGuest)
                    dishFlights.RemoveAt(i);
            if (coinLanding>0 && cashClock>=coinLanding)
            {
                coinLanding=0;
                PlayCue(Cue.CoinDrop);
            }
            for(int i=receipts.Count-1;i>=0;i--)
                if(cashClock-receipts[i].start>.42f) receipts.RemoveAt(i);
            if (service.Ended)
            {
                reportTime = Math.Min(ReportDuration, reportTime + dt);
                return;
            }
            var before = FirstGuest;
            questionTime = Math.Max(0, questionTime - dt);
            paymentTime = Math.Max(0, paymentTime - dt);
            departureTime = Math.Max(0, departureTime - dt);
            int assists = service.assists, previous = service.earned;
            int lost = service.lost, fees = service.penalty;
            bool hadNoble = service.NobleActive;
            if (counterTask > 0 && counterTask != PotatoTap && service.Hold(counterTask, Math.Min(dt,service.left)))
            {
                if (counterTask == DayService.Pack) { ScatterCash(); PlayCue(Cue.BagSeal); }
                counterTask = 0;
            }
            float fryBefore = service.FryTime;
            bool frying = fryBefore >= 0 && !service.FryReady;
            int served=service.served;
            service.Tick(dt, strokeGuest);
            if(!service.Ended && service.served>served) { ScatterCash(); PlayCue(Cue.BagSeal); }
            if(frying && !service.Ended)
            {
                if(fryBefore < service.CutTime && service.FryTime >= service.CutTime)
                    PlayCue(Cue.FryerSizzle);
                else if(service.FryTime < service.SliceTime && service.FryTime >= 0)
                {
                    int hit=ChopHits(service.FryTime);
                    if(hit>ChopHits(fryBefore))
                        PlayCue(knifeHits[hit%knifeHits.Length],knifeLevels[hit%knifeLevels.Length]);
                }
            }
            int stolen = service.MoveThief(dt, LandedX);
            if(game.VacuumLevel>0 && !service.Ended)
            {
                float oldX=service.VacuumX;
                int target=service.MoveVacuum(dt,LandedX,i=>drops[i].offset);
                if(game.VacuumLevel==5)
                {
                    while(vacuumTrail.Count>0 && cashClock-vacuumTrail[0].z>=.34f) vacuumTrail.RemoveAt(0);
                    if(oldX!=service.VacuumX && (vacuumTrail.Count==0 || cashClock-vacuumTrail[vacuumTrail.Count-1].z>=.025f))
                        vacuumTrail.Add(new Vector3(service.VacuumX+(service.VacuumLeft?29:-29),service.VacuumY,cashClock));
                }
                if(target>=0) CreditPickup(CollectDrop(target));
            }
            if (stolen > 0)
            {
                CounterNotice("小偷偷走了 " + stolen + " 金币");
                Save();
            }
            if (frying && service.FryReady && !service.Ended) PlayCue(Cue.Coin);
            bool warn = false, healed = false;
            bool nobleActive = service.NobleActive;
            if (nobleActive && !hadNoble && patienceAlert) patienceAlert.Stop();
            foreach (var guest in service.queue)
            {
                float age = guest.sootheAt - service.left;
                if (age >= SkillFlight && age - dt < SkillFlight) healed = true;
                if (guest.UpdateWarning(service.left,nobleActive)) warn = true;
            }
            if (warn && !service.Ended) PlayPatienceAlert();
            if (healed) PlayCue(Cue.Soothe);
            if (service.Ended)
            {
                FinishShift();
                return;
            }
            if (service.lost != lost)
            {
                departureFee = service.penalty - fees;
                departureTime = 1.45f;
                // A simultaneous sale will save the final balance in AfterServing.
                if (departureFee > 0 && service.earned == previous) Save();
            }
            if (service.assists != assists) AfterServing(previous);
            else if (before != FirstGuest) ResetRecipe();
            UpdateIdlePulse();
        }

        void FinishShift()
        {
            if(service.Completed && service.day>=3 && !loadError)
            {
                game.bestDailyRevenue=Math.Max(game.bestDailyRevenue,service.earned);
                SyncFriends();
            }
            ShowDayReport();
            if (pressed) dragged = true;
            ResetRecipe();
            PlayCue(Cue.ShiftReport);
            Save();
        }

        void AfterServing(int previous)
        {
            ResetRecipe();
            PlayCue(Cue.DishRight);
            if (service.earned == previous) return;
            payment = service.earned - previous;
            paymentTime = 1.05f;
            Save();
        }

        void ServiceBack()
        {
            if (service == null || service.Ended) { LobbyBack(); return; }
            CancelServiceStroke();
            servicePaused = !servicePaused;
            lastTutorialInput = cashClock;
        }

        void SuspendService()
        {
            CancelServiceStroke();
            pressed = dragged = false;
            finger = -1;
            if (service != null && !service.Ended && !daySmoke && !Unlocking) servicePaused = true;
            UpdateStationAudio();
        }

        void CancelServiceStroke()
        {
            counterTask = 0;
            pressedCounterTask = 0;
            if (service != null) service.CancelSlicing();
            service?.CancelHold();
            stroke.Clear();
            strokeGuest = 0;
            missedCell = false;
        }

        // One contact owns a stroke. Lifting another finger must never serve it.
        void UpdateServiceInput(float safeTop)
        {
            if (Input.GetKeyDown(KeyCode.Escape)) { ServiceBack(); return; }
            if (Input.touchCount > 0 || finger != -1)
            {
                for (int i = 0; i < Input.touchCount; i++)
                {
                    Touch touch = Input.GetTouch(i);
                    if (finger == -1 && touch.phase == TouchPhase.Began) finger = touch.fingerId;
                    if (touch.fingerId != finger) continue;
                    if (touch.phase == TouchPhase.Canceled) break;
                    TrackServicePointer(touch.position, safeTop, touch.phase == TouchPhase.Began, touch.phase == TouchPhase.Ended);
                    if (touch.phase == TouchPhase.Ended) finger = -1;
                    return;
                }
                finger = -1;
                pressed = false;
                CancelServiceStroke();
                return;
            }
            if (Input.GetMouseButtonDown(0) || pressed)
                TrackServicePointer(Input.mousePosition, safeTop, Input.GetMouseButtonDown(0), Input.GetMouseButtonUp(0));
        }

        void TrackServicePointer(Vector2 screenPoint, float safeTop, bool start, bool end)
        {
            lastTutorialInput = cashClock;
            var p = new Vector2((screenPoint.x - left) / scale, (safeTop - screenPoint.y) / scale);
            if (start)
            {
                down = p;
                pressed = true;
                dragged = ServicePointerDown(p.x, p.y);
            }
            if (!pressed) return;
            if ((p - down).sqrMagnitude > 100) dragged = true;
            if (end && dragged && service==null && nightPage==NightPage.Awards)
            {
                Vector2 delta=p-down;
                float distance=Mathf.Abs(delta.y)>Mathf.Abs(delta.x)?delta.y:delta.x;
                if(Mathf.Abs(distance)>75) TurnAwards(distance<0?1:-1);
            }
            if (end) { ServicePointerUp(p.x, p.y); pressed = false; }
            else if (!start) ServicePointerMove(p.x, p.y);
        }

        int DayCell(float x, float y)
        {
            float pitch = DayPitch;
            int col = Mathf.RoundToInt((x - CellX(0)) / pitch);
            int row = Mathf.RoundToInt((y - CellY(0)) / RowPitch);
            if (col < 0 || col >= service.GridSize || row < 0 || row >= service.GridSize) return -1;
            int cell = row * service.GridSize + col;
            float dx = x - CellX(cell), dy = (y - CellY(cell)) * pitch / RowPitch;
            return dx * dx + dy * dy <= pitch * pitch * .196f ? cell : -1;
        }

        int counterTask, pressedCounterTask, feedbackCell=-1;
        float feedbackUntil;
        struct Drop
        {
            public float x, offset, start;
        }
        struct Receipt
        {
            public Vector2 origin;
            public int value;
            public float start;
        }
        readonly List<Receipt> receipts = new List<Receipt>();
        readonly List<Drop> drops = new List<Drop>();
        readonly System.Random scatter = new System.Random();
        float cashClock, coinLanding;
        // Each sample stores the exhaust position relative to the order and its emission time.
        readonly List<Vector3> vacuumTrail=new List<Vector3>(16);
        Vector2 previousSweep;
        float CounterScale => 1.1f - .1f * CompactDay;
        float CounterTop => SkillsTop - 116 * CounterScale - 14;
        int friesTarget, drinkTarget;
        float trayFlight, serveFlight, serveDrinkFlight;
        string counterNotice;
        float noticeUntil;
        Vector2 CounterPoint(float x, float y) => new Vector2((x-360)/CounterScale+300,(y-CounterTop)/CounterScale);
        const int TrayTap=3, FryerTap=4, PotatoTap=5;
        int CounterTarget(Vector2 p)
        {
            if (p.y < 0 || p.y > 116 || p.x < 0 || p.x > 600) return 0;
            if (p.x < 118) return DayService.Pack;
            if (p.x < 235) return service.Progression.Drinks ? DayService.Pour : 0;
            if (!service.Progression.Fries) return 0;
            if (p.x < 377) return TrayTap;
            return p.x < 516 ? FryerTap : PotatoTap;
        }

        void CounterNotice(string message)
        {
            counterNotice = message;
            noticeUntil = cashClock + 1.35f;
        }

        float ChopPhase(float t) => .68f*t/service.SliceTime*8.5f+.28f;
        // Start the slicing sound just before the blade reaches the board.
        int ChopHits(float t) => Mathf.FloorToInt(ChopPhase(t)-.52f);

        void TapFries(int task)
        {
            if (task == PotatoTap)
            {
                if (service.StartFrying()) counterTask = service.TapSlice ? 0 : PotatoTap;
                else
                {
                    CounterNotice(service.FryReady ? "点击炸锅取出薯条" : "薯条制作中");
                    return;
                }
            }
            else if (task == FryerTap)
            {
                if (!service.TakeFries())
                {
                    CounterNotice(service.FryTime < 0 ? "先"+SlicePrompt :
                        !service.FryReady ? "还在油炸" : "托盘已满");
                    return;
                }
                trayFlight = cashClock;
                PlayCue(Cue.FriesLift);
            }
            else
            {
                if (!service.ServeFries())
                {
                    CounterNotice(FirstGuest?.fries != true ? "顾客没有点薯条" : FirstGuest.gotFries ?
                        "已送出薯条" : service.FryTime < 0 ? "先"+SlicePrompt :
                        service.FryReady ? "点击炸锅取出薯条" : "还在油炸");
                    return;
                }
                serveFlight = cashClock;
                PlayCue(Cue.ServeOrder);
            }
            noticeUntil = 0;
        }

        void ScatterCash()
        {
            int first = drops.Count;
            if (service.CoinCount>first) coinLanding=cashClock+.46f;
            for (int i=first; i<service.CoinCount; i++)
            {
                float margin = service.CoinValue(i)>=100 ? 42 : 23;
                var drop = new Drop { start=cashClock+Mathf.Min(.24f,(i-first)*.032f) };
                float best = float.NegativeInfinity;
                for (int n=0;n<28;n++)
                {
                    float x = margin+(float)scatter.NextDouble()*(OrderWidth-2*margin);
                    float clearance = OrderWidth;
                    for (int j=0;j<i;j++)
                    {
                        int value=service.CoinValue(j);
                        if(value==0) continue;
                        clearance=Mathf.Min(clearance,Mathf.Abs(x-drops[j].x*OrderWidth)-margin-(value>=100?42:23));
                    }
                    if(clearance>best) { best=clearance; drop.x=x/OrderWidth; }
                    if(best>=0) break;
                }
                drop.offset=(float)scatter.NextDouble()*56-28;
                drops.Add(drop);
            }
        }

        float LandedX(int i) => i < drops.Count && cashClock >= drops[i].start+.62f
            ? OrderInset + drops[i].x*OrderWidth : -1;

        Vector2 CashPoint(int i)
        {
            var drop = drops[i];
            float t = Mathf.Clamp01((cashClock-drop.start)/.62f);
            float u = Mathf.Min(1,t/.74f);
            var target = new Vector2(OrderInset+drop.x*OrderWidth,RecipeTop+drop.offset);
            float x = Mathf.Lerp(GuestCenter(0),target.x,u);
            float y = Mathf.Lerp(PatienceTop-29,target.y,u*u) - 76*4*u*(1-u);
            return new Vector2(x,y-19*Mathf.Sin(Mathf.PI*Mathf.Max(0,t-.74f)/.26f));
        }

        float PickupRadius(int i) => service.CoinValue(i)>=100 ? 59 : 39;
        bool OnCash(float x,float y)
        {
            for(int i=0;i<drops.Count;i++)
                if(service.CoinValue(i)>0 && cashClock>=drops[i].start &&
                    (CashPoint(i)-new Vector2(x,y)).magnitude<=PickupRadius(i)) return true;
            return false;
        }

        // Segment distance catches fast swipes even if the finger skips a coin between frames.
        void SweepCash(Vector2 p)
        {
            Vector2 delta = p-previousSweep;
            int gain = 0;
            for(int i=0; i<drops.Count && service.Collecting; i++)
            {
                if (service.CoinValue(i)==0 || cashClock<drops[i].start) continue;
                Vector2 v = CashPoint(i)-previousSweep;
                float t = Mathf.Clamp01(Vector2.Dot(v,delta)/Mathf.Max(.001f,delta.sqrMagnitude));
                if ((v-delta*t).sqrMagnitude > PickupRadius(i)*PickupRadius(i)) continue;
                gain+=CollectDrop(i);
            }
            previousSweep = p;
            CreditPickup(gain);
            if(service.Ended) FinishShift();
            else if (!service.Collecting && counterTask < 0) counterTask = 0;
        }

        int CollectDrop(int i)
        {
            int value=service.CoinValue(i);
            if(!service.PickCoin(i)) return 0;
            receipts.Add(new Receipt { origin=CashPoint(i), value=value, start=cashClock });
            return value;
        }

        void CreditPickup(int gain)
        {
            if (gain>0)
            {
                payment = gain;
                paymentTime = .55f;
                PlayCue(Cue.Coin);
                Save();
            }
        }

        bool ServicePointerDown(float x, float y)
        {
            if (service == null || servicePaused || service.Ended) return false;
            if (Mathf.Abs(x-service.ThiefX)<50 && Mathf.Abs(y-RecipeTop+55)<49 && service.DismissThief())
            {
                CounterNotice("赶走了小偷");
                PlayCue(Cue.Cook);
                return true;
            }
            previousSweep = new Vector2(x,y);
            if (service.Collecting && (service.left <= 0 || OnCash(x,y)))
            {
                CancelServiceStroke();
                counterTask = -1;
                SweepCash(previousSweep);
                return true;
            }
            int task = CounterTarget(CounterPoint(x,y));
            if (task > 0)
            {
                CancelServiceStroke();
                pressedCounterTask = task;
                if (task==DayService.Pour && service.Filled)
                {
                    if (service.ServeDrink()) { serveDrinkFlight=cashClock; PlayCue(Cue.ServeOrder); CounterNotice("饮料已递给顾客"); }
                    else CounterNotice("顾客没有点饮料");
                }
                else if(task==DayService.Pour && service.TapPour) service.StartPour();
                else if (task >= TrayTap) TapFries(task);
                else
                {
                    service.Hold(task,0);
                    counterTask = service.HoldingTask;
                }
                return true;
            }
            if (FirstGuest == null || service.AtCounter) return false;
            int cell = DayCell(x, y);
            if (cell < 0) return false;
            CancelServiceStroke();
            questionTime = 0;
            showRoute = false;
            strokeGuest = FirstGuest.id;
            stroke.Add(cell);
            feedbackCell = cell;
            feedbackUntil = Time.unscaledTime + .18f;
            pointerX = x;
            pointerY = y;
            return true;
        }

        void ServicePointerMove(float x, float y)
        {
            if (service == null || servicePaused || service.Ended) return;
            if (counterTask != 0)
            {
                var p = CounterPoint(x,y);
                if(counterTask < 0) SweepCash(new Vector2(x,y));
                else if(CounterTarget(p) != counterTask) CancelServiceStroke();
                return;
            }
            if (service.Collecting) SweepCash(new Vector2(x,y));
            if (stroke.Count == 0) return;
            // Sample between frames so quick swipes also visit the middle plate.
            int count = Mathf.CeilToInt(Math.Max(Math.Abs(x - pointerX), Math.Abs(y - pointerY)) / (DayPitch * .14f));
            for (int i = 1; i <= count; i++)
            {
                int cell = DayCell(Mathf.Lerp(pointerX, x, (float)i / count), Mathf.Lerp(pointerY, y, (float)i / count));
                if (cell < 0) continue;
                int n = stroke.Count, last = stroke[n - 1];
                if (cell == last) { missedCell = false; continue; }
                if (!service.Adjacent(cell, last))
                {
                    missedCell = true;
                    continue;
                }
                missedCell = false;
                if (n > 1 && stroke[n - 2] == cell) stroke.RemoveAt(n - 1);
                else if (n < 16)
                {
                    stroke.Add(cell);
                    feedbackCell = cell;
                    feedbackUntil = Time.unscaledTime + .18f;
                }
            }
            pointerX = x;
            pointerY = y;
        }

        void ServicePointerUp(float x, float y)
        {
            pressedCounterTask = 0;
            if (service == null || servicePaused || service.Ended) return;
            if(counterTask != 0)
            {
                ServicePointerMove(x,y);
                CancelServiceStroke();
                return;
            }
            if (stroke.Count == 0)
            {
                if (service.Collecting) SweepCash(new Vector2(x,y));
                return;
            }
            ServicePointerMove(x, y);
            // Taps are silent. Evaluate the complete path only on release, for its original owner.
            if (!servicePaused && FirstGuest?.id == strokeGuest && (stroke.Count > 1 || missedCell))
            {
                int previous = service.earned;
                if (!missedCell && service.Submit(strokeGuest, stroke, recipeSlot)) AfterServing(previous);
                else { questionTime = 1.05f; PlayCue(Cue.DishWrong); }
            }
            CancelServiceStroke();
        }

        void ReturnToDiner()
        {
            if(!servicePaused || service==null || service.Ended) return;
            CancelServiceStroke();
            service.Close();
            servicePaused=false;
            service = null;
            LobbyBack();
            Save();
        }
    }
}
