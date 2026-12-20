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
        readonly Dictionary<string, Texture2D> art = new Dictionary<string, Texture2D>();
        string path;
        long Now => DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        float sinceSave;
        bool paused, saveError;
        float scale, height, left, bottom;
        Vector2 down;
        bool dragged, pressed;
        bool daySmoke;

        void Awake()
        {
            font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "PingFang SC", "Noto Sans CJK SC", "Noto Sans CJK", "Droid Sans Fallback" }, 36);
            if (!font) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            StartFeedback();
            daySmoke=Application.isBatchMode && Array.IndexOf(Environment.GetCommandLineArgs(),"-daySmoke")>=0;
            SetupView();
            path = daySmoke ? Path.Combine(Application.temporaryCachePath,"day-test-"+Guid.NewGuid().ToString("N")+".json")
                         : Path.Combine(Application.persistentDataPath, "orbit-v2.json");
            game = Read(path) ?? Diner.NewDayGame();
            var recipes = JsonUtility.FromJson<RecipeBook>(Resources.Load<TextAsset>("RestaurantConfig/Menu").text);
            var pantry = JsonUtility.FromJson<Pantry>(Resources.Load<TextAsset>("RestaurantConfig/Ingredients").text);
            game.Bind(recipes.rows, pantry.rows);
            game.Configure(JsonUtility.FromJson<Expedition>(Resources.Load<TextAsset>("RestaurantConfig/Expedition").text));
            InitDayCrew();
            Save();
            if(daySmoke)StartCoroutine(DaySmoke());
            else if (Tutorial.GuestLimit == 1) BeginService();
        }
        Diner Read(string file)=>ProgressFile.Load(file,JsonUtility.FromJson<Diner>,message=>Debug.LogWarning(message));

        void Save()
        {
            if (game == null || paused) return;
            game.savedAt = Math.Max(game.savedAt, Now);
            sinceSave = 0;
            try
            {
                ProgressFile.Write(path, JsonUtility.ToJson(game));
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
        void OnApplicationFocus(bool active) { if(!active)SuspendService(); }
        void OnApplicationQuit() => Save();

        void Update()
        {
            if (paused || game == null) return;
            UpdateMusic();
            var safe = Screen.safeArea;
            scale = Mathf.Min(safe.width / 720f, safe.height / 1040f);
            if (scale <= 0) return;
            viewportHeight = Screen.height;
            topInset = (viewportHeight-safe.yMax)/scale;
            BottomInset = safe.yMin/scale;
            height = safe.height / scale;
            left = safe.center.x - scale * 360;
            bottom = height - 168;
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
