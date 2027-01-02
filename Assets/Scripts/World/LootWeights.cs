using UnityEngine;

namespace Sanctuary.World
{
    [System.Serializable]
    public sealed class LootWeights
    {
        public const int Shelter=-1,Recruit=-2,Empty=0;
        public enum Pool { Chest, Arena, Supply, Bonus, Boss }

        [System.Serializable]
        public struct Entry
        {
            public int id,weight,bonusWeight;
            public string name;

            public int Weight(Pool pool,int level)
            {
                if(id==Empty)return pool==Pool.Chest?weight:0;
                if(id==Shelter || id==Recruit)return pool==Pool.Chest || pool==Pool.Arena?weight:0;
                int item=id-Supplies.First;
                if(!Supplies.IsItem(id) || Supplies.IsCore(item) || level<4 && Supplies.Advanced(item))return 0;
                if(pool==Pool.Boss && !Supplies.Usable(item))return 0;
                return pool==Pool.Bonus?bonusWeight:weight;
            }
        }

        public Entry[] entries;
        static LootWeights current;
        public static LootWeights Current=>current??=JsonUtility.FromJson<LootWeights>(
            Resources.Load<TextAsset>("LootWeights").text);

        public int Draw(Pool pool,int level,System.Random rng)
        {
            long total=0;
            foreach(var entry in entries)total+=Mathf.Max(0,entry.Weight(pool,level));
            if(total==0)return Empty;
            double roll=rng.NextDouble()*total;
            foreach(var entry in entries)
            {
                int weight=entry.Weight(pool,level);
                if(weight<=0)continue;
                if(roll<weight)return entry.id;
                roll-=weight;
            }
            return Empty;
        }
    }
}
