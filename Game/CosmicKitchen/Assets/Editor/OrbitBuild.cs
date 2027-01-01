using UnityEngine;
using UnityEditor;
using UnityEditor.Build.Reporting;
using System;
using CosmicKitchen;

public static class OrbitBuild
{
    [MenuItem("Tools/Cosmic Kitchen/Build WeChat (Optimized)")]
    public static void WeChat()
    {
        var root=System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath,".."));
        var script=System.IO.Path.Combine(root,"Tools","BuildWeChat.ps1");
        var shell=Environment.GetEnvironmentVariable("CK_PWSH") ?? "pwsh.exe";
        var bundled=System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            ".cache/codex-runtimes/codex-primary-runtime/dependencies/native/powershell/pwsh.exe");
        if(shell=="pwsh.exe" && System.IO.File.Exists(bundled)) shell=bundled;
        AssetDatabase.SaveAssets();
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(shell,
            $"-NoProfile -NoExit -File \"{script}\" -Editor \"{EditorApplication.applicationPath}\"")
            { WorkingDirectory=root, UseShellExecute=true });
    }
    [InitializeOnLoadMethod]
    static void ScheduleGameIcon()
    {
        EditorApplication.delayCall += InstallGameIcon;
    }

    static void InstallGameIcon()
    {
        var icon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/CosmicKitchen.png");
        if (!icon) return;
        var current = PlayerSettings.GetIconsForTargetGroup(BuildTargetGroup.Unknown);
        if (current.Length > 0 && current[0] == icon) return;
        PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Unknown, new[] { icon });
    }

    [MenuItem("Tools/Cosmic Kitchen/Validate Orbit")]
    public static void Validate()
    {
        var recipes = JsonUtility.FromJson<RecipeBook>(Resources.Load<TextAsset>("RestaurantConfig/Menu").text);
        var foods = JsonUtility.FromJson<Pantry>(Resources.Load<TextAsset>("RestaurantConfig/Ingredients").text);
        void Require(string asset,int width=0,int height=0)
        {
            var art=asset=="JinjinLoading" ? Resources.Load<Texture2D>(asset) : RestaurantMainScene.LoadArt(asset);
            if(!art)throw new Exception("Missing "+asset);
            if(width>0 && art.width*height!=art.height*width)
                throw new Exception($"Incorrect proportions for {asset} ({art.width} x {art.height}). Reimport the room textures.");
#if CK_PACKED_ART
            if(asset!="JinjinLoading") UnityEngine.Object.DestroyImmediate(art);
#endif
        }
        var rules=JsonUtility.FromJson<Expedition>(Resources.Load<TextAsset>("RestaurantConfig/Expedition").text);
        var restaurant=Diner.NewDayGame();
        restaurant.Bind(recipes.rows,foods.rows);
        restaurant.Configure(rules);
        restaurant.coins=100;
        // Use the first timed shift. Guided shifts override the featured recipe and timeout rules.
        var shift=new DayService(restaurant,3,0,0,0,new System.Random(1));
        foreach(int index in shift.cells)Require(restaurant.foods[index].icon);
        shift.Tick(DayService.DurationSeconds);
        if(!shift.Ended || shift.queue.Count!=0 || shift.penalty<=0 ||
            restaurant.coins!=100-shift.penalty || restaurant.coins<0)
            throw new Exception("Restaurant closing and missed orders");
        restaurant.coins=restaurant.DayDishCost(4);
        if(!restaurant.BuyDayDish(4) || restaurant.coins!=0 || restaurant.BuyDayDish(4))
            throw new Exception("Recipe purchase");
        var reopened=JsonUtility.FromJson<Diner>(JsonUtility.ToJson(restaurant));
        reopened.Bind(recipes.rows,foods.rows);
        var sale=new DayService(reopened,3,0,0,0,new System.Random(1));
        sale.Tick(3);
        if(!reopened.OwnsDayDish(4) || sale.queue[0].orders[0]!=4 ||
            !sale.Submit(sale.queue[0].id,sale.Hint(0),0))
            throw new Exception("Purchased recipe after reload");
        if(RestaurantMainScene.SpringFestival)
        {
            Require("Stars/RecruitSpringA",5,7);
            Require("Stars/RecruitSpringB",5,7);
        }
        else
        {
            foreach(var unit in rules.units) Require(unit.card);
            Require("Stars/UpgradeLuma");
        }
        Require(RestaurantMainScene.RecruitCardBack,22,31);
        foreach(var name in new[]{"Spark","Halo"})Require("Stars/Recruit"+name);
        foreach(var name in new[]{"Fade","Frame","Ticket","Wok"})Require("Stars/Upgrade"+name);
        Require(RestaurantMainScene.SeasonArt("DayGuests"),3,2);
        foreach(var name in new[]{"CabinPlate","ButtonGlass","CitrusSoda","CoinVacuum","OrderPaw","OrderPending","PaperFold","TutorialHand"}) Require(name);
        if (RestaurantMainScene.SpringFestival)
        {
            Require("SpringFestival",1,1);
            Require("SpringSky",3,1);
            Require("SpringCouplets",1,1);
        }
        Require(RestaurantMainScene.SeasonArt("DinerLobby"));
        Require("DinerFriends",1,1);
        Require("DinerTrophy",1,1);
        Require("AwardIcons",1,1);
        Require("HonorCharms",3,1);
        Require("JinjinLoading",9,16);
        Require(RestaurantMainScene.SeasonArt("CrewClipboard"));
        Require("CrewControls",1,1);
        foreach(var name in new[]{"Menu","Dorm","Open","Ledger","Stations"}) Require("Diner"+name);
        Require("CounterAtlas");
        Require(RestaurantMainScene.SeasonArt("NobleDuke"),1,1);
        Require(RestaurantMainScene.SeasonArt("DinerStaffA"),1,1);
        Require(RestaurantMainScene.SeasonArt("DinerStaffB"),1,1);
        Require(RestaurantMainScene.SeasonArt("MenuBoard"),2,3);
        Require("FlightSky",1,1);
        Require("CabinIcons",576,384);
        Require("CabinStools",220,330);
        Require("Suite0DayKitchen",720,1536);
        foreach(var dish in recipes.rows)Require(dish.icon);
        foreach(var food in foods.rows)Require(food.icon);
        Debug.Log("ORBIT VALIDATED");
    }
    [MenuItem("Tools/Cosmic Kitchen/Build Android")]
    public static void Android()
    {
        Validate();
        if(!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android,BuildTarget.Android))
            throw new Exception("Android support missing");
        EditorUserBuildSettings.buildAppBundle=false;
        PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Android,ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures=AndroidArchitecture.ARM64;
        Build(BuildTarget.Android,"../../Builds/Android/CosmicKitchen-arm64.apk");
    }

    static void Build(BuildTarget target,string path)
    {
        InstallGameIcon();
        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
        var result=BuildPipeline.BuildPlayer(new[]{"Assets/Scenes/FirstScene.scene","Assets/Scenes/MainScene.scene"},
            path,target,BuildOptions.None);
        if(result.summary.result!=BuildResult.Succeeded) throw new Exception(result.summary.result.ToString());
    }
    [MenuItem("Tools/Cosmic Kitchen/Build Windows")]
    public static void Windows()
    {
        Validate();
        Build(BuildTarget.StandaloneWindows64,"../../Builds/Orbit/CosmicKitchen.exe");
    }
}
