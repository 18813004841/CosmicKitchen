using System;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using CosmicKitchen;
static class DinerCheck
{
    static void Check(bool ok, string name) { if (!ok) throw new Exception(name); }
    static JavaScriptSerializer json = new JavaScriptSerializer();
    static T Data<T>(string name) => json.Deserialize<T>(File.ReadAllText("Assets/Configs/Resources/RestaurantConfig/" + name + ".json"));
    static void Main()
    {
        var game=Diner.NewDayGame();
        game.Bind(Data<RecipeBook>("Menu").rows, Data<Pantry>("Ingredients").rows);
        game.Configure(Data<Expedition>("Expedition"));
        var legacy=json.Deserialize<Diner>(File.ReadAllText("Tools/Fixtures/preview-v2.json"));
        legacy.Bind(game.dishes,game.foods);
        legacy.Configure(game.rules);
        legacy.BindDayCrew();
        Check(legacy.coins==37 && legacy.menu.Count(x=>x)==1 &&
              legacy.roster.Select(h=>h.id).SequenceEqual(new[]{"Luma","Yan","Jinjin"}), "Legacy restaurant migration");
        Check(game.rules.units.Length==8 && game.rules.units.All(u=>!string.IsNullOrEmpty(u.card)), "Current crew catalog");
        var saved=json.Serialize(legacy);
        Check(!saved.Contains("\"level\"") && !saved.Contains("\"floorStyles\""),"Retired save fields");
        Console.WriteLine("PASS Legacy wallet, recipes and crew");
        CheckWeChatProgress(saved);
        DayServiceChecks.Run(game);
        Console.WriteLine("PASS");
    }

    static void CheckWeChatProgress(string legacy)
    {
        var store = new System.Collections.Generic.Dictionary<string,string>();
        bool full = false;
        WeChatProgress Restart() => new WeChatProgress(
            key => store.TryGetValue(key, out var value) ? value : "",
            (key, value) => {
                if (full && !key.EndsWith(".bak")) return 0;
                store[key] = value;
                return 1;
            });
        string path = Path.Combine("Library", "missing-" + Guid.NewGuid());
        Diner Load(WeChatProgress session) => session.Load(path, json.Deserialize<Diner>, null);
        var first = Restart();
        Check(Load(first) == null, "First launch");
        Check(first.Load("Tools/Fixtures/preview-v2.json", json.Deserialize<Diner>, null).coins == 37, "Old file");
        first.Write(legacy);
        var second = Restart();
        var game = Load(second);
        Check(game.coins == 37 && game.roster.Count == 3, "Cold launch");
        Check(game.totalStolen == 0 && game.todayStolen == 0, "Legacy theft counter defaults to zero");
        game.totalStolen = 3000000000L;
        game.todayStolen = 1234;
        game.coins = 123;
        second.Write(json.Serialize(game));
        var restored = Load(Restart());
        Check(restored.coins == 123 && restored.totalStolen == 3000000000L && restored.todayStolen == 1234, "Latest balance and theft total");
        full = true;
        try { second.Write(legacy); throw new Exception("Write failure ignored"); }
        catch (IOException) {}
        Check(Load(Restart()).coins == 123, "Failed write preserves primary");
        full = false;
        store["ck.orbit-v2"] = "{}";
        var recovered = Restart();
        Check(Load(recovered).coins == 123, "Backup recovery");
        recovered.Write(legacy);
        Check(Load(Restart()).coins == 37 && store["ck.orbit-v2.bak"] != "{}", "Repair primary");
        store["ck.orbit-v2"] = store["ck.orbit-v2.bak"] = "{}";
        try { Load(Restart()); throw new Exception("Corrupt storage treated as new"); }
        catch (InvalidDataException) {}
        try { Load(new WeChatProgress(key => null, null)); throw new Exception("Read error treated as new"); }
        catch (IOException) {}
        Console.WriteLine("PASS WeChat migration, restart, recovery and storage errors");
    }
}
