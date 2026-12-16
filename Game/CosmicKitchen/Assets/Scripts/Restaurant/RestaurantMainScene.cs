using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace CosmicKitchen
{
    // Rendering is a projection of one simulation. No floor owns a timer or an order.
    public sealed partial class RestaurantMainScene : MonoBehaviour
    {
        Diner game;
        Font font;
        readonly Dictionary<string, Texture2D> art = new Dictionary<string, Texture2D>();
        string path;
        long Now => DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        float tick, sinceSave;
        bool paused, saveError;
        float scale, height, left, bottom;
        Vector2 down;
        bool dragged, pressed;
        bool useDayService, daySmoke;

        void Awake()
        {
            font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "PingFang SC", "Noto Sans CJK SC", "Noto Sans CJK", "Droid Sans Fallback" }, 36);
            if (!font) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if(characterGallery){SetupGallery();return;}
            StartFeedback();
            bool tourSmoke=Application.isBatchMode && Array.IndexOf(Environment.GetCommandLineArgs(),"-tourSmoke")>=0;
            bool starSmoke=Application.isBatchMode && Array.IndexOf(Environment.GetCommandLineArgs(),"-starSmoke")>=0;
            daySmoke=Application.isBatchMode && Array.IndexOf(Environment.GetCommandLineArgs(),"-daySmoke")>=0;
            bool smoke=tourSmoke || starSmoke || daySmoke;
            useDayService=!tourSmoke && !starSmoke;
            SetupView();
            path = smoke ? Path.Combine(Application.temporaryCachePath,"star-test-"+Guid.NewGuid().ToString("N")+".json")
                         : Path.Combine(Application.persistentDataPath, "orbit-v2.json");
            game = Read(path) ?? (useDayService ? Diner.NewDayGame() : new Diner{viewFloor=1});
            var recipes = JsonUtility.FromJson<RecipeBook>(Resources.Load<TextAsset>("RestaurantConfig/Menu").text);
            var pantry = JsonUtility.FromJson<Pantry>(Resources.Load<TextAsset>("RestaurantConfig/Ingredients").text);
            game.Bind(recipes.rows, pantry.rows);
            game.Configure(JsonUtility.FromJson<Expedition>(Resources.Load<TextAsset>("RestaurantConfig/Expedition").text));
            if(useDayService)
            {
                focus=1;
                night=false; // Day service uses the daytime room even between shifts.
                InitDayCrew();
                Save();
                if(daySmoke)StartCoroutine(DaySmoke());
                return;
            }
            game.Offline(Now);
            ResumeKitchen();
            if (game.pendingCoins + game.pendingXp > 0) page = 4;
            ResumeChallenge();
            Save();
            if(tourSmoke)StartCoroutine(TourSmoke());
            else if(smoke)StartCoroutine(StarSmoke());
        }

        // Opt-in packaged-player smoke test, isolated from player saves.
        System.Collections.IEnumerator TourSmoke()
        {
            yield return null;
            EnterTour();
            yield return null;
            var layout=new TableLayout(height,table);
            TourPointer(layout.X(0,3),layout.Y(0,3),true);
            yield return null;
            TourPointer(layout.X(2,3),layout.Y(2,3),false);
            yield return null;
            var saved=Read(path);
            if(saved==null||saved.tourCleared!=1||receipt==null||!receipt.Won||saved.coins<150)
            {
                Debug.LogError("TOUR SMOKE FAILED");
                Application.Quit(1);
                yield break;
            }
            AdvanceTour(1);
            yield return null;
            EnterTour();
            yield return null;
            TourPointer(layout.X(2,3),layout.Y(2,3),true);
            TourPointer(layout.X(0,3),layout.Y(0,3),false);
            SuspendTour();
            yield return null;
            saved=Read(path);
            if(saved==null||saved.tour==null||saved.tour.stage!=2||saved.tour.Count!=1||!saved.tour.carry)
            {
                Debug.LogError("TOUR SAVE FAILED");
                Application.Quit(1);
                yield break;
            }
            Debug.Log("TOUR SMOKE PASS");
            Application.Quit();
        }

        System.Collections.IEnumerator StarSmoke()
        {
            yield return null;
            OpenStars();
            chosen=game.Draw(new System.Random(2));
            game.Assign(chosen,true,Now);
            yield return null;
            run=new StarRun(game,chosen,new System.Random(13));
            chosen=null;
            for(int i=0;i<run.Gate+30&&!run.waiting&&!run.ended;i++){
                yield return null;
                if(run.Choosing||run.NearbyBook!=null)run.SimulateAction();else Strike(run.enemies.Find(run.Visible));
                yield return null;
                AdvanceStars(5);
            }
            yield return null;
            var saved=Read(path);
            if(saved==null||saved.victories.Count!=1||saved.roster[0].experience!=run.owner.experience || run.owner.experience<run.earned||!run.waiting){
                Debug.LogError("STAR SMOKE FAILED");
                Application.Quit(1);
                yield break;
            }
            Debug.Log("STAR SMOKE PASS "+run.owner.id+" "+run.earned+" "+run.hero.hp);
            Application.Quit();
        }

        Diner Read(string file)=>ProgressFile.Load(file,JsonUtility.FromJson<Diner>,message=>Debug.LogWarning(message));

        void Save()
        {
            if (characterGallery || game == null || paused) return;
            if(!useDayService)
            {
                CheckpointRun();
                game.Payroll(Now);
            }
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
            if (characterGallery || game == null || paused == value) return;
            if (useDayService)
            {
                if(value){ SuspendService(); Save(); }
                paused=value;
                return;
            }
            if (value) { SuspendTour(); holdingCook=pressed=false; if(holdTarget)holdTarget.Release(); Save(); paused = true; }
            else
            {
                paused = false;
                game.Offline(Now);
                if (run==null && game.pendingCoins + game.pendingXp > 0 && page!=TourPage) page = 4;
                Save();
            }
        }
        void OnApplicationFocus(bool active)
        {
            if(useDayService){ if(!active)SuspendService(); return; }
            if(!characterGallery && !active){holdingCook=pressed=false;SuspendTour();}
        }
        void OnApplicationQuit() => Save();

        void Update()
        {
            if(characterGallery){UpdateGallery();return;}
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
            if(useDayService)
            {
                if(!daySmoke)
                {
                    if(!servicePaused)
                    {
                        Fly(Time.unscaledDeltaTime);
                        tick=flightSeconds%60f;
                    }
                    if(service==null) AdvanceDayRecruitment(Time.unscaledDeltaTime);
                    else AdvanceService(Time.unscaledDeltaTime);
                    UpdateServiceInput(safe.yMax);
                    sinceSave+=Time.unscaledDeltaTime;
                    if(sinceSave>10 && (service!=null || saveError))Save();
                }
                return;
            }
            Vector2 point = new Vector2((Input.mousePosition.x - left) / scale, (safe.yMax - Input.mousePosition.y) / scale);
            AdvanceTour(Time.unscaledDeltaTime);
            if (Input.GetMouseButtonDown(0))
            {
                down = point;
                pressed = true;
                dragged = false;
                if(TourPointer(point.x,point.y,true))dragged=true;
            }
            if (pressed && Input.GetMouseButton(0) && (point - down).magnitude > 8)
            {
                dragged = true;
                TourPointer(point.x,point.y,false);
                if (page == 0 && focus == 0) { scroll += point.y - down.y; down = point; }
            }
            if (pressed && Input.GetMouseButtonUp(0))
            {
                TourPointer(point.x,point.y,false);
                tourTouch=false;
                pressed = false;
            }
            if (page == 0 && focus == 0) scroll += Input.mouseScrollDelta.y * 90;
            if (Input.GetKeyDown(KeyCode.Escape) && page != 4)
            {
                if (page != 0) ClosePage();
                else focus = 0;
            }
            Fly(Time.unscaledDeltaTime);
            if (page == 4) return;
            AdvanceDraw(Time.unscaledDeltaTime);
            tick += Time.deltaTime;
            while (tick >= .05f) { StepKitchen(); tick -= .05f; }
            sinceSave += Time.unscaledDeltaTime;
            if (sinceSave > 10) Save();
        }

        static Color Tint(float r,float g,float b,float a) => new Color(r,g,b,a);
        static Color Hex(uint value) => new Color32((byte)(value >> 16), (byte)(value >> 8), (byte)value, 255);
    }
}
