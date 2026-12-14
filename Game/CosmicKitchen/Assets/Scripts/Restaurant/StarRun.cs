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
    public class CoinDrop
    {
        public Fighter source;
        public int amount;
    }
    public class Turn
    {
        public Fighter target;
        public readonly List<Fighter> impacts=new List<Fighter>();
        public readonly List<int> damage=new List<int>();
        public string cast,passive;
        public bool immune;
        public List<int> incoming=new List<int>();
        public int coins,books;
        public readonly List<CoinDrop> coinDrops=new List<CoinDrop>();
        public readonly List<Fighter> fallen=new List<Fighter>();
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
        public int Gate=>enemies.Find(e=>e.boss).row-Horizon;
        public bool Visible(Fighter e)=>e.hp>0 && (e.label==Elite)==InRift && e.row>=position && e.row-position<=Horizon;
        public bool Threat(Fighter e)=>Visible(e)&&(e.kind==2||e.kind==0&&(e.boss||e.unit.role==0||e.row-position<=config.jobs[e.unit.role].reach));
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
            foreach(var spot in s.enemies){
                int row=Horizon+(spot.row-Horizon)*3/2;
                enemies.Add(Mob(config.Unit(spot.id),row,spot.column,false));
            }
            // Boss enters only when the route reaches its gate.
            enemies.Add(new Fighter{boss=true,unit=config.Unit(s.boss),row=s.gate*3/2+Horizon,column=2,
                attack=Scale(s.attack),armor=Scale(s.armor),hp=Supply?BossLife()*4/5:BossLife()});
            cards.timer=cards.rest=cards.sequence=cards.heat=cards.reserve=0;
            cards.used=false;
            BeginDraft();
            if(!Supply)diner.bestStage=Math.Max(diner.bestStage,stage);
        }
        public const int BossCoins=18,EliteCoins=14;
        public const string Elite="裂隙精英";
        public bool InRift=>cards.inRift;
        public bool RiftNearby=>!InRift&&!ended&&!waiting&&!Choosing&&cards.rift>0&&position>=cards.rift&&position<cards.rift+4;
        Fighter Mob(UnitSpec unit,int row,int column,bool elite)
        {
            var j=config.jobs[unit.role];
            int n=stage-1;
            int hp=j.mobLife+7*n+n*n/5, attack=j.mobAttack+2*n, armor=j.mobArmor+n;
            if(Supply){hp=hp*7/10;attack=Math.Max(1,attack-1-n);armor-=n/2;}
            return new Fighter{unit=unit,row=row,column=column,label=elite?Elite:null,
                hp=elite?hp*2:hp,attack=elite?attack+2+n/2:attack,armor=elite?armor+1:armor};
        }
        public bool EnterRift()
        {
            if(!RiftNearby)return false;
            var spot=Level.enemies[random.Next(Level.enemies.Length)];
            enemies.Add(Mob(config.Unit(spot.id),position+2,2,true));
            cards.rift=0;cards.inRift=true;
            return true;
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
                if(victim.hp<=0)t.fallen.Add(victim);
                if(victim.hp>0||victim.kind!=0)continue;
                if(!victim.boss&&hero.hp>0&&boss.hp>0)DropBook(victim,t);
                Reward(victim,t);
            }
            if(InRift){
                if(target.hp<=0)cards.inRift=false;
            }else if(faced&&boss.hp<=0){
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
                // A kill on the bottom row must leave its book within reach.
                if(!Blocked&&!(t.books>0&&cards.drops.Exists(b=>b.row==position)))position++;
                cards.drops.RemoveAll(b=>b.row<position);
                if(Blocked)Telegraph(boss);
            }
            ended=hero.hp==0;
            round++;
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
            int coins=target.boss?BossCoins:target.label==Elite?EliteCoins:Roll(65)?random.Next(2,5):0;
            if(coins>0)t.coinDrops.Add(new CoinDrop{source=target,amount=coins});
            cards.coins+=coins;t.coins+=coins;
            if(Supply)return;
            int xp=Scale(target.boss?config.bossXp*Level.experience/100:config.mobXp);
            owner.experience+=xp;earned+=xp;t.xp+=xp;
            if(!target.boss)return;
            if(!diner.victories.Contains(target.unit.id)){
                var fixedDrop=config.materials.First(m=>m.id==Level.unlockFood);
                bool newFood=!diner.discovered[Index(fixedDrop)];
                diner.FirstVictory(target.unit.id);t.newBoss=true;
                var reward=GrantStock(fixedDrop);
                reward.unlocked=newFood;
                t.loot.Add(reward);
            }
            int rolls=random.Next(Level.low,Level.high+1)+Cycle*config.loopRolls;
            var pool=StockPool();
            for(int i=0;i<rolls;i++)if(random.Next(100)<config.dropChance)t.loot.Add(Drop(pool));
        }
        int Index(DropSpec d)=>Array.FindIndex(diner.foods,f=>f.id==d.id);
        // Draw a rarity first so the number of unlocked items never skews the tier odds.
        IGrouping<int,DropSpec>[] StockPool()
        {
            return config.materials.Where(m=>diner.discovered[Index(m)]&&Level.materialWeights[m.rarity]>0)
                .GroupBy(m=>m.rarity).ToArray();
        }
        internal Loot Drop(IGrouping<int,DropSpec>[] pool=null)
        {
            var tier=Expedition.Pick(pool??StockPool(),g=>Level.materialWeights[g.Key],random);
            return GrantStock(tier.ElementAt(random.Next(tier.Count())));
        }
        Loot GrantStock(DropSpec item)
        {
            int n=Index(item);
            int amount=(int)Math.Min(config.stockAmount+Cycle,int.MaxValue-(long)diner.stock[n]);
            diner.stock[n]+=amount;
            return new Loot{id=item.id,label=diner.foods[n].label,rarity=item.rarity,stock=true,amount=amount};
        }
    }
}
