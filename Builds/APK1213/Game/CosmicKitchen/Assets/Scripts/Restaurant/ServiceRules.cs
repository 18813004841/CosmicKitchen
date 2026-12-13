using System;
using System.Collections.Generic;

namespace CosmicKitchen
{
    public static class ServiceRules
    {
        // A smooth start. Smooth the transition to Lv10 and beyond.
        static readonly int[] goals={0,38,76,118,168,225,330,510,790,1200};
        public const int TipPercent=10, WorkXp=1;
        public static int Experience(int level)
        {
            int n=Math.Min(45,Math.Max(1,level));
            return n<goals.Length?goals[n]:13*n*n+20;
        }
        public static int Tip(Dish dish,float work)
        {
            int profit=dish.salePrice-dish.cost;
            if(profit<=0 || work+.00001f<dish.cookSeconds*Diner.CookScale*.5f)return 0;
            return Math.Max(1,(profit*TipPercent+50)/100);
        }
    }

    public partial class Diner
    {
        // Stable IDs, independent of current roster slot and table ordering.
        [System.Runtime.Serialization.OptionalField] public bool trialPending;
        [System.Runtime.Serialization.OptionalField] public int upstairsSales;
        [NonSerialized] public int frameSales,frameTips;
        [NonSerialized] public bool deferTrial;
        [NonSerialized] public int[] sources;
        public bool OnlineSupply=>chefs>0 || autoSupply;

        void IndexRecipes()
        {
            sources=new int[foods.Length];
            for(int i=0;i<sources.Length;i++)sources[i]=int.MaxValue;
            foreach(var dish in dishes)
                if(string.IsNullOrEmpty(dish.firstBoss))
                    foreach(var p in dish.ingredients)
                        sources[p.index]=Math.Min(sources[p.index],dish.requiredLevel);
        }
        public void RefreshSources()
        {
            for(int i=0;i<sources.Length;i++)if(sources[i]<=level)discovered[i]=true;
            for(int i=0;i<dishes.Length;i++)
            {
                var dish=dishes[i];
                bool won=!string.IsNullOrEmpty(dish.firstBoss)&&victories.Contains(dish.firstBoss);
                foreach(var p in dish.ingredients)
                    if(menu[i] || (won && (sources[p.index]==int.MaxValue || level>=dish.requiredLevel)))discovered[p.index]=true;
            }
        }

        public int BossStage(string boss)=>rules==null?0:Array.FindIndex(rules.stages,s=>s.boss==boss)+1;

        public string FoodSource(int index)
        {
            if(sources[index]!=int.MaxValue)return "经营 Lv."+sources[index];
            foreach(var d in dishes)
                if(!string.IsNullOrEmpty(d.firstBoss))
                    foreach(var p in d.ingredients)if(p.index==index)return "首胜 第"+BossStage(d.firstBoss)+"关";
            return "探索发现";
        }
        public void FirstVictory(string boss)
        {
            if(victories.Contains(boss))return;
            victories.Add(boss);
            if(BossStage(boss)==1)trialPending=true;
            RefreshSources();
        }

        public int AvailableRecipe()
        {
            for(int i=0;i<menu.Length;i++)
                if(!menu[i] && coins>=dishes[i].unlockPrice && Requirement(i)=="")return i;
            return -1;
        }

        public static float Traffic(int prosperity)=>Math.Min(.13f, .074f + prosperity * .00025f);
        public float KitchenCapacity()
        {
            float rate=0,weight=0,work=0;
            for(int i=0;i<chefs;i++)rate+=CookRate(i);
            for(int i=0;i<menu.Length;i++)if(menu[i]){
                weight+=dishes[i].orderChance;
                work+=dishes[i].cookSeconds*CookScale*dishes[i].orderChance;
            }
            return work>0?rate*weight/work:0;
        }

        string ServerId(Server waiter)
        {
            int slot=staff.IndexOf(waiter);
            foreach(var h in roster)if(!h.chef && h.slot==slot)return h.id;
            return null;
        }

        void Checkout(Customer g)
        {
            var dish=dishes[g.dish];
            int tip=ServiceRules.Tip(dish,g.manualWork);
            frameSales+=dish.salePrice;
            frameTips+=tip;
            foreach(var h in roster)
                if(!string.IsNullOrEmpty(h.id) && (h.id==g.preparedBy || h.id==g.takenBy || h.id==g.deliveredBy ||
                    (g.previousCooks!=null && g.previousCooks.Contains(h.id))))
                    h.experience+=ServiceRules.WorkXp;
            Earn(dish.salePrice+tip,dish.experience);
            completed++;
            if(g.level>1)upstairsSales++;
            Leave(g);
        }

        // Choose only feasible orders. A no-chef starter can still buy by hand.
        int PickDish()
        {
            int chosen=-1,weight=0;
            for(int i=0;i<dishes.Length;i++)
            {
                var d=dishes[i];
                if(!menu[i]||!Supplied(d))continue;
                weight+=d.orderChance;
                if(Roll(weight)<d.orderChance)chosen=i;
            }
            if(chosen<0 && !OnlineSupply && !NeedsAid)chosen=0;
            return chosen;
        }

        public int MissingCost(Dish dish)
        {
            int cost=0;
            foreach(var p in dish.ingredients)
                cost+=Math.Max(0,p.quantity-stock[p.index])*foods[p.index].salePrice;
            return cost;
        }

        bool Prepare(Dish dish)
        {
            if(!Supplied(dish))return false;
            coins-=MissingCost(dish);
            foreach(var p in dish.ingredients)stock[p.index]=Math.Max(0,stock[p.index]-p.quantity);
            return true;
        }
    }
}
