using QFramework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CosmicKitchen
{
    public sealed class KitchenDemoController : MonoBehaviour, IController
    {
        private Text status;
        private Text actionLabel;
        private IUnRegister plateSubscription;

        public IArchitecture GetArchitecture() => KitchenArchitecture.Interface;

        private void Start()
        {
            CreateInterface();
            plateSubscription = this.GetModel<KitchenModel>().PlateInHand
                .RegisterWithInitValue(UpdatePlateDisplay);
        }

        private void OnDestroy()
        {
            plateSubscription?.UnRegister();
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Space))
                Interact();
        }

        private void Interact()
        {
            this.SendCommand(new InteractWithCounterCommand());
        }

        private void UpdatePlateDisplay(bool plateInHand)
        {
            status.text = plateInHand ? "Plate in hand" : "Plate on the counter";
            actionLabel.text = plateInHand ? "Put down plate" : "Pick up plate";
        }

        private void CreateInterface()
        {
            var canvasObject = new GameObject("Kitchen HUD", typeof(Canvas), typeof(CanvasScaler),
                typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(transform, false);
            canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(960, 540);
            scaler.matchWidthOrHeight = 0f;

            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            status = CreateLabel("Plate status", canvasObject.transform, font, 32, new Vector2(0, 60));

            var buttonObject = new GameObject("Interact", typeof(RectTransform), typeof(Image), typeof(Button));
            buttonObject.transform.SetParent(canvasObject.transform, false);
            var rect = (RectTransform)buttonObject.transform;
            rect.sizeDelta = new Vector2(320, 80);

            var image = buttonObject.GetComponent<Image>();
            image.color = new Color(0.16f, 0.25f, 0.34f);
            var button = buttonObject.GetComponent<Button>();
            button.targetGraphic = image;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(Interact);

            actionLabel = CreateLabel("Action label", buttonObject.transform, font, 28, Vector2.zero);
            var hint = CreateLabel("Keyboard hint", canvasObject.transform, font, 20, new Vector2(0, -72));
            hint.text = "Space";

            if (EventSystem.current == null)
            {
                var eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
                eventSystem.transform.SetParent(transform, false);
            }
        }

        private static Text CreateLabel(string name, Transform parent, Font font, int fontSize, Vector2 position)
        {
            var label = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            label.transform.SetParent(parent, false);
            label.rectTransform.sizeDelta = new Vector2(320, 48);
            label.rectTransform.anchoredPosition = position;
            label.font = font;
            label.fontSize = fontSize;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = Color.white;
            label.raycastTarget = false;
            return label;
        }
    }
}
