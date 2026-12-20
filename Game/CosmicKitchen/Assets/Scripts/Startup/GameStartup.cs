using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CosmicKitchen
{
    public sealed class GameStartup : MonoBehaviour
    {
        Texture2D cover;
        AsyncOperation loading;

        IEnumerator Start()
        {
            cover = Resources.Load<Texture2D>("JinjinLoading");
            yield return null;
            loading = SceneManager.LoadSceneAsync("MainScene");
            yield return loading;
        }

        void OnGUI()
        {
            if (!cover || Event.current.type != EventType.Repaint) return;
            var screen = new Rect(0, 0, Screen.width, Screen.height);
            var oldColor = GUI.color;
            GUI.color = new Color32(16, 11, 48, 255);
            GUI.DrawTexture(screen, Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.DrawTexture(screen, cover, ScaleMode.ScaleToFit);

            float width = Mathf.Min(screen.width, screen.height * 9f / 16f);
            float y = screen.center.y + width * .73f;
            var bar = new Rect(screen.center.x - width * .36f, y, width * .72f, width * .018f);
            GUI.color = new Color32(69, 59, 106, 255);
            GUI.DrawTexture(bar, Texture2D.whiteTexture);
            GUI.color = new Color32(255, 201, 83, 255);
            bar.width *= loading == null ? 0 : Mathf.Clamp01(loading.progress / .9f);
            GUI.DrawTexture(bar, Texture2D.whiteTexture);
            GUI.color = oldColor;
        }
    }
}
