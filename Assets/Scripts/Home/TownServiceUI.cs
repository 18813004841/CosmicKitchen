using System;
using System.Linq;
using Sanctuary.World;
using UnityEngine;
using UnityEngine.UI;
using static Sanctuary.Home.HomeScene;

namespace Sanctuary.Home
{
    internal sealed partial class WarehouseUI
    {
        Action refreshService;
        void WithMaterials((int item,int quantity)[] costs,string action,Func<bool> apply,Action completed,Action cancel=null)
        {
            var missing=costs.Where(c=>Inventory.supplies[c.item]<c.quantity)
                .Select(c=>(c.item,have:Inventory.supplies[c.item],need:c.quantity-Inventory.supplies[c.item])).ToArray();
            long Price(int item,int count)=>(long)LootBag.ShopPrice(Supplies.First+item)*count;
            long total=missing.Sum(c=>Price(c.item,c.need));
            void Commit()
            {
                if(Inventory.energy<total || missing.Any(c=>Inventory.supplies[c.item]!=c.have))return;
                // Only the current action can use the top-up. A rejected action costs nothing.
                foreach(var c in missing)Inventory.supplies[c.item]+=c.need;
                if(!apply())
                {
                    foreach(var c in missing)Inventory.supplies[c.item]=c.have;
                    return;
                }
                Inventory.energy-=total;
                home.Save();
                home.RefreshResources();
                completed();
            }
            if(missing.Length==0){Commit();return;}
            bool affordable=Inventory.energy>=total;
            var lines=missing.Select((c,i)=>(i==0?"":i%2==0?"\n":"    ")+
                $"{Supplies.Names[c.item]} ×{c.need}（{Price(c.item,c.need):N0}）");
            string message=string.Concat(lines)+$"\n合计 {total:N0} 能量    持有 {Inventory.energy:N0}";
            home.Confirmation.Show("补购材料并"+action,message,Commit,cancel,
                confirmText:affordable?"确认购买":"能量不足",destructive:affordable,typeface:Supplies.Font,canConfirm:affordable);
        }

        bool OfferExchange(Transform p,(int item,int quantity)[] costs,float x,float y,float width,float height=120)
        {
            var trade=TownSite.All[TownSite.Trade-1];
            if(!trade.Restored(Inventory))return false;
            foreach(var cost in costs)
            {
                int target=Array.IndexOf(TownSite.Basic,cost.item);
                if(target<0 || Inventory.supplies[cost.item]>=cost.quantity)continue;
                MetalButton(p,"GetMaterial","换"+Supplies.Names[cost.item],x,y,width,height,
                    ()=>OpenService(trade,target:target),size:30);
                return true;
            }
            return false;
        }

        void MaterialButtons(Transform p,(int item,int quantity)[] costs,float y,UnityEngine.Events.UnityAction back,
            string key,string action,Func<bool> apply)
        {
            bool exchange=OfferExchange(p,costs,0,y,246);
            float x=exchange?268:195,width=exchange?246:350;
            MetalButton(p,"Back","返回",-x,y,width,120,back);
            MetalButton(p,key,"立即"+action,x,y,width,120,()=>WithMaterials(costs,action,apply,()=>{
                CloseTownModal();
                RefreshTown();
            }),true);
        }

        static string ServiceBenefit(TownSite site,int level)
        {
            if(site.Product>=0)return $"每 {TownSite.Interval(level)/60} 分钟产出 1 份{Supplies.Names[site.Product]}";
            if(site.id==TownSite.Workshop)
            {
                var odds=TownSite.Chances(level);
                return $"一级 {odds.one}%    二级 {odds.two}%    三级 {odds.three}%";
            }
            if(site.id==TownSite.Radio)return $"额外获得一张英雄卡的概率  {TownSite.ExtraChance(level)}%";
            return level<4?$"每 {6-level} 份材料换 1 份":$"每日首笔 {6-level} 换 1，之后 3 换 1";
        }

        bool ShowCosts(Transform panelRoot,(int item,int quantity)[] costs,float y)
        {
            bool enough=true;
            for(int i=0;i<costs.Length;i++)
            {
                var (item,qty)=costs[i];
                int have=Inventory.supplies[item];
                float x=(i-(costs.Length-1)*.5f)*247;
                Supplies.Icon(panelRoot,item,x,y,108,false);
                Label(panelRoot,Supplies.Names[item]+" "+have+"/"+qty,x,y-87,30,have>=qty?Green:ColorOf(0xFF9982));
                enough&=have>=qty;
            }
            return enough;
        }

        void ServiceButtons(RectTransform p,TownSite site)
        {
            MetalButton(p,"Back","返回", -268,-400,246,122,CloseTownModal);
            bool max=site.Level(Inventory)>=TownSite.MaxLevel;
            MetalButton(p,"Upgrade",max?"已满级":"升级",0,-400,246,122,()=>UpgradeService(site),false,!max);
        }

        void UpgradeService(TownSite site)
        {
            int level=site.Level(Inventory);
            var p=TownPanel(site.name+"升级",1120);
            Picture(p,"Building",finished,TownMap.Preview(site.id),0,268,372,216);
            Label(p,"Lv."+level+"     "+ServiceBenefit(site,level),0,98,32,Soft);
            Label(p,"Lv."+(level+1)+"     "+ServiceBenefit(site,level+1),0,30,35,Gold);
            var costs=site.UpgradeCost(level);
            bool enough=ShowCosts(p,costs,-109);
            Label(p,enough?"确认消耗以上材料升级？":"材料不足，可用能量补齐",0,-278,30,Parchment);
            MaterialButtons(p,costs,-400,()=>OpenService(site),"Confirm","升级",()=>site.Upgrade(Inventory,level));
        }

        void OpenService(TownSite site,string receipt=null,bool stone=false,int target=0)
        {
            int level=site.Level(Inventory);
            if(level==0)return;
            var p=TownPanel(site.name+"   Lv."+level,1120);
            ServiceButtons(p,site);
            if(site.Product>=0){ProductionPanel(p,site,level);return;}
            if(site.id==TownSite.Trade){TradePanel(p,site,target,receipt);return;}

            bool workshop=site.id==TownSite.Workshop;
            if(workshop)
            {
                for(int i=0;i<3;i++)
                {
                    int x=(i-1)*226;
                    var art=Node(p,"Shelter "+(i+1),x,265,178,169).gameObject.AddComponent<Image>();
                    art.sprite=home.shelters[i];
                    art.preserveAspect=true;
                    art.raycastTarget=false;
                }
                bool unlocked=TownSite.All[TownSite.Sawmill-1].Restored(Inventory);
                MetalButton(p,"Wood","木材配方",-165,30,302,92,()=>OpenService(site),!stone,true,30);
                MetalButton(p,"Stone",unlocked?"石材配方":"需修复锯木场",165,30,302,92,
                    ()=>OpenService(site,stone:true),stone,unlocked,30);
            }
            else
            {
                catalog??=BattleData.Load();
                for(int i=0;i<5;i++)
                {
                    var art=Node(p,"Hero "+i,(i-2)*143,264,126,184).gameObject.AddComponent<RawImage>();
                    int hero=LootRules.RecruitStart+i;
                    BindHero(art,hero);
                    art.raycastTarget=false;
                    var banner=Box(art.transform,"Role",0x101B25,0,-68,122,42);
                    Label(banner.transform,LootRules.Hero(catalog,hero).name,0,0,26,Cream);
                }
                Label(p,"随机获得一张一级普通英雄卡",0,30,33,Cream);
            }
            Label(p,ServiceBenefit(site,level),0,125,33,Gold);
            var costs=site.Recipe(Inventory,stone);
            bool enough=ShowCosts(p,costs,-110);
            string hint=workshop?"获得一张普通避难所卡":"五种职业等概率，额外卡独立抽取";
            if(!enough)
            {
                bool exchange=OfferExchange(p,costs,254,-279,256,94);
                Label(p,receipt??"材料不足",exchange?-140:0,-279,30,receipt==null?Parchment:Green);
            }
            else Label(p,receipt??hint,0,-279,31,receipt==null?Parchment:Green);
            string action=workshop?"加工":"招募";
            int[] result=null;
            MetalButton(p,"Produce",action,268,-400,246,122,()=>WithMaterials(costs,action,
                ()=>(result=site.Produce(Inventory,stone)).Length>0,()=>{
                RefreshTown();
                string reward=workshop?$"Lv.{result[0]} {Names[result[0]]}":
                    string.Join("、",result.Select(id=>LootRules.Hero(catalog,id).name));
                OpenService(site,"已入背包   "+reward,stone);
            }),true);
        }

        void ProductionPanel(RectTransform p,TownSite site,int level)
        {
            Picture(p,"Building",finished,TownMap.Preview(site.id),0,253,426,270);
            Label(p,ServiceBenefit(site,level),0,55,36,Gold);
            Supplies.Icon(p,site.Product,-125,-70,98,false);
            var amount=Label(p,"",48,-70,40,Green);
            var timer=Label(p,"",0,-177,32,Cream);
            Label(p,"离线也会生产，点击收取后入库",0,-260,28,Soft);
            var collect=MetalButton(p,"Collect","收取",268,-400,246,122,()=>CollectYield(site),true);
            long last=0;
            refreshService=()=>{
                long now=TownSite.UtcNow;
                if(last==now)return;
                last=now;
                int count=site.Pending(Inventory,now);
                amount.text=$"待收取  {count:N0}";
                long left=site.NextYield(Inventory,now)-now;
                timer.text=$"距下一份  {left/60:00}:{left%60:00}";
                collect.interactable=count>0;
            };
            refreshService();
        }

        void TradePanel(RectTransform p,TownSite site,int target,string receipt)
        {
            int day=TownSite.Today,price=site.TradePrice(Inventory,day);
            int[] items=TownSite.Basic,offer=new int[items.Length];
            int output=items[target];
            Label(p,(price<3?"今日首笔优惠   ":"选择想要的材料   ")+price+" 换 1",0,355,35,Gold);
            var quantity=new Text[items.Length];
            var plus=new Button[items.Length];
            var minus=new Button[items.Length];
            var status=Label(p,"",0,-280,30,Green);
            var exchange=MetalButton(p,"Exchange","兑换",268,-400,246,122,()=>{
                if(!site.Exchange(Inventory,target,offer,TownSite.Today)){OpenService(site,target:target);return;}
                home.Save();
                RefreshTown();
                OpenService(site,"已获得 "+Supplies.Names[output]+" 1 份",target:target);
            },true);

            void RefreshOffer()
            {
                int total=offer.Sum();
                for(int i=0;i<items.Length;i++)
                {
                    if(i==target)continue;
                    quantity[i].text=offer[i].ToString();
                    plus[i].interactable=total<price && Inventory.supplies[items[i]]>offer[i];
                    minus[i].interactable=offer[i]>0;
                }
                exchange.interactable=total==price;
                status.text=total==0 && receipt!=null?receipt:
                    "已选 "+total+"/"+price+"    换取 "+Supplies.Names[output]+" 1 份";
            }

            Label(p,"选择用于交换的材料，可混合提交",0,75,30,Parchment);
            int slot=0;
            for(int i=0;i<items.Length;i++)
            {
                int k=i,item=items[i];
                float x=(i-2)*153;
                var tile=Box(p,"Target "+i,k==target?0x36D5D6:0x62533E,x,228,144,168);
                Box(tile.transform,"Inset",k==target?0x113A40:0x16171A,0,0,136,160);
                Supplies.Icon(tile.transform,item,0,29,91,false);
                Label(tile.transform,Supplies.Names[item],0,-29,28,k==target?Green:Cream);
                Label(tile.transform,"x"+Inventory.supplies[item],0,-59,23,Soft);
                Click(tile,()=>{if(target!=k)OpenService(site,target:k);});
                if(i==target)continue;
                x=(slot++-1.5f)*192;
                var icon=Supplies.Icon(p,item,x,-23,83,false);
                Click(icon,()=>{if(plus[k].interactable){offer[k]++;RefreshOffer();}});
                Label(p,Supplies.Names[item],x,-89,27,White);
                quantity[i]=Label(p,"0",x,-174,32,Gold);
                minus[i]=MetalButton(p,"Minus "+i,"-",x-56,-174,72,85,()=>{offer[k]--;RefreshOffer();});
                plus[i]=MetalButton(p,"Plus "+i,"+",x+56,-174,72,85,()=>{offer[k]++;RefreshOffer();});
            }
            RefreshOffer();
            float nextCheck=Time.unscaledTime+1;
            refreshService=()=>{
                if(Time.unscaledTime<nextCheck)return;
                nextCheck=Time.unscaledTime+1;
                if(TownSite.Today!=day)OpenService(site,target:target);
            };
        }
    }
}
