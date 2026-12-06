using System;
using UnityEngine;

namespace CosmicKitchen
{
    internal static class RestaurantWorld
    {
        private const float PixelsPerUnit = 100f;
        internal const float DesignWidth = 1080f;
        internal const float DesignHeight = 1920f;
        private const float WindowBandStart = 160f;
        private const float UpperPaddingStart = 355f;
        private const float UpperPaddingEnd = 470f;
        private const float LowerPaddingStart = 1880f;
        private const float UpperPaddingShare = .60f;
        private static float extraHeight;
        private static float windowInset;

        internal static float Height => (DesignHeight + extraHeight) / PixelsPerUnit;
        internal static float Width => DesignWidth / PixelsPerUnit;
        private static float UpperPadding => extraHeight * UpperPaddingShare;
        private static float LowerPadding => extraHeight - UpperPadding;
        internal static float CameraCenterY => (UpperPadding - LowerPadding) / (2f * PixelsPerUnit);

        internal static bool ConfigureViewport(float aspect, float topSafeInset)
        {
            var height = Mathf.Max(0f, DesignWidth / aspect - DesignHeight);
            // Keep the window band below the HUD and the top safe area.
            var inset = Mathf.Min(height * UpperPaddingShare, topSafeInset + 34f);
            if (Mathf.Approximately(extraHeight, height) && Mathf.Approximately(windowInset, inset))
                return false;
            extraHeight = height;
            windowInset = inset;
            return true;
        }

        private static float BackgroundY(float y)
        {
            // Only the decorative areas above the tables and below the chef absorb extra screen height.
            return y - (UpperPadding - windowInset * Mathf.InverseLerp(0f, WindowBandStart, y))
                * (1f - Mathf.InverseLerp(UpperPaddingStart, UpperPaddingEnd, y))
                + LowerPadding * Mathf.InverseLerp(LowerPaddingStart, DesignHeight, y);
        }

        internal static int DepthOrder(Vector2 worldPosition)
        {
            return 4000 - 4 * Mathf.RoundToInt(worldPosition.y * PixelsPerUnit);
        }

        internal static Vector2 WorldPosition(Vector2 point)
        {
            return new Vector2((point.x - DesignWidth * .5f) / PixelsPerUnit,
                (DesignHeight * .5f - point.y) / PixelsPerUnit);
        }

        internal static Vector2 DesignPosition(Vector2 point)
        {
            return new Vector2(point.x * PixelsPerUnit + DesignWidth * .5f,
                DesignHeight * .5f - point.y * PixelsPerUnit);
        }

        internal static Vector2 ClockPosition => WorldPosition(new Vector2(917f, BackgroundY(255f)));

        internal static Action Build(Transform parent, SceneTable scene, RestaurantRouteManager routes)
        {
            var texture = Resources.Load<Texture2D>(scene.starfield.sprite);
            var stars = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                new Vector2(.5f, .5f), PixelsPerUnit);
            var windows = new GameObject("Window Scenery").transform;
            windows.SetParent(parent, false);
            var starPosition = scene.starfield.position;
            var renderer = Place(windows, "Starfield", stars, starPosition, scene.starfield.size, -50);
            renderer.gameObject.AddComponent<RuntimeSpriteOwner>().Initialize(stars);
            var nextTile = Place(windows, "Starfield Tile", stars, starPosition, scene.starfield.size, -50);
            var mask = new GameObject("Starfield Viewport", typeof(SpriteMask)).GetComponent<SpriteMask>();
            mask.transform.SetParent(windows, false);
            mask.transform.position = renderer.transform.position;
            mask.transform.localScale = renderer.transform.localScale;
            mask.sprite = stars;
            renderer.maskInteraction = nextTile.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
            windows.gameObject.AddComponent<StarfieldMotion>().Initialize(renderer, nextTile, scene.starfield.size.x / PixelsPerUnit);

            var resizeHull = BuildHull(parent, scene.shell);
            var carpet = scene.diningFloor;
            var diningFloor = Place(parent, "DiningFloor", RestaurantConfiguration.LoadSprite(carpet.sprite),
                carpet.position, carpet.size, -20);
            var kitchen = BuildKitchenFloor(parent, scene.kitchenFloor);
            var counterOrder = routes.CounterOrder;
            Place(parent, "KitchenCounter", scene.counter, counterOrder);
            var slot = RestaurantConfiguration.LoadSprite("Restaurant/Orders/SlotBackground");
            for (var i = 0; i < RestaurantRouteManager.CounterSlotCount; i++)
                Place(parent, $"Counter Slot {i + 1}", slot, routes.CounterSlot(i),
                    new Vector2(68f, 53f), counterOrder + 1);

            void Resize()
            {
                windows.localPosition = Vector3.up * ((starPosition.y - BackgroundY(starPosition.y)) / PixelsPerUnit);
                resizeHull();
                ResizeBand(diningFloor, carpet.position.x, carpet.position.y - carpet.size.y * .5f,
                    carpet.position.y + carpet.size.y * .5f);

                var floor = scene.kitchenFloor;
                kitchen.transform.position = WorldPosition(floor.position + Vector2.up * (LowerPadding * .5f));
                kitchen.drawMode = LowerPadding > 0f ? SpriteDrawMode.Tiled : SpriteDrawMode.Simple;
                var bounds = kitchen.sprite.bounds.size;
                kitchen.size = new Vector2(bounds.x, bounds.y * (floor.size.y + LowerPadding) / floor.size.y);
            }

            Resize();
            return Resize;
        }

        private static Action BuildHull(Transform parent, ScenePiece shell)
        {
            var sprite = RestaurantConfiguration.LoadSprite(shell.sprite);
            var rect = sprite.rect;
            var edges = new[] { 0f, WindowBandStart, UpperPaddingStart, UpperPaddingEnd, LowerPaddingStart, DesignHeight };
            var segments = new SpriteRenderer[edges.Length - 1];
            for (var i = 0; i < edges.Length - 1; i++)
            {
                var top = edges[i];
                var bottom = edges[i + 1];
                var sliceRect = new Rect(rect.x, rect.y + rect.height * (1f - bottom / DesignHeight),
                    rect.width, rect.height * (bottom - top) / DesignHeight);
                var slice = Sprite.Create(sprite.texture, sliceRect, new Vector2(.5f, .5f), PixelsPerUnit, 0, SpriteMeshType.FullRect);
                var segment = Place(parent, "ShipInterior " + i, slice, shell.position,
                    new Vector2(shell.size.x, bottom - top), -10);
                segment.gameObject.AddComponent<RuntimeSpriteOwner>().Initialize(slice);
                segments[i] = segment;
            }

            return () =>
            {
                for (var i = 0; i < segments.Length; i++)
                    ResizeBand(segments[i], shell.position.x, edges[i], edges[i + 1]);
            };
        }

        private static void ResizeBand(SpriteRenderer renderer, float x, float top, float bottom)
        {
            var visibleTop = BackgroundY(top);
            var visibleBottom = BackgroundY(bottom);
            renderer.transform.position = WorldPosition(new Vector2(x, (visibleTop + visibleBottom) * .5f));
            var scale = renderer.transform.localScale;
            scale.y = (visibleBottom - visibleTop) / (PixelsPerUnit * renderer.sprite.bounds.size.y);
            renderer.transform.localScale = scale;
        }

        private static SpriteRenderer BuildKitchenFloor(Transform parent, ScenePiece piece)
        {
            var source = RestaurantConfiguration.LoadSprite(piece.sprite);
            var fullTile = Sprite.Create(source.texture, source.rect, new Vector2(.5f, .5f),
                PixelsPerUnit, 0, SpriteMeshType.FullRect);
            var floor = Place(parent, "KitchenFloor", fullTile, piece.position, piece.size, -19);
            floor.gameObject.AddComponent<RuntimeSpriteOwner>().Initialize(fullTile);
            return floor;
        }

        private static void Place(Transform parent, string name, ScenePiece piece, int order)
        {
            Place(parent, name, RestaurantConfiguration.LoadSprite(piece.sprite), piece.position, piece.size, order);
        }

        internal static SpriteRenderer Place(Transform parent, string name, Sprite sprite, Vector2 position,
            Vector2 size, int order)
        {
            var renderer = new GameObject(name, typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
            renderer.transform.SetParent(parent, false);
            renderer.transform.position = WorldPosition(position);
            renderer.transform.localScale = new Vector3(
                size.x / (PixelsPerUnit * sprite.bounds.size.x),
                size.y / (PixelsPerUnit * sprite.bounds.size.y), 1);
            renderer.sprite = sprite;
            renderer.sortingOrder = order;
            return renderer;
        }
    }

    internal sealed class StarfieldMotion : MonoBehaviour
    {
        private Transform first;
        private Transform second;
        private Vector3 origin;
        private float width;
        private float travel;

        internal void Initialize(SpriteRenderer firstTile, SpriteRenderer secondTile, float tileWidth)
        {
            first = firstTile.transform;
            second = secondTile.transform;
            origin = first.localPosition;
            width = tileWidth;
            second.localPosition = origin + Vector3.right * width;
        }

        private void Update()
        {
            travel = Mathf.Repeat(travel + Time.deltaTime * .20f, width);
            first.localPosition = origin - Vector3.right * travel;
            second.localPosition = origin + Vector3.right * (width - travel);
        }
    }

    internal static class DiningAreas
    {
        internal static string ChairDirection(Vector2 seatOffset)
        {
            if (Mathf.Abs(seatOffset.y) > Mathf.Abs(seatOffset.x))
                return seatOffset.y < 0 ? "South" : "North";
            return seatOffset.x < 0 ? "East" : "West";
        }

        internal static string ChairSpritePath(DiningArea area, Vector2 seatOffset)
        {
            return area.chairSprite + "_" + ChairDirection(seatOffset);
        }

        internal static void Build(Transform parent, DiningArea entry)
        {
            var area = new GameObject($"DiningArea {entry.id}").transform;
            area.SetParent(parent, false);
            area.position = RestaurantWorld.WorldPosition(entry.position);

            var tableOrder = RestaurantWorld.DepthOrder(
                RestaurantWorld.WorldPosition(entry.position + Vector2.up * 8f));
            RestaurantWorld.Place(area, "Table", RestaurantConfiguration.LoadSprite(entry.tableSprite),
                entry.position, entry.tableSize, tableOrder);

            foreach (var offset in entry.chairOffsets)
            {
                var position = entry.position + offset;
                var chair = RestaurantConfiguration.LoadSprite(ChairSpritePath(entry, offset));
                var vertical = Mathf.Abs(offset.y) > Mathf.Abs(offset.x);
                var vertices = chair.vertices;
                var artwork = new Bounds(vertices[0], Vector3.zero);
                foreach (var vertex in vertices)
                    artwork.Encapsulate(vertex);
                    // Match the visible width and height of both front/back views despite different source proportions.
                    var chairScale = vertical
                        ? new Vector2(entry.chairSize.x * .84f / artwork.size.x, 74f / artwork.size.y)
                        : Vector2.one * Mathf.Min(entry.chairSize.x / artwork.size.x, entry.chairSize.y / artwork.size.y);
                var size = Vector2.Scale(chair.bounds.size, chairScale);
                var center = position + Vector2.Scale(new Vector2(-artwork.center.x, artwork.center.y), chairScale);
                var chairOrder = RestaurantWorld.DepthOrder(RestaurantWorld.WorldPosition(position));
                RestaurantWorld.Place(area, "Chair " + ChairDirection(offset), chair, center, size, chairOrder);
            }
        }
    }
}
