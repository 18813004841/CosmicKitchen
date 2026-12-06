using System.Collections.Generic;
using UnityEngine;

namespace CosmicKitchen
{
    internal sealed class RestaurantRouteManager
    {
        internal const int CounterSlotCount = 8;
        private const float HalfColumn = 161f;
        private const float HalfRow = 121f;
        private const float WaiterTableStopY = 72f;
        private static readonly float[] GuestLanes = { 57f, 379f, 701f };
        private static readonly Vector2 GuestEntrance = new Vector2(57f, 1530f);

        private readonly Dictionary<int, DiningArea> diningAreas = new();
        private readonly ScenePiece counter;
        private int nextGuestLane;

        internal RestaurantRouteManager(DiningTable dining, ScenePiece counter)
        {
            this.counter = counter;
            foreach (var area in dining.rows)
                diningAreas.Add(area.id, area);
        }

        internal bool TryPlanGuest(int tableId, int seatIndex, Vector2 anchorOffset, int? laneIndex,
            out (List<Vector2> Waypoints, Vector2 SeatOffset) route)
        {
            route = default;
            if (!diningAreas.TryGetValue(tableId, out var table) ||
                seatIndex < 0 || seatIndex >= table.chairOffsets.Length ||
                (laneIndex.HasValue && (laneIndex.Value < 0 || laneIndex.Value >= GuestLanes.Length)))
                return false;

            var seatOffset = table.chairOffsets[seatIndex];
            route = (GuestWaypoints(table, seatOffset, anchorOffset, laneIndex ?? nextGuestLane), seatOffset);
            if (!laneIndex.HasValue)
                nextGuestLane = (nextGuestLane + 1) % GuestLanes.Length;
            return true;
        }

        private static List<Vector2> GuestWaypoints(DiningArea table, Vector2 offset, Vector2 anchorOffset,
            int laneIndex)
        {
            var seat = table.position + offset + anchorOffset;
            var upperSeat = offset.y < -Mathf.Abs(offset.x);
            var approachX = upperSeat ? table.position.x - HalfColumn : seat.x;
            // Enter an earlier aisle when the preferred aisle is beyond the seat approach.
            var aisleIndex = laneIndex;
            while (aisleIndex > 0 && GuestLanes[aisleIndex] > approachX)
                aisleIndex--;

            var lane = GuestLanes[aisleIndex];
            var entryBranchY = GuestEntrance.y - (GuestLanes.Length - 1 - laneIndex) * 30f;
            var crossAisle = table.position.y + HalfRow;
            var route = new List<Vector2>
            {
                GuestEntrance,
                new Vector2(GuestEntrance.x, entryBranchY),
                new Vector2(lane, entryBranchY),
                new Vector2(lane, crossAisle),
                new Vector2(approachX, crossAisle),
                new Vector2(approachX, seat.y)
            };
            if (upperSeat)
                route.Add(seat);
            return route;
        }

        internal Vector2 CounterSlot(int index)
        {
            var x = counter.position.x + counter.size.x * ((index + 0.5f) / CounterSlotCount - 0.5f);
            return new Vector2(x, counter.position.y - counter.size.y * 0.18f);
        }

        internal bool TryGetChefStation(int slotIndex, out Vector2 position)
        {
            position = default;
            if (slotIndex < 0 || slotIndex >= CounterSlotCount)
                return false;

            position = new Vector2(CounterSlot(slotIndex).x,
                counter.position.y + counter.size.y * 0.5f);
            return true;
        }

        internal Vector2 WaiterCounterStop(int slot)
        {
            const float clearanceAboveCounter = 46f;
            return new Vector2(CounterSlot(slot).x, counter.position.y - counter.size.y * .5f - clearanceAboveCounter);
        }

        internal int CounterOrder => RestaurantWorld.DepthOrder(
            RestaurantWorld.WorldPosition(counter.position + Vector2.up * (counter.size.y * .5f)));

        internal Vector2 WaiterEntranceStop(int slot) =>
            GuestEntrance + Vector2.right * (64f + 58f * (slot / 2));

        internal List<Vector2> PlanWaiterReturn(Vector2 start, Vector2 entrance)
        {
            if (InEntranceAisle(start.y))
                return new List<Vector2> { new Vector2(start.x, entrance.y), entrance };

            var aisle = NearestTableAisle(start.x);
            return new List<Vector2> { new Vector2(aisle, start.y), new Vector2(aisle, entrance.y), entrance };
        }

        private static bool InEntranceAisle(float y) => y >= GuestEntrance.y - .01f;

        internal List<Vector2> PlanWaiterPickup(Vector2 start, int slot)
        {
            var pickup = WaiterCounterStop(slot);
            if (Mathf.Approximately(start.y, pickup.y))
                return new List<Vector2> { pickup };

            var aisle = WaiterCounterApproachX(start);
            return new List<Vector2> { new Vector2(aisle, start.y), new Vector2(aisle, pickup.y), pickup };
        }

        internal float WaiterCounterApproachX(Vector2 start) =>
            InEntranceAisle(start.y) ? start.x : NearestTableAisle(start.x);

        internal List<Vector2> PlanWaiterTable(Vector2 start, int tableId, Vector2 seatOffset)
        {
            var table = diningAreas[tableId];
            var side = seatOffset.x < 0 || (seatOffset.x == 0f && seatOffset.y < 0f) ? -1f : 1f;
            var aisle = table.position.x + HalfColumn * side;
            var stop = table.position + new Vector2(119f * side, WaiterTableStopY);
            if ((start - stop).sqrMagnitude < .01f)
                return new List<Vector2> { stop };
            if (InEntranceAisle(start.y))
                return new List<Vector2> { new Vector2(aisle, start.y), new Vector2(aisle, stop.y), stop };

            var startAisle = NearestTableAisle(start.x);
            if (startAisle == aisle)
                return new List<Vector2> { new Vector2(aisle, start.y), new Vector2(aisle, stop.y), stop };

            // Cross below the upper table row, between its chairs and the next row.
            var crossY = (Mathf.Abs(startAisle - start.x) < .01f ? stop.y : Mathf.Min(start.y, stop.y))
                + HalfRow - WaiterTableStopY;
            return new List<Vector2>
            {
                new Vector2(startAisle, start.y), new Vector2(startAisle, crossY),
                new Vector2(aisle, crossY), new Vector2(aisle, stop.y), stop
            };
        }

        private float NearestTableAisle(float x)
        {
            var nearest = float.PositiveInfinity;
            foreach (var table in diningAreas.Values)
            {
                var side = x < table.position.x ? -1f : 1f;
                var aisle = table.position.x + HalfColumn * side;
                if (Mathf.Abs(aisle - x) < Mathf.Abs(nearest - x))
                    nearest = aisle;
            }
            return nearest;
        }
    }
}
