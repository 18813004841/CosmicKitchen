using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Sanctuary
{
    // One physical-pixel viewport for the loading overlay, game UI and input.
    internal static class GameViewport
    {
#if !UNITY_EDITOR && (UNITY_WEBGL || SANCTUARY_WECHAT_SDK || UNITY_ANDROID || UNITY_IOS)
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void LimitFrameRate()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 30;
        }
#endif

        public static Rect MenuButton { get; private set; }
        public static float StatusBottom { get; private set; }
        public static Rect SafeArea
        {
            get
            {
                var safe = Screen.safeArea;
#if SANCTUARY_WECHAT_SDK && !UNITY_EDITOR
                if (Screen.width != width || Screen.height != height || Time.unscaledTime >= refreshAt)
                {
                    width = Screen.width;
                    height = Screen.height;
                    refreshAt = Time.unscaledTime + (Time.timeSinceLevelLoad < 10f ? .5f : 2f);
                    wechat = ReadWeChatBounds(width, height);
                }
                if (safe.width <= 0 || safe.height <= 0) return wechat;
                return Rect.MinMaxRect(Mathf.Max(safe.xMin, wechat.xMin), Mathf.Max(safe.yMin, wechat.yMin),
                    Mathf.Min(safe.xMax, wechat.xMax), Mathf.Min(safe.yMax, wechat.yMax));
#else
                return safe;
#endif
            }
        }

#if SANCTUARY_WECHAT_SDK && !UNITY_EDITOR
        static int width, height;
        static float refreshAt;
        static Rect wechat;
        static bool warned;

        static Rect ReadWeChatBounds(int w, int h)
        {
            try
            {
                MenuButton = default;
                var win = WeChatWASM.WX.GetWindowInfo();
                if (win.windowWidth > 0 && win.windowHeight > 0)
                {
                    var area = win.safeArea;
                    float status = Mathf.Max((float)win.statusBarHeight, (float)(area?.top ?? 0));
                    float sx = w / (float)win.windowWidth, sy = h / (float)win.windowHeight;
                    StatusBottom = h - Mathf.Ceil(status * sy);
                    // Some clients briefly return an empty menu rect. Leave the right side free
                    // until the next refresh, and keep the actual window safe insets.
                    float capsule = Mathf.Max(status + 44, 88);
                    if (status > 0 && win.windowWidth >= 320)
                        MenuButton = new Rect(w - 112 * sx, h - (status + 38) * sy, 112 * sx, 32 * sy);
                    try
                    {
                        var menu = WeChatWASM.WX.GetMenuButtonBoundingClientRect();
                        if (menu != null && menu.left > 0 && menu.left < win.windowWidth &&
                            menu.top >= 0 && menu.bottom > menu.top && menu.bottom < win.windowHeight * .4)
                        {
                            capsule = (float)menu.bottom;
                            MenuButton = new Rect((float)menu.left * sx, h - capsule * sy,
                                w - (float)menu.left * sx, (capsule - (float)menu.top) * sy);
                        }
                    }
                    catch (System.Exception error)
                    {
                        if (!warned) Debug.LogWarning("WeChat menu unavailable: " + error.Message);
                        warned = true;
                    }
                    return FromWindow(w, h, (float)win.windowWidth, (float)win.windowHeight,
                      (float)(area?.left ?? 0), (float)(area?.top ?? 0),
                      (float)(area?.right ?? 0), (float)(area?.bottom ?? 0), status, capsule);
                }
            }
            catch (System.Exception error)
            {
                if (!warned) Debug.LogWarning("WeChat safe area unavailable: " + error.Message);
                warned = true;
            }
            // Reserve space for the capsule and home indicator during SDK startup.
            return Rect.MinMaxRect(0, h * .045f, w, h * .87f);
        }
#endif

        // WeChat measures from the top left in logical pixels. Unity uses the bottom left.
        internal static Rect FromWindow(float w, float h, float windowW, float windowH,
            float left, float top, float right, float bottom, float status, float capsule)
        {
            float sx = w / windowW, sy = h / windowH;
            float upper = Mathf.Max(Mathf.Max(top, status), capsule) + 6;
            float lower = bottom > 0 && bottom <= windowH ? windowH - bottom : windowH * .045f;
            return Rect.MinMaxRect(Mathf.Ceil(left * sx), Mathf.Ceil(lower * sy),
                Mathf.Floor((right > left ? Mathf.Min(right, windowW) : windowW) * sx),
                h - Mathf.Ceil(upper * sy));
        }
    }

    public sealed class GameStartup : MonoBehaviour
    {
        Texture2D cover;
        AsyncOperation loading;
        string version;
        GUIStyle versionStyle;

        IEnumerator Start()
        {
            cover = Resources.Load<Texture2D>("ShelterLoading");
            var label = Resources.Load<TextAsset>("WeChatBuildLabel");
            version = label ? label.text.Trim() : "v" + Application.version;
            yield return null;
            loading = SceneManager.LoadSceneAsync("ShelterHome");
            if (loading == null) yield break;
            loading.allowSceneActivation = false;
            while (loading.progress < .9f) yield return null;
            // Present a full progress bar for one frame before switching scenes.
            yield return null;
            loading.allowSceneActivation = true;
            yield return loading;
        }

        void DrawCover(Rect screen)
        {
            float height = screen.width * cover.height / cover.width;
            if (height >= screen.height)
            {
                GUI.DrawTexture(screen, cover, ScaleMode.ScaleAndCrop);
                return;
            }

            // Stretch only the empty sky and counter. Keep the hero and shelter at native aspect.
            const float edge = .12f;
            float margin = Mathf.Round((screen.height - height) * .5f + height * edge);
            GUI.DrawTextureWithTexCoords(new Rect(0, 0, screen.width, margin),
                cover, new Rect(0, 1 - edge, 1, edge));
            GUI.DrawTextureWithTexCoords(new Rect(0, margin, screen.width, screen.height - 2 * margin),
                cover, new Rect(0, edge, 1, 1 - 2 * edge));
            GUI.DrawTextureWithTexCoords(new Rect(0, screen.height - margin, screen.width, margin),
                cover, new Rect(0, 0, 1, edge));
        }

        void OnGUI()
        {
            if (!cover || Event.current.type != EventType.Repaint) return;
            var screen = new Rect(0, 0, Screen.width, Screen.height);
            var oldColor = GUI.color;
            GUI.color = Color.white;
            DrawCover(screen);

            float width = Mathf.Min(screen.width, screen.height * 9f / 16f);
            var safe = GameViewport.SafeArea;
            float y = screen.height - Mathf.Max(width * .16f, safe.yMin + width * .12f);
            var bar = new Rect(screen.center.x - width * .36f, y, width * .72f, width * .018f);
            GUI.color = new Color32(69, 59, 106, 255);
            GUI.DrawTexture(bar, Texture2D.whiteTexture);
            GUI.color = new Color32(255, 201, 83, 255);
            bar.width *= loading == null ? 0 : Mathf.Clamp01(loading.progress / .9f);
            GUI.DrawTexture(bar, Texture2D.whiteTexture);
            int size = Mathf.Max(12, Mathf.RoundToInt(width * .029f));
            if (versionStyle == null)
                versionStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleRight };
            versionStyle.fontSize = size;
            versionStyle.normal.textColor = Color.white;
            var rect = new Rect(safe.xMin, screen.height - safe.yMin - 2.5f * size,
                safe.width - size, 2 * size);
            GUI.color = Color.black;
            GUI.Label(rect, version, versionStyle);
            rect.y -= 1;
            GUI.color = Color.white;
            GUI.Label(rect, version, versionStyle);
            GUI.color = oldColor;
        }
    }
}

