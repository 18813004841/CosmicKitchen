using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace CosmicKitchen
{
    internal sealed class RestaurantCharacter : MonoBehaviour
    {
        internal const float Scale = 2.12f;
        private const float StandingFootOffset = .225f * Scale;
        private const float TakingOrderSeconds = 1.6f;
        private const float ServingSeconds = .5f;
        private const float DishWidth = 0.21f;
        private static readonly Vector2 CarryIdleHand = new Vector2(0f, -0.065f);
        private static readonly Vector2 CarryWalkHand = new Vector2(0.10f, -0.028f);
        private SpriteRenderer spriteRenderer;
        private SpriteRenderer carriedDish;
        private Coroutine kitchenAnimation;
        private Coroutine waiterReturn;
        private CharacterDefinition definition;
        private Action releasePosition;
        private GameObject orderBubble;
        private Vector2 bubbleHead;
        private float bubbleOffset;
        private SpriteRenderer waitFill;
        private bool leaving;
        private bool served;
        private float speedMultiplier = 1f;
        private string motionAction;
        private float motionStarted;
        private float motionDuration;
        private float walkPhase;

        private void BindSprites(CharacterDefinition character)
        {
            definition = character;
            spriteRenderer = GetComponent<SpriteRenderer>();
            if (!character.Row.alien)
                return;

            var art = new GameObject("Animated Art", typeof(SpriteRenderer));
            art.transform.SetParent(transform, false);
            spriteRenderer = art.GetComponent<SpriteRenderer>();
        }

        internal void BeginWaiter(CharacterDefinition character, Vector2 position, float multiplier)
        {
            BindSprites(character);
            speedMultiplier = multiplier;
            transform.position = RestaurantWorld.WorldPosition(position);
            UpdateWalkingDepth();
            WaiterIdle();
        }

        internal void RunWaiterJob(List<Vector2> pickupRoute, List<Vector2> tableRoute, Sprite dish,
            Func<bool> pickUp, Func<bool> beginInteraction, Action onArrival, Action onFinished)
        {
            if (waiterReturn != null)
            {
                StopCoroutine(waiterReturn);
                waiterReturn = null;
            }
            else
                StopCoroutine(kitchenAnimation);
            StartCoroutine(WaiterJob(pickupRoute, tableRoute, dish, pickUp, beginInteraction, onArrival, onFinished));
        }

        internal bool IsReturningToEntrance => waiterReturn != null;

        internal void ReturnWaiterToEntrance(List<Vector2> route)
        {
            StopCoroutine(kitchenAnimation);
            waiterReturn = StartCoroutine(WalkToEntrance(route));
        }

        private IEnumerator WalkToEntrance(List<Vector2> route)
        {
            yield return WalkRoute(route);
            waiterReturn = null;
            WaiterIdle();
        }

        private IEnumerator WaiterJob(List<Vector2> pickupRoute, List<Vector2> tableRoute, Sprite dish,
            Func<bool> pickUp, Func<bool> beginInteraction, Action onArrival, Action onFinished)
        {
            var serving = pickupRoute != null;
            if (serving)
            {
                yield return WalkRoute(pickupRoute);
                if (!pickUp())
                {
                    WaiterIdle();
                    onFinished();
                    yield break;
                }
                if (dish != null)
                {
                    spriteRenderer.sprite = definition.Frames("CarryIdleSouth")[0];
                    PickUpDish(dish);
                }
            }
            yield return WalkRoute(tableRoute);
            if (beginInteraction())
            {
                var duration = (serving ? ServingSeconds : TakingOrderSeconds) / speedMultiplier;
                if (definition.Row.alien)
                {
                    var action = serving ? "ServeEast" : "TakeOrderNorth";
                    SetMotion(action, duration);
                    if (!serving)
                        spriteRenderer.flipX = false;
                    spriteRenderer.sprite = definition.Frames(action)[0];
                }
                else if (!serving)
                {
                    spriteRenderer.flipX = false;
                    spriteRenderer.sprite = definition.Frames("IdleNorth")[0];
                }
                yield return new WaitForSeconds(duration);
                onArrival();
            }
            DropDish();

            WaiterIdle();
            onFinished();
        }

        internal void DropDish()
        {
            if (carriedDish == null)
                return;
            Destroy(carriedDish.gameObject);
            carriedDish = null;
        }

        private void WaiterIdle()
        {
            SetMotion("IdleSouth");
            spriteRenderer.flipX = false;
            kitchenAnimation = StartCoroutine(PlayLoop(definition.Frames("IdleSouth"), definition.Row.idleFps));
        }

        internal void ShowOrderBubble(Sprite background, Sprite dish, Sprite barSprite)
        {
            orderBubble = new GameObject("Dish Request");
            orderBubble.transform.SetParent(transform, false);
            orderBubble.transform.localScale = Vector3.one / Scale;
            var frame = AddBubbleSprite(orderBubble.transform, background, .60f, 10000);
            bubbleHead = new Vector2(0f, float.NegativeInfinity);
            foreach (var vertex in spriteRenderer.sprite.vertices)
                if (vertex.y > bubbleHead.y)
                    bubbleHead = vertex;
            var bubbleBottom = float.PositiveInfinity;
            foreach (var vertex in background.vertices)
                bubbleBottom = Mathf.Min(bubbleBottom, vertex.y);
            const float headGap = .045f;
            bubbleOffset = (headGap - bubbleBottom * frame.transform.localScale.y) / Scale;
            PositionOrderBubble();
            AddBubbleSprite(orderBubble.transform, dish, .43f, 10001);
            var track = AddBubbleSprite(orderBubble.transform, barSprite, .70f, 10002);
            track.transform.localPosition = new Vector3(0f, .43f);
            track.transform.localScale = new Vector3(.70f, .115f, 1f);
            track.color = new Color32(58, 22, 25, 246);
            waitFill = AddBubbleSprite(orderBubble.transform, barSprite, .64f, 10003);
            SetWaitProgress(1f);
        }

        private void PositionOrderBubble()
        {
            var head = transform.InverseTransformPoint(spriteRenderer.transform.TransformPoint(bubbleHead));
            orderBubble.transform.localPosition = new Vector3(0f, head.y + bubbleOffset);
        }

        internal void SetWaitProgress(float remaining)
        {
            if (waitFill == null)
                return;
            var fraction = Mathf.Clamp01(remaining);
            var width = .64f * fraction;
            waitFill.transform.localScale = new Vector3(width, .065f, 1f);
            waitFill.transform.localPosition = new Vector3((width - .64f) * .5f, .43f);
            waitFill.color = Color.Lerp(new Color32(251, 100, 75, 255), new Color32(255, 217, 108, 255), fraction);
        }

        private static SpriteRenderer AddBubbleSprite(Transform parent, Sprite sprite, float width, int order)
        {
            var image = new GameObject(sprite.name, typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
            image.transform.SetParent(parent, false);
            image.sprite = sprite;
            image.sortingOrder = order;
            image.transform.localScale = Vector3.one * (width / sprite.bounds.size.x);
            return image;
        }

        internal void FinishVisit(bool wasServed)
        {
            served = wasServed;
            leaving = true;
            if (orderBubble != null)
            {
                Destroy(orderBubble);
                waitFill = null;
            }
        }

        internal void ShowCoinChange(Font font, int delta, bool earned)
        {
            var floating = new GameObject("Customer Coin Change", typeof(TextMesh));
            floating.transform.SetParent(transform.parent, false);
            floating.transform.position = transform.position + Vector3.up * 1.1f;
            var label = floating.GetComponent<TextMesh>();
            label.font = font;
            label.fontSize = 56;
            label.characterSize = .085f;
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            label.text = $"{(earned ? "+" : "−")}{Math.Abs(delta)} 金币";
            label.color = earned ? new Color32(255, 216, 99, 255) : new Color32(255, 130, 116, 255);
            var renderer = floating.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = font.material;
            renderer.sortingOrder = 11000;
            floating.AddComponent<CoinFloat>().Initialize(label);
        }

        internal void BeginKitchenWork(CharacterDefinition character, Vector2 position, bool cooking, float multiplier,
            Action onStationReleased)
        {
            BindSprites(character);
            speedMultiplier = multiplier;
            releasePosition = onStationReleased;
            transform.position = RestaurantWorld.WorldPosition(position);
            UpdateWalkingDepth();
            SetCooking(cooking);
        }

        internal void SetCooking(bool cooking)
        {
            if (kitchenAnimation != null)
                StopCoroutine(kitchenAnimation);
            var action = cooking ? "CookNorth" : "IdleNorth";
            SetMotion(action);
            var frames = definition.Frames(action);
            var fps = cooking ? definition.Row.cookFps * speedMultiplier : definition.Row.idleFps;
            kitchenAnimation = StartCoroutine(PlayLoop(frames, fps));
        }

        private IEnumerator PlayLoop(Sprite[] frames, float fps)
        {
            while (true)
                yield return Play(frames, fps);
        }

        internal void BeginVisit(CharacterDefinition character, List<Vector2> route, Vector2 seatOffset, int chairOrder,
            Action onSeated, Action onSeatReleased, Action onVisitFinished)
        {
            BindSprites(character);
            releasePosition = onVisitFinished;
            StartCoroutine(Visit(route, seatOffset, chairOrder, onSeated, onSeatReleased));
        }

        private void PickUpDish(Sprite dish)
        {
            carriedDish = new GameObject("Carried Dish", typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
            carriedDish.transform.SetParent(transform, false);
            carriedDish.sprite = dish;
            carriedDish.sortingLayerID = spriteRenderer.sortingLayerID;
            carriedDish.sortingOrder = spriteRenderer.sortingOrder + 1;
            carriedDish.transform.localScale = Vector3.one * (DishWidth / dish.bounds.size.x);
            PlaceDishAtHand(CarryIdleHand);
        }

        private void PlaceDishAtHand(Vector2 hand)
        {
            var bounds = carriedDish.sprite.bounds;
            var dishBase = new Vector2(bounds.center.x, bounds.min.y);
            carriedDish.transform.localPosition = hand - dishBase * carriedDish.transform.localScale.x;
        }

        private IEnumerator WalkRoute(List<Vector2> route, int startIndex = 0)
        {
            for (var i = startIndex; i < route.Count; i++)
                yield return WalkTo(RestaurantWorld.WorldPosition(route[i]));
        }

        private IEnumerator Visit(List<Vector2> route, Vector2 seatOffset, int chairOrder, Action onSeated,
            Action onSeatReleased)
        {
            var row = definition.Row;
            var verticalSeat = Mathf.Abs(seatOffset.y) > Mathf.Abs(seatOffset.x);
            var facing = DiningAreas.ChairDirection(seatOffset);
            var transition = verticalSeat ? null : definition.Frames("SitDown" + facing);

            transform.position = RestaurantWorld.WorldPosition(route[0]);
            UpdateWalkingDepth();
            SetMotion("IdleSouth");
            yield return Play(definition.Frames("IdleSouth"), row.idleFps);
            yield return WalkRoute(route, 1);

            // A foreground chair back covers the seated guest. The upper and side seats tuck under the table.
            spriteRenderer.sortingOrder = chairOrder + (facing == "North" ? -1 : 1);
            SetMotion("Sit", transition == null ? .2f : transition.Length / row.transitionFps);
            if (transition != null)
                yield return Play(transition, row.transitionFps, mirror: definition.Row.alien && facing == "West");
            else if (row.alien)
                yield return new WaitForSeconds(.2f);

            var eating = definition.Frames("Eat" + facing);
            SetMotion("WaitSeated");
            spriteRenderer.sprite = row.alien
                ? definition.Frames("Stand" + (verticalSeat ? facing : "East"))[0]
                : eating[0];
            onSeated();
            while (!leaving)
                yield return null;

            if (served)
            {
                SetMotion(verticalSeat ? "EatVertical" : "EatSide", eating.Length / row.eatFps);
                for (var cycle = 0; cycle < row.mealCycles; cycle++)
                    yield return Play(eating, row.eatFps, mirror: row.alien && facing == "West");
            }

            if (row.alien)
            {
                SetMotion(served ? "Happy" : "Disappointed", .42f);
                spriteRenderer.sprite = definition.Frames("IdleSouth")[0];
                spriteRenderer.flipX = false;
                yield return new WaitForSeconds(.42f);
            }

            SetMotion("Stand", transition == null ? .2f : transition.Length / row.transitionFps);
            if (transition != null)
                yield return Play(transition, row.transitionFps, reverse: true, mirror: row.alien && facing == "West");
            else if (row.alien)
                yield return new WaitForSeconds(.2f);

            onSeatReleased();
            UpdateWalkingDepth();
            for (var i = route.Count - 2; i >= 0; i--)
                yield return WalkTo(RestaurantWorld.WorldPosition(route[i]));
            Destroy(gameObject);
        }

        private IEnumerator WalkTo(Vector2 destination)
        {
            if ((Vector2)transform.position == destination)
                yield break;

            var delta = destination - (Vector2)transform.position;
            var vertical = Mathf.Abs(delta.y) > Mathf.Abs(delta.x);
            var direction = vertical ? (delta.y > 0 ? "North" : "South") : "East";
            spriteRenderer.flipX = !vertical && delta.x < 0f;
            var action = carriedDish != null ? "CarryWalk" : "Walk";
            SetMotion(action + direction);
            var frames = definition.Frames(action + direction);
            if (carriedDish != null)
            {
                var hand = vertical ? CarryIdleHand : CarryWalkHand;
                if (spriteRenderer.flipX)
                    hand.x = -hand.x;
                PlaceDishAtHand(hand);
            }
            var elapsed = 0f;
            var row = definition.Row;
            var fps = vertical ? row.walkFps * .67f : row.walkFps;
            var cycleLength = row.motion switch
            {
                "squash" => .58f,
                "stride" => .84f,
                "amble" => .61f,
                "rock" => .88f,
                "float" => 1.02f,
                _ => .72f
            };
            while ((Vector2)transform.position != destination)
            {
                var position = (Vector2)transform.position;
                var next = Vector2.MoveTowards(position, destination, row.walkSpeed * speedMultiplier * Time.deltaTime);
                if (row.alien)
                {
                    // Keep the stride continuous across short path segments and changes of facing.
                    walkPhase = Mathf.Repeat(walkPhase + Vector2.Distance(position, next) / cycleLength, 1f);
                    spriteRenderer.sprite = frames[(int)(walkPhase * frames.Length) % frames.Length];
                }
                else
                {
                    spriteRenderer.sprite = frames[(int)(elapsed * fps) % frames.Length];
                }
                transform.position = next;
                UpdateWalkingDepth(direction == "North");
                elapsed += Time.deltaTime;
                yield return null;
            }
        }

        private void UpdateWalkingDepth(bool dishBehind = false)
        {
            var feet = transform.position - Vector3.up * StandingFootOffset;
            spriteRenderer.sortingOrder = RestaurantWorld.DepthOrder(feet);
            if (carriedDish != null)
                carriedDish.sortingOrder = spriteRenderer.sortingOrder + (dishBehind ? -1 : 1);
        }

        private IEnumerator Play(Sprite[] frames, float fps, bool reverse = false, bool mirror = false)
        {
            spriteRenderer.flipX = mirror;
            var frameTime = new WaitForSeconds(1f / fps);
            for (var i = 0; i < frames.Length; i++)
            {
                spriteRenderer.sprite = frames[reverse ? frames.Length - i - 1 : i];
                yield return frameTime;
            }
        }

        private void SetMotion(string action, float duration = 1f)
        {
            motionAction = action;
            if (!IsWalking(action))
                walkPhase = .25f;
            motionDuration = duration;
            motionStarted = Time.time;
        }

        private static bool IsWalking(string action) =>
            action.StartsWith("Walk", StringComparison.Ordinal) ||
            action.StartsWith("CarryWalk", StringComparison.Ordinal);

        private void LateUpdate()
        {
            if (definition == null || !definition.Row.alien || motionAction == null)
                return;

            var time = Time.time - motionStarted;
            var progress = Mathf.Clamp01(time / motionDuration);
            var walking = IsWalking(motionAction);
            var species = definition.Row.motion;
            var floating = species == "float";
            var direction = spriteRenderer.flipX ? -1f : 1f;
            var height = floating ? .046f : 0f;
            var stretch = 1f;
            var tilt = 0f;
            var idle = Mathf.Sin(time * 4f);

            if (walking)
            {
                var cycle = (walkPhase - .125f) * 2f * Mathf.PI;
                if (floating)
                    height += .020f * Mathf.Sin(cycle);
                else if (species != "squash")
                    height += (species == "rock" ? .004f : .009f) * Mathf.Abs(Mathf.Sin(cycle));
            }
            else
            {
                switch (motionAction)
                {
                    case "Sit": stretch = 1f - .22f * progress; break;
                    case "Stand": stretch = .78f + .22f * progress; break;
                    case "WaitSeated": stretch = .78f + .014f * idle; break;
                    case "EatSide":
                    case "EatVertical":
                        var chew = Mathf.Sin(time * 13f);
                        stretch = (motionAction == "EatSide" ? 1f : .78f) + .035f * chew;
                        tilt = -3f * chew;
                        break;
                    case "TakeOrderNorth": tilt = 3f * Mathf.Sin(time * 18f); break;
                    case "ServeEast": tilt = -9f * Mathf.Sin(progress * Mathf.PI); break;
                    case "CookNorth":
                        var stir = Mathf.Sin(time * 12f * speedMultiplier);
                        tilt = 6f * stir;
                        height += .025f * Mathf.Abs(stir);
                        break;
                    case "Happy": height += .10f * Mathf.Sin(progress * Mathf.PI); break;
                    case "Disappointed":
                        stretch -= .12f * Mathf.Sin(progress * Mathf.PI);
                        tilt = -6f * Mathf.Sin(progress * Mathf.PI);
                        break;
                    default: stretch += .027f * idle; break;
                }
            }

            if (floating && !walking)
                height += .019f * idle;
            var art = spriteRenderer.transform;
            art.localScale = new Vector3(1f + (1f - stretch) * .45f, stretch, 1f);
            art.localRotation = Quaternion.Euler(0f, 0f, tilt * direction);
            art.localPosition = Vector3.up * (height + (stretch - 1f) * .225f);
            if (orderBubble != null)
                PositionOrderBubble();

            if (carriedDish != null)
            {
                var hand = motionAction.EndsWith("East", StringComparison.Ordinal) ? CarryWalkHand : CarryIdleHand;
                hand.x *= direction;
                hand.y += walking && !floating ? height * .25f : height;
                if (motionAction == "ServeEast")
                    hand.x += direction * .07f * Mathf.Sin(progress * Mathf.PI);
                PlaceDishAtHand(hand);
            }
        }

        private void OnDestroy() => releasePosition?.Invoke();
    }

    internal sealed class CoinFloat : MonoBehaviour
    {
        private TextMesh label;
        private float elapsed;

        internal void Initialize(TextMesh text) => label = text;

        private void Update()
        {
            const float duration = 1.4f;
            elapsed += Time.deltaTime;
            transform.position += Vector3.up * (.52f * Time.deltaTime);
            var color = label.color;
            color.a = 1f - Mathf.InverseLerp(.55f, duration, elapsed);
            label.color = color;
            if (elapsed >= duration)
                Destroy(gameObject);
        }
    }
}
