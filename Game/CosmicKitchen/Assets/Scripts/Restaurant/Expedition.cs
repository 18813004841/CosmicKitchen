using System;
using System.Collections.Generic;
using System.Linq;

namespace CosmicKitchen
{
    [Serializable] public class UnitSpec
    {
        public string id,name,card,intro,portrait;
        public int skin,role,quality,cook,serve;
        public bool boss,monster;
        public float bodyScale;
        // Older catalogs and newly added characters default to standard size.
        public float BodyScale=>bodyScale>0?bodyScale:1f;
    }
    [Serializable] public class RigScaleSpec
    {
        public string rig;
        public float bodyScale;
    }
    [Serializable] public class JobSpec
    {
        public string name;
    }
    [Serializable] public class Expedition
    {
        public int dayDrawPrice;
        public string[] qualityNames;
        public int[] points,dayUpgradeCoins;
        public JobSpec[] jobs;
        public UnitSpec[] units;
        public RigScaleSpec[] rigScales;
        [NonSerialized] public float tallestStaff=1f;
        public float RigScale(string rig)
        {
            if(rigScales!=null)
                foreach(var spec in rigScales)
                    if(spec.rig==rig && spec.bodyScale>0)return spec.bodyScale;
            return 1f;
        }
        public UnitSpec Unit(string id)=>Array.Find(units,x=>x.id==id);
        public void Validate()
        {
            void check(bool ok,string field) { if(!ok)throw new ArgumentException(field); }
            check(dayDrawPrice>0 && jobs.Length==3 && qualityNames.Length==5,"catalog");
            check(dayUpgradeCoins.Length==qualityNames.Length-1 && dayUpgradeCoins.All(cost=>cost>0),"dayUpgradeCoins");
            check(points.Length==5 && points.All(n=>n>0),"points");
            check(units.Any(u=>!u.boss&&!u.monster) && units.Select(u=>u.id).Distinct().Count()==units.Length,"units");
            check(rigScales==null || rigScales.All(r=>!string.IsNullOrEmpty(r.rig) && r.bodyScale>0) &&
                rigScales.Select(r=>r.rig).Distinct().Count()==rigScales.Length,"rigScales");
            tallestStaff=1f;
            for(int i=0;i<units.Length;i++){
                var u=units[i];
                check(u.bodyScale>=0,u.id+"/bodyScale");
                if(!u.monster)tallestStaff=Math.Max(tallestStaff,u.BodyScale);
                check((!u.boss || u.monster) && u.skin==i && u.role>=0 && u.role<3 && u.quality>=0 && u.quality<5 && u.cook>0 && u.serve>0,u.id);
            }
        }
    }
    public readonly struct RecruitResult
    {
        public readonly Employee hero;
        // The same hero can appear again later in this batch.
        public readonly int points,grade;
        public bool Spotlight=>points==0 || grade>=2;
        public RecruitResult(Employee hero,int points,int? grade=null)
        {
            this.hero=hero;
            this.points=points;
            this.grade=grade??hero.spec.quality;
        }
    }
    public partial class Employee
    {
        public string id;
        public int rank,points;
        // Day service starts at level 1 (common). Zero identifies pre-upgrade saves.
        [System.Runtime.Serialization.OptionalField] public int dayLevel,dayPoints;
        [NonSerialized] public UnitSpec spec;
        [NonSerialized] public Expedition rules;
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
            h.rules=rules;
            h.spec=rules.Unit(h.id);
            if(h.spec==null)return;
            h.skin=h.spec.skin;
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
            var pool=rules.units.Where(u=>!u.monster && (roster.Count!=1 || roster[0].id!=u.id));
            var candidates=pool.Where(u=>!roster.Exists(h=>h.id==u.id && h.dayLevel>=rules.qualityNames.Length)).ToArray();
            if(candidates.Length==0)return null;
            var unit=candidates[rng.Next(candidates.Length)];
            coins-=DrawPrice;
            var h=roster.Find(c=>c.id==unit.id);
            gainedPoints=0;
            if(h==null){
                h=new Employee{id=unit.id,chef=unit.cook>=unit.serve,dayLevel=1};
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
