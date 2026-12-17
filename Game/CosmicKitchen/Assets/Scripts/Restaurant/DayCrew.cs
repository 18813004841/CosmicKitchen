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
                    case DaySkillKind.Streak: return $"每层 +{power}金";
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
                    case DaySkillKind.Streak: return $"连单每层多赚{power}金，最多5层，流失清零";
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
        public static readonly string[] GearNames = { "智能眼镜", "星际饮料机", "食材吸附器", "万能调料机", "量子连接器", "恒星能量炉", "料理机器人", "星光门牌" };
        static readonly int[][] GearPrices = {
            new[] { 500, 1500, 4000, 10000 },
            new[] { 500, 1000, 2500, 5000, 12000 },
            new[] { 300 },
            new[] { 1500, 3000, 6000, 12000, 24000 },
            new[] { 2000, 5000, 12000, 30000 },
            new[] { 1800, 3600, 8000, 16000, 32000 },
            new[] { 8000, 14000, 24000 },
            new[] { 1200, 2800, 6800 },
        };
        static readonly string[][] GearEffects = {
            new[] { "高亮所选菜品的食材", "隐藏已经划过的食材提示", "只提示相邻的下一步", "标出双菜的共用食材" },
            new[] { "手制汽水，随餐多赚 20%", "制饮从 5 秒缩短至 3 秒", "可储存两杯，逐桌售出", "自动制饮，随餐售出", "特饮收入提升至 35%" },
            new[] { "扩大手指划过食材的有效范围" },
            new[] { "每 5 桌一格万能调料", "每 4 桌一格万能调料", "每 3 桌一格万能调料", "每 2 桌一格万能调料", "每桌一格万能调料" },
            new[] { "每桌可斜连 1 次", "每桌可斜连 2 次", "每桌可斜连 3 次", "不限次数斜向连接" },
            new[] { "狂热蓄能提高 20%", "狂热延长至 13 秒", "狂热期间收益升至 2.5 倍", "狂热期间每桌都有万能格", "狂热期间无限斜连" },
            new[] { "每 30 秒代做排队的单菜订单", "代做冷却降至 25 秒", "代做冷却降至 20 秒" },
            new[] { "大厅挂上薄荷星灯", "升级为琥珀星灯", "升级为紫晶星灯" },
        };
        [OptionalField] public int[] equipment;
        [OptionalField] public int wishId, lastHints, lastMisses, lastDiagonals, lastDrinks;
        [OptionalField] public bool equipmentInitialized;
        public void BindEquipment()
        {
            Array.Resize(ref equipment, GearNames.Length);
            if (!equipmentInitialized)
            {
                // Existing restaurants keep their unlocked drink machine, including automatic brewing.
                equipment[1] = daysClosed >= 11 ? 4 : daysClosed >= 6 ? 2 : daysClosed >= 3 ? 1 : 0;
                equipmentInitialized = true;
            }
            for (int i = 0; i < equipment.Length; i++)
                equipment[i] = Math.Min(GearPrices[i].Length, Math.Max(0, equipment[i]));
            if (GearCost(wishId - 1) == 0) wishId = 0;
        }
        public int Gear(int i) => equipment != null && i >= 0 && i < equipment.Length ? equipment[i] : 0;
        public int GearCost(int i) => i >= 0 && i < GearNames.Length && Gear(i) < GearPrices[i].Length ? GearPrices[i][Gear(i)] : 0;
        public string GearEffect(int i) => GearEffects[i][Math.Min(Gear(i), GearEffects[i].Length - 1)];
        public bool BuyGear(int i)
        {
            int cost = GearCost(i);
            if (cost <= 0 || coins < cost || equipment == null) return false;
            coins -= cost;
            equipment[i]++;
            if (wishId == i + 1) wishId = 0;
            return true;
        }
        public int GearGoal()
        {
            if (GearCost(wishId - 1) > 0) return wishId - 1;
            if (lastHints >= 2 && GearCost(0) > 0) return 0;
            if (lastMisses >= 2 && Gear(2) == 0) return 2;
            if (lastDiagonals >= 3 && GearCost(4) > 0 && coins >= 1000) return 4;
            if (lastLost >= 2 && GearCost(6) > 0 && coins >= 6000) return 6;
            if (Gear(1) == 0 && coins >= 500) return 1;
            if (Gear(1) > 0 && Gear(1) < 4 && lastServed >= 5 && lastDrinks * 2 < lastServed) return 1;
            int best = -1;
            for (int i = 0; i < GearNames.Length; i++)
                if (GearCost(i) > 0 && (best < 0 || GearCost(i) < GearCost(best))) best = i;
            return best;
        }

        const int DaySlots = 3;
        [NonSerialized] Employee[] team;

        public static Diner NewDayGame() => new Diner { viewFloor = 1, coins = 0, dayMode = true, equipmentInitialized = true, equipment = new int[GearNames.Length] };

        public Employee[] BindDayCrew()
        {
            // Loading a lineup never grants or assigns a missing helper.
            dayMode = true;
            BindEquipment();
            // Freeze the old automatic grade once. Expedition points stay with that mode.
            foreach (var hero in roster)
            {
                if (hero.dayLevel != 0 || hero.spec == null || hero.spec.monster) continue;
                int q = hero.spec.quality;
                hero.dayLevel = Math.Min(rules.qualityNames.Length, 1 + q + hero.rank + hero.points / rules.points[q]);
            }
            Array.Resize(ref dayCrew, DaySlots);
            team = new Employee[DaySlots];
            for (int i = 0; i < team.Length; i++)
            {
                string id = dayCrew[i];
                var owned = string.IsNullOrEmpty(id) ? null :
                    roster.Find(h => h.id == id && h.spec != null && !h.spec.monster);
                if (owned != null && Array.IndexOf(team, owned) < 0) team[i] = owned;
                else dayCrew[i] = string.Empty;
            }
            return team;
        }

        // Empty slots carry no power, keeping the effect array aligned with the lineup.
        public DaySkill[] DaySkills() => Array.ConvertAll(team, hero => hero == null ? default : SkillFor(hero));

        public bool EquipHelper(Employee hero, int slot)
        {
            if (team == null || slot < 0 || slot >= team.Length || hero?.spec == null || hero.spec.monster ||
                !roster.Contains(hero) || Array.Exists(team, member => member?.id == hero.id)) return false;
            team[slot] = hero;
            dayCrew[slot] = hero.id;
            return true;
        }

        public const int DayUpgradePoints = 10;

        public int DayGrade(Employee hero) => Math.Max(0, Math.Min(rules.qualityNames.Length, hero.dayLevel) - 1);

        public int DayUpgradeCost(Employee hero)
        {
            if (hero?.spec == null || hero.spec.monster || hero.dayLevel < 1 || hero.dayLevel >= rules.qualityNames.Length)
                return 0;
            return rules.dayUpgradeCoins[hero.dayLevel - 1];
        }

        public bool CanUpgradeDayHero(Employee hero)
        {
            int cost = DayUpgradeCost(hero);
            return dayMode && cost > 0 && roster.Contains(hero) && hero.dayPoints >= DayUpgradePoints && coins >= cost;
        }

        public bool UpgradeDayHero(Employee hero)
        {
            if (!CanUpgradeDayHero(hero)) return false;
            coins -= DayUpgradeCost(hero);
            hero.dayPoints -= DayUpgradePoints;
            hero.dayLevel++;
            return true;
        }

        public DaySkill SkillFor(Employee hero) => DaySkillAt(hero.id, DayGrade(hero));

        internal static DaySkill DaySkillAt(string id, int grade)
        {
            switch (id)
            {
                case "Bobo":    return new DaySkill(DaySkillKind.Soothe, 50 + grade * 10);
                case "Luma":    return new DaySkill(DaySkillKind.Assist, 40 - grade * 5);
                case "Yan":     return new DaySkill(DaySkillKind.Promote, 5 + grade * 5);
                case "AuntGu":  return new DaySkill(DaySkillKind.Welcome, 6 + grade * 2);
                case "Rongqiu": return new DaySkill(DaySkillKind.Tea, 2 + grade);
                case "Taoyu":   return new DaySkill(DaySkillKind.Attract, 20 + grade * 10);
                case "Jinjin":  return new DaySkill(DaySkillKind.Streak, 2 + grade);
                case "Motuan":  return new DaySkill(DaySkillKind.Shortcut, 30 - grade * 4);
                default: throw new ArgumentException("Missing day skill for " + id, nameof(id));
            }
        }

        // Preserve the original five recipes and their draw order, including on older saves.
        static readonly string[] dayBasics = { "salad", "burger", "pizza", "ramen", "moon_potato_soup" };
        public static bool BaseDayDish(string id) => Array.IndexOf(dayBasics, id) >= 0;

        public bool OwnsDayDish(int index) => index >= 0 && index < dishes.Length &&
            (BaseDayDish(dishes[index].id) || (menu != null && index < menu.Length && menu[index]));

        public int[] DayMenu()
        {
            var orders = new List<int>(dishes.Length);
            foreach (string id in dayBasics)
            {
                int index = Array.FindIndex(dishes, dish => dish.id == id);
                if (index >= 0) orders.Add(index);
            }
            for (int i = 0; i < dishes.Length; i++)
                if (!BaseDayDish(dishes[i].id) && OwnsDayDish(i)) orders.Add(i);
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

        // Day service uses the existing recipe ownership flags. The older
        // expedition mode's level and exploration requirements do not run here.
        public bool BuyDayDish(int index)
        {
            if (index < 0 || index >= dishes.Length || menu == null || index >= menu.Length ||
                OwnsDayDish(index)) return false;
            var dish = dishes[index];
            int cost = DayDishCost(index);
            if (cost <= 0 || coins < cost) return false;
            coins -= cost;
            menu[index] = true;
            lastDayDish = dish.id;
            return true;
        }

        public void RecordDay(DayService service)
        {
            daysClosed++;
            lastHints = service.hintCount;
            lastMisses = service.misses;
            lastDiagonals = service.diagonalAttempts;
            lastDrinks = service.drinks;
            lastServed = service.served;
            lastLost = service.lost;
            lastEarned = service.earned;
            lastPromotionRate = service.promotionRate;
            lastPromotion = service.promotionEarned;
            lastStreak = service.streakEarned;
            lastPenalty = service.penalty;
            lastDayDish = string.Empty;
        }
    }
}
