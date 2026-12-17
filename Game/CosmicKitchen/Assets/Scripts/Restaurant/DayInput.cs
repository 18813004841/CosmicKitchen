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

        void BeginService()
        {
            if (service != null || nightPage != NightPage.Lobby) return;
            servingSkills = game.DaySkills();
            service = new DayService(game, ServiceDay, servingSkills,
                daySmoke ? new System.Random(246) : new System.Random());
            service.flightDuration = SkillFlight;
            wishReady = false;
            servicePaused = false;
            paymentTime = departureTime = 0;
            ResetRecipe();
        }

        void ResetRecipe()
        {
            CancelServiceStroke();
            showRoute = false;
            questionTime = 0;
            recipeSlot = FirstGuest == null ? 0 : Array.IndexOf(FirstGuest.done, false);
        }

        void AdvanceService(float dt)
        {
            if (service == null || servicePaused) return;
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
            int lost = service.lost, fees = service.penalty, robots = service.robotSales;
            service.Tick(dt, strokeGuest);
            bool warn = false, healed = false;
            foreach (var guest in service.queue)
            {
                float age = guest.sootheAt - service.left;
                if (age >= SkillFlight && age - dt < SkillFlight) healed = true;
                if (guest.remaining > guest.patience * WarningRatio)
                    guest.warningAt = -1;
                else if (guest.warningAt < 0)
                {
                    guest.warningAt = service.left;
                    warn = true;
                }
            }
            if (warn) Sound(5);
            if (healed) Sound(6);
            if (service.Ended)
            {
                SaveDayReport(service);
                // Ignore the release of a press that began on a now-recycled board control.
                if (pressed) dragged = true;
                ResetRecipe();
                Sound(3);
                Save();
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
            else
            {
                if (before != FirstGuest) ResetRecipe();
                if (robots != service.robotSales) { Sound(2); Save(); }
            }
            CheckWish();
        }

        bool wishReady;
        void CheckWish()
        {
            if(game.wishId==0 || service.Ended) return;
            bool reached = game.coins >= game.GearCost(game.wishId-1);
            if(reached && !wishReady)
            {
                service.flash = "心愿达成 · 打烊可买";
                service.flashUntil = service.left - 3;
            }
            wishReady = reached;
        }

        void AfterServing(int previous)
        {
            ResetRecipe();
            if (service.earned == previous) { Sound(1); return; }
            payment = service.earned - previous;
            paymentTime = 1.05f;
            CheckWish();
            Sound(2);
            Save();
        }

        void ServiceBack()
        {
            if (service == null || service.Ended) { LobbyBack(); return; }
            CancelServiceStroke();
            servicePaused = !servicePaused;
        }

        void SuspendService()
        {
            CancelServiceStroke();
            pressed = dragged = false;
            finger = -1;
            if (service != null && !service.Ended && !daySmoke) servicePaused = true;
        }

        void CancelServiceStroke()
        {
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
            var p = new Vector2((screenPoint.x - left) / scale, (safeTop - screenPoint.y) / scale);
            if (start)
            {
                down = p;
                pressed = true;
                dragged = ServicePointerDown(p.x, p.y);
            }
            if (!pressed) return;
            if ((p - down).sqrMagnitude > 100) dragged = true;
            if (end) { ServicePointerUp(p.x, p.y); pressed = false; }
            else if (!start) ServicePointerMove(p.x, p.y);
        }

        int DayCell(float x, float y)
        {
            float pitch = DayPitch;
            int col = Mathf.RoundToInt((x - CellX(0)) / pitch);
            int row = Mathf.RoundToInt((y - CellY(0)) / pitch);
            if (col < 0 || col >= service.GridSize || row < 0 || row >= service.GridSize) return -1;
            int cell = row * service.GridSize + col;
            float dx = x - CellX(cell), dy = y - CellY(cell);
            return dx * dx + dy * dy <= pitch * pitch * (game.Gear(2)>0 ? .32f : .196f) ? cell : -1;
        }

        bool ServicePointerDown(float x, float y)
        {
            if (servicePaused || FirstGuest == null) return false;
            int cell = DayCell(x, y);
            if (cell < 0) return false;
            CancelServiceStroke();
            questionTime = 0;
            showRoute = false;
            strokeGuest = FirstGuest.id;
            stroke.Add(cell);
            pointerX = x;
            pointerY = y;
            return true;
        }

        void ServicePointerMove(float x, float y)
        {
            if (stroke.Count == 0) return;
            // Sample between frames so quick swipes also visit the middle plate.
            int count = Mathf.CeilToInt(Math.Max(Math.Abs(x - pointerX), Math.Abs(y - pointerY)) / (DayPitch * .14f));
            for (int i = 1; i <= count; i++)
            {
                int cell = DayCell(Mathf.Lerp(pointerX, x, (float)i / count), Mathf.Lerp(pointerY, y, (float)i / count));
                if (cell < 0) continue;
                int n = stroke.Count, last = stroke[n - 1];
                if (cell == last) { missedCell = false; continue; }
                if (!service.CanLink(stroke, cell))
                {
                    if (!missedCell && service.Diagonal(stroke[n-1],cell)) service.diagonalAttempts++;
                    missedCell = true;
                    continue;
                }
                missedCell = false;
                if (n > 1 && stroke[n - 2] == cell) stroke.RemoveAt(n - 1);
                else if (n < 16) stroke.Add(cell);
            }
            pointerX = x;
            pointerY = y;
        }

        void ServicePointerUp(float x, float y)
        {
            if (stroke.Count == 0) return;
            ServicePointerMove(x, y);
            // Taps are silent. Evaluate the complete path only on release, for its original owner.
            if (!servicePaused && FirstGuest?.id == strokeGuest && (stroke.Count > 1 || missedCell))
            {
                int previous = service.earned;
                if (!missedCell && service.Submit(strokeGuest, stroke, recipeSlot)) AfterServing(previous);
                else { service.misses++; questionTime = 1.05f; }
            }
            CancelServiceStroke();
        }
    }
}
