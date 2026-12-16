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
        [OptionalField] public string lastDayDish;
        const int DaySlots = 3;
        [NonSerialized] Employee[] team;

        public static Diner NewDayGame() => new Diner { viewFloor = 1, coins = 0, dayPricing = true };

        public Employee[] BindDayCrew()
        {
            // Loading a lineup never grants or assigns a missing helper.
            dayPricing = true;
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

        // Duplicate draws give points through the existing recruitment system.
        // Derive a service grade without consuming points or changing the original unit.
        public int DayGrade(Employee hero)
        {
            int q = hero.spec.quality;
            return Math.Min(rules.qualityNames.Length - 1, q + hero.rank + hero.points / rules.points[q]);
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

        public int DayDishCost(int index)
        {
            if (index < 0 || index >= dishes.Length || BaseDayDish(dishes[index].id)) return 0;
            return checked(dishes[index].unlockPrice * 2);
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
            lastServed = service.served;
            lastLost = service.lost;
            lastEarned = service.earned;
            lastPenalty = service.penalty;
            lastDayDish = string.Empty;
        }
    }
}
