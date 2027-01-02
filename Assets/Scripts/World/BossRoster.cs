using System;

namespace Sanctuary.World
{
    public static class BossRoster
    {
        // Same order as Supplies.Elements, followed by the neutral king.
        static readonly (string model,string name,float range,float contact)[] types={
            ("SolarMoth","蚀日天蛾",4.68f,0),
            ("HollowMaw","噬渊魔",1.86f,.32f),
            ("GildedFang","裂金剑齿兽",2.32f,0),
            ("SporeTitan","朽冠古王",3.08f,.56f),
            ("Tidebreaker","覆海巨魁",4.49f,.53f),
            ("InfernoBoar","熔狱獠王",2.63f,.47f),
            ("SandQueen","噬沙虫后",1.96f,.46f),
            ("JiangshiThrust","僵尸王",2.72f,.45f)
        };
        const int First=4001;
        public static bool IsBoss(UnitData unit)=>unit.id>=First && unit.id<First+types.Length;
        public static System.Collections.Generic.IEnumerable<string> Models
        {
            get { foreach(var type in types)yield return type.model; }
        }
        internal static UnitData Roll(BattleData data,int level,Random rng)
            =>level>3 && rng.Next(3)==0?Create(data,rng.Next(types.Length)):null;

        internal static UnitData Create(BattleData data,int index)
        {
            var type=types[index];
            var unit=data.Get(3001).Copy();
            unit.id=First+index;
            unit.kind="Monster";
            unit.name=type.name;
            unit.model=type.model;
            unit.element=index<Supplies.Elements.Length?Supplies.Elements[index].ToString():"无";
            // Fighter doubles the rounded attack to preserve an exact 2:1 ratio.
            unit.hp*=10;
            unit.hpGain*=10;
            unit.range=type.range;
            unit.duration=type.model switch {
                "SolarMoth"=>SolarBeam.Duration,
                "GildedFang"=>GildedSlash.Duration,
                "Tidebreaker"=>2.4f,
                _=>1.6f
            };
            unit.cd=Math.Max(unit.cd,unit.duration);
            return unit;
        }

        // The beam and pounce have their own timing components.
        internal static float Contact(UnitData unit)=>types[unit.id-First].contact*unit.duration;
    }
}
