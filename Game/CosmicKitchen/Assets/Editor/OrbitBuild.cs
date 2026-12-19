using UnityEngine;
using UnityEditor;
using UnityEditor.Build.Reporting;
using System;
using CosmicKitchen;

public static class OrbitBuild
{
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
        if (current.Length > 0 && current[0]) return;
        PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Unknown, new[] { icon });
    }

    [MenuItem("Tools/Cosmic Kitchen/Validate Orbit")]
    public static void Validate()
    {
        var recipes = JsonUtility.FromJson<RecipeBook>(Resources.Load<TextAsset>("RestaurantConfig/Menu").text);
        var foods = JsonUtility.FromJson<Pantry>(Resources.Load<TextAsset>("RestaurantConfig/Ingredients").text);
        void Require(string asset,int width=0,int height=0)
        {
            var art=Resources.Load<Texture2D>(asset);
            if(!art)throw new Exception("Missing "+asset);
            if(width>0 && art.width*height!=art.height*width)
                throw new Exception($"Incorrect proportions for {asset} ({art.width} x {art.height}). Reimport the room textures.");
        }
        var rules=JsonUtility.FromJson<Expedition>(Resources.Load<TextAsset>("RestaurantConfig/Expedition").text);
        var restaurant=Diner.NewDayGame();
        restaurant.Bind(recipes.rows,foods.rows);
        restaurant.Configure(rules);
        restaurant.coins=100;
        var shift=new DayService(restaurant,1,0,0,0,new System.Random(1));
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
        var sale=new DayService(reopened,2,0,0,0,new System.Random(1));
        sale.Tick(3);
        if(!reopened.OwnsDayDish(4) || sale.queue[0].orders[0]!=4 ||
            !sale.Submit(sale.queue[0].id,sale.Hint(0),0))
            throw new Exception("Purchased recipe after reload");
        foreach(var unit in rules.units){
            Require(RestaurantMainScene.Portrait(unit));
            if(!string.IsNullOrEmpty(unit.card))Require(unit.card);
        }
        for(int i=0;i<rules.qualityNames.Length;i++)Require("Stars/Recruit"+i,7,10);
        foreach(var name in new[]{"Back","Sky","Spark","Halo","Prism"})Require("Stars/Recruit"+name);
        Require("DinerLobby");
        Require("CrewClipboard");
        Require("CrewControls",1,1);
        foreach(var name in new[]{"Menu","Recruit","Schedule","Dorm","Open","Ledger","Stations"}) Require("Diner"+name);
        Require("CounterAtlas");
        Require("NobleDuke");
        Require("DinerStaffA",1,1);
        Require("DinerStaffB",1,1);
        Require("MenuBoard",2,3);
        Require("FlightSky",1,1);
        Require("CabinStools",1100,660);
        for(int i=0;i<Diner.StyleCount;i++) { Require($"Suite{i}DayKitchen",720,1536); Require($"Suite{i}Furniture"); }
        foreach(var dish in recipes.rows)Require(dish.icon);
        foreach(var food in foods.rows)Require(food.icon);
        RigScreenCheck.Validate();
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
