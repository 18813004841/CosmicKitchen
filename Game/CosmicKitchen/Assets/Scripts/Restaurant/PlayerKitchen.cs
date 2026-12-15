using System;
using System.Collections.Generic;
#if !ORBIT_DESKTOP
using UnityEngine;
#endif

namespace CosmicKitchen
{
    public sealed partial class RestaurantMainScene
    {
        const int CookingPage=5;
        readonly List<Customer> tickets=new List<Customer>();
        int ticketPage;
        bool holdingCook;
        string kitchenMessage;
        float messageTime;
        float CookTop=>(height-830)/2;
        float HoldTop=>CookTop+687;

        void ResumeKitchen()
        {
            holdingCook=false;
            var g=game.PlayerOrder();
            if(g==null)return;
            focus=1;
            page=CookingPage;
        }
        void Accept(Customer g)
        {
            if(page!=0 || focus!=1 || !game.TakeOrder(g))return;
            ResumeKitchen();
            Save();
        }
        void ClosePage()
        {
            if(page==AlbumPage){AlbumBack();return;}
            if(page==TourPage){TourBack();return;}
            if(page==1 && run!=null){LeaveStars();return;}
            if(page==1 && zoomHero!=null){CloseCardZoom();return;}
            if(page==1 && chosen!=null){chosen=null;return;}
            if(page==1&&selecting&&routeChoice!=0){routeChoice=0;return;}
            if(page==1&&recruiting){draws=null;recruiting=false;return;}
            if(page==3 && game.PlayerOrder()!=null){ResumeKitchen();return;}
            if(page==CookingPage)
            {
                holdingCook=false;
                game.ReturnOrder();
                Save();
            }
            page=0;
        }
#if ORBIT_DESKTOP
        void CookPointer(float x,float y,bool started)
        {
            bool inside=page==CookingPage && x>=63 && x<=657 && y>=HoldTop && y<=HoldTop+92;
            holdingCook=inside && (started||holdingCook) && game.CanCook(game.PlayerOrder());
        }
#else
        CookHold holdTarget;
        void UpdateHoldTarget(bool ready)
        {
            if(!holdTarget)
            {
                var go=new GameObject("HoldToCook",typeof(RectTransform),typeof(UnityEngine.UI.Image),typeof(CookHold));
                go.layer=ui.gameObject.layer;
                var rt=(RectTransform)go.transform;
                rt.SetParent(ui.transform,false);
                rt.anchorMin=rt.anchorMax=rt.pivot=new Vector2(0,1);
                rt.sizeDelta=new Vector2(594,92);
                go.GetComponent<UnityEngine.UI.Image>().color=Color.clear;
                holdTarget=go.GetComponent<CookHold>();
                holdTarget.changed=value=>holdingCook=value&&page==CookingPage&&game.CanCook(game.PlayerOrder());
            }
            if(holdTarget.gameObject.activeSelf!=ready)holdTarget.gameObject.SetActive(ready);
            ((RectTransform)holdTarget.transform).anchoredPosition=new Vector2(63,-HoldTop);
            holdTarget.transform.SetAsLastSibling();
        }
#endif
        void StepKitchen()
        {
            game.Payroll(Now);
            var active=page==CookingPage?game.PlayerOrder():null;
            int oldLevel=game.level, oldCount=game.completed, oldUpstairs=game.upstairsSales;
            game.deferTrial=run!=null;
            if(active!=null && holdingCook && !active.prepared)Sound(1);
            game.Step(.05f,active!=null&&holdingCook,page==0&&focus==1);
            if(page==TourPage&&game.tour!=null&&game.tour.started&&!tourPaused)
                game.tour.counterSales+=game.frameSales;
            CheckFeedback(oldLevel,oldCount,oldUpstairs);
            if(page==0 && messageTime>0 && receiptTime<=0 && celebrationTime<=0)messageTime-=.05f;
            if(page!=CookingPage || game.playerOrderId!=0)return;
            page=0;
            holdingCook=false;
            if(active!=null)
            {
                kitchenMessage=active.unhappy?"顾客已离开":game.dishes[active.dish].label+
                    (active.level==1?" 已上桌":" 已出餐，等待配送");
                messageTime=2;
            }
            Save();
        }

        static int Urgency(Customer a,Customer b)=>a.patience.CompareTo(b.patience);
        void OrderList()
        {
            tickets.Clear();
            foreach(var g in game.guests)if(g.phase==Phase.Queue)tickets.Add(g);
            tickets.Sort(Urgency);
            foreach(var g in game.guests)if(g.phase==Phase.Cooking)tickets.Add(g);
            const float x=434,w=274,row=88;
            float y=150+Mathf.Clamp((height-1150)*.10f,0,26);
            float room=CounterY-ActorBasis*1.18f*.63f-96-y;
            int capacity=Math.Max(1,Math.Min(5,(int)((room-65)/row)));
            int pages=Math.Max(1,(tickets.Count+capacity-1)/capacity);
            ticketPage=Math.Min(ticketPage,pages-1);
            int first=ticketPage*capacity;
            int rows=Math.Min(capacity,tickets.Count-first);
            float h=62+Math.Max(1,rows)*row;
            Box(x,y+5,w,h,Tint(.01f,.07f,.16f,.28f),23);
            Box(x,y,w,h,Navy,23);
            Icon(Symbol.Dish,x+29,y+27,43);
            Text(x+52,y+3,90,47,"点单 "+tickets.Count,21,Cream,true);
            if(pages>1)
            {
                Button(x+132,y+6,38,39,"‹",Gold,()=>ticketPage=(ticketPage+pages-1)%pages,28);
                Text(x+170,y+4,43,44,$"{ticketPage+1}/{pages}",pages>9?14:17,Cream);
                Button(x+213,y+6,38,39,"›",Gold,()=>ticketPage=(ticketPage+1)%pages,28);
            }
            if(rows==0)
            {
                Box(x+9,y+54,w-18,84,CardFace,17);
                Text(x,y+54,w,84,"等待新订单",22,Slate);
            }
            for(int i=0;i<rows;i++)
            {
                var g=tickets[first+i];
                var d=game.dishes[g.dish];
                bool free=g.phase==Phase.Queue && g.chef<0 && g.id!=game.playerOrderId;
                float top=y+54+i*row;
                Box(x+8,top,w-16,81,free?CardFace:Paper,16);
                Image(d.icon,x+46,top+9,68,61);
                Text(x+81,top+5,139,32,d.label,d.label.Length>6?16:20,Ink,true);
                Text(x+81,top+38,71,33,$"{g.level}F·{g.seat+1}桌",17,Slate,true);
                if(free)
                {
                    Box(x+150,top+38,74,34,Gold,13);
                    Text(x+150,top+38,74,34,g.trial?"试做":g.prepared||game.Supplied(d)?"接单":"缺料",19,Ink);
                    if(page==0)HitBox(x+8,top,w-16,81,()=>Accept(g));
                }
                else
                {
                    Text(x+146,top+38,83,33,g.chef>=0?$"厨师 {g.chef+1}":"本人",17,Slate);
                    float ratio=g.chef<0 && !g.prepared?0:1-g.time/(d.cookSeconds*Diner.CookScale);
                    Box(x+83,top+71,132,5,Line,2);
                    Box(x+83,top+71,132*Mathf.Clamp(ratio,0,1),5,Sea,2);
                }
            }
            GoalRibbon();
        }

        void CookingPanel()
        {
            var g=game.PlayerOrder();
            if(g==null)return;
            var dish=game.dishes[g.dish];
            var items=dish.ingredients;
            float y=CookTop,total=dish.cookSeconds*Diner.CookScale;
            float remaining=g.prepared?g.time:total;
            float progress=Mathf.Clamp(1-remaining/total,0,1);
            int chosen=0;
            Box(0,0,720,height,Tint(.04f,.06f,.18f,.68f));
            Box(20,y-8,680,850,Ink,43);
            Box(26,y-2,668,837,Gold,39);
            Box(32,y+4,656,824,Paper,33);
            Box(32,y+4,656,107,Navy,32);
            Box(32,y+60,656,51,Navy);
            Region("CabinRim",32,y+51,656,61,0,0,1,1);
            Icon(Symbol.Hat,92,y+57,80);
            Text(147,y+16,300,75,g.trial?"首胜试做":"亲自下厨",36,Cream,true);
            Text(376,y+19,210,71,$"{g.level}F  ·  {g.seat+1} 号桌",25,Gold);
            Button(601,y+22,64,61,"×",Pink,ClosePage,38);
            Card(57,y+130,606,147);
            Image(dish.icon,143,y+140,148,125);
            Text(230,y+143,406,52,dish.label,32,Ink,true);
            Text(230,y+203,190,46,$"售价 {dish.salePrice} 金币",22,Slate,true);
            Text(417,y+203,231,46,$"耐心 {Mathf.CeilToInt(g.patience)} 秒",22,g.patience<12?Berry:Sea);
            for(int i=0;i<items.Length;i++)
            {
                var p=items[i];
                var food=game.foods[p.index];
                bool selected=(game.selectedIngredients&(1<<i))!=0;
                if(selected)chosen++;
                int columns=items.Length==4?2:3;
                int count=Math.Min(columns,items.Length-i/columns*columns);
                float x=360-count*99+(i%columns)*198;
                float top=y+342+(items.Length<=3?61:122*(i/columns));
                Box(x+4,top,190,112,selected?Sea:Line,18);
                Box(x+8,top+4,182,104,selected?Hex(0xd7f8e8):CardFace,14);
                Image(food.icon,x+99,top+5,88,63);
                Text(x+7,top+67,184,37,food.label+" ×"+p.quantity,food.label.Length>6?16:20,!g.prepared&&game.stock[p.index]<p.quantity?Berry:selected?Sea:Ink);
                Box(x+152,top+10,31,31,selected?Sea:Line,16);
                if(selected)
                {
                    // Draw a tick without relying on the font's symbol coverage.
                    for(int j=0;j<=8;j++)
                        Box(x+157+2*j,top+28-2*Math.Abs(j-3),5,5,Cream,2.5f);
                }
                else Box(x+155,top+13,25,25,CardFace,13);
                int index=i;
                if(!g.prepared)HitBox(x+4,top,190,112,()=>game.SelectIngredient(index));
            }
            Text(64,y+287,320,48,$"选择食材   {chosen}/{items.Length}",25,Ink,true);
            Text(358,y+287,288,48,g.prepared?"食材已投入":game.OnlineSupply?(game.MissingCost(dish)>0?"按单补料 "+game.MissingCost(dish)+" 金币":"库存充足"):"缺料请前往商店",19,Slate);
            Text(60,y+588,350,45,$"Lv.{game.level}  制作速度 ×{game.PlayerSpeed:0.##}",23,Sea,true);
            Text(438,y+588,212,45,$"剩余 {remaining/game.PlayerSpeed:0.0} 秒",23,Ink);
            Box(63,y+638,594,24,Ink,12);
            Box(67,y+642,586,16,Hex(0xdde6e9),8);
            Box(67,y+642,586*progress,16,Hex(0x12bd95),8);
            bool ready=game.CanCook(g);
            bool missing=!g.prepared&&!game.Supplied(dish);
            string title=missing?"缺料 · 前往商店":chosen<items.Length?"请选齐食材":!ready?"金币不足，无法补货":
                holdingCook?$"制作中   {Math.Min(99,(int)(100*progress))}%":g.prepared?"继续长按制作":"长按制作";
            Button(63,HoldTop,594,92,title,holdingCook?Mint:Gold,missing?(Action)(()=>OpenList(3)):ready?(Action)(()=>{}):null,32,Symbol.Dish);
#if !ORBIT_DESKTOP
            UpdateHoldTarget(ready);
#endif
            Text(40,y+785,640,36,ServiceRules.Tip(dish,g.manualWork)>0?"小费已达标  ·  结账时发放":game.chefs==0?"松手暂停  ·  亲自制作过半可获小费":"做满一半得小费  ·  关闭交由厨师接手",19,Slate);
        }
    }
}
