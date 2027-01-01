using System;
using System.Linq;
using Sanctuary.World;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Sanctuary.Home.Editor
{
    public static class ShopTests
    {
        static void Check(bool ok,string message){if(!ok)throw new Exception(message);}

        public static void Run()
        {
            var inventory=new LootBag{energy=500};
            int potion=Supplies.First;
            inventory.supplies[0]=1;
            inventory.supplies[Supplies.CoreStart]=1;
            inventory.cards.Add(new HeroCard{id=1101,key=-1,level=3});
            inventory.nextSerial=-1;
            inventory.cards.Add(new HeroCard{id=1002,key=1002,level=1});
            inventory.shelters.Add(3);
            inventory.RememberStock(new[]{1,0,4});
            inventory.supplies[0]=0;
            inventory.LoseHero(-1);
            inventory.shelters.Clear();
            var restored=JsonUtility.FromJson<LootBag>(JsonUtility.ToJson(inventory));
            Check(restored.CanBuy(1) && restored.CanBuy(3) && restored.CanBuy(4) &&
                !restored.CanBuy(2),"Exact shelter levels, including placed and spent");
            foreach(int id in new[]{potion+1,1102,1002,potion+Supplies.CoreStart,2,16,0})
                Check(!restored.Purchase(id,1),"Unknown or elemental goods: "+id);
            Check(!restored.Purchase(potion,0) && !restored.Purchase(potion,-1) &&
                !restored.Purchase(3,3) && restored.energy==500,"Invalid order never debits");
            Check(restored.Purchase(1101,2) && restored.cards.Count(c=>c.id==1101 && c.level==1)==2 &&
                restored.cards.Select(c=>c.key).Distinct().Count()==3,"Independent level-one copies");
            Check(restored.Purchase(potion,2) && restored.supplies[0]==2 && restored.energy==260,
                "Rebuy after using the last supply");
            Check(restored.Purchase(3,1) && restored.shelters.Single()==3 && restored.energy==60,"Store in bag");

            EditorSceneManager.OpenScene(HomeBuilder.Scene);
            var home=UnityEngine.Object.FindObjectOfType<HomeScene>();
            home.demo=true;
            home.Initialize();
            var bag=home.Loot;
            bag.energy=500;
            bag.supplies[0]=1;
            bag.cards.Add(new HeroCard{id=1002,key=1002,level=1});
            bag.shelters.Add(3);
            void Click(string path)=>home.hud.transform.Find(path).GetComponent<Button>().onClick.Invoke();
            Click("商店");
            const string list="Shop/Cards/Content/Goods ";
            const string order="Shop/Order/Panel/";
            Click(list+potion+"/Price");
            Click(order+"Plus");
            Click(order+"Cancel");
            Check(bag.energy==500 && bag.supplies[0]==1,"Cancel is free");
            Click(list+potion);
            Click(order+"Plus");
            Click(order+"Buy");
            Check(bag.energy==460 && bag.supplies[0]==3,"Buy supplies from list");
            Click("Shop/Tab 1");
            Check(!home.hud.transform.Find(list+"1002"),"No elemental heroes");
            Click(list+"1001");
            Click(order+"Buy");
            Check(bag.cards.Count(c=>c.id==1001)==2,"Buy starter");
            Click("Shop/Tab 2");
            Click(list+"3");
            Click(order+"Buy");
            Check(bag.shelters.Count==2 && bag.energy==160,"Buy shelter");
            Click(list+"3");
            Check(!home.hud.transform.Find(order+"Buy").GetComponent<Button>().interactable,"Insufficient funds");
            Click(order+"Cancel");
            Click("Shop/Back");
            Check(home.sceneCamera.GetComponent<UnityEngine.EventSystems.Physics2DRaycaster>().enabled,"Restore input");
            Debug.Log("SHOP TESTS PASSED");
        }
    }
}
