using System.Collections.Generic;
using Sanctuary.Home;
using UnityEngine;

namespace Sanctuary.World
{
    public sealed partial class LootBag
    {
        // Shop IDs are regular shelter levels, hero IDs or Supplies.First + item index.
        [SerializeField] List<int> discovered=new List<int>();

        public static int ShopPrice(int id)
        {
            if(id>=1 && id<=ShelterBoard.MaxLevel)return 500 << (id-1);
            if(id==StarterId || LootRules.Recruit(id))return 1000;
            if(!Supplies.IsItem(id))return 0;
            int i=id-Supplies.First;
            if(i==Supplies.Wild)return 150;
            if(System.Array.IndexOf(Supplies.Materials,i)>=0)
                return i>=Supplies.CoreStart?500:Supplies.Advanced(i)?200:50;
            if(!Supplies.Usable(i))return 0;
            if(i<3)return 20*(i+1);
            return Supplies.Exploration(i)?80:50;
        }

        void Remember(int id)
        {
            discovered ??= new List<int>();
            if(ShopPrice(id)>0 && !discovered.Contains(id))discovered.Add(id);
        }

        // An item can be consumed on the same trip. Bank its discovery on extraction.
        internal void CollectSupply(int id)
        {
            supplies[id-Supplies.First]++;
            Remember(id);
        }

        internal void RememberFinds(LootBag trip)
        {
            if(trip.discovered!=null)foreach(int id in trip.discovered)Remember(id);
        }

        public void RememberStock(int[] levels)
        {
            for(int i=0;i<supplies.Length;i++)if(supplies[i]>0)Remember(Supplies.First+i);
            foreach(var card in cards)Remember(card.id);
            foreach(int id in granted)Remember(id);
            foreach(int level in shelters)Remember(level);
            foreach(int level in levels)Remember(level);
        }

        public bool CanBuy(int id)=>ShopPrice(id)>0 && discovered!=null && discovered.Contains(id);

        public bool Purchase(int id,int quantity)
        {
            if(quantity<=0 || !CanBuy(id))return false;
            long cost=(long)ShopPrice(id)*quantity;
            if(energy<cost)return false;
            if(Supplies.IsItem(id))
            {
                int i=id-Supplies.First;
                if(supplies[i]>int.MaxValue-quantity)return false;
                supplies[i]+=quantity;
            }
            else if(id<=ShelterBoard.MaxLevel)
            {
                for(int i=0;i<quantity;i++)shelters.Add(id);
            }
            else
            {
                if(nextSerial<int.MinValue+quantity)return false;
                for(int i=0;i<quantity;i++)cards.Add(new HeroCard{key= --nextSerial,id=id,level=1});
            }
            energy-=cost;
            return true;
        }
    }
}
