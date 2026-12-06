using QFramework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CosmicKitchen
{
    public sealed class RestaurantMainScene : MonoBehaviour, IController
    {
        internal const string ScenePath = "Assets/Scenes/MainScene.scene";
        private Camera sceneCamera;
        private Font ownedFont;
        private UserDataModel user;
        private RestaurantHud hud;
        private RestaurantCharacterManager characters;
        private RestaurantOrders orders;
        private RectTransform header;
        private CanvasGroup headerControls;
        private Canvas uiCanvas;
        private DiningExpansion diningExpansion;
        private bool restarting;
        private bool paused;
        private bool gameOver;
        private float timeScaleBeforePause;
        private bool checkAutoShopping = true;
        private System.Action resizeRoom;

        public IArchitecture GetArchitecture() => KitchenArchitecture.Interface;

        private void Start()
        {
            var configuration = this.GetUtility<RestaurantConfiguration>();
            configuration.Validate();
            user = this.GetModel<UserDataModel>();

            sceneCamera = new GameObject("Restaurant Camera", typeof(Camera), typeof(AudioListener))
                .GetComponent<Camera>();
            sceneCamera.tag = "MainCamera";
            sceneCamera.transform.SetParent(transform, false);
            sceneCamera.transform.localPosition = new Vector3(0, 0, -10f);
            sceneCamera.orthographic = true;
            sceneCamera.clearFlags = CameraClearFlags.SolidColor;
            sceneCamera.backgroundColor = new Color32(19, 8, 18, 255);
            FitCamera();

            var room = new GameObject("Restaurant and Kitchen").transform;
            room.SetParent(transform, false);
            var scene = configuration.Read<SceneTable>("Restaurant");
            var diningTable = user.Dining;
            var routes = new RestaurantRouteManager(diningTable, scene.counter);
            resizeRoom = RestaurantWorld.Build(room, scene, routes);

            var dining = new GameObject("Dining Areas").transform;
            dining.SetParent(transform, false);
            if (EventSystem.current == null)
            {
                var events = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
                events.transform.SetParent(transform, false);
            }

            var canvas = new GameObject("Restaurant UI", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas.transform.SetParent(transform, false);
            uiCanvas = canvas.GetComponent<Canvas>();
            uiCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = ScreenLayout.PortraitSize;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            ownedFont = Font.CreateDynamicFontFromOSFont(
                new[] { "Microsoft YaHei", "PingFang SC", "Noto Sans CJK SC", "Noto Sans CJK", "Droid Sans Fallback" }, 30);
            var font = ownedFont != null ? ownedFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var viewport = RestaurantUi.Rect(canvas.transform, "Portrait Layout", ScreenLayout.PortraitSize * .5f,
                ScreenLayout.PortraitSize);
            header = RestaurantUi.Rect(viewport, "Safe Area Header", new Vector2(540, 100), new Vector2(1080, 200));
            headerControls = header.gameObject.AddComponent<CanvasGroup>();

            var orderLayout = configuration.Read<OrdersTable>("Orders");
            characters = new RestaurantCharacterManager(transform, routes,
                configuration.Read<RestaurantCharacterTable>("Characters"), diningTable, scene, user,
                orderLayout.background, font);
            hud = new RestaurantHud(viewport, header, configuration, user, font, characters, TryRestart,
                () => paused, SetPaused);
            var seatCount = 0;
            foreach (var area in diningTable.rows)
                seatCount += area.chairOffsets.Length;
            orders = new RestaurantOrders(viewport, orderLayout, font, seatCount, hud.InspectOrder);
            characters.OrdersChanged += RefreshOrders;
            diningExpansion = new DiningExpansion(dining, viewport, sceneCamera, user, font, hud.ShowDiningPurchase);
            user.Changed += RefreshUser;
            RefreshUser();
        }

        private void Update()
        {
            if (hud == null || restarting || paused)
                return;

            user.AdvanceClock(Time.deltaTime);
            if (checkAutoShopping)
            {
                checkAutoShopping = false;
                user.ReplenishIfShort();
            }
            hud.ShowClock(user.ClockMinute);
            characters.Tick();
            if (gameOver)
                return;
            orders.Tick();
            hud.TickCooking();
        }

        private void LateUpdate()
        {
            FitCamera();
            if (header != null && Screen.width > 0 && Screen.height > 0)
            {
                var safe = ScreenLayout.SafeCanvasRect(uiCanvas);
                ScreenLayout.Fit(header, safe, alignTop: true);
                hud?.FitScreen(safe);
                orders?.FitScreen(safe);
            }
            hud?.PositionClock(sceneCamera);
            diningExpansion?.PositionMarkers();
        }

        private void RefreshUser()
        {
            checkAutoShopping = true;
            characters.RefreshStaff();
            characters.RefreshProsperity();
            diningExpansion.Refresh();
            hud.RefreshUser();
            hud.ShowProsperity(characters.Prosperity);
            hud.ShowServiceStatus();
            RefreshOrders();
            if (!gameOver && user.Coins < 0)
            {
                gameOver = true;
                SetPaused(true);
                hud.ShowGameOver();
            }
        }

        private void RefreshOrders() => orders.Refresh(characters.Orders, user);

        private void FitCamera()
        {
            if (sceneCamera == null || Screen.width == 0 || Screen.height == 0)
                return;

            var aspect = (float)Screen.width / Screen.height;
            var topInset = Mathf.Max(0f, Screen.height - ScreenLayout.SafeArea.yMax)
                * RestaurantWorld.DesignWidth / Screen.width;
            if (RestaurantWorld.ConfigureViewport(aspect, topInset))
                resizeRoom?.Invoke();
            sceneCamera.orthographicSize = .5f * Mathf.Max(RestaurantWorld.Height, RestaurantWorld.Width / aspect);
            sceneCamera.transform.localPosition = new Vector3(0f, RestaurantWorld.CameraCenterY, -10f);
        }

        private void OnDestroy()
        {
            SetPaused(false);
            if (user != null && hud != null)
            {
                user.Changed -= RefreshUser;
                characters.OrdersChanged -= RefreshOrders;
                if (restarting)
                    user.ResetProgress();
                else
                {
                    characters.CancelPlayerCooking(characters.PlayerOrder);
                    user.SaveClock();
                }
            }

            if (ownedFont != null)
                Destroy(ownedFont);
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused && hud != null && !restarting)
                user.SaveClock();
        }

        private void SetPaused(bool value)
        {
            if (paused == value)
                return;
            paused = value;
            if (headerControls != null)
                headerControls.interactable = !paused;
            if (paused)
            {
                timeScaleBeforePause = Time.timeScale;
                Time.timeScale = 0f;
            }
            else
                Time.timeScale = timeScaleBeforePause;
        }

        private bool TryRestart()
        {
            if (restarting)
                return false;
            try
            {
                restarting = SceneManager.LoadSceneAsync(GameStartup.ScenePath, LoadSceneMode.Single) != null;
                return restarting;
            }
            catch (System.Exception exception)
            {
                Debug.LogException(exception, this);
                return false;
            }
        }

#if UNITY_EDITOR
        [ContextMenu("Save alternate portrait and add one coin")]
        private void VerifyUserSave()
        {
            if (!Application.isPlaying)
                return;

            var model = this.GetModel<UserDataModel>();
            var config = this.GetUtility<RestaurantConfiguration>();
            var defaultPortrait = config.Read<HudAvatar>("Avatar").portrait;
            var alternate = config.Read<HudFunction>("Staff").icon;
            model.Save(model.Portrait == defaultPortrait ? alternate : defaultPortrait, checked(model.Coins + 1));
        }
#endif
    }
}
