using System;
using System.Collections.Generic;
using System.Linq;
namespace CosmicKitchen
{
    public class Loot
    {
        public string id,label;
        public int rarity,amount,need,total;
        public bool first,unlocked,stock;
    }
    public class Turn
    {
        public Fighter target;
        public int hit,collision,healed,xp,oldPosition;
        public bool victory,newBoss;
        public readonly List<Fighter> attacks=new List<Fighter>();
        public List<Loot> loot=new List<Loot>();
    }
    // Only permanent rewards are written to Diner. A run never resumes from disk.
    public class StarRun
    {
        readonly Diner diner;
        readonly Expedition config;
        readonly Random random;
        public readonly Employee owner;
        public readonly Fighter hero;
        public readonly int maxLife;
        public int stage=1,round=1,position,biome=-1,earned,cleared;
        public bool ended,waiting;
        public int Cycle=>(stage-1)/config.stages.Length;
        public StageSpec Level=>config.stages[(stage-1)%config.stages.Length];
        public readonly List<Fighter> enemies=new List<Fighter>();
        public const int Horizon=4;
        public bool Visible(Fighter e)=>e.hp>0 && e.row>=position && e.row-position<=Horizon;
        public bool Threat(Fighter e)=>Visible(e)&&(e.boss||e.row-position<=config.jobs[e.unit.role].reach);
        public bool Blocked=>enemies.Any(e=>e.boss&&Visible(e));
        public StarRun(Diner game,Employee h,Random rng)
        {
            if(!game.roster.Contains(h))throw new ArgumentException("Hero not owned");
            diner=game;owner=h;config=diner.rules;random=rng;
            hero=h.Stats();maxLife=hero.hp;
            Enter();
        }
        int Scale(int n)=>n+n*Cycle*config.loopGrowth/100;
        void Enter()
        {
            enemies.Clear();
            position=0;
            int next=random.Next(config.biomes.Length-(biome<0?0:1));
            biome=biome>=0&&next>=biome?next+1:next;
            var s=Level;
            int index=(stage-1)%config.stages.Length;
            foreach(var spot in s.enemies){
                var unit=config.Unit(spot.id);
                var j=config.jobs[unit.role];
                enemies.Add(new Fighter{row=spot.row,column=spot.column,unit=unit,attack=Scale(j.mobAttack+index),
                    armor=Scale(j.mobArmor+index/2),hp=Scale(j.mobLife+index*4)});
            }
            // Boss enters only when the route reaches its gate.
            enemies.Add(new Fighter{boss=true,unit=config.Unit(s.boss),row=s.gate+Horizon,column=2,
                attack=Scale(s.attack),armor=Scale(s.armor),hp=Scale(s.life)});
            diner.bestStage=Math.Max(diner.bestStage,stage);
        }
        public void Continue()
        {
            if(!waiting||ended)return;
            waiting=false;
            stage++;
            Enter();
        }
        public Turn Act(Fighter target)
        {
            if(ended||waiting)return null;
            if(target==null?enemies.Any(Visible):!enemies.Contains(target)||!Visible(target))return null;
            var t=new Turn{target=target,oldPosition=position};
            if(target!=null){
                t.hit=hero.Damage(target);
                if(hero.unit.role==0)t.collision=target.Damage(hero);
                hero.hp=Math.Max(0,hero.hp-t.collision);
                target.hp=Math.Max(0,target.hp-t.hit);
                if(target.hp==0){
                    t.xp=Scale(target.boss?config.bossXp*Level.experience/100:config.mobXp);
                    owner.experience+=t.xp;earned+=t.xp;
                    if(target.boss){
                        t.victory=true;cleared++;
                        if(!diner.victories.Contains(target.unit.id)){
                            diner.victories.Add(target.unit.id);
                            t.newBoss=true;
                        }
                        int rolls=random.Next(Level.low,Level.high+1)+Cycle*config.loopRolls;
                        for(int i=0;i<rolls;i++)if(random.Next(100)<config.dropChance)t.loot.Add(Drop());
                        if(hero.hp>0){
                            t.healed=Math.Min(maxLife-hero.hp,maxLife*config.heal/100);
                            hero.hp+=t.healed;
                            waiting=true;
                        }
                    }
                }
            }
            if(!t.victory){
                foreach(var e in enemies){
                    if(hero.hp==0)break;
                    if(!Threat(e))continue;
                    t.attacks.Add(e);
                    hero.hp=Math.Max(0,hero.hp-e.Damage(hero));
                }
                if(hero.hp>0&&!Blocked)position++;
            }
            ended=hero.hp==0;
            round++;
            return t;
        }
        int Index(DropSpec d)=>Array.FindIndex(diner.foods,f=>f.id==d.id);
        internal Loot Drop()
        {
            var known=Level.pool.Where(d=>diner.discovered[Index(d)]).ToArray();
            var unknown=Level.pool.Where(d=>!diner.discovered[Index(d)]).ToArray();
            bool stock=unknown.Length==0||known.Length>0&&random.Next(100)<config.knownChance;
            var item=stock?known[random.Next(known.Length)]:Expedition.Pick(unknown,d=>config.rarityWeights[d.rarity],random);
            int n=Index(item);
            var loot=new Loot{id=item.id,label=diner.foods[n].label,rarity=item.rarity,stock=stock,need=config.required[item.rarity]};
            if(stock){
                loot.amount=config.stockAmount+Cycle;
                diner.stock[n]+=loot.amount;
            }else{
                var entry=diner.collection.Find(c=>c.id==item.id);
                if(entry==null){
                    entry=new CollectionEntry{id=item.id};
                    diner.collection.Add(entry);
                    loot.first=true;
                }
                loot.total=++entry.cards;
                if(loot.total>=loot.need)loot.unlocked=diner.DiscoverIngredient(item.id);
            }
            return loot;
        }
    }
}
