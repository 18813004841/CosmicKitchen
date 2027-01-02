using System;
using System.Collections.Generic;
using System.Linq;
using Sanctuary.World;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static Sanctuary.Home.HomeScene;

namespace Sanctuary.Home
{
    internal sealed partial class WarehouseUI
    {
        const int Columns=3,RowHeight=402,ViewHeight=1320;
        static readonly string[] Tabs={"英雄","避难所","道具","材料"};
        RectTransform bag,bagContent;
        int tab;
        float sourceOffset;
        bool ascending,compact;
        int selectedWild;
        Action repaintMaterials;
        static readonly Color Cream=ColorOf(0xFFE6B0);
        static readonly Color Parchment=ColorOf(0xE8CE9D);
        HeroCard target;
        Text materialCount;
        Button upgrade;
        readonly HashSet<HeroCard> selected=new HashSet<HeroCard>();
        BattleData catalog;
        LootBag Inventory=>home.Loot;

        void OpenBag(int section)
        {
            if(home.Board.Moving || home.Confirmation.IsOpen)return;
            catalog ??= BattleData.Load();
            Inventory.Prepare(catalog,home.extraHeroIds);
            home.sceneCamera.GetComponent<Physics2DRaycaster>().enabled=false;
            SwitchTab(section);
        }

        void SwitchTab(int section)
        {
            tab=section;
            target=null;
            selected.Clear();
            DrawBag(0);
        }

        void ClearBag()
        {
            repaintMaterials=null;
            if(!bag)return;
            bag.gameObject.SetActive(false);
            if(Application.isPlaying)UnityEngine.Object.Destroy(bag.gameObject);
            else UnityEngine.Object.DestroyImmediate(bag.gameObject);
            bag=null;
        }

        void CloseBag()
        {
            ClearBag();
            selected.Clear();
            target=null;
            home.sceneCamera.GetComponent<Physics2DRaycaster>().enabled=!town || !town.gameObject.activeSelf;
            home.Refresh();
        }

        Button MetalButton(Transform parent,string name,string text,float x,float y,float width,float height,
            UnityAction action,bool accent=false,bool enabled=true,int size=34)
        {
            var plate=WorkbenchArt.Plate(parent,name,accent?WorkbenchArt.Red:WorkbenchArt.Steel,x,y,width,height);
            var button=Click(plate,action);
            button.interactable=enabled;
            var caption=Label(plate.transform,text,0,2,size,accent?Cream:enabled?White:ColorOf(0xB8B2A9),Supplies.Font);
            WorkbenchArt.Engrave(caption);
            return button;
        }

        RectTransform WorkshopPanel(string name,string heading,UnityAction back,out Text balance)
        {
            var bg=Box(home.hud.transform,name,0x171310,0,0,6000,6000);
            bg.sprite=null;
            bg.raycastTarget=true;
            var root=bg.rectTransform;
            var frame=Node(root,"Workshop",0,0,1080,1920).gameObject.AddComponent<BackpackFrame>();
            frame.texture=Resources.Load<Texture2D>("Home/WorkshopLintel");
            frame.raycastTarget=false;
            // Leather inset and two narrow brass rules, kept clear of the card hit areas.
            Box(root,"Edge",0x75471E,0,-144,1006,1522);
            Box(root,"Backing",0x140C08,0,-144,998,1514);
            Box(root,"Brass",0xB88953,0,-144,980,1486);
            WorkbenchArt.Plate(root,"Leather",WorkbenchArt.Leather,0,-144,974,1480);
            foreach(int side in new[]{-1,1})
            {
                Box(root,"Trim",0x70604D,side*478,-144,2,1460);
                Box(root,"Trim",0x70604D,0,-144+side*730,956,2);
            }
            Box(root,"Rule",0x786349,0,470,884,2);
            var header=Node(root,"Header",0,0,1080,1920);
            var title=Label(header,heading,-306,878,66,ColorOf(0xFFF5D6));
            title.rectTransform.sizeDelta=new Vector2(368,104);
            title.alignment=TextAnchor.MiddleLeft;
            WorkbenchArt.Engrave(title);
            Box(header,"Energy rim",0x97724A,132,876,276,80);
            Box(header,"Energy",0x171511,132,876,272,76);
            var icon=Node(header,"Energy icon",38,876,64,64).gameObject.AddComponent<RawImage>();
            icon.texture=Resources.Load<Texture2D>("Home/Energy");
            icon.raycastTarget=false;
            balance=Label(header,Inventory.energy.ToString("N0"),164,876,41,ColorOf(0xA8FFE3));
            balance.rectTransform.sizeDelta=new Vector2(172,65);
            balance.alignment=TextAnchor.MiddleRight;
            balance.resizeTextForBestFit=true;
            balance.resizeTextMinSize=17;
            balance.resizeTextMaxSize=41;
            frame.Bind(header,MetalButton(root,"Back","返回",398,875,224,110,back));
            return root;
        }

        void BuildBagFrame()
        {
            bag=WorkshopPanel("Inventory",target==null?"背包":"英雄升级",()=>{
                if(target==null){CloseBag();return;}
                target=null;
                selected.Clear();
                DrawBag(sourceOffset);
            },out _);
        }

        List<HeroCard> OrderedCards()
        {
            // Stable ties keep copies in acquisition order without rearranging saved cards.
            IEnumerable<HeroCard> cards=Inventory.cards;
            if(compact)cards=cards.GroupBy(c=>c.id).Select(g=>g.OrderByDescending(c=>c.level).First());
            return (ascending?cards.OrderBy(c=>c.level):cards.OrderByDescending(c=>c.level)).ToList();
        }

        void BagHeading(int count)
        {
            if(tab==0)
            {
                var caption=Label(bag,"英雄卡  ·  "+count+" 张",-225,505,33,Parchment,Supplies.Font);
                caption.alignment=TextAnchor.MiddleLeft;
                caption.rectTransform.sizeDelta=new Vector2(442,55);
                MetalButton(bag,"All","全部",-58,505,149,68,()=>{compact=false;DrawBag(0);},!compact,size:29);
                MetalButton(bag,"Compact","精简",96,505,149,68,()=>{compact=true;DrawBag(0);},compact,size:29);
                var sort=Box(bag,"Sort",0,332,505,232,68);
                sort.color=Color.clear;
                Label(sort.transform,ascending?"等级优先 ↑":"等级优先 ↓",0,0,30,ColorOf(0xDED6C9),Supplies.Font);
                Click(sort,()=>{ascending=!ascending;DrawBag(0);});
                return;
            }
            string hint=tab==1?"未放置 "+count+" 张  ·  "+(Array.IndexOf(home.Board.Levels,0)<0?"棋盘已满":"应用后放入棋盘首个空位"):
                tab==2?"已拥有 "+count+" 种道具  ·  点击查看详情":"建筑图纸等高级材料从 4 级战场开始掉落";
            Label(bag,hint,0,505,30,Parchment,Supplies.Font);
        }

        int SelectedCount=>selected.Count+selectedWild;
        void UpdateCost()
        {
            materialCount.text="已选 "+SelectedCount+" / "+LootBag.Required+"\n万能卡 "+selectedWild+" 张";
            upgrade.interactable=SelectedCount==LootBag.Required && Inventory.energy>=LootBag.Cost(target.level);
            repaintMaterials?.Invoke();
        }

        void DrawBag(float offset)
        {
            ClearBag();
            BuildBagFrame();
            var list=Inventory.cards;
            int wild=0;
            if(target==null)
            {
                if(tab==0)list=OrderedCards();
                for(int i=0;i<Tabs.Length;i++)
                {
                    int section=i;
                    MetalButton(bag,"Tab "+i,Tabs[i],(i-1.5f)*242,609,238,118,()=>SwitchTab(section),i==tab,size:38);
                }
            }
            else
            {
                selectedWild=0;
                wild=Inventory.supplies[Supplies.Wild];
                list=list.FindAll(c=>LootBag.CanUseMaterial(target,c));
                string title=target.Unit(catalog).name+"  #"+Math.Abs(target.key)+"    Lv."+target.level+"  >  Lv."+(target.level+1);
                WorkbenchArt.Engrave(Label(bag,title,0,689,42,Cream));
                materialCount=Label(bag,"",-340,538,29,Parchment,Supplies.Font);
                materialCount.rectTransform.sizeDelta=new Vector2(212,108);
                MetalButton(bag,"AutoSelect","自动选择",-111,538,230,110,()=>{
                    selected.Clear();
                    selected.UnionWith(list.Take(LootBag.Required));
                    selectedWild=Math.Min(wild,LootBag.Required-selected.Count);
                    UpdateCost();
                },enabled:list.Count+wild>0);
                upgrade=MetalButton(bag,"Upgrade","升级  -"+LootBag.Cost(target.level)+" 能量",226,538,410,120,ConfirmUpgrade,true);
            }
            var supplies=tab==2?Array.FindAll(Supplies.Equipment,i=>Inventory.supplies[i]>0):Supplies.Materials;
            int count=tab==0?list.Count+(wild>0?1:0):tab==1?Inventory.shelters.Count:supplies.Length;
            if(target==null)BagHeading(count);
            if(count==0)Label(bag,tab==2?"暂无道具":target==null?"暂无卡片":"暂无同一英雄的同等级卡片",0,0,40,Soft,Supplies.Font);
            BuildBagScroll(count,offset);
            for(int n=0;n<count;n++)
            {
                var slot=Box(bagContent,"Slot "+n,0x171412,(n%Columns-1)*302-8,-RowHeight*(n/Columns+.5f),276,393);
                slot.rectTransform.anchorMin=slot.rectTransform.anchorMax=new Vector2(.5f,1);
                if(wild>0 && n==0)WildTile(slot,wild);
                else if(tab==0)HeroTile(slot,list[wild>0?n-1:n]);
                else if(tab==1)ShelterTile(slot,n);
                else SupplyTile(slot,supplies[n]);
            }
            if(target!=null)UpdateCost();
        }

        void WildTile(Image slot,int owned)
        {
            Label(slot.transform,"万能英雄卡",0,148,34,Cream,Supplies.Font);
            Supplies.Icon(slot.transform,Supplies.Wild,0,38,166).raycastTarget=false;
            var amount=Label(slot.transform,"",0,-63,27,Parchment,Supplies.Font);
            var minus=MetalButton(slot.transform,"Minus","-",-64,-138,116,86,()=>{
                if(selectedWild>0)selectedWild--;
                UpdateCost();
            });
            void Add()
            {
                if(selectedWild<owned && SelectedCount<LootBag.Required)selectedWild++;
                UpdateCost();
            }
            var plus=MetalButton(slot.transform,"Plus","+",64,-138,116,86,Add);
            Click(slot,Add);
            repaintMaterials+=()=>{
                amount.text="已选 "+selectedWild+" / "+owned;
                minus.interactable=selectedWild>0;
                plus.interactable=selectedWild<owned && SelectedCount<LootBag.Required;
            };
        }

        void BuildBagScroll(int count,float offset)
        {
            var resize=BuildCardScroll(bag,-196,out bagContent);
            resize(count,offset);
        }

        Action<int,float> BuildCardScroll(RectTransform parent,float y,out RectTransform grid)
        {
            var viewport=Box(parent,"Cards",0,0,y,920,ViewHeight);
            viewport.color=Color.clear;
            viewport.raycastTarget=true;
            viewport.gameObject.AddComponent<RectMask2D>();
            var content=grid=Node(viewport.transform,"Content",0,0,920,ViewHeight);
            content.anchorMin=content.anchorMax=content.pivot=new Vector2(.5f,1);
            var scroll=viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport=viewport.rectTransform;
            scroll.content=content;
            scroll.horizontal=false;
            scroll.vertical=true;
            scroll.movementType=ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity=90;
            var track=Box(parent,"Scroll track",0x211B16,456,y,9,ViewHeight);
            var thumb=Box(track.transform,"Thumb",0xCFA45D,0,0,9,ViewHeight).rectTransform;
            void Position(float value)=>thumb.anchoredPosition=Vector2.up*((value-.5f)*(ViewHeight-thumb.sizeDelta.y));
            scroll.onValueChanged.AddListener(position=>Position(position.y));
            return (count,offset)=>
            {
                int rows=(count+Columns-1)/Columns;
                int height=Math.Max(ViewHeight,rows*RowHeight);
                scroll.StopMovement();
                content.sizeDelta=new Vector2(920,height);
                content.anchoredPosition=Vector2.up*Mathf.Clamp(offset,0,height-ViewHeight);
                track.gameObject.SetActive(height>ViewHeight);
                thumb.sizeDelta=new Vector2(9,Mathf.Max(64,(float)ViewHeight*ViewHeight/height));
                Position(height>ViewHeight?1-content.anchoredPosition.y/(height-ViewHeight):1);
            };
        }

        void SupplyTile(Image slot,int i)
        {
            int amount=Inventory.supplies[i];
            Label(slot.transform,Supplies.Names[i],0,146,34,White,Supplies.Font);
            if(tab==2)
            {
                Supplies.Icon(slot.transform,i,0,0,220).raycastTarget=false;
                Label(slot.transform,"×"+amount,0,-146,35,Gold,Supplies.Font);
                Click(slot,()=>ShowSupplyDetail(i));
                return;
            }
            var icon=Supplies.Icon(slot.transform,i,0,21,196,highlight:amount>0);
            if(amount==0)icon.color=Color.gray;
            var detail=Label(slot.transform,Supplies.Effects[i],0,-94,23,Parchment,Supplies.Font);
            detail.rectTransform.sizeDelta=new Vector2(266,50);
            detail.resizeTextForBestFit=true;
            detail.resizeTextMaxSize=23;
            detail.resizeTextMinSize=16;
            Label(slot.transform,"x"+amount,0,-149,35,amount>0?Gold:Parchment);
        }

        void ShowSupplyDetail(int i)
        {
            if(bag.Find("Supply detail"))return;
            var shade=Box(bag,"Supply detail",0,0,0,6000,6000);
            shade.sprite=null;
            shade.color=new Color(.035f,.023f,.015f,.78f);
            void CloseDetail()
            {
                shade.gameObject.SetActive(false);
                if(Application.isPlaying)UnityEngine.Object.Destroy(shade.gameObject);
                else UnityEngine.Object.DestroyImmediate(shade.gameObject);
            }
            Click(shade,CloseDetail);
            var panel=WorkbenchArt.Plate(shade.transform,"Panel",WorkbenchArt.Panel,0,0,890,880).transform;
            WorkbenchArt.Engrave(Label(panel,Supplies.Names[i],0,312,50,Cream,Supplies.Font));
            Supplies.Icon(panel,i,0,148,222);
            Label(panel,"拥有 "+Inventory.supplies[i]+" 件",0,-4,32,Gold,Supplies.Font);
            Label(panel,Supplies.Effects[i],0,-92,42,White,Supplies.Font);
            string usage=i==Supplies.Wild?"升级英雄时可替代同英雄、同等级的材料卡":
                Supplies.Exploration(i)?"出战前选择携带，每局限带一件探索道具":"战斗中打开道具栏使用";
            Label(panel,usage,0,-168,31,Parchment,Supplies.Font);
            MetalButton(panel,"Dismiss","返回",0,-302,308,124,CloseDetail,size:39);
        }

        void HeroTile(Image slot,HeroCard card)
        {
            var art=Node(slot.transform,"Hero",0,0,264,385).gameObject.AddComponent<RawImage>();
            BindHero(art,card.id);
            art.raycastTarget=false;
            var badge=Box(slot.transform,"Level rim",0xAA9163,75,162,104,48);
            Box(badge.transform,"Plate",0x160F09,0,0,100,44);
            Label(badge.transform,"Lv."+card.level,0,1,28,Cream);
            var mark=Box(slot.transform,"Selected",0xA32615,0,-77,112,48);
            Label(mark.transform,"已选",0,1,30,White);
            void Paint()
            {
                bool marked=selected.Contains(card);
                slot.color=marked?Gold:Color.clear;
                mark.gameObject.SetActive(marked);
                art.color=marked?ColorOf(0xD3CCB9):Color.white;
            }
            if(target!=null)repaintMaterials+=Paint;
            else Paint();
            Click(slot,()=>{
                if(target==null)
                {
                    sourceOffset=bagContent.anchoredPosition.y;
                    target=card;
                    DrawBag(0);
                }
                else
                {
                    if(!selected.Remove(card) && SelectedCount<LootBag.Required)selected.Add(card);
                    UpdateCost();
                }
            });
        }

        void ConfirmUpgrade()
        {
            var card=target;
            int wild=selectedWild;
            home.Confirmation.Show("确认升级",card.Unit(catalog).name+"  #"+Math.Abs(card.key)+
                "  升至 Lv."+(card.level+1)+"\n消耗同名卡 "+selected.Count+" 张，万能英雄卡 "+wild+" 张"+
                "\n消耗 "+LootBag.Cost(card.level)+" 能量，材料卡将移除",()=>{
                if(!Inventory.Upgrade(card,selected,wild))return;
                home.Save();
                target=null;
                selected.Clear();
                DrawBag(OrderedCards().IndexOf(card)/Columns*RowHeight);
            },confirmText:"升级",destructive:true,typeface:Supplies.Font);
        }

        void ShelterTile(Image slot,int index)
        {
            int level=Inventory.shelters[index];
            bool available=Array.IndexOf(home.Board.Levels,0)>=0;
            ShelterCardView.Thumbnail(Node(slot.transform,"Shelter",0,42,206,290),home,level,290);
            void Apply()
            {
                if(!slot || !slot.gameObject.activeInHierarchy || index>=Inventory.shelters.Count ||
                    Inventory.shelters[index]!=level)return;
                if(home.PlaceStored(index))CloseBag();
            }
            MetalButton(slot.transform,"Apply",available?"应用":"棋盘已满",0,-151,237,88,Apply,available,available,30);
            Click(slot,()=>{
                home.Confirmation.Show("放置避难所",Names[level]+"  Lv."+level+"\n放入首个空位？",Apply,
                    confirmText:"应用",illustration:home.shelters[level-1]);
            }).interactable=available;
        }
    }
}
