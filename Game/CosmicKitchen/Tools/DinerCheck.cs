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
        DayServiceChecks.Run(game);
        Console.WriteLine("PASS");
    }
}
