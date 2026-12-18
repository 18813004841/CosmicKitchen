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
        var d = new Diner{chefs=1};
        d.Bind(recipes.rows, foods.rows);
        void Require(string asset,int width=0,int height=0)
        {
            var art=Resources.Load<Texture2D>(asset);
            if(!art)throw new Exception("Missing "+asset);
            if(width>0 && art.width*height!=art.height*width)
                throw new Exception($"Incorrect proportions for {asset} ({art.width} x {art.height}). Reimport the room textures.");
        }
        var rules=JsonUtility.FromJson<Expedition>(Resources.Load<TextAsset>("RestaurantConfig/Expedition").text);
        d.Configure(rules);
        // An idle shift charges for missed orders. Keep its wallet separate from
        // the legacy waiter delivery and save recovery tests below.
        var restaurant=Diner.NewDayGame();
        restaurant.Bind(recipes.rows,foods.rows);
        restaurant.coins=100;
        var shift=new DayService(restaurant,1,0,0,0,new System.Random(1));
        foreach(int index in shift.cells)Require(restaurant.foods[index].icon);
        shift.Tick(120);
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
        for(int i=0;i<rules.qualityNames.Length;i++)Require("Stars/Recruit"+i,7,10);
        foreach(var name in new[]{"Back","Sky","Spark","Halo","Prism"})Require("Stars/Recruit"+name);
        for(int i=0;i<6;i++){Require("Stars/Sky"+i);Require("Stars/Tile"+i);for(int j=1;j<4;j++)Require("Stars/Tile"+i+"_"+j);}
        foreach(var name in new[]{"Role0","Role1","Role2","CardSky","Pan","Toque","Tray","Shot1","Shot2"})Require("Stars/"+name);
        var sample=new Diner();
        sample.Bind(recipes.rows,foods.rows);
        sample.Configure(rules);
        var hero=sample.Draw(new System.Random(2));
        var run=new StarRun(sample,hero,new System.Random(13));
        while(!run.waiting&&!run.ended){
            if(run.Choosing){
                sample.challenge=run.Capture(null,0,0,0);
                var copy=JsonUtility.FromJson<Diner>(JsonUtility.ToJson(sample));
                copy.Bind(recipes.rows,foods.rows);
                copy.Configure(rules);
                var savedRun=StarRun.Restore(copy);
                if(savedRun==null||!savedRun.Choosing||!System.Linq.Enumerable.SequenceEqual(run.cards.options,savedRun.cards.options))
                    throw new Exception("Interrupted draft");
                sample=copy;run=savedRun;hero=run.owner;
            }
            run.SimulateAction();
        }
        sample.challenge=null;
        if(!run.waiting||sample.victories.Count!=1)throw new Exception("First boss");
        var restored=JsonUtility.FromJson<Diner>(JsonUtility.ToJson(sample));
        restored.Bind(recipes.rows,foods.rows);
        restored.Configure(rules);
        if(restored.roster[0].experience!=hero.experience||restored.victories.Count!=1)throw new Exception("Expedition save");
        Debug.Log("STAR CHECK "+hero.id+" "+hero.experience+" "+run.hero.hp);
        Require("Orbital");
        Require("CabinIcons",4,3);
        Require("DinerLobby");
        Require("CrewClipboard");
        Require("CrewControls",1,1);
        foreach(var name in new[]{"Menu","Recruit","Schedule","Dorm","Open","Ledger"}) Require("Diner"+name);
        Require("DinerStaffA",1,1);
        Require("DinerStaffB",1,1);
        Require("MenuBoard",2,3);
        Require("FlightSky",1,1);
        Require("CabinPlate",1,1);
        Require("CabinRim",720,80);
        Require("CabinLift",720,1376);
        Require("LiftPanels",1600,2040);
        Require("LiftRim",720,688);
        Require("LiftWalk",2048,1920);
        Require("CabinStools",1100,660);
        Require("ButtonGlass",240,72);
        for(int i=0;i<6;i++)Require("OrbitSky"+i,416,624);
        for(int i=0;i<Diner.Styles.Length;i++)
        {
            Require("Suite"+i+"Furniture",720,540);
            foreach(string light in new[]{"Day","Night"})
            {
                string name="Suite"+i+light;
                Require(name+"Kitchen",720,1536);
                Require(name+"Dining",720,1080);
                Require(name+"Mini",720,1080);
            }
        }
        foreach(var style in Diner.Styles)
        {
            if(style.mini==null)
            {
                Require(style.kitchen);Require(style.furniture);Require(style.dining);
                continue;
            }
            Require(style.kitchen,720,1280);
            Require(style.dining,720,1080);
            Require(style.furniture,720,540);
            Require(style.mini,720,720);
        }
        var cast=JsonUtility.FromJson<RestaurantMainScene.Cast>(Resources.Load<TextAsset>("KitchenRigs/Cast").text);
        if(cast.rigs.Length!=18) throw new Exception("Incomplete restaurant rigs");
        foreach(var rig in cast.rigs) Require("KitchenRigs/"+rig.id);
        foreach (var dish in d.dishes) Require(dish.icon);
        foreach (var food in d.foods) Require(food.icon);
        foreach (var skin in new[]{"Bobo","Luma","Jinjin","Yan","AuntGu"})
            foreach(var role in new[]{"Guests/Guest_","Staff/Chef_","Staff/Waiter_"})
                foreach(var dir in new[]{"/North","/South"}) Require("Restaurant/"+role+skin+dir);
        d.level=5;
        d.RefreshSources();
        var waiter=new Employee();
        d.roster.Add(waiter);
        d.Toggle(waiter,1);
        d.spawn=500;
        d.guests.Add(new Customer { id=1,level=2,seat=2 });
        bool saved=false;
        for(int i=0;i<1200;i++)
        {
            d.Step(.05f);
            if(saved || !d.staff[0].carrying || d.staff[0].ride!=Ride.Inside) continue;
            string before=JsonUtility.ToJson(d);
            d=JsonUtility.FromJson<Diner>(before);
            d.Bind(recipes.rows,foods.rows);
            if(before!=JsonUtility.ToJson(d)) throw new Exception("Save mismatch");
            saved=true;
        }
        if(!saved || d.completed!=1 || d.coins!=117) throw new Exception("Delivery failed");
        var temporary=System.IO.Path.Combine(Application.temporaryCachePath,"ck-check-"+Guid.NewGuid().ToString("N")+".json");
        ProgressFile.Write(temporary,JsonUtility.ToJson(d));
        ProgressFile.Write(temporary,"{}");
        var fallback=ProgressFile.Load(temporary,JsonUtility.FromJson<Diner>,null);
        if(fallback==null || fallback.coins!=117 || fallback.completed!=1 || !System.IO.File.Exists(temporary+".bak"))
            throw new Exception("Backup recovery failed");
        var tourGame=new Diner{tourCleared=4,tourStreak=4};
        tourGame.Bind(recipes.rows,foods.rows);
        var tour=tourGame.OpenTour();
        foreach(int cell in new[]{6,7,8})tour.Pick(cell,true);
        tour.Tick(4);
        var resumed=JsonUtility.FromJson<Diner>(JsonUtility.ToJson(tourGame));
        resumed.Bind(recipes.rows,foods.rows);
        var board=resumed.tour;
        if(board==null||board.Count!=1||board.left!=46||!board.carry)
            throw new Exception("Tour checkpoint");
        foreach(int cell in new[]{13,12,11,6,5,10})board.Pick(cell,true);
        var bill=resumed.SettleTour(board);
        if(bill==null||!bill.Won||board.longest!=4||resumed.tourCleared!=5||bill.drop<0||
            resumed.SettleTour(board)!=null)throw new Exception("Tour settlement");
        var paid=JsonUtility.FromJson<Diner>(JsonUtility.ToJson(resumed));
        paid.Bind(recipes.rows,foods.rows);
        if(paid.tour!=null||paid.tourCleared!=5||paid.coins!=100+bill.Gold||paid.OpenTour().stage!=6)
            throw new Exception("Tour progress");
        Debug.Log("TOUR VALIDATED");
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
