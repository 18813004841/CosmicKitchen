using System;
using System.Collections.Generic;
using System.Linq;
using Sanctuary.World;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static Sanctuary.Home.HomeScene;

namespace Sanctuary.Home
{
    internal sealed partial class WarehouseUI
    {
        static readonly string[] ShopTabs={"道具","英雄卡","避难所卡"};

        void OpenShop()
        {
            if(home.Board.Moving || home.Confirmation.IsOpen || bag)return;
            catalog ??= BattleData.Load();
            Inventory.RememberStock(home.Board.Levels);
            home.sceneCamera.GetComponent<Physics2DRaycaster>().enabled=false;
            DrawShop(Supplies.Equipment.Any(i=>Inventory.CanBuy(Supplies.First+i))?0:1);
        }

        List<int> Goods(int section)
        {
            var goods=new List<int>();
            void Add(int id){if(Inventory.CanBuy(id))goods.Add(id);}
            if(section==0)
                foreach(int i in Supplies.Equipment)Add(Supplies.First+i);
            else if(section==1)
            {
                Add(LootBag.StarterId);
                for(int id=LootRules.RecruitStart;LootRules.Recruit(id);id++)Add(id);
            }
            else for(int level=1;level<=ShelterBoard.MaxLevel;level++)Add(level);
            return goods;
        }

        void DrawShop(int section,float offset=0,string receipt=null)
        {
            ClearBag();
            bag=WorkshopPanel("Shop","商店",CloseBag,out _);
            for(int i=0;i<ShopTabs.Length;i++)
            {
                int next=i;
                MetalButton(bag,"Tab "+i,ShopTabs[i],(i-1)*304,609,298,120,()=>DrawShop(next),i==section,size:38);
            }
            var goods=Goods(section);
            string hint=section==0?"获得过的道具可在这里补充":section==1?"仅出售获得过的无属性英雄 · Lv.1":"仅出售获得过的普通避难所";
            Label(bag,receipt??hint,0,505,30,receipt==null?Parchment:Green,Supplies.Font);
            if(goods.Count==0)
            {
                Label(bag,"暂无可购买的"+ShopTabs[section],0,20,42,Cream,Supplies.Font);
                Label(bag,"探索外界，带回战利品后解锁",0,-54,30,Parchment,Supplies.Font);
                return;
            }
            BuildBagScroll(goods.Count,offset);
            for(int i=0;i<goods.Count;i++)
            {
                int id=goods[i];
                var slot=Box(bagContent,"Goods "+id,0x191512,(i%Columns-1)*302-8,-RowHeight*(i/Columns+.5f),276,393);
                slot.rectTransform.anchorMin=slot.rectTransform.anchorMax=new Vector2(.5f,1);
                string name;
                if(section==0)
                {
                    int item=id-Supplies.First;
                    name=Supplies.Names[item];
                    Supplies.Icon(slot.transform,item,0,38,176,false);
                    Label(slot.transform,name,0,151,32,Cream,Supplies.Font);
                    Label(slot.transform,"拥有 "+Inventory.supplies[item],0,-78,27,Parchment,Supplies.Font);
                }
                else if(section==1)
                {
                    name=LootRules.Recruit(id)?LootRules.Hero(catalog,id).name:catalog.Get(id).name;
                    var art=Node(slot.transform,"Card",0,62,174,254).gameObject.AddComponent<RawImage>();
                    BindHero(art,id);
                    art.raycastTarget=false;
                    if(LootRules.Recruit(id))
                    {
                        var banner=Box(art.transform,"Role",0x161514,0,-94,158,48);
                        Label(banner.transform,name,0,0,28,Cream,Supplies.Font);
                    }
                    Label(slot.transform,"拥有 "+Inventory.cards.Count(c=>c.id==id),0,-89,26,Parchment,Supplies.Font);
                }
                else
                {
                    name=Names[id]+" Lv."+id;
                    Label(slot.transform,Names[id],0,151,32,Cream,Supplies.Font);
                    var house=Box(slot.transform,"Shelter",0xFFFFFF,0,38,188,178);
                    house.sprite=home.shelters[id-1];
                    house.preserveAspect=true;
                    Label(slot.transform,"Lv."+id+"  ·  背包 "+Inventory.shelters.Count(level=>level==id),
                        0,-78,26,Parchment,Supplies.Font);
                }
                int price=LootBag.ShopPrice(id);
                void Choose()=>ShopOrder(section,id,name);
                MetalButton(slot.transform,"Price",price.ToString("N0")+" 能量",0,-149,250,94,Choose,
                    Inventory.energy>=price,size:28);
                Click(slot,Choose);
            }
        }

        void ShopOrder(int section,int id,string name)
        {
            if(!Inventory.CanBuy(id) || bag.Find("Order"))return;
            var shade=Box(bag,"Order",0,0,0,6000,6000);
            shade.sprite=null;
            shade.color=new Color(.035f,.023f,.015f,.69f);
            shade.raycastTarget=true;
            var root=WorkbenchArt.Plate(shade.transform,"Panel",WorkbenchArt.Panel,0,0,920,748).transform;
            int quantity=1;
            int price=LootBag.ShopPrice(id);
            WorkbenchArt.Engrave(Label(root,"确认购买",0,252,48,Cream,Supplies.Font));
            Label(root,name,0,166,40,White,Supplies.Font);
            string detail=section==0?Supplies.Effects[id-Supplies.First]:section==1?"获得 1 级英雄卡，独立升级":"放入背包，可在仓库中使用";
            Label(root,detail,0,107,29,Parchment,Supplies.Font);
            var number=Label(root,"",0,13,42,Cream,Supplies.Font);
            var total=Label(root,"",0,-91,33,Gold,Supplies.Font);
            Button minus=null,plus=null,confirm=null;
            minus=MetalButton(root,"Minus","－",-174,13,130,98,()=>Change(-1),size:43);
            plus=MetalButton(root,"Plus","＋",174,13,130,98,()=>Change(1),size:43);
            confirm=MetalButton(root,"Buy","购买",184,-218,348,132,Buy,true,size:39);
            MetalButton(root,"Cancel","取消",-184,-218,348,132,Cancel,size:39);
            void Cancel()
            {
                shade.gameObject.SetActive(false);
                if(Application.isPlaying)UnityEngine.Object.Destroy(shade.gameObject);
                else UnityEngine.Object.DestroyImmediate(shade.gameObject);
            }
            void Change(int delta)
            {
                long limit=Inventory.energy/price;
                if(delta>0 && quantity<limit && quantity<int.MaxValue)quantity++;
                if(delta<0 && quantity>1)quantity--;
                number.text=quantity.ToString();
                minus.interactable=quantity>1;
                plus.interactable=quantity<limit && quantity<int.MaxValue;
                confirm.interactable=quantity<=limit;
                total.color=confirm.interactable?Gold:ColorOf(0xFF977F);
                total.text=(confirm.interactable?"合计 ":"能量不足，需 ")+((long)price*quantity).ToString("N0")+" 能量";
            }
            void Buy()
            {
                if(!shade || !shade.gameObject.activeInHierarchy)return;
                if(!Inventory.Purchase(id,quantity)){Change(0);return;}
                home.Save();
                home.RefreshResources();
                DrawShop(section,bagContent.anchoredPosition.y,"已放入背包  ·  "+name+" × "+quantity);
            }
            Change(0);
        }
    }
}
