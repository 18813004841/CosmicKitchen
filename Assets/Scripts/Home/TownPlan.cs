using Sanctuary.World;
using static Sanctuary.World.Supplies;

namespace Sanctuary.Home
{
    // Permanent save IDs, independent of screen position and repair order.
    public sealed partial class TownSite
    {
        const int Parts=24,Steel=23;
        public const int Terrace=5,Well=7,ProductionMinutes=10;
        public static int Interval(int level)=>(ProductionMinutes-2*(level-1))*60;
        public static long UtcNow=>System.DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        public int Product=>id==Terrace?Food:id==Well?Water:-1;
        public readonly int id;
        public readonly string name,benefit;
        public readonly (int item,int quantity)[] costs;

        TownSite(int id,string name,string benefit,params (int,int)[] costs)
        {
            this.id=id;
            this.name=name;
            this.benefit=benefit;
            this.costs=costs;
        }

        public static readonly TownSite[] All={
            new TownSite(1,"建筑工坊","修复工坊，获得一级避难所卡 1 张",(Wood,3),(Stone,1)),
            new TownSite(2,"风力发电站","恢复供电，获得 200 能量",(Iron,25),(Parts,5)),
            new TownSite(3,"招募电台","获得随机一级普通英雄卡 1 张",(Iron,6),(Water,3)),
            new TownSite(4,"山坡牧场","小羊回到牧场，获得粮食 3 份",(Wood,5),(Stone,3)),
            new TownSite(Terrace,"梯田",$"首批粮食 2 份，之后每 {ProductionMinutes} 分钟产 1 份",(Water,3)),
            new TownSite(6,"玻璃温室","获得粮食 5 份",(Iron,5),(Water,5)),
            new TownSite(Well,"水井",$"首批净化水 2 份，之后每 {ProductionMinutes} 分钟产 1 份",(Stone,3)),
            new TownSite(8,"红顶住宅群","获得一级避难所卡 2 张",(Wood,10),(Stone,8)),
            new TownSite(9,"蓝顶宿舍群","获得随机一级普通英雄卡 1 张",(Wood,10),(Iron,10)),
            new TownSite(10,"小镇花园","樱花盛开，获得 100 能量",(Wood,2),(Water,2)),
            new TownSite(11,"篝火广场","点燃篝火，获得 50 能量",(Wood,2)),
            new TownSite(12,"锯木场","解锁工坊的石材替代配方",(Wood,6),(Iron,4)),
            new TownSite(13,"冶炼炉","获得精钢 1 份",(Stone,20),(Iron,15)),
            new TownSite(14,"回收站","获得零件 2 份",(Iron,12),(Stone,8)),
            new TownSite(15,"商队交易站","修复商队货车，解锁交易站",(Wood,5),(Iron,3)),
            new TownSite(16,"集市摊位","获得宝箱探测器和万能钥匙各 1 个",(Wood,12),(Food,8)),
            new TownSite(17,"医疗站","获得高级红药瓶 2 瓶",(Water,20),(Stone,15)),
            new TownSite(18,"救援帐篷","获得随机一级普通英雄卡 1 张",(Food,10),(Water,10)),
            new TownSite(19,"围墙与哨塔","获得城市地图和强力磁铁各 2 个",(Stone,30),(Iron,15),(Parts,2)),
            new TownSite(20,"基地大门与道路","铺设道路，获得二级避难所卡 1 张",(Wood,15),(Stone,20),(Iron,15),(Steel,2))
        };

        public bool Restored(LootBag bag)=>(bag.townRepairs & (1<<(id-1)))!=0;

        public static bool StartLegacyProduction(LootBag bag,long now)
        {
            // Older saves already received their one-time repair rewards.
            bool terrace=bag.terraceUtc==0 && All[Terrace-1].Restored(bag);
            bool well=bag.wellUtc==0 && All[Well-1].Restored(bag);
            if(terrace)bag.terraceUtc=now;
            if(well)bag.wellUtc=now;
            return terrace || well;
        }

        long ProductionStart(LootBag bag)=>id==Terrace?bag.terraceUtc:bag.wellUtc;

        public int Pending(LootBag bag,long now)
        {
            if(Product<0 || !Restored(bag))return 0;
            long start=ProductionStart(bag);
            if(start<=0 || now<=start)return 0;
            return (int)System.Math.Min(int.MaxValue,(now-start)/Interval(Level(bag)));
        }

        public long NextYield(LootBag bag,long now)
        {
            long start=ProductionStart(bag);
            int period=Interval(Level(bag));
            return start+((System.Math.Max(0,now-start)/period)+1)*period;
        }

        public int Collect(LootBag bag,long now)
        {
            int count=Pending(bag,now);
            if(count==0)return 0;
            count=System.Math.Min(count,int.MaxValue-bag.supplies[Product]);
            bag.supplies[Product]+=count;
            // Advance only by whole units collected so a partial interval survives.
            long consumed=(long)count*Interval(Level(bag));
            if(id==Terrace)bag.terraceUtc+=consumed;
            else bag.wellUtc+=consumed;
            return count;
        }

        public static int Progress(LootBag bag)
        {
            int count=0;
            foreach(var site in All)if(site.Restored(bag))count++;
            return count;
        }

        public bool CanRepair(LootBag bag)
        {
            if(Restored(bag))return false;
            foreach(var cost in costs)
                if(bag.supplies[cost.item]<cost.quantity)return false;
            return true;
        }

        public static string Milestone(int count)
        {
            switch(count)
            {
                case 5:return "一级避难所卡 2 张";
                case 10:return "随机一级普通英雄卡 1 张";
                case 15:return "二级避难所卡 1 张";
                case 20:return "万能英雄卡 1 张";
                default:return "";
            }
        }

        public bool Repair(LootBag bag)
        {
            if(!CanRepair(bag))return false;
            foreach(var cost in costs)bag.supplies[cost.item]-=cost.quantity;
            bag.townRepairs|=1<<(id-1);
            switch(id)
            {
                case 1:bag.shelters.Add(1);break;
                case 2:bag.energy+=200;break;
                case 3:case 9:case 18:Recruit(bag);break;
                case 4:bag.supplies[Food]+=3;break;
                // Two units are ready for manual collection immediately after repair.
                case Terrace:bag.terraceUtc=UtcNow-2*Interval(1);break;
                case 6:bag.supplies[Food]+=5;break;
                case Well:bag.wellUtc=UtcNow-2*Interval(1);break;
                case 8:bag.shelters.AddRange(new[]{1,1});break;
                case 10:bag.energy+=100;break;
                case 11:bag.energy+=50;break;
                case 13:bag.supplies[Steel]++;break;
                case 14:bag.supplies[Parts]+=2;break;
                case 16:bag.supplies[Scanner]++;bag.supplies[Key]++;break;
                case 17:bag.supplies[2]+=2;break;
                case 19:bag.supplies[Map]+=2;bag.supplies[Magnet]+=2;break;
                case 20:bag.shelters.Add(2);break;
            }
            // Monotonic progress makes each threshold a one-time grant.
            switch(Progress(bag))
            {
                case 5:bag.shelters.AddRange(new[]{1,1});break;
                case 10:Recruit(bag);break;
                case 15:bag.shelters.Add(2);break;
                case 20:bag.supplies[Wild]++;break;
            }
            return true;
        }
    }
}
