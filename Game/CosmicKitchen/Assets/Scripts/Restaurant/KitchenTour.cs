using System;
using System.Runtime.Serialization;

namespace CosmicKitchen
{
    // Standard commission anchors are fixed, not sampled from a player's bank
    // balance. A slow kitchen or a large purchase must never lower the next fee.
    public static class TourPay
    {
        static readonly int[] Levels={1,2,3,4,5,10,15,20,30,40,49};
        static readonly int[] Coins ={50,67,74,81,95,128,143,173,238,367,566};
        static readonly int[] Rates ={100,100,120,150,200};

        static int Grade(int stage,int level) => Math.Max(1,Math.Min(49,Math.Max(level,1+(stage-1)/3)));
        public static int Price(int stage,int level)
        {
            int grade=Grade(stage,level);
            int i=1;
            while(grade>Levels[i])i++;
            int span=Levels[i]-Levels[i-1];
            int amount=Coins[i-1]+((grade-Levels[i-1])*(Coins[i]-Coins[i-1])+span/2)/span;
            return (amount*Rates[(stage-1)%5]+50)/100;
        }
        public static int Experience(int stage,int level,int dishes)
            => (12+6*dishes+Grade(stage,level)*2)*Rates[(stage-1)%5]/100;
        public static int Streak(int wins) => wins>=10?50:wins>=5?30:wins>=3?20:wins>=2?10:0;
        public static int Chain(int length,int orders) => length<2?0:length==orders?25:length>=3?10:5;
    }

    public sealed class TourReceipt
    {
        public TourBoard board;
        public int streakCoins,chainCoins,drop=-1,levelBefore;
        public int ExtraXP => board.MetGoal?Math.Max(1,board.experience/5):0;
        public bool servedOpening;
        public bool Won => board.Full;
        public int Gold => Won?board.price+streakCoins+chainCoins:0;
    }

    public partial class Diner
    {
        [OptionalField] public int tourCleared,tourStreak,tourRecord,tourChain;
        [OptionalField] public TourBoard tour;

        void BindTour()
        {
            tourCleared=Math.Max(0,tourCleared);
            tourStreak=Math.Max(0,Math.Min(tourCleared,tourStreak));
            if(tour!=null&&(tour.stage!=tourCleared+1||!tour.Bind(this)))tour=null;
        }
        public TourBoard OpenTour()
        {
            if(tour==null)tour=TourBoard.Create(this,tourCleared+1);
            return tour;
        }

        // The opening salad can also satisfy an actual first-floor order. It
        // goes through the normal stock transaction, meal and delayed checkout.
        bool ServeOpening(TourBoard b)
        {
            if(b.stage!=1||completed!=0||playerOrderId!=0)return false;
            var first=guests.Find(g=>g.level==1&&(g.phase==Phase.Queue||g.phase==Phase.Arriving)&&
                !g.prepared&&g.chef<0&&g.dish==b.menu[0]);
            if(first==null)return false;
            bool walking=first.phase==Phase.Arriving;
            if(!StartCooking(first,-1))return false;
            first.manualWork=first.time;
            if(walking){first.time=0;first.phase=Phase.Arriving;}
            else Eat(first);
            return true;
        }

        // Consume the active ticket exactly once, before exposing the results UI.
        public TourReceipt SettleTour(TourBoard b)
        {
            if(b==null||b!=tour||b.stage!=tourCleared+1||(!b.Full&&b.left>0))return null;
            var receipt=new TourReceipt{board=b,levelBefore=level};
            tour=null;
            if(!b.Full)
            {
                tourStreak=0;
                return receipt;
            }
            tourCleared++;
            tourStreak++;
            tourRecord=Math.Max(tourRecord,tourStreak);
            tourChain=Math.Max(tourChain,b.longest);
            receipt.servedOpening=ServeOpening(b);
            receipt.streakCoins=(b.price*TourPay.Streak(tourStreak)+50)/100;
            receipt.chainCoins=(b.price*TourPay.Chain(b.longest,b.menu.Length)+50)/100;
            int cap=b.price*75/100;
            receipt.chainCoins=Math.Min(receipt.chainCoins,cap-receipt.streakCoins);
            Earn(receipt.Gold,b.experience+receipt.ExtraXP);
            if(b.Slot==4)
            {
                // Award one complete set for an already listed dish. Sponsored
                // tour samples do not bypass shop levels or boss requirements.
                int pick=0;
                for(int i=0;i<menu.Length;i++)
                    if(menu[i]&&dishes[i].cost>dishes[pick].cost)pick=i;
                foreach(var p in dishes[pick].ingredients)
                    stock[p.index]=(int)Math.Min(int.MaxValue,(long)stock[p.index]+p.quantity);
                receipt.drop=pick;
            }
            return receipt;
        }
    }
}
