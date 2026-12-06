using UnityEngine;

namespace CosmicKitchen
{
    internal static class ScreenLayout
    {
        internal static readonly Vector2 PortraitSize = new Vector2(1080f, 1920f);

        internal static Rect SafeArea
        {
            get
            {
                var safe = Screen.safeArea;
                return safe.width > 0f && safe.height > 0f
                    ? safe : new Rect(0f, 0f, Screen.width, Screen.height);
            }
        }

        internal static Rect SafeCanvasRect(Canvas canvas)
        {
            var safe = SafeArea;
            var origin = new Vector2(Screen.width, Screen.height) * .5f;
            return new Rect((safe.min - origin) / canvas.scaleFactor, safe.size / canvas.scaleFactor);
        }

        internal static void Fit(RectTransform content, Rect safe, bool alignTop = false)
        {
            var size = content.sizeDelta;
            var scale = Mathf.Min(1f, Mathf.Min(safe.width / size.x, safe.height / size.y));
            content.localScale = new Vector3(scale, scale, 1f);
            content.anchoredPosition = alignTop
                ? new Vector2(safe.center.x, safe.yMax - size.y * scale * .5f)
                : safe.center;
        }
    }
}
