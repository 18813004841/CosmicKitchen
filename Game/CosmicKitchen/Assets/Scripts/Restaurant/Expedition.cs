using System;
using System.Collections.Generic;
using System.Linq;

namespace CosmicKitchen
{
    [Serializable] public class UnitSpec
    {
        public string id,name,card;
        public int quality; // Old saves use the original grade when migrating staff.
    }
    [Serializable] public class Expedition
    {
        public int dayDrawPrice;
        public string[] qualityNames;
        public int[] points,dayUpgradeCoins;
        public UnitSpec[] units;
        public UnitSpec Unit(string id)=>Array.Find(units,x=>x.id==id);
        public void Validate()
        {
            void check(bool ok,string field) { if(!ok)throw new ArgumentException(field); }
            check(dayDrawPrice>0 && qualityNames.Length==5,"catalog");
            check(dayUpgradeCoins.Length==qualityNames.Length-1 && dayUpgradeCoins.All(cost=>cost>0),"dayUpgradeCoins");
            check(points.Length==5 && points.All(n=>n>0),"points");
            check(units.Length>0 && units.Select(u=>u.id).Distinct().Count()==units.Length,"units");
            foreach(var u in units)
                check(!string.IsNullOrEmpty(u.id) && !string.IsNullOrEmpty(u.card) &&
                    u.quality>=0 && u.quality<qualityNames.Length,u.id);
        }
    }
    public readonly struct RecruitResult
    {
        public readonly Employee hero;
        // The same hero can appear again later in this batch.
        public readonly int points,grade;
        public RecruitResult(Employee hero,int points,int? grade=null)
        {
            this.hero=hero;
            this.points=points;
            this.grade=grade??hero.spec.quality;
        }
    }
    [Serializable] public class Employee
    {
        public string id;
        public int rank,points;
        // Day service starts at level 1 (common). Zero identifies pre-upgrade saves.
        [System.Runtime.Serialization.OptionalField] public int dayLevel,dayPoints;
        [NonSerialized] public UnitSpec spec;
    }
    public partial class Diner
    {
        [NonSerialized] public Expedition rules;
        [NonSerialized] public int gainedPoints;
        internal int DrawPrice => rules.dayDrawPrice;
        public void Configure(Expedition data)
        {
            rules=data;
            data.Validate();
            roster.RemoveAll(h=>h==null || rules.Unit(h.id)==null);
            foreach(var h in roster)BindHero(h);
        }
        void BindHero(Employee h)
        {
            h.spec=rules.Unit(h.id);
        }
        public RecruitResult[] Recruit(int count,Random rng=null)
        {
            if((count!=1 && count!=10) || coins<(long)DrawPrice*count)return null;
            rng=rng??new Random(Guid.NewGuid().GetHashCode());
            var results=new RecruitResult[count];
            for(int i=0;i<count;i++){
                var hero=Draw(rng);
                if(hero==null)return null;
                results[i]=new RecruitResult(hero,gainedPoints,0);
            }
            return results;
        }
        public Employee Draw(Random rng=null)
        {
            if(coins<DrawPrice)return null;
            rng=rng??new Random(Guid.NewGuid().GetHashCode());
            var pool=rules.units.Where(u=>roster.Count!=1 || roster[0].id!=u.id);
            var candidates=pool.Where(u=>!roster.Exists(h=>h.id==u.id && h.dayLevel>=rules.qualityNames.Length)).ToArray();
            if(candidates.Length==0)return null;
            var unit=candidates[rng.Next(candidates.Length)];
            coins-=DrawPrice;
            var h=roster.Find(c=>c.id==unit.id);
            gainedPoints=0;
            if(h==null){
                h=new Employee{id=unit.id,dayLevel=1};
                BindHero(h);
                roster.Add(h);
            }else{
                gainedPoints=1;
                h.dayPoints+=gainedPoints;
            }
            return h;
        }
    }
}
