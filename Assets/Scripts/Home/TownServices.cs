using System;
using Sanctuary.World;
using static Sanctuary.World.Supplies;
using Random=UnityEngine.Random;

namespace Sanctuary.Home
{
    public sealed partial class TownSite
    {
        public const int Workshop=1,Radio=3,Sawmill=12,Trade=15,MaxLevel=5;
        public bool IsCore=>id==Workshop || id==Radio || id==Trade;

        // The repair bit is authoritative, including saves from before upgrades.
        public int Level(LootBag bag)
        {
            if(!IsCore || !Restored(bag))return 0;
            int value=id==Workshop?bag.workshopLevel:id==Radio?bag.radioLevel:bag.tradeLevel;
            return UnityEngine.Mathf.Clamp(value,1,MaxLevel);
        }

        public (int item,int quantity)[] UpgradeCost(int level)
        {
            if(!IsCore || level<1 || level>=MaxLevel)return Array.Empty<(int,int)>();
            int primary=id==Workshop?Wood:id==Radio?Food:Iron;
            int secondary=id==Workshop?Stone:id==Radio?Water:Wood;
            int qty=10<<(level-1);
            if(level==1)return new[]{(primary,qty),(secondary,qty/2)};
            int rare=level==2?Parts:level==3?Steel:25;
            return new[]{(primary,qty),(secondary,qty/2),(rare,level-1)};
        }

        static bool Spend(LootBag bag,(int item,int quantity)[] costs)
        {
            if(costs.Length==0)return false;
            foreach(var cost in costs)if(bag.supplies[cost.item]<cost.quantity)return false;
            foreach(var cost in costs)bag.supplies[cost.item]-=cost.quantity;
            return true;
        }

        public bool Upgrade(LootBag bag,int expectedLevel)
        {
            if(Level(bag)!=expectedLevel || !Spend(bag,UpgradeCost(expectedLevel)))return false;
            if(id==Workshop)bag.workshopLevel=expectedLevel+1;
            else if(id==Radio)bag.radioLevel=expectedLevel+1;
            else bag.tradeLevel=expectedLevel+1;
            return true;
        }

        public (int item,int quantity)[] Recipe(LootBag bag,bool stone)
        {
            if(Level(bag)==0)return Array.Empty<(int,int)>();
            if(id==Workshop && (!stone || All[Sawmill-1].Restored(bag)))
                return new[]{(stone?Stone:Wood,5),(Iron,2)};
            if(id==Radio && !stone)return new[]{(Food,10),(Water,5)};
            return Array.Empty<(int,int)>();
        }

        public static (int one,int two,int three) Chances(int level) =>
            level==MaxLevel?(60,35,5):(110-level*10,(level-1)*10,0);
        public static int ExtraChance(int level)=>(level-1)*5;

        static int Recruit(LootBag bag)
        {
            int hero=LootRules.RecruitStart+Random.Range(0,5);
            bag.cards.Add(new HeroCard{key= --bag.nextSerial,id=hero,level=1});
            return hero;
        }

        // Returns one shelter level or the independently recruited hero IDs.
        public int[] Produce(LootBag bag,bool stone)
        {
            int level=Level(bag);
            if(id==Radio && bag.nextSerial<int.MinValue+2)return Array.Empty<int>();
            if(!Spend(bag,Recipe(bag,stone)))return Array.Empty<int>();
            if(id==Workshop)
            {
                int roll=Random.Range(0,100);
                var odds=Chances(level);
                int card=roll<odds.one?1:roll<odds.one+odds.two?2:3;
                bag.shelters.Add(card);
                return new[]{card};
            }
            int first=Recruit(bag);
            return Random.Range(0,100)<ExtraChance(level)?new[]{first,Recruit(bag)}:new[]{first};
        }

        public static readonly int[] Basic={Wood,Stone,Iron,Food,Water};
        public static int Today
        {
            get
            {
                var date=DateTime.Today;
                return date.Year*10000+date.Month*100+date.Day;
            }
        }

        public int TradePrice(LootBag bag,int day)
        {
            int level=Level(bag);
            if(id!=Trade || level==0)return 0;
            return level>=4 && bag.tradeDiscountDay>=day?3:6-level;
        }

        // Both target and payment slots are indices into Basic, not the inventory.
        public bool Exchange(LootBag bag,int target,int[] offered,int day)
        {
            int required=TradePrice(bag,day);
            if(required==0 || target<0 || target>=Basic.Length || offered==null ||
               offered.Length!=Basic.Length || offered[target]!=0 || bag.supplies[Basic[target]]==int.MaxValue)return false;
            int total=0;
            for(int i=0;i<Basic.Length;i++)
            {
                int n=offered[i];
                if(n<0 || n>required || n>bag.supplies[Basic[i]])return false;
                total+=n;
            }
            if(total!=required)return false;
            for(int i=0;i<Basic.Length;i++)bag.supplies[Basic[i]]-=offered[i];
            bag.supplies[Basic[target]]++;
            if(required<3)bag.tradeDiscountDay=day;
            return true;
        }
    }
}
