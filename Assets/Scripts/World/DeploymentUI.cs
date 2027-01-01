using System.Collections.Generic;
using Sanctuary.Home;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using static Sanctuary.Home.HomeScene;

namespace Sanctuary.World
{
    public sealed partial class ExpeditionUI
    {
        const int Column=230,Columns=4,RowHeight=328,ViewWidth=Column*Columns,ViewHeight=2*RowHeight;
        static readonly Color Cream=ColorOf(0xFFE6B0),Bronze=ColorOf(0x987345),Ink=ColorOf(0x17130E);
        readonly RawImage[] portraits=new RawImage[Expedition.Limit];
        readonly Text[] names=new Text[Expedition.Limit];
        readonly Image[] meters=new Image[Expedition.Limit];
        readonly List<Card> cards=new List<Card>();
        readonly List<int> order=new List<int>();
        RectTransform content,thumb;
        ScrollRect scroll;
        Texture2D lineup;
        Text hint,empty;
        float hideHint;

        sealed class Card
        {
            public Image edge;
            public RawImage art;
            public Text number,level,role;
        }

        Image Plate(Transform parent,string name,Color color,float x,float y,float width,float height)
        {
            var image=Box(parent,name,color,x,y,width,height);
            image.sprite=home.slots[0].face.sprite;
            image.type=Image.Type.Sliced;
            image.pixelsPerUnitMultiplier=home.hud.referencePixelsPerUnit/image.sprite.pixelsPerUnit;
            return image;
        }

        Text Caption(Transform parent,string value,int size,Color color,float x,float y,float width)
        {
            var t=Label(parent,value,size,color,x,y,width);
            t.font=Supplies.Font;
            WorkbenchArt.Engrave(t);
            return t;
        }

        Button SteelButton(Transform parent,string title,float x,float y,float width,float height,int size,UnityAction action,bool red=false)
        {
            var metal=WorkbenchArt.Plate(parent,title,red?WorkbenchArt.Red:WorkbenchArt.Steel,x,y,width,height);
            metal.raycastTarget=true;
            var button=metal.gameObject.AddComponent<Button>();
            button.targetGraphic=metal;
            button.navigation=new Navigation{mode=Navigation.Mode.None};
            button.onClick.AddListener(action);
            button.onClick.AddListener(sounds.Play);
            Caption(metal.transform,title,size,red?Cream:White,0,2,width-40);
            return button;
        }

        Text Badge(Transform parent,float x,float y,int size)
        {
            var badge=Plate(parent,"Order",ColorOf(0xFFCB69),x,y,size,size);
            var n=Label(badge.transform,"",size*2/3,Ink,0,1,size);
            n.fontStyle=FontStyle.Bold;
            return n;
        }

        void BuildDeployment()
        {
            picker=Node(safe,"Deployment",0,0,1080,1920);
            Box(picker,"Surround",Ink,0,0,6000,6000);
            var frame=Node(picker,"Workshop",0,0,1080,1920).gameObject.AddComponent<BackpackFrame>();
            frame.texture=Resources.Load<Texture2D>("Home/WorkshopLintel");
            frame.raycastTarget=false;
            var header=Node(picker,"Header",0,0,1080,1920);
            Caption(header,"出战准备",66,ColorOf(0xFFF5D6),-356,878,350);
            Plate(header,"Level rim",Bronze,317,873,348,92);
            Plate(header,"Level",Ink,317,873,344,88);
            var shelter=Box(header,"Shelter",Color.white,202,874,96,96);
            shelter.sprite=home.shelters[trip.Level-1];
            shelter.preserveAspect=true;
            Caption(header,trip.IsArena?trip.ElementName+"系":"外界",36,White,301,874,100);
            Caption(header,"Lv."+trip.Level,37,Gold,415,874,135);
            Plate(header,"Enemy level",new Color(.05f,.04f,.03f,.84f),362,789,260,60);
            Caption(header,trip.IsArena?(home.Loot.ArenaRemaining>0?"挑战 10 波":"练习 · 无奖励"):"敌人等级  "+trip.Level,30,Cream,362,790,252);

            Plate(picker,"Edge",Bronze,0,-117,1008,1582);
            Plate(picker,"Backing",Ink,0,-117,1002,1576);
            Plate(picker,"Brass",ColorOf(0xB88953),0,-116,980,1554);
            WorkbenchArt.Plate(picker,"Leather",WorkbenchArt.Leather,0,-116,974,1548);
            for(int sign=-1;sign<=1;sign+=2)
            {
                Box(picker,"Trim",ColorOf(0x70604D),sign*478,-116,2,1526);
                Box(picker,"Trim",ColorOf(0x70604D),0,-116+sign*763,956,2);
            }
            SteelButton(picker,"出战阵容",-296,650,328,134,40,trip.ToggleStage);
            count=Caption(picker,"",40,Cream,-30,612,150);
            for(int i=0;i<meters.Length;i++)
            {
                Plate(picker,"Capacity",Bronze,208+i*54,615,44,22);
                meters[i]=Plate(picker,"Filled",Ink,208+i*54,615,40,18);
            }
            Plate(picker,"Lineup rim",Bronze,0,328,918,470);
            Plate(picker,"Lineup",Ink,0,328,914,466);
            empty=Caption(picker,"请选择出战英雄",38,Cream,0,328,740);
            lineup=Resources.Load<Texture2D>("Formation/Lineup");
            for(int i=0;i<portraits.Length;i++)
            {
                var image=Node(picker,"Portrait "+i,0,328,0,456).gameObject.AddComponent<RawImage>();
                image.raycastTarget=false;
                portraits[i]=image;
                names[i]=Caption(image.transform,"",37,ColorOf(0xFFF5DB),0,-180,176);
                var number=Badge(image.transform,38,-36,46);
                var badge=number.transform.parent.GetComponent<RectTransform>();
                badge.anchorMin=badge.anchorMax=new Vector2(0,1);
                number.text=(i+1).ToString();
            }
            Caption(picker,"选择英雄",38,Cream,-372,36,200);
            hint=Caption(picker,"",30,Cream,245,36,410);
            hint.alignment=TextAnchor.MiddleRight;
            Box(picker,"Rule",Bronze,0,-4,904,2);

            var viewport=Box(picker,"Cards",Color.clear,0,-348,ViewWidth,ViewHeight);
            viewport.raycastTarget=true;
            viewport.gameObject.AddComponent<RectMask2D>();
            scroll=viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport=viewport.rectTransform;
            scroll.horizontal=false;
            scroll.vertical=true;
            scroll.movementType=ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity=64;
            content=Node(viewport.transform,"Content",0,0,ViewWidth,ViewHeight);
            content.anchorMin=content.anchorMax=content.pivot=new Vector2(0,1);
            scroll.content=content;
            var track=Box(picker,"Track",Ink,464,-348,8,ViewHeight);
            thumb=Box(track.transform,"Progress",ColorOf(0xCFA156),0,0,8,ViewHeight).rectTransform;
            thumb.anchorMin=thumb.anchorMax=thumb.pivot=new Vector2(.5f,1);
            scroll.onValueChanged.AddListener(v=>Progress(v.y));
            SteelButton(picker,"返回仓库",-289,-792,330,132,36,trip.ReturnHome);
            go=SteelButton(picker,"进入外界",173,-792,562,140,48,trip.Deploy,true);
            frame.Bind(header,BuildToolPicker());
        }

        Button BuildToolPicker()
        {
            var entry=SteelButton(picker,"探索道具",-12,866,292,106,34,()=>{});
            var label=entry.GetComponentInChildren<Text>();
            var modal=Box(picker,"Exploration",new Color(0,0,0,.78f),0,0,5000,5000);
            modal.raycastTarget=true;
            var frame=Plate(modal.transform,"Frame",Bronze,0,0,950,1136);
            Plate(frame.transform,"Inset",Ink,0,0,942,1128);
            Caption(frame.transform,"探索道具",50,Cream,0,467,850);
            Caption(frame.transform,"每局最多携带一件，使用时扣除",31,Gold,0,388,850);
            var rows=new Image[4];
            void RefreshTools()
            {
                label.text=trip.Tool<0?"探索道具  ＋":Supplies.Names[trip.Tool];
                label.color=trip.Tool<0?Cream:Green;
                for(int j=0;j<4;j++)rows[j].color=trip.Tool==j+Supplies.Key?Green:Bronze;
            }
            for(int j=0;j<4;j++)
            {
                int item=Supplies.Key+j;
                var row=rows[j]=Plate(frame.transform,Supplies.Names[item],Bronze,0,260-j*175,844,154);
                var tile=Plate(row.transform,"Item",ColorOf(0x302A22),0,0,834,144);
                Supplies.Icon(tile.transform,item,-333,0,124);
                Caption(tile.transform,Supplies.Names[item],36,Cream,-40,31,414).alignment=TextAnchor.MiddleLeft;
                Caption(tile.transform,Supplies.Effects[item],30,White,-40,-30,414).alignment=TextAnchor.MiddleLeft;
                bool allowed=trip.IsArena?item==Supplies.Magnet:home.cityBattles || item==Supplies.Key || item==Supplies.Magnet;
                int owned=home.Loot.supplies[item];
                Caption(tile.transform,allowed?"× "+owned:"城市限定",30,allowed && owned>0?Green:Bronze,294,0,194);
                row.raycastTarget=true;
                var button=row.gameObject.AddComponent<Button>();
                button.targetGraphic=tile;
                button.interactable=allowed && owned>0;
                button.onClick.AddListener(()=>{trip.SelectTool(item);RefreshTools();});
                button.onClick.AddListener(sounds.Play);
            }
            SteelButton(frame.transform,"不携带",-212,-445,384,122,38,()=>{
                trip.SelectTool(-1);RefreshTools();modal.gameObject.SetActive(false);
            });
            SteelButton(frame.transform,"确定",212,-445,384,122,38,()=>modal.gameObject.SetActive(false),true);
            entry.onClick.AddListener(()=>{modal.transform.SetAsLastSibling();modal.gameObject.SetActive(true);});
            RefreshTools();
            modal.gameObject.SetActive(false);
            return entry;
        }

        // The live 3D stage can replace the illustrated portraits in the same slots.
        public void Slot(int slot,RenderTexture atlas,float x,float width,Rect uv)
        {
            if(!atlas)return;
            var image=portraits[slot];
            image.texture=atlas;
            float fraction=456f*1080/(904*902);
            uv.y+=uv.height*(1-fraction)*.5f;
            uv.height*=fraction;
            image.uvRect=uv;
        }

        void ShowLineup(int selectedCount)
        {
            empty.gameObject.SetActive(selectedCount==0);
            float pitch=904f/Mathf.Max(1,selectedCount);
            for(int i=0;i<portraits.Length;i++)
            {
                bool used=i<selectedCount;
                meters[i].color=used?Gold:Ink;
                var image=portraits[i];
                image.gameObject.SetActive(used);
                if(!used)continue;
                var u=trip.roster[trip.Selection[i]];
                names[i].text=u.name;
                int n=LootRules.GalleryId(u.id)-1001;
                float width=pitch-(selectedCount>1?5:0);
                image.rectTransform.anchoredPosition=new Vector2((i+.5f)*pitch-452,328);
                image.rectTransform.sizeDelta=new Vector2(width,456);
                image.texture=lineup;
                // Atlas uses 4 columns of 512 x 227 including a small bleed margin.
                float crop=223*width/456;
                image.uvRect=new Rect((n%4*512+256-crop/2)/2048,1-(n/4*227+225)/2048f,crop/2048,223/2048f);
            }
        }

        Card CreateCard(int index)
        {
            var hit=Box(content,"Hero "+index,Color.clear,0,0,Column,326);
            hit.rectTransform.anchorMin=hit.rectTransform.anchorMax=new Vector2(0,1);
            hit.raycastTarget=true;
            var b=hit.gameObject.AddComponent<Button>();
            b.navigation=new Navigation{mode=Navigation.Mode.None};
            b.onClick.AddListener(()=>trip.Toggle(index));
            b.onClick.AddListener(sounds.Play);
            var edge=Plate(hit.transform,"Selected",Gold,0,0,218,312);
            var art=Node(hit.transform,"Hero",0,0,204,298).gameObject.AddComponent<RawImage>();
            art.raycastTarget=false;
            var rim=Plate(hit.transform,"Level rim",Bronze,55,121,86,44);
            Plate(rim.transform,"Plate",Ink,0,0,82,40);
            var level=Label(rim.transform,"",26,Cream,0,1,82);
            var role=Plate(hit.transform,"Recruit",Ink,0,-112,124,40);
            return new Card{edge=edge,art=art,level=level,role=Caption(role.transform,"",26,White,0,0,120),
                number=Badge(hit.transform,-84,-123,42)};
        }

        void Progress(float fraction)
        {
            thumb.anchoredPosition=Vector2.down*((ViewHeight-thumb.sizeDelta.y)*(1-Mathf.Clamp01(fraction)));
        }

        void ResetHint()
        {
            hideHint=0;
            hint.text="点击上阵或取消";
            hint.color=ColorOf(0xCABCA7);
        }

        public void Full()
        {
            hint.text="已满，请先取消一名";
            hint.color=Gold;
            hideHint=Time.unscaledTime+1.6f;
        }

        public void Refresh()
        {
            int n=trip.roster.Count,chosen=trip.Selection.Count;
            count.text=chosen+"  /  "+Expedition.Limit;
            ResetHint();
            ShowLineup(chosen);
            go.interactable=chosen>0;
            order.Clear();
            order.AddRange(trip.Selection);
            for(int i=0;i<n;i++)if(!order.Contains(i))order.Add(i);
            while(cards.Count<n)cards.Add(CreateCard(cards.Count));
            for(int i=n;i<cards.Count;i++)cards[i].edge.transform.parent.gameObject.SetActive(false);
            int rows=(n+Columns-1)/Columns;
            float height=Mathf.Max(ViewHeight,rows*RowHeight);
            content.sizeDelta=new Vector2(ViewWidth,height);
            thumb.parent.gameObject.SetActive(height>ViewHeight);
            thumb.sizeDelta=new Vector2(8,ViewHeight*ViewHeight/height);
            scroll.StopMovement();
            float offset=Mathf.Clamp(content.anchoredPosition.y,0,height-ViewHeight);
            content.anchoredPosition=Vector2.up*offset;
            Progress(height>ViewHeight?1-offset/(height-ViewHeight):1);
            for(int i=0;i<n;i++)
            {
                int index=order[i];
                var unit=trip.roster[index];
                var card=cards[index];
                var rect=(RectTransform)card.edge.transform.parent;
                rect.gameObject.SetActive(true);
                rect.anchoredPosition=new Vector2(Column*(i%Columns+.5f),-RowHeight*(i/Columns+.5f));
                WarehouseUI.BindHero(card.art,unit.id);
                card.level.text="Lv."+trip.HeroLevel(index);
                card.role.transform.parent.gameObject.SetActive(LootRules.Recruit(unit.id));
                card.role.text=unit.name;
                card.edge.enabled=i<chosen;
                card.number.transform.parent.gameObject.SetActive(i<chosen);
                card.number.text=(i+1).ToString();
            }
        }
    }
}
