using UnityEngine;
using UnityEngine.EventSystems;

namespace Sanctuary.World
{
    public sealed class WorldStick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public RectTransform pad, knob;
        public Vector2 Value { get; private set; }
        int? pointer;

        public void OnPointerDown(PointerEventData data)
        {
            if (pointer.HasValue || data.button != PointerEventData.InputButton.Left) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                (RectTransform)pad.parent, data.position, data.pressEventCamera, out var origin)) return;
            pointer = data.pointerId;
            pad.anchoredPosition = origin;
        }

        public void OnDrag(PointerEventData data)
        {
            if (pointer != data.pointerId || !RectTransformUtility.ScreenPointToLocalPointInRectangle(
                (RectTransform)pad.parent, data.position, data.pressEventCamera, out var point)) return;
            pad.gameObject.SetActive(true);
            float range = (pad.rect.width - knob.rect.width) * .5f;
            Value = Vector2.ClampMagnitude((point - pad.anchoredPosition) / range, 1);
            if (Value.sqrMagnitude < .01f) Value = Vector2.zero;
            knob.anchoredPosition = Value * range;
        }

        public void OnPointerUp(PointerEventData data)
        {
            if (pointer == data.pointerId) Release();
        }

        void OnDisable() => Release();
        void OnApplicationFocus(bool focused) { if (!focused) Release(); }
        void OnApplicationPause(bool paused) { if (paused) Release(); }

        void Release()
        {
            pointer = null;
            Value = Vector2.zero;
            if (knob) knob.anchoredPosition = Vector2.zero;
            if (pad) pad.gameObject.SetActive(false);
        }
    }
}
