using UnityEngine;
using UnityEngine.UI;

namespace CosmicKitchen
{
    public sealed class LoadingScreen : MonoBehaviour
    {
        [SerializeField] private RawImage background;
        [SerializeField] private Texture landscapeArtwork;
        [SerializeField] private AspectRatioFitter backgroundFit;
        [SerializeField] private RectTransform safeContent;
        [SerializeField] private Text status;

        private Texture portraitArtwork;
        private Font fallbackFont;

        private void Awake()
        {
            portraitArtwork = background.texture;
            UpdateBackground();
        }

        private void OnRectTransformDimensionsChange()
        {
            if (portraitArtwork != null)
                UpdateBackground();
        }

        private void LateUpdate()
        {
            if (Screen.width <= 0 || Screen.height <= 0)
                return;

            var safe = ScreenLayout.SafeArea;
            var screenSize = new Vector2(Screen.width, Screen.height);
            safeContent.anchorMin = new Vector2(safe.xMin / screenSize.x, safe.yMin / screenSize.y);
            safeContent.anchorMax = new Vector2(safe.xMax / screenSize.x, safe.yMax / screenSize.y);
        }

        private void UpdateBackground()
        {
            var size = ((RectTransform)transform).rect.size;
            var artwork = size.x > size.y ? landscapeArtwork : portraitArtwork;
            background.texture = artwork;
            backgroundFit.aspectRatio = (float)artwork.width / artwork.height;
        }

        public void ShowSceneLoadFailure()
        {
            const string message = "主场景加载失败";
            fallbackFont = Font.CreateDynamicFontFromOSFont(
                new[] { "Microsoft YaHei", "PingFang SC", "Noto Sans CJK SC", "Droid Sans Fallback" },
                status.fontSize);

            if (fallbackFont != null)
            {
                fallbackFont.RequestCharactersInTexture(message, status.fontSize);
                if (System.Array.TrueForAll(message.ToCharArray(), fallbackFont.HasCharacter))
                {
                    status.font = fallbackFont;
                    status.text = message;
                    return;
                }
            }

            status.text = "Main scene failed to load";
        }

        private void OnDestroy()
        {
            if (fallbackFont != null)
                Destroy(fallbackFont);
        }
    }
}
