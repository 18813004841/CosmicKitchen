// Read a historical preview fixture and exercise migration only on disposable copies.
using System;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Web.Script.Serialization;
using CosmicKitchen;

static class CheckPreviewSave
{
    static readonly DataContractJsonSerializer codec=new DataContractJsonSerializer(typeof(Diner));
    static Diner Read(string data)
    {
        using(var stream=new MemoryStream(Encoding.UTF8.GetBytes(data)))return (Diner)codec.ReadObject(stream);
    }
    static string Write(Diner data)
    {
        using(var stream=new MemoryStream()){
            codec.WriteObject(stream,data);
            return Encoding.UTF8.GetString(stream.ToArray());
        }
    }
    static T Config<T>(string name)=>new JavaScriptSerializer().Deserialize<T>(
        File.ReadAllText("Assets/Configs/Resources/RestaurantConfig/"+name+".json"));

    static void Main(string[] args)
    {
        var dishes=Config<RecipeBook>("Menu").rows;
        var foods=Config<Pantry>("Ingredients").rows;
        var settings=Config<Expedition>("Expedition");
        var archive=Path.Combine("Library","OrbitEvidence","restore-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(archive);
        foreach(var source in args)
        {
            var original=File.ReadAllText(source);
            var before=Read(original);
            string copy=Path.Combine(archive,Path.GetFileName(source)+".copy");
            File.Copy(source,copy);
            var current=ProgressFile.Load(copy,Read,null);
            current.Bind(dishes,foods);
            current.Configure(settings);
            if(!original.Contains("\"upstairsSales\"") && File.ReadAllText(copy+".before-upgrade")!=original)
                throw new Exception("Historical copy mismatch");
            ProgressFile.Write(copy,Write(current));
            var after=ProgressFile.Load(copy,Read,null);
            after.Bind(dishes,foods);after.Configure(settings);
            var formerBosses=new[]{"Meteor","Spore","Orbit","Lava","Tide","Aurora","Crystal","Void","Galaxy","Core"};
            var expectedClears=before.victories.Select(id=>{
                int i=Array.IndexOf(formerBosses,id);
                return i<0?id:settings.stages[i].boss;
            }).OrderBy(id=>id);
            if(after.level!=before.level || after.coins!=before.coins || after.autoSupply!=before.autoSupply ||
              !before.menu.SequenceEqual(after.menu.Take(before.menu.Length)) ||
              !before.stock.SequenceEqual(after.stock.Take(before.stock.Length)) ||
              !expectedClears.SequenceEqual(after.victories.OrderBy(id=>id)) || before.guests.Count!=after.guests.Count ||
              !before.roster.Where(h=>!formerBosses.Contains(h.id)).Select(h=>h.id+":"+h.experience).SequenceEqual(after.roster.Select(h=>h.id+":"+h.experience)))
                throw new Exception("Migration changed the historical save");
            foreach(string victory in after.victories){
                var d=after.dishes.First(dish=>dish.firstBoss==victory);
                if(!d.ingredients.Where(p=>after.sources[p.index]==int.MaxValue).All(p=>after.discovered[p.index]))
                    throw new Exception("Missing exclusive ingredient");
            }
            if(!before.trialPending && after.trialPending)throw new Exception("Re-awarded first victory");
            if(File.ReadAllText(source)!=original)throw new Exception("Source changed");
            Console.WriteLine($"PASS {Path.GetFileName(source)} Lv{after.level}, {after.coins} coins, {after.roster.Count} staff, {after.victories.Count} victories");
        }
    }
}
