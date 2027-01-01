using System;
using System.Collections.Generic;
using System.Runtime.Serialization;

namespace CosmicKitchen
{
    public enum DaySkillKind { Soothe, Assist, Promote, Welcome, Tea, Attract, Streak, Shortcut }

    public readonly struct DaySkill
    {
        public readonly DaySkillKind kind;
        public readonly int power;
        public DaySkill(DaySkillKind kind, int power)
        {
            this.kind = kind;
            this.power = power;
        }

        public bool timed => kind == DaySkillKind.Assist || kind == DaySkillKind.Shortcut;
        public string name
        {
            get
            {
                switch (kind)
                {
                    case DaySkillKind.Soothe: return "安抚";
                    case DaySkillKind.Assist: return "助攻";
                    case DaySkillKind.Promote: return "宣传";
                    case DaySkillKind.Welcome: return "迎宾";
                    case DaySkillKind.Tea: return "续茶";
                    case DaySkillKind.Attract: return "揽客";
                    case DaySkillKind.Streak: return "连赏";
                    case DaySkillKind.Shortcut: return "巧手";
                    default: throw new ArgumentOutOfRangeException(nameof(kind));
                }
            }
        }

        public string summary
        {
            get
            {
                switch (kind)
                {
                    case DaySkillKind.Soothe: return $"恢复 {power}%";
                    case DaySkillKind.Assist: return $"代炒 · {power}秒";
                    case DaySkillKind.Promote: return $"菜价 +{power}%";
                    case DaySkillKind.Welcome: return $"初始 +{power}秒";
                    case DaySkillKind.Tea: return $"后排 +{power}秒";
                    case DaySkillKind.Attract: return $"间隔 -{power}%";
                    case DaySkillKind.Streak: return $"每层 +{power}%";
                    case DaySkillKind.Shortcut: return $"两格 · {power}秒";
                    default: throw new ArgumentOutOfRangeException(nameof(kind));
                }
            }
        }

        public string detail
        {
            get
            {
                switch (kind)
                {
                    case DaySkillKind.Soothe: return $"耐心耗尽时恢复{power}%，每人一次";
                    case DaySkillKind.Assist: return $"开业5秒后自动代炒，之后每{power}秒一道";
                    case DaySkillKind.Promote: return $"所有菜品售价提高{power}%";
                    case DaySkillKind.Welcome: return $"每位顾客的初始耐心增加{power}秒";
                    case DaySkillKind.Tea: return $"每上道菜，后排顾客恢复{power}秒耐心";
                    case DaySkillKind.Attract: return $"首位顾客入座后，来客间隔缩短{power}%";
                    case DaySkillKind.Streak: return $"连单每层加菜价的{power}%，最多5层，流失清零";
                    case DaySkillKind.Shortcut: return $"连两格自动成菜，成功后冷却{power}秒";
                    default: throw new ArgumentOutOfRangeException(nameof(kind));
                }
            }
        }
    }

    public partial class Diner
    {
        // Keep the service lineup independent of the original staff slots and wages.
        [OptionalField] public string[] dayCrew;
        [OptionalField] public int daysClosed, lastServed, lastLost, lastEarned, lastPenalty;
        [OptionalField] public int lastPromotionRate, lastPromotion, lastStreak;
        [OptionalField] public string lastDayDish;
        [OptionalField] public bool pendingCounterUnlock;
        const int DaySlots = 3;
        [NonSerialized] Employee[] team;

        public static Diner NewDayGame() => new Diner { coins = 0, rankSaveId = Guid.NewGuid().ToString("N") };

        public Employee[] BindDayCrew()
        {
            // Loading a lineup never grants or assigns a missing helper.
            // Convert legacy ranks once, without awarding extra shards.
            foreach (var hero in roster)
            {
                if (hero.dayLevel != 0 || hero.spec == null) continue;
                int q = hero.spec.quality;
                hero.dayLevel = Math.Min(rules.qualityNames.Length, 1 + q + hero.rank + hero.points / rules.points[q]);
            }
            Array.Resize(ref kitchenLevels, 4);
            Array.Resize(ref dayCrew, DaySlots);
            team = new Employee[DaySlots];
            for (int i = 0; i < team.Length; i++)
            {
                string id = dayCrew[i];
                var owned = string.IsNullOrEmpty(id) ? null :
                    roster.Find(h => h.id == id && h.spec != null);
                if (owned != null && Array.IndexOf(team, owned) < 0) team[i] = owned;
                else dayCrew[i] = string.Empty;
            }
            return team;
        }

        // Empty slots carry no power, keeping the effect array aligned with the lineup.
        public DaySkill[] DaySkills() => Array.ConvertAll(team, hero => hero == null ? default : SkillFor(hero));

        public bool EquipHelper(Employee hero, int slot)
        {
            if (team == null || slot < 0 || slot >= team.Length || hero?.spec == null ||
                !roster.Contains(hero) || Array.Exists(team, member => member?.id == hero.id)) return false;
            team[slot] = hero;
            dayCrew[slot] = hero.id;
            return true;
        }

        public int RequiredShards(Employee hero)
        {
            if (DayUpgradeCost(hero)==0) return 0;
            int amount=10;
            for(int i=0;i<DayGrade(hero);i++) amount*=3;
            return amount;
        }

        public int DayGrade(Employee hero) => Math.Max(0, Math.Min(rules.qualityNames.Length, hero.dayLevel) - 1);

        public int DayUpgradeCost(Employee hero)
        {
            if (hero?.spec == null || hero.dayLevel < 1 || hero.dayLevel >= rules.qualityNames.Length)
                return 0;
            return rules.dayUpgradeCoins[hero.dayLevel - 1];
        }

        public bool CanUpgradeDayHero(Employee hero)
        {
            int cost = DayUpgradeCost(hero);
            return cost > 0 && roster.Contains(hero) && hero.dayPoints >= RequiredShards(hero) && coins >= cost;
        }

        public bool UpgradeDayHero(Employee hero)
        {
            if (!CanUpgradeDayHero(hero)) return false;
            coins -= DayUpgradeCost(hero);
            hero.dayPoints -= RequiredShards(hero);
            hero.dayLevel++;
            return true;
        }

        public DaySkill SkillFor(Employee hero) => DaySkillAt(hero.id, DayGrade(hero));

        internal static DaySkill DaySkillAt(string id, int grade)
        {
            switch (id)
            {
                case "Bobo":    return new DaySkill(DaySkillKind.Soothe, 35 + grade * 7);
                case "Luma":    return new DaySkill(DaySkillKind.Assist, 40 - grade * 5);
                case "Yan":     return new DaySkill(DaySkillKind.Promote, 5 + grade * 5);
                case "AuntGu":  return new DaySkill(DaySkillKind.Welcome, 6 + grade * 2);
                case "Rongqiu": return new DaySkill(DaySkillKind.Tea, 2 + grade);
                case "Taoyu":   return new DaySkill(DaySkillKind.Attract, 20 + grade * 10);
                case "Jinjin":  return new DaySkill(DaySkillKind.Streak, 4 + 2 * grade);
                case "Motuan":  return new DaySkill(DaySkillKind.Shortcut, 30 - grade * 4);
                default: throw new ArgumentException("Missing day skill for " + id, nameof(id));
            }
        }

        // Preserve the original five recipes and their draw order, including on older saves.
        static readonly string[] dayBasics = { "salad", "burger", "pizza", "ramen", "moon_potato_soup" };
        public static bool BaseDayDish(string id) => Array.IndexOf(dayBasics, id) >= 0;

        public bool OwnsDayDish(int index) => index >= 0 && index < dishes.Length &&
            (BaseDayDish(dishes[index].id) || (menu != null && index < menu.Length && menu[index]));

        public const int MenuEditorCost=100000, MinimumListed=10;
        [OptionalField] public bool menuEditor;
        [OptionalField] public bool[] unlistedDishes;

        public bool BuyMenuEditor()
        {
            if(menuEditor || coins<MenuEditorCost) return false;
            coins-=MenuEditorCost;
            menuEditor=true;
            return true;
        }

        // Older saves have no exclusions. Ownership and price never depend on listing.
        public bool Listed(int index) => OwnsDayDish(index) &&
            (!menuEditor || unlistedDishes==null || index>=unlistedDishes.Length || !unlistedDishes[index]);

        public int ListedCount()
        {
            int n=0;
            for(int i=0;i<dishes.Length;i++) if(Listed(i)) n++;
            return n;
        }

        public bool SetListed(int index,bool listed)
        {
            if(!menuEditor || !OwnsDayDish(index) || Listed(index)==listed) return false;
            if(!listed && ListedCount()<=MinimumListed) return false;
            Array.Resize(ref unlistedDishes,dishes.Length);
            unlistedDishes[index]=!listed;
            return true;
        }

        public int[] DayMenu()
        {
            var orders = new List<int>(dishes.Length);
            foreach (string id in dayBasics)
            {
                int index = Array.FindIndex(dishes, dish => dish.id == id);
                if (Listed(index)) orders.Add(index);
            }
            for (int i = 0; i < dishes.Length; i++)
                if (!BaseDayDish(dishes[i].id) && Listed(i)) orders.Add(i);
            return orders.ToArray();
        }

        // Only the five starters share the original restaurant's prices. Day shifts
        // have no ingredient costs, level gates or boss requirements.
        public int DayDishPrice(int index)
        {
            var dish = dishes[index];
            return BaseDayDish(dish.id) ? dish.salePrice : dish.daySalePrice;
        }

        public int DayDishCost(int index)
        {
            if (index < 0 || index >= dishes.Length || BaseDayDish(dishes[index].id)) return 0;
            return dishes[index].dayUnlockPrice;
        }

        public bool BuyDayDish(int index)
        {
            if (index < 0 || index >= dishes.Length || menu == null || index >= menu.Length ||
                OwnsDayDish(index)) return false;
            var dish = dishes[index];
            int cost = DayDishCost(index);
            if (cost <= 0 || coins < cost) return false;
            coins -= cost;
            menu[index] = true;
            if(unlistedDishes!=null && index<unlistedDishes.Length) unlistedDishes[index]=false;
            lastDayDish = dish.id;
            return true;
        }

        [OptionalField] public int bestDailyRevenue;
        // Older saves only have a peak, so start both cumulative counters at zero.
        [OptionalField] public long totalRevenue, todayRevenue;
        [OptionalField] public int revenueDay;
        [OptionalField] public long totalStolen, todayStolen;
        [OptionalField] public string rankSaveId;

        public static int BeijingDay(long seconds) => (int)((seconds + 8 * 3600) / 86400);

        // Both counters share a Beijing date, whichever event happens first.
        void BeginRankDay(long seconds)
        {
            int day = BeijingDay(seconds);
            if (day != revenueDay)
            {
                revenueDay = day;
                todayRevenue = 0;
                todayStolen = 0;
            }
        }

        public void RecordTheft(int value, long seconds)
        {
            BeginRankDay(seconds);
            totalStolen += value;
            todayStolen += value;
        }

        public void RecordRevenue(int value, long seconds)
        {
            BeginRankDay(seconds);
            totalRevenue += value;
            todayRevenue += value;
        }

        // IDs are save bits: append new awards without renumbering existing ones.
        [OptionalField] public int awardClaims, chestClaims, bestDishCount, nobleOrders, bestService;
        [OptionalField] public bool perfectDay;
        public readonly struct Award
        {
            public readonly string title, condition;
            public readonly int icon, goal, reward;
            public Award(string name,string detail,int art,int target,int coins)
            { title=name; condition=detail; icon=art; goal=target; reward=coins; }
        }
        public static readonly Award[] Awards = {
            new Award("初次开张","完成首次营业",1,1,100),
            new Award("行业老手","累计营业10天",2,10,500),
            new Award("完美服务","单日接客且零流失",3,1,200),
            new Award("人才济济","招募8位不同员工",8,8,1000),
            new Award("贵族御厨","接待50位贵族",4,50,3000),
            new Award("厨神降临","单日出餐100道菜",6,100,3000),
            new Award("小有名气","累计营业3天",1,3,150),
            new Award("初具规模","招募3位不同员工",8,3,300),
            new Award("门庭若市","单日接待15位顾客",3,15,500),
            new Award("第一桶金","累计营业额达1万",5,10000,500),
            new Award("快手大厨","单日出餐30道菜",6,30,500),
            new Award("皇家常客","接待5位贵族",4,5,500),
            new Award("金牌餐厅","累计营业30天",7,30,1500),
            new Award("百年老店","累计营业100天",2,100,5000),
            new Award("财源滚滚","累计营业额达10万",5,100000,2000)
        };
        public int AwardProgress(int id)
        {
            long value=id switch {
                2 => perfectDay || (lastServed>0 && lastLost==0) ? 1 : 0,
                3 => roster.Count, 7 => roster.Count,
                4 => nobleOrders, 11 => nobleOrders,
                5 => bestDishCount, 10 => bestDishCount,
                8 => Math.Max(bestService,lastServed),
                9 => totalRevenue, 14 => totalRevenue,
                _ => daysClosed
            };
            return (int)Math.Min(value,Awards[id].goal);
        }
        public bool Completed(int id) => (awardClaims & (1<<id))!=0 || AwardProgress(id)>=Awards[id].goal;
        public bool CanClaim(int id) => (awardClaims & (1<<id))==0 && Completed(id);
        public int MedalCount {
            get { int n=0; for(int i=0;i<Awards.Length;i++) if(Completed(i)) n++; return n; }
        }
        public const int ChestCount=3;
        public static int ChestGoal(int tier) => tier*5;
        public static int ChestReward(int tier) => tier switch {
            1 => 10000,
            2 => 30000,
            3 => 100000,
            _ => throw new ArgumentOutOfRangeException(nameof(tier))
        };
        public int NextChest {
            get { for(int i=1;i<=ChestCount;i++) if((chestClaims & (1<<i))==0) return i; return 0; }
        }
        public bool ChestReady => NextChest>0 && MedalCount>=ChestGoal(NextChest);
        public bool HasAwards {
            get { for(int i=0;i<Awards.Length;i++) if(CanClaim(i)) return true; return ChestReady; }
        }
        public bool ClaimAward(int id,bool chest=false)
        {
            if(chest ? id!=NextChest || !ChestReady : id<0 || id>=Awards.Length || !CanClaim(id)) return false;
            int amount=chest?ChestReward(id):Awards[id].reward;
            if(coins>int.MaxValue-amount) return false;
            coins+=amount;
            if(chest) chestClaims|=1<<id;
            else awardClaims|=1<<id;
            return true;
        }

        public void RecordDay(DayService service)
        {
            perfectDay |= (lastServed>0 && lastLost==0) || (service.served>0 && service.lost==0);
            bestService=Math.Max(bestService,Math.Max(lastServed,service.served));
            bestDishCount=Math.Max(bestDishCount,service.dishesServed);
            nobleOrders+=service.noblesServed;
            daysClosed++;
            lastServed = service.served;
            lastLost = service.lost;
            lastEarned = service.earned;
            if (daysClosed >= 3) bestDailyRevenue = Math.Max(bestDailyRevenue, lastEarned);
            lastPromotionRate = service.promotionRate;
            lastPromotion = service.promotionEarned;
            lastStreak = service.streakEarned;
            lastPenalty = service.penalty;
            lastDayDish = string.Empty;
        }
        [OptionalField] public int[] kitchenLevels;
        [OptionalField] public bool autoServe;
        [OptionalField] public int vacuumRank;
        static readonly int[] VacuumPrices={10000,15000,30000,60000,120000};
        public int VacuumLevel => Math.Max(0,Math.Min(5,vacuumRank));
        public int VacuumCost => VacuumLevel==5 ? 0 : VacuumPrices[VacuumLevel];
        public bool UpgradeVacuum()
        {
            if(VacuumLevel==5 || coins<VacuumCost) return false;
            coins-=VacuumCost;
            vacuumRank=VacuumLevel+1;
            return true;
        }
        public const int AutoServeCost=10000;
        public bool BuyAutoServe()
        {
            if(autoServe || coins<AutoServeCost) return false;
            coins-=AutoServeCost;
            autoServe=true;
            return true;
        }
        public int FryBatchSize => StationLevel(0)>=5 ? 5 : StationLevel(0)>=3 ? 4 : 3;
        public static readonly string[] StationNames = { "切条台", "油炸锅", "饮料机", "打包台" };
        public static readonly int[] StationTiles = { 22, 25, 15, 26 };
        static readonly float[] BaseSeconds = { 1.8f, 6f, 1.2f, 2f };
        public int StationLevel(int slot) => kitchenLevels!=null && slot<kitchenLevels.Length ? Math.Max(0,Math.Min(5,kitchenLevels[slot])) : 0;
        static readonly int[] StationPrices = { 1200, 3600, 10800, 32400, 97200 };
        public int StationCost(int slot) => StationLevel(slot)>=5 ? 0 : StationPrices[StationLevel(slot)];
        public float StationSeconds(int slot, int extra=0) =>
            BaseSeconds[slot] * (10 - StationLevel(slot) - extra) / 10f;
        public bool UpgradeStation(int slot)
        {
            if (StationLevel(slot)>=5 || coins<StationCost(slot)) return false;
            Array.Resize(ref kitchenLevels,4);
            coins -= StationCost(slot);
            kitchenLevels[slot]++;
            return true;
        }
    }
}
