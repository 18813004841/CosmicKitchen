using Sanctuary.City;
using System.Collections.Generic;
using UnityEngine;

namespace Sanctuary.World
{
    [System.Serializable]
    public sealed partial class LootBag
    {
        [SerializeField] int[] cores; // Legacy save: counts indexed by level minus one.
        public long coreCount;
        public bool openedFirstChest;
        public bool bankedChestMaterials;
        public int townRepairs;
        public long terraceUtc,wellUtc;
        public int terraceLevel,wellLevel;
        public int workshopLevel,radioLevel,tradeLevel,tradeDiscountDay;
        public int[] supplies=new int[Supplies.Count];
        public int[] shelterRanks=new int[7];
        // Expedition rewards and pre-inventory saves store one template ID per drop.
        public List<int> heroes=new List<int>();
        public List<int> shelters=new List<int>();
        public List<HeroCard> cards=new List<HeroCard>();
        public List<int> granted=new List<int>();
        public long energy;
        public int nextSerial;
        public const int Required=3;
        public const int StarterId=1001;
        public static long Cost(int level)=>100L*level;
        public const int EnergyPerCore=10;
        public long CoreEnergy=>coreCount*EnergyPerCore;

        public void Prepare(BattleData data,int[] extra)
        {
            if(shelterRanks==null || shelterRanks.Length!=7)System.Array.Resize(ref shelterRanks,7);
            if(bestWave==null || bestWave.Length!=7)System.Array.Resize(ref bestWave,7);
            cards ??= new List<HeroCard>();
            granted ??= new List<int>();
            heroes ??= new List<int>();
            shelters ??= new List<int>();
            if(cores!=null)
            {
                for(int i=0;i<cores.Length;i++)coreCount+=(long)cores[i]*(i+1);
                cores=null;
            }
            if(supplies==null || supplies.Length!=Supplies.Count)System.Array.Resize(ref supplies,Supplies.Count);
            foreach(var unit in data.units)
                if(unit.kind=="Hero" && (unit.owned || System.Array.IndexOf(extra,unit.id)>=0)
                    && !granted.Contains(unit.id))
                {
                    granted.Add(unit.id);
                    cards.Add(new HeroCard{key=unit.id,id=unit.id,level=unit.level});
                }
            foreach(int id in heroes)
                if(LootRules.Recruit(id) || System.Array.Exists(data.units,u=>u.kind=="Hero" && u.id==id))
                    cards.Add(new HeroCard{key= --nextSerial,id=id,level=1});
            heroes.Clear();
            if(!cards.Exists(c=>c.id==StarterId))
                cards.Add(new HeroCard{key=StarterId,id=StarterId,level=1});
        }

        public HeroCard Strongest(int id)
        {
            HeroCard best=null;
            foreach(var card in cards)
                if(card.id==id && (best==null || card.level>best.level))best=card;
            return best;
        }

        public bool LoseHero(int key)
        {
            var dead=cards.Find(c=>c.key==key);
            if(dead==null)return false;
            if(dead.id==StarterId && !cards.Exists(c=>c!=dead && c.id==StarterId && c.level==1))
            {
                if(dead.level==1)return false;
                dead.level=1;
            }
            else cards.Remove(dead);
            return true;
        }

        // The target always survives, including when upgrading the starter.
        public static bool CanUseMaterial(HeroCard target,HeroCard card) =>
            card!=target && card.id==target.id && card.level==target.level;

        public bool ConvertStoredCores()
        {
            long gain=CoreEnergy;
            if(gain<=0 || energy>long.MaxValue-gain)return false;
            coreCount=0;
            energy+=gain;
            return true;
        }

        public bool Upgrade(HeroCard target,HashSet<HeroCard> materials,int wild=0)
        {
            if(wild<0 || wild>supplies[Supplies.Wild] || !cards.Contains(target) || materials.Count+wild!=Required
                || energy<Cost(target.level))return false;
            foreach(var card in materials)
                if(!cards.Contains(card) || !CanUseMaterial(target,card))return false;
            supplies[Supplies.Wild]-=wild;
            energy-=Cost(target.level);
            cards.RemoveAll(materials.Contains);
            target.level++;
            return true;
        }
    }

    [System.Serializable]
    public sealed class HeroCard
    {
        // Positive keys preserve original formation IDs. Drops get unique negative keys.
        public int key,id,level;
        public UnitData Unit(BattleData data)
        {
            var unit=LootRules.Recruit(id)?LootRules.Hero(data,id):data.Get(id).Copy();
            unit.level=level;
            unit.cardKey=key;
            return unit;
        }
    }

    // One stream per trip. Never advance the chest card, placement or enemy RNG.
    public sealed class ChestMaterials
    {
        readonly System.Random random;
        readonly bool guaranteeWood;
        int opened;

        public ChestMaterials(int seed,bool guaranteeWood)
        {
            random=new System.Random(seed^0x739b);
            this.guaranteeWood=guaranteeWood;
        }

        public (int item,int count) Next()
        {
            if(opened>=8)return (-1,0);
            opened++;
            if(opened==1 && guaranteeWood)return (Supplies.Wood,2);
            int reward=LootWeights.Current.Draw(LootWeights.Pool.Bonus,1,random);
            return reward==0?(-1,0):(reward-Supplies.First,opened<=4?2:1);
        }
    }

    [System.Serializable]
    public sealed class LootRules
    {
        [Range(0,1)] public float monsterChance=.60f;
        [Range(0,1)] public float zombieChance=.20f;
        [Range(0,1),Tooltip("额外掉落补给的概率，粮食和净化水各占一半")]
        public float rationChance=.12f;
        [Range(0,1),Tooltip("1 级房间宝箱概率，每升一级增加 2 个百分点")] public float roomChance=.20f;
        public float ChestChance(int level)=>Mathf.Clamp01(roomChance+.02f*(Mathf.Clamp(level,1,Home.ShelterBoard.MaxLevel)-1));
        [Min(.1f)] public float hackSeconds=2.5f;
        [Min(.1f)] public float hackRange=1.65f;

        public bool DropsCore(string kind,double roll) =>
            roll < (kind=="Zombie" ? zombieChance : kind=="Monster" ? monsterChance : 0);
        // Zero means no drop. Core quantities and inventory item IDs have disjoint ranges.
        public int EnemyReward(UnitData enemy,int level,System.Random rng,int battlefield=0)
        {
            bool elemental=!string.IsNullOrEmpty(enemy.element) && enemy.element!="无";
            if(DropsCore(elemental?"Monster":enemy.kind,rng.NextDouble()))
                return Mathf.Clamp(level,1,15);
            return elemental?LootWeights.Current.Draw(LootWeights.Pool.Supply,battlefield>0?battlefield:level,rng):0;
        }
        public static int ElementReward(UnitData enemy)
        {
            if(enemy.element==null || enemy.element.Length!=1 || (enemy.kind!="Monster" && enemy.kind!="Zombie"))return 0;
            int index=Supplies.Elements.IndexOf(enemy.element[0]);
            return index<0?0:Supplies.First+Supplies.CoreStart+index;
        }
        public const float CoreSize=.37f, ArenaCoreSize=1.16f;

        // Job templates provide base stats, equipment and actions, never elemental ownership.
        static readonly int[] Templates={1002,1009,1016,1023,1030};
        public static int GalleryId(int id)=>Recruit(id)?Templates[id-RecruitStart]:id;
        public const int RecruitStart=1101;
        public const int FirstElementHero=1002,LastElementHero=1036;
        public static bool HeroReward(int id)=>Recruit(id) || id>=FirstElementHero && id<=LastElementHero;
        public static bool Recruit(int id)=>id>=RecruitStart && id<RecruitStart+Templates.Length;
        public static UnitData Hero(BattleData data,int id)=>
            data.Get(GalleryId(id)).NeutralRecruit(id);

        // Resolve card level or profession only after its category wins the weighted draw.
        public static int Reward(int level,System.Random random,bool includeEmpty=true)
        {
            var pool=includeEmpty?LootWeights.Pool.Chest:LootWeights.Pool.Arena;
            int reward=LootWeights.Current.Draw(pool,level,random);
            if(reward==LootWeights.Shelter)return random.Next(Mathf.Max(1,level-5),level+1);
            if(reward==LootWeights.Recruit)return RecruitStart+random.Next(Templates.Length);
            return reward;
        }

        // Local coordinates follow the partitions in MarketHall, EngineShed and DistrictInterior.
        // Return the same rectangle throughout a connected hall, even where an aisle widens.
        public static IEnumerable<Rect> Rooms(CityPlan.Lot lot)
        {
            var hall=Room(lot,Vector2.zero);
            yield return hall;
            if(!lot.Through)yield break;
            // Walk down each wing using the same boundaries as chest discovery.
            for(int side=-1;side<=1;side+=2)
            {
                float x=side*(lot.half.x-.5f);
                float z=lot.half.y-.5f;
                while(z>-lot.half.y)
                {
                    var room=Room(lot,new Vector2(x,z));
                    if(room==hall)break;
                    yield return room;
                    z=room.yMin-.5f;
                }
            }
        }

        public static Rect Room(CityPlan.Lot lot,Vector2 local)
        {
            float w=lot.half.x,d=lot.half.y;
            var hall=new Rect(-w,-d,2*w,2*d);
            if(!lot.Through)return hall;
            bool left=local.x<0;
            if(lot.type==CityPlan.Market)
                return local.y>=6 && Mathf.Abs(local.x)>2
                    ? new Rect(left?-w:2,6,w-2,d-6) : hall;
            int style=CityPlan.Slot(lot.type);
            bool depot=lot.type==CityPlan.Depot;
            float aisle=depot?14:3.25f;
            if(Mathf.Abs(local.x)<=aisle)return hall;
            int rows;
            if(depot)rows=3;
            else if(style==7)rows=1;
            else if(style==2 || style==6 || style==9 || (style==4 && left))
                rows=CityPlan.Size(lot.type)==3?4:6;
            else return hall;
            float span=depot?11.52f:2*d/rows;
            int row=Mathf.Clamp(Mathf.FloorToInt((local.y+d)/span),0,rows-1);
            return new Rect(left?-w:aisle,-d+row*span,w-aisle,span);
        }
    }
}
