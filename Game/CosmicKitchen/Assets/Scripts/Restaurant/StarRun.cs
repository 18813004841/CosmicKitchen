using System;
using System.Collections.Generic;
using System.Linq;
namespace CosmicKitchen
{
    [Serializable] public class Loot
    {
        public string id,label;
        public int rarity,amount,need,total;
        public bool first,unlocked,stock;
    }
    public class Turn
    {
        public Fighter target;
        public readonly List<Fighter> impacts=new List<Fighter>();
        public readonly List<int> damage=new List<int>();
        public string cast,passive;
        public bool immune;
        public List<int> incoming=new List<int>();
        public int hit,collision,healed,xp,oldPosition;
        public bool victory,newBoss;
        public readonly List<Fighter> attacks=new List<Fighter>();
        public List<Loot> loot=new List<Loot>();
    }
    // The view checkpoints the completed action alongside permanent rewards.
    public partial class StarRun
    {
        readonly Diner diner;
        readonly Expedition config;
        readonly Random random;
        public readonly Employee owner;
        public readonly Fighter hero;
        public int maxLife;
        public int stage=1,round=1,position,biome=-1,earned,cleared;
        public bool ended,waiting;
        public int Cycle=>(stage-1)/config.stages.Length;
        public StageSpec Level=>config.stages[(stage-1)%config.stages.Length];
        public readonly List<Fighter> enemies=new List<Fighter>();
        public const int Horizon=4;
        public bool Visible(Fighter e)=>e.hp>0 && e.row>=position && e.row-position<=Horizon;
        public bool Threat(Fighter e)=>Visible(e)&&(e.kind==2||e.kind==0&&(e.boss||e.row-position<=config.jobs[e.unit.role].reach));
        public bool Blocked=>enemies.Any(e=>e.boss&&Visible(e));
        public StarRun(Diner game,Employee h,Random rng,Dish shipment=null)
        {
            if(!game.roster.Contains(h))throw new ArgumentException("Hero not owned");
            if(shipment!=null){
                int i=Array.IndexOf(game.dishes,shipment);
                if(i<0||!game.menu[i]||shipment.ingredients.Any(p=>!game.discovered[p.index]))throw new ArgumentException("Unavailable dish");
                supply=shipment.id;portions=SupplyCount(shipment);
            }
            diner=game;owner=h;config=diner.rules;random=rng.GetType()==typeof(Random)?new StarRandom(rng.Next()):rng;
            hero=h.Stats();maxLife=cards.baseLife=hero.hp;cards.baseAttack=hero.attack;
            Enter();
        }
        int Scale(int n)=>n+n*Cycle*config.loopGrowth/100;
        void Enter()
        {
            enemies.Clear();
            hero.burn=hero.poison=0;
            position=0;
            int next=random.Next(config.biomes.Length-(biome<0?0:1));
            biome=biome>=0&&next>=biome?next+1:next;
            var s=Level;
            int index=(stage-1)%config.stages.Length;
            foreach(var spot in s.enemies){
                var unit=config.Unit(spot.id);
                var j=config.jobs[unit.role];
                enemies.Add(new Fighter{row=spot.row,column=spot.column,unit=unit,attack=Supply?Math.Max(1,j.mobAttack+index-1):Scale(j.mobAttack+index),
                    armor=Scale(j.mobArmor+index/2),hp=Supply?(j.mobLife+index*4)*7/10:Scale(j.mobLife+index*4)});
            }
            // Boss enters only when the route reaches its gate.
            enemies.Add(new Fighter{boss=true,unit=config.Unit(s.boss),row=s.gate+Horizon,column=2,
                attack=Scale(s.attack),armor=Scale(s.armor),hp=Supply?BossLife()*4/5:BossLife()});
            cards.timer=cards.rest=cards.sequence=cards.heat=cards.reserve=0;
            cards.used=false;
            BeginDraft();
            if(!Supply)diner.bestStage=Math.Max(diner.bestStage,stage);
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
            if(ended||waiting||Choosing)return null;
            if(target==null?enemies.Any(Visible):!enemies.Contains(target)||!Visible(target))return null;
            var t=new Turn{target=target,oldPosition=position};
            enemies.RemoveAll(e=>e.kind!=0&&e.hp<=0);
            var boss=enemies.Find(e=>e.boss);
            var active=enemies.Where(Visible).ToList();
            bool faced=Visible(boss);
            if(target!=null){
                int[] before=active.Select(e=>e.hp).ToArray();
                Attack(t,active);
                for(int i=0;i<before.Length;i++){
                    if(active[i].hp==before[i])continue;
                    t.impacts.Add(active[i]);t.damage.Add(before[i]-active[i].hp);
                }
            }
            if(faced&&boss.hp<=0)foreach(var e in enemies){if(e.kind!=0)e.hp=0;}
            else EnemyPhase(t,boss);
            foreach(var victim in active){
                if(victim.hp>0||victim.kind!=0)continue;
                if(!victim.boss)cards.kills++;
                Reward(victim,t);
            }
            if(faced&&boss.hp<=0){
                cards.timer=0;
                t.victory=true;cleared++;
                if(Supply&&stage==3){
                    if(hero.hp>0){
                        var dish=diner.dishes.First(x=>x.id==supply);
                        foreach(var p in dish.ingredients){
                            int amount=p.quantity*portions;
                            diner.stock[p.index]+=(int)Math.Min(amount,int.MaxValue-(long)diner.stock[p.index]);
                            t.loot.Add(new Loot{id=p.ingredientId,label=diner.foods[p.index].label,stock=true,amount=amount});
                        }
                    }
                    ended=true;
                    return t;
                }
                if(hero.hp>0){
                    t.healed=Math.Min(maxLife-hero.hp,maxLife*(Supply?55:config.heal)/100);
                    hero.hp+=t.healed;
                    waiting=true;
                }
            }else if(hero.hp>0){
                if(!Blocked)position++;
                if(Blocked)Telegraph(boss);
            }
            ended=hero.hp==0;
            round++;
            Offer();
            return t;
        }
        public static int SupplyCount(Dish dish)=>dish.cost<=25?3:dish.cost<=75?2:1;
        public static Dish Recommend(Diner d)
        {
            return d.dishes.Where((dish,i)=>d.menu[i]&&dish.ingredients.All(p=>d.discovered[p.index]))
                .OrderBy(dish=>dish.ingredients.Min(p=>d.stock[p.index]/p.quantity))
                .ThenByDescending(dish=>dish.orderChance).FirstOrDefault();
        }
        void Reward(Fighter target,Turn t)
        {
            if(Supply||target.kind!=0)return;
            int xp=Scale(target.boss?config.bossXp*Level.experience/100:config.mobXp);
            owner.experience+=xp;earned+=xp;t.xp+=xp;
            if(!target.boss)return;
            if(!diner.victories.Contains(target.unit.id)){
                diner.FirstVictory(target.unit.id);t.newBoss=true;
            }
            int rolls=random.Next(Level.low,Level.high+1)+Cycle*config.loopRolls;
            for(int i=0;i<rolls;i++)if(random.Next(100)<config.dropChance)t.loot.Add(Drop());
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
