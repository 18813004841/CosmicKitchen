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
        public int reach,attack,armor,life,mobAttack,mobArmor,mobLife;
        public float attackGrowth,armorGrowth,lifeGrowth;
    }
    [Serializable] public class SpawnSpec { public string id; public int row,column; }
    [Serializable] public class DropSpec { public string id; public int rarity; }
    [Serializable] public class StageSpec
    {
        public string boss;
        public int gate,attack,armor,life,experience,low,high;
        public SpawnSpec[] enemies;
        public string unlockFood;
        public int[] materialWeights;
    }
    [Serializable] public class Expedition
    {
        public int drawPrice,dayDrawPrice,rankStep,levelCoins,levelXp,qualityBonus,rankBonus,mobXp,bossXp;
        public int dropChance,heal,stockAmount,loopGrowth,loopRolls;
        public float efficiencyPerLevel,efficiencyPerRank;
        public string[] qualityNames,biomes;
        public int[] weights,points,rankCost,dayUpgradeCoins;
        public DropSpec[] materials;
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
        public StageSpec[] stages;
        public UnitSpec Unit(string id)=>Array.Find(units,x=>x.id==id);
        public void Validate(Food[] foods)
        {
            Action<bool,string> check=(valid,item)=>{if(!valid)throw new ArgumentException("Expedition.json / "+item);};
            check(drawPrice>0 && dayDrawPrice>0 && stages.Length==10 && jobs.Length==3 && biomes.Length==6 && qualityNames.Length==5,"catalog");
            check(dayUpgradeCoins?.Length==qualityNames.Length-1 && dayUpgradeCoins.All(cost=>cost>0),"dayUpgradeCoins");
            foreach(var a in new[]{weights,points})
                check(a.Length==5 && a.All(n=>n>0),"weights");
            check(rankCost.Length>0 && rankCost.All(n=>n>0) && rankStep>0 && dropChance>0 && dropChance<=100 && stockAmount>0,"rewards");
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
            check(materials.Length==foods.Length&&materials.Select(m=>m.id).Distinct().Count()==foods.Length&&
                materials.All(m=>m.rarity>=0&&m.rarity<5&&foods.Any(f=>f.id==m.id)),"material catalog");
            var seen=new HashSet<string>();
            var bosses=new HashSet<string>();
            foreach(var s in stages){
                check(Unit(s.boss)?.boss==true && bosses.Add(s.boss) && seen.Add(s.unlockFood) && materials.Any(m=>m.id==s.unlockFood) && s.low>0 && s.high>=s.low,s.boss);
                var occupied=new HashSet<int>();
                foreach(var e in s.enemies)check(Unit(e.id)!=null && e.row>=StarRun.Horizon && e.row<=s.gate+StarRun.Horizon-2 && e.column>=0 && e.column<5 && occupied.Add(e.row*5+e.column),s.boss+"/"+e.id);
                check(s.materialWeights.Length==5&&s.materialWeights.All(w=>w>=0)&&s.materialWeights[0]>0&&
                    s.materialWeights.Sum()==100,s.boss+"/materialWeights");
            }
        }
        public static T Pick<T>(IEnumerable<T> items,Func<T,int> weight,Random rng)
        {
            var list=items.ToArray();
            int r=rng.Next(list.Sum(weight));
            foreach(var x in list)if((r-=weight(x))<0)return x;
            throw new InvalidOperationException("Empty weighted pool");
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
        public int level=1,rank,points,experience;
        // Day service starts at level 1 (common). Zero identifies pre-upgrade saves.
        [System.Runtime.Serialization.OptionalField] public int dayLevel,dayPoints;
        [NonSerialized] public UnitSpec spec;
        [NonSerialized] public Expedition rules;
        internal int Cost=>rank<rules.rankCost.Length?rules.rankCost[rank]:rules.rankCost.Last()+rules.rankStep*(rank-rules.rankCost.Length+1);
        public bool Locked=>level>=(rank+1)*10;
        internal int CoinCost=>rules.levelCoins*level;
        internal int XpCost=>rules.levelXp*(level+1);
        public float Rate(bool kitchen)=>spec==null?1:((kitchen?spec.cook:spec.serve)+(level-1)*rules.efficiencyPerLevel+rank*rules.efficiencyPerRank)/100f;
        public Fighter Stats()
        {
            var j=rules.jobs[spec.role];
            float bonus=1+(spec.quality*rules.qualityBonus+rank*rules.rankBonus)/100f;
            return new Fighter{unit=spec,hp=(int)((j.life+(level-1)*j.lifeGrowth)*bonus),
                attack=(int)((j.attack+(level-1)*j.attackGrowth)*bonus),armor=(int)((j.armor+(level-1)*j.armorGrowth)*bonus)};
        }
    }
    public partial class Diner
    {
        [NonSerialized] public Expedition rules;
        [NonSerialized] public int gainedPoints;
        [NonSerialized] bool dayMode;
        internal int DrawPrice => dayMode ? rules.dayDrawPrice : rules.drawPrice;
        public List<string> victories=new List<string>();
        public List<CollectionEntry> collection=new List<CollectionEntry>();
        public int bestStage;
        public void Configure(Expedition data)
        {
            rules=data;
            data.Validate(foods);
            foreach(var stage in data.stages){
                var exclusive=dishes.Where(d=>d.firstBoss==stage.boss).SelectMany(d=>d.ingredients)
                    .Where(p=>sources[p.index]==int.MaxValue).Select(p=>p.ingredientId).Distinct().ToArray();
                if(exclusive.Length!=1||exclusive[0]!=stage.unlockFood)
                    throw new ArgumentException("Boss ingredient mismatch: "+stage.boss);
            }
            MigrateRetiredHeroes();
            foreach(var h in roster)BindHero(h);
        }

        // Old saves used hero IDs for both staff and first-clear rewards.
        static readonly string[] retiredHeroes={"Meteor","Spore","Orbit","Lava","Tide","Aurora","Crystal","Void","Galaxy","Core"};
        void MigrateRetiredHeroes()
        {
            foreach(var h in roster.ToArray()){
                if(!retiredHeroes.Contains(h.id) && !(string.IsNullOrEmpty(h.id)&&h.skin>=5&&h.skin<=14))continue;
                if(h.slot>=0)Unassign(h);
                roster.Remove(h);
            }
            collection?.RemoveAll(c=>retiredHeroes.Contains(c.id));
            if(challenge?.hero!=null && retiredHeroes.Contains(challenge.hero.unitId))challenge=null;
            for(int i=0;i<retiredHeroes.Length;i++){
                string old=retiredHeroes[i],gate=rules.stages[i].boss;
                if(victories.Remove(old)&&!victories.Contains(gate))victories.Add(gate);
                if(challenge?.enemies!=null)
                    foreach(var e in challenge.enemies)if(e?.unitId==old)e.unitId=gate;
            }
            RefreshSources();
        }
        void BindHero(Employee h)
        {
            h.rules=rules;
            h.spec=rules.Unit(h.id);
            if(h.spec==null)return;
            h.skin=h.spec.skin;
            if(!h.chef && h.slot>=0 && h.slot<staff.Count)staff[h.slot].skin=h.skin;
        }
        public RecruitResult[] Recruit(int count,Random rng=null)
        {
            if((count!=1 && count!=10) || coins<(long)DrawPrice*count)return null;
            rng=rng??new Random(Guid.NewGuid().GetHashCode());
            var results=new RecruitResult[count];
            for(int i=0;i<count;i++){
                var hero=Draw(rng);
                if(hero==null)return null;
                results[i]=new RecruitResult(hero,gainedPoints,dayMode?0:hero.spec.quality);
            }
            return results;
        }
        public Employee Draw(Random rng=null)
        {
            if(coins<DrawPrice)return null;
            rng=rng??new Random(Guid.NewGuid().GetHashCode());
            var pool=rules.units.Where(u=>!u.monster && (roster.Count!=1 || roster[0].id!=u.id));
            UnitSpec[] candidates;
            if(dayMode){
                // Every character has a common card, regardless of its expedition rarity.
                candidates=pool.Where(u=>!roster.Exists(h=>h.id==u.id && h.dayLevel>=rules.qualityNames.Length)).ToArray();
                if(candidates.Length==0)return null;
            }else{
                var tiers=pool.GroupBy(u=>u.quality).OrderBy(t=>t.Key);
                candidates=Expedition.Pick(tiers,t=>rules.weights[t.Key],rng).ToArray();
            }
            var unit=candidates[rng.Next(candidates.Length)];
            coins-=DrawPrice;
            var h=roster.Find(c=>c.id==unit.id);
            gainedPoints=0;
            if(h==null){
                h=new Employee{id=unit.id,chef=unit.cook>=unit.serve,dayLevel=dayMode?1:0};
                BindHero(h);
                roster.Add(h);
            }else if(dayMode){
                gainedPoints=1;
                h.dayPoints+=gainedPoints;
            }else{
                gainedPoints=rules.points[unit.quality];
                h.points+=gainedPoints;
            }
            return h;
        }
        public bool Train(Employee h)
        {
            if(!roster.Contains(h))return false;
            if(h.Locked){
                if(h.points<h.Cost)return false;
                h.points-=h.Cost;
                h.rank++;
            }else{
                if(coins<h.CoinCost || h.experience<h.XpCost)return false;
                coins-=h.CoinCost;
                h.experience-=h.XpCost;
                h.level++;
            }
            return true;
        }
        public bool Assign(Employee h,bool kitchen,long now)
        {
            if(!roster.Contains(h)||!CanDeploy(kitchen))return false;
            if(h.slot>=0 && (h.chef==kitchen||!Toggle(h,now)))return false;
            h.chef=kitchen;
            return Toggle(h,now);
        }
        public int Cards(string id)=>collection.Find(c=>c.id==id)?.cards??0;
    }
    [Serializable] public class CollectionEntry { public string id; public int cards; }
    [Serializable] public class Fighter
    {
        [NonSerialized] public UnitSpec unit;
        public string unitId;
        public int burn,poison,mark,link,weak,barrier,age,kind;
        public string label;
        public bool spread;
        public int aftershock,fracture;
        public int attack,armor,hp,row,column;
        public bool boss;
        public int Damage(Fighter target)=>Math.Max(1,attack-target.armor);
    }
}
