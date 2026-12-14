using System;
using System.Linq;
using System.Collections.Generic;

namespace CosmicKitchen
{
    // Save a portable generator state instead of depending on runtime-specific Random fields.
    internal sealed class StarRandom : Random
    {
        internal int state;
        internal StarRandom(int seed){state=seed==0?1:seed;}
        protected override double Sample()
        {
            uint n=unchecked((uint)state);
            n^=n<<13;n^=n>>17;n^=n<<5;
            state=unchecked((int)n);
            return n/4294967296d;
        }
        public override int Next(int max)=>Next(0,max);
        public override int Next(int min,int max)
        {
            if(min>max)throw new ArgumentOutOfRangeException();
            return min+(int)((max-min)*Sample());
        }
    }
    public partial class Diner
    {
        [System.Runtime.Serialization.OptionalField] public Checkpoint challenge;
    }
    [Serializable] public class Checkpoint
    {
        public int version,stage,round,position,biome,earned,cleared,maxLife,seed;
        public int coins,completed,missed,healed;
        public bool waiting,first;
        public string supply;
        public int portions;
        public Draft cards;
        public Fighter hero;
        public List<Fighter> enemies;
        public List<Loot> loot;
    }
    public partial class StarRun
    {
        public string supply;
        public int portions;
        public bool Supply=>!string.IsNullOrEmpty(supply);
        public Checkpoint Capture(Turn turn,int coins,int completed,int missed)
        {
            if(ended)return null;
            if(!(random is StarRandom sequence))throw new InvalidOperationException("Test random provider cannot be saved");
            hero.unitId=owner.id;
            foreach(var e in enemies)e.unitId=e.unit.id;
            return new Checkpoint{
                version=1,hero=hero,enemies=enemies,stage=stage,round=round,position=position,
                biome=biome,earned=earned,cleared=cleared,maxLife=maxLife,seed=sequence.state,
                cards=cards,supply=supply,portions=portions,waiting=waiting,
                loot=waiting?turn.loot:new List<Loot>(),first=waiting&&turn.newBoss,healed=waiting?turn.healed:0,
                coins=coins,completed=completed,missed=missed
            };
        }
        StarRun(Diner game,Checkpoint c,Employee h)
        {
            diner=game;config=game.rules;owner=h;random=new StarRandom(c.seed);
            stage=c.stage;round=c.round;position=c.position;biome=c.biome;
            earned=c.earned;cleared=c.cleared;maxLife=c.maxLife;waiting=c.waiting;
            supply=c.supply;portions=c.portions;cards=c.cards;
            if(cards.drops==null)cards.drops=new List<GroundBook>();
            for(int i=0;i<cards.books;i++)cards.drops.Add(new GroundBook{row=position+1,column=i%5});
            cards.books=0;
            hero=c.hero;hero.unit=h.spec;
            enemies.AddRange(c.enemies);
            foreach(var enemy in enemies)enemy.unit=config.Unit(enemy.unitId);
        }
        public static StarRun Restore(Diner game)
        {
            var c=game.challenge;
            if(c==null||c.version!=1||c.hero==null||c.hero.hp<1||c.maxLife<c.hero.hp||
               c.stage<1||c.seed==0||c.round<1||c.biome<0||c.biome>=game.rules.biomes.Length||
               c.cards?.levels?.Length!=7||c.cards.options==null||c.cards.windows==null||
               c.cards.windows.Length<2||c.cards.windows.Length>3||c.cards.picks<0||c.cards.picks>c.cards.windows.Length||
               c.cards.levels.Any(l=>l<0||l>100000)||c.cards.move<0||c.cards.move>2||
               c.cards.options.Any(i=>i<0||i>=7)||c.cards.options.Length!=0&&c.cards.options.Length!=3||
               c.enemies==null||c.enemies.Any(e=>e==null||game.rules.Unit(e.unitId)==null)||
               c.enemies.Count(e=>e.boss)!=1||c.waiting&&(c.loot==null||c.loot.Any(l=>l==null||l.rarity<0||l.rarity>4)))return null;
            if(!string.IsNullOrEmpty(c.supply)&&(c.stage>3||c.portions<1||!game.dishes.Any(d=>d.id==c.supply)))return null;
            var level=game.rules.stages[(c.stage-1)%game.rules.stages.Length];
            var gate=c.enemies.Find(e=>e.boss);
            if(c.position<0||c.position>gate.row-Horizon||gate.row!=level.gate+Horizon&&gate.row!=level.gate*3/2+Horizon||
               c.cards.coins<0||c.cards.books<0||c.cards.books>3*c.stage||
               c.cards.drops!=null&&c.cards.drops.Any(b=>b==null||b.row<c.position||b.row>c.position+Horizon||b.column<0||b.column>4)||
               c.cards.inRift!=(c.enemies.Count(e=>e.label==Elite&&e.hp>0)==1)||gate.unitId!=level.boss||c.waiting!=(gate.hp==0))return null;
            var h=game.roster.Find(x=>x.id==c.hero.unitId);
            return h?.spec==null?null:new StarRun(game,c,h);
        }
    }
}
