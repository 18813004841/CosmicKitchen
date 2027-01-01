using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace CosmicKitchen
{
    public sealed partial class RestaurantMainScene : MonoBehaviour
    {
        Diner game;
        Font font;
        string buildLabel;
        readonly Dictionary<string, Texture2D> art = new Dictionary<string, Texture2D>();
        string path;
        long Now => DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        float sinceSave;
        bool paused, saveError;
        float scale, height, left, bottom;
        Vector2 down;
        bool dragged, pressed;
        bool daySmoke;
#if CK_PACKED_ART && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")]
        static extern string CKReadProgress(string key);
        [System.Runtime.InteropServices.DllImport("__Internal")]
        static extern int CKWriteProgress(string key, string data);
#endif
        WeChatProgress wechatProgress;
        bool loadError;

        void Awake()
        {
#if CK_PACKED_ART
            buildLabel = Resources.Load<TextAsset>("WeChatBuildLabel")?.text.Trim();
            font = Resources.Load<Font>("NotoSC");
#else
            font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "PingFang SC", "Noto Sans CJK SC", "Noto Sans CJK", "Droid Sans Fallback" }, 36);
#endif
            if (!font) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            StartFeedback();
            daySmoke=Application.isBatchMode && Array.IndexOf(Environment.GetCommandLineArgs(),"-daySmoke")>=0;
            SetupView();
            path = daySmoke ? Path.Combine(Application.temporaryCachePath,"day-test-"+Guid.NewGuid().ToString("N")+".json")
                         : Path.Combine(Application.persistentDataPath, "orbit-v2.json");
#if CK_PACKED_ART && !UNITY_EDITOR
            if (!daySmoke)
            {
                wechatProgress = new WeChatProgress(CKReadProgress, CKWriteProgress);
                try { game = wechatProgress.Load(path, JsonUtility.FromJson<Diner>, Debug.LogWarning); }
                catch (Exception error)
                {
                    Debug.LogError(error);
                    loadError = true;
                }
            }
#endif
            if (wechatProgress == null) game = Read(path);
            if (game == null) game = Diner.NewDayGame();
#if CK_PACKED_ART && !UNITY_EDITOR
            if(!daySmoke && !loadError) CKRankSave(game.rankSaveId ?? "");
#endif
            var recipes = JsonUtility.FromJson<RecipeBook>(Resources.Load<TextAsset>("RestaurantConfig/Menu").text);
            var pantry = JsonUtility.FromJson<Pantry>(Resources.Load<TextAsset>("RestaurantConfig/Ingredients").text);
            game.Bind(recipes.rows, pantry.rows);
            game.Configure(JsonUtility.FromJson<Expedition>(Resources.Load<TextAsset>("RestaurantConfig/Expedition").text));
            InitDayCrew();
            if(game.daysClosed>=3 && !loadError)
            {
                game.bestDailyRevenue=Math.Max(game.bestDailyRevenue,game.lastEarned);
                SyncFriends();
            }
            Save();
            if(daySmoke)StartCoroutine(DaySmoke());
            else if (Tutorial.GuestLimit == 1) BeginService();
        }
        Diner Read(string file)=>ProgressFile.Load(file,JsonUtility.FromJson<Diner>,message=>Debug.LogWarning(message));

        void Save()
        {
            if (game == null || paused || loadError) return;
            game.savedAt = Math.Max(game.savedAt, Now);
            sinceSave = 0;
            try
            {
                string data = JsonUtility.ToJson(game);
                if (wechatProgress != null) wechatProgress.Write(data);
                else ProgressFile.Write(path, data);
                saveError = false;
            }
            catch (Exception e) { Debug.LogError(e); saveError = true; }
        }

        void OnApplicationPause(bool value)
        {
            if (game == null || paused == value) return;
            if(value){ SuspendService(); Save(); }
            paused=value;
        }
        void OnApplicationFocus(bool active)
        {
            if (!active && game != null && !paused) { SuspendService(); Save(); }
        }
        void OnApplicationQuit() => Save();

        const float InfoLeft = 86, InfoWidth = 312;
        float headerCenter, infoScale = 1;

        void FitServiceHeader(ref Rect safe)
        {
            headerCenter = 0;
            infoScale = 1;
            var menu = GameViewport.MenuButton;
            if (service == null || menu.width <= 0 || menu.height <= 0 || menu.center.y <= safe.yMax) return;

            // WeChat reports the capsule alone. Reserve the adjacent gamepad and gap
            // even while the gamepad is hidden, so the HUD stays still on launch.
            float edge = (menu.xMin - safe.center.x - 1.5f * menu.height) / scale + 360;
            float available = edge - InfoLeft - 12;
            if (available < InfoWidth * .8f) return; // Keep the full row below the menu.

            float limit = GameViewport.StatusBottom;
            var native = Screen.safeArea;
            if (native.height > 0) limit = Mathf.Min(limit, native.yMax);
            if (limit <= safe.yMax) return;
            infoScale = Mathf.Min(1, available / InfoWidth);
            headerCenter = 32;
            safe.yMax = Mathf.Min(limit, menu.center.y + headerCenter * scale);
        }

        void Update()
        {
            if (paused || game == null) return;
            UpdateMusic();
            var safe = GameViewport.SafeArea;
            scale = Mathf.Min(safe.width / 720f, safe.height / 1040f);
            if (scale <= 0) return;
            FitServiceHeader(ref safe);
            viewportHeight = Screen.height;
            topInset = (viewportHeight-safe.yMax)/scale;
            BottomInset = safe.yMin/scale;
            height = safe.height / scale;
            left = safe.center.x - scale * 360;
            bottom = height - 168;
#if CK_WX_PACKS && !UNITY_EDITOR
            if(PreparingView())return;
#endif
            if(friendsOpen)
            {
                if(Input.GetKeyDown(KeyCode.Escape))CloseFriends();
                return;
            }
            if(!daySmoke)
            {
                if(!servicePaused) Fly(Time.unscaledDeltaTime);
                if (Unlocking)
                {
                    unlockTime += Time.unscaledDeltaTime;
                    if (unlockTime >= UnlockDuration) unlocking = FeatureUnlock.None;
                    return;
                }
                if(service==null) AdvanceDayRecruitment(Time.unscaledDeltaTime);
                else AdvanceService(Time.unscaledDeltaTime);
                UpdateServiceInput(safe.yMax);
                sinceSave+=Time.unscaledDeltaTime;
                if(sinceSave>10 && (service!=null || saveError))Save();
            }
        }
        static Color Tint(float r,float g,float b,float a) => new Color(r,g,b,a);
        static Color Hex(uint value) => new Color32((byte)(value >> 16), (byte)(value >> 8), (byte)value, 255);
    }
}
