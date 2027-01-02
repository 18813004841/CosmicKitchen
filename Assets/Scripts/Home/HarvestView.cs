using System.Collections.Generic;
using Sanctuary.World;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static Sanctuary.Home.HomeScene;

namespace Sanctuary.Home
{
    // Read-only expedition receipt. Only Expedition.ReturnHome commits the bag.
    public sealed class HarvestView : MonoBehaviour
    {
        readonly List<int> cards=new List<int>();
        readonly Dictionary<int,int> counts=new Dictionary<int,int>();
        HomeScene home;
        Physics2DRaycaster board;
        bool restoreInput;

        static T GraphicAt<T>(Transform parent,string label,float x,float y,float w,float h) where T:Graphic
        {
            var g=new GameObject(label,typeof(RectTransform)).AddComponent<T>();
            g.rectTransform.SetParent(parent,false);
            g.rectTransform.sizeDelta=new Vector2(w,h);
            g.rectTransform.anchoredPosition=new Vector2(x,y);
            g.raycastTarget=false;
            return g;
        }

        static void Click(Graphic g,UnityEngine.Events.UnityAction action)
        {
            g.raycastTarget=true;
            var button=g.gameObject.AddComponent<Button>();
            button.transition=Selectable.Transition.None;
            button.navigation=new Navigation{mode=Navigation.Mode.None};
            button.onClick.AddListener(action);
        }

        Text Caption(Transform parent,string value,float x,float y,int size,Color color)
        {
            var t=GraphicAt<Text>(parent,value,x,y,410,size*1.6f);
            t.font=home.chineseFont;
            t.fontSize=size;
            t.text=value;
            t.color=color;
            t.alignment=TextAnchor.MiddleCenter;
            return t;
        }

        // Static headings contain glyphs outside the small in-game font subset.
        RectTransform Heading(string name,int top,int height,float y,float scale,Color tint)
        {
            var image=GraphicAt<RawImage>(transform,name,0,y,768*scale,height*scale);
            image.texture=Resources.Load<Texture2D>("Home/HarvestType");
            image.uvRect=new Rect(0,1-(top+height)/384f,1,height/384f);
            image.color=tint;
            return image.rectTransform;
        }

        public static void Show(HomeScene home,LootBag bag,IReadOnlyList<HeroCard> fallen=null,bool defeated=false,string arenaResult=null)
        {
            var bg=GraphicAt<Image>(home.hud.transform,"Harvest",0,0,6000,6000);
            bg.raycastTarget=true;
            bg.color=ColorOf(0x0D1525);
            var view=bg.gameObject.AddComponent<HarvestView>();
            view.home=home;
            view.board=home.sceneCamera.GetComponent<Physics2DRaycaster>();
            view.restoreInput=view.board && view.board.enabled;
            if(view.restoreInput)view.board.enabled=false;
            view.Build(bag,fallen,defeated,arenaResult);
        }

        void AddCard(int id)
        {
            if(!counts.ContainsKey(id)){cards.Add(id);counts[id]=0;}
            counts[id]++;
        }

        Text doneText,energyText;
        RectTransform energyBar;
        long gain;
        void Build(LootBag bag,IReadOnlyList<HeroCard> fallen,bool defeated,string arenaResult)
        {
            foreach(int level in bag.shelters)AddCard(level);
            foreach(int id in bag.heroes)AddCard(id);
            cards.Sort();
            for(int i=0;i<Supplies.Count;i++)
                if(bag.supplies[i]>0)
                {
                    cards.Add(Supplies.First+i);
                    counts[Supplies.First+i]=bag.supplies[i];
                }
            gain=bag.CoreEnergy;
            var sky=GraphicAt<RawImage>(transform,"Skyline",0,800,1300,325);
            sky.texture=Resources.Load<Texture2D>("Home/Sunset");
            sky.color=new Color(1,1,1,.62f);
            if(arenaResult!=null)
            {
                Caption(transform,"属性战场",0,731,62,Gold).font=Supplies.Font;
                Caption(transform,arenaResult,0,604,36,White).font=Supplies.Font;
            }
            else if(defeated)
            {
                Caption(transform,"全队阵亡",0,731,68,new Color32(255,125,100,255)).font=Supplies.Font;
                Caption(transform,"本次探索物资全部丢失",0,596,36,Soft).font=Supplies.Font;
            }
            else Heading("收获物资",0,148,731,.68f,Gold);
            foreach(int sign in new[]{-1,1})
                GraphicAt<Image>(transform,"Rule",sign*326,731,216,3).color=Gold;

            var meter=GraphicAt<RawImage>(transform,"Energy",333,869,336,98);
            meter.texture=Resources.Load<Texture2D>("Home/EnergyBar");
            energyBar=meter.rectTransform;
            var token=GraphicAt<RawImage>(energyBar,"Energy icon",-106,0,70,70);
            token.texture=Resources.Load<Texture2D>("Home/Energy");
            destination=energyBar.anchoredPosition+token.rectTransform.anchoredPosition;
            energyText=Caption(energyBar,home.Loot.energy.ToString("N0"),31,0,42,Green);
            energyText.name="Value";
            energyText.rectTransform.sizeDelta=new Vector2(196,64);
            energyText.resizeTextForBestFit=true;
            energyText.resizeTextMaxSize=42;
            var done=WorkbenchArt.Plate(transform,"Done",WorkbenchArt.Red,0,-818,396,174);
            doneText=Caption(done.transform,"返回仓库",0,2,46,White);
            WorkbenchArt.Engrave(doneText);
            Click(done,()=>{
                if(converting || losses){Advance(10);return;}
                RestoreInput();
                Remove(gameObject);
            });
            if(gain>0)Crystals(bag);
            if(fallen!=null && fallen.Count>0)ShowLosses(fallen);
            else ShowCards();
        }

        CanvasGroup losses;
        ShatteredCard[] portraits;
        const float BreakAt=.42f, BreakDuration=.68f;
        void ShowLosses(IReadOnlyList<HeroCard> fallen)
        {
            doneText.text="确认";
            var row=GraphicAt<Image>(transform,"Fallen",0,gain>0?-180:0,980,620);
            row.color=Color.clear;
            losses=row.gameObject.AddComponent<CanvasGroup>();
            var red=new Color32(255,125,100,255);
            Caption(row.transform,"阵亡英雄",0,288,46,red);
            foreach(int side in new[]{-1,1})
                GraphicAt<Image>(row.transform,"Rule",side*258,288,224,2).color=red;
            portraits=new ShatteredCard[fallen.Count];
            float pitch=Mathf.Min(328,960f/fallen.Count);
            float width=pitch*.84f,height=width*368/252;
            for(int i=0;i<fallen.Count;i++)
            {
                var hero=fallen[i];
                float x=(i-(fallen.Count-1)*.5f)*pitch;
                var card=GraphicAt<ShatteredCard>(row.transform,"Lost "+hero.id,x,0,width,height);
                WarehouseUI.BindHero(card,hero.id);
                portraits[i]=card;
                Caption(row.transform,"Lv."+hero.level,x,-height*.5f-42,36,red);
            }
        }

        void AnimateLosses()
        {
            float t=Mathf.Clamp01((age-BreakAt)/BreakDuration);
            if(t<1)
            {
                foreach(var card in portraits)card.Fracture(t);
                losses.alpha=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.55f,1,t));
                return;
            }
            Remove(losses.gameObject);
            losses=null;
            portraits=null;
            if(!converting)doneText.text="返回仓库";
            ShowCards();
        }

        const float CompactHeight=906, FullHeight=1282;
        CanvasGroup crystals;
        ScrollRect scroll;
        RectTransform header,track,thumb;

        void LayoutCards(float height)
        {
            if(!scroll)return;
            header.anchoredPosition=Vector2.up*(height-700+44);
            scroll.viewport.sizeDelta=new Vector2(980,height);
            float range=scroll.content.rect.height-height;
            scroll.vertical=range>0;
            if(!scroll.vertical)scroll.StopMovement();
            // Keep the current offset until the last row reaches the bottom.
            scroll.content.anchoredPosition=Vector2.up*Mathf.Clamp(scroll.content.anchoredPosition.y,0,Mathf.Max(0,range));
            track.gameObject.SetActive(scroll.vertical);
            if(!scroll.vertical)return;
            track.sizeDelta=new Vector2(6,height);
            thumb.sizeDelta=new Vector2(6,height*height/scroll.content.rect.height);
            PositionThumb();
        }

        void PositionThumb()
        {
            if(!scroll.vertical)return;
            float ratio=scroll.content.anchoredPosition.y/scroll.content.rect.height;
            thumb.anchoredPosition=Vector2.down*(ratio*track.rect.height);
        }

        void ShowCards()
        {
            if(cards.Count==0)
            {
                if(gain==0)Heading("本次探索暂无收获",148,80,0,.73f,Soft);
                else Caption(transform,"获得能量   +"+gain.ToString("N0"),0,0,40,Green);
                return;
            }
            header=Supplies.IsItem(cards[0])?Caption(transform,"收获道具与材料",0,0,34,White).rectTransform:
                Heading("轻触卡片查看详情",228,80,0,.53f,White);
            if(Supplies.IsItem(cards[0]))header.GetComponent<Text>().font=Supplies.Font;
            foreach(int sign in new[]{-1,1})
                GraphicAt<Image>(header,"Divider",sign*334,0,244,2).color=ColorOf(0x465365);
            const int columns=3;
            int rows=(cards.Count+columns-1)/columns;
            const float height=358,stride=height+68;
            var window=GraphicAt<Image>(transform,"Card viewport",0,-700,980,CompactHeight);
            window.rectTransform.pivot=new Vector2(.5f,0);
            window.color=Color.clear;
            window.raycastTarget=true;
            window.gameObject.AddComponent<RectMask2D>();
            var content=(RectTransform)new GameObject("Cards",typeof(RectTransform)).transform;
            content.SetParent(window.transform,false);
            content.anchorMin=content.anchorMax=content.pivot=new Vector2(.5f,1);
            content.sizeDelta=new Vector2(980,rows*stride);
            content.anchoredPosition=Vector2.zero;
            scroll=window.gameObject.AddComponent<ScrollRect>();
            scroll.viewport=window.rectTransform;
            scroll.content=content;
            scroll.horizontal=false;
            scroll.movementType=ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity=78;
            var rail=GraphicAt<Image>(transform,"Scroll track",470,-700,6,CompactHeight);
            rail.color=ColorOf(0x273347);
            track=rail.rectTransform;
            track.pivot=new Vector2(.5f,0);
            var marker=GraphicAt<Image>(track,"Position",0,0,6,0);
            marker.color=Gold;
            thumb=marker.rectTransform;
            thumb.anchorMin=thumb.anchorMax=thumb.pivot=new Vector2(.5f,1);
            scroll.onValueChanged.AddListener(_=>PositionThumb());
            LayoutCards(converting?CompactHeight:FullHeight);
            for(int i=0;i<cards.Count;i++)
            {
                int id=cards[i];
                int row=i/columns;
                int inRow=Mathf.Min(columns,cards.Count-row*columns);
                float x=(i%columns-(inRow-1)*.5f)*308;
                float y=-height/2-8-row*stride;
                var slot=GraphicAt<Image>(content,"Reward "+id,x,y,height*.71f,height);
                slot.rectTransform.anchorMin=slot.rectTransform.anchorMax=content.pivot;
                slot.color=Color.clear;
                if(Supplies.IsItem(id))
                {
                    int n=id-Supplies.First;
                    slot.color=ColorOf(0x192940);
                    Supplies.Icon(slot.transform,n,0,25,206);
                    Caption(slot.transform,Supplies.Names[n],0,-112,33,White).font=Supplies.Font;
                }
                else if(LootRules.HeroReward(id))
                {
                    var card=GraphicAt<RawImage>(slot.transform,"Hero",0,0,height*252/368,height);
                    WarehouseUI.BindHero(card,id);
                    Click(slot,()=>InspectHero(id));
                }
                else
                {
                    ShelterCardView.Thumbnail(slot.transform,home,id,height);
                    Click(slot,()=>ShelterCardView.Show(home,id));
                }
                string label=LootRules.HeroReward(id)?"Lv.1    x"+counts[id]:"x"+counts[id];
                Caption(slot.transform,label,0,-height*.5f-28,31,Gold);
            }
        }

        sealed class Batch
        {
            public Image crystal;
            public RectTransform orb;
            public RectTransform[] trail;
            public Text amount;
            public Vector2 start;
        }

        readonly Batch batch=new Batch();
        Vector2 destination;
        long initial,displayed=-1;
        float age;
        bool converting;
        const float Hold=.32f,Travel=.43f;

        void Crystals(LootBag bag)
        {
            converting=true;
            doneText.text="确认";
            initial=System.Math.Max(0,home.Loot.energy-gain);
            var grid=(RectTransform)new GameObject("Crystals",typeof(RectTransform)).transform;
            grid.SetParent(transform,false);
            crystals=grid.gameObject.AddComponent<CanvasGroup>();
            Caption(grid,"晶核",0,620,39,White);
            batch.start=new Vector2(0,504);
            batch.crystal=GraphicAt<Image>(grid,"Crystal",0,504,152,152);
            batch.crystal.sprite=Resources.Load<Sprite>("World/MonsterCore");
            Caption(grid,"x"+bag.coreCount.ToString("N0"),0,399,34,White);
            batch.amount=Caption(grid,"+"+gain.ToString("N0"),0,352,31,Green);
            batch.orb=(RectTransform)new GameObject("Energy flight",typeof(RectTransform)).transform;
            batch.orb.SetParent(grid,false);
            batch.orb.gameObject.SetActive(false);
            Advance(0);
        }

        Vector2 FlightPoint(Vector2 start,float t)
        {
            float u=t*t;
            return Vector2.Lerp(start,destination,u)+new Vector2(start.x<0?80:-90,145)*(4*u*(1-u));
        }

        void Fly(Batch batch,float t)
        {
            if(batch.trail==null)
            {
                batch.trail=new RectTransform[7];
                var glow=Resources.Load<Texture2D>("Home/EnergyGlow");
                for(int j=0;j<batch.trail.Length;j++)
                {
                    float size=114-14*j;
                    var dot=GraphicAt<RawImage>(batch.orb,"Trail",0,0,size,size);
                    dot.texture=glow;
                    dot.color=new Color(1,1,1,.83f-.09f*j);
                    batch.trail[j]=dot.rectTransform;
                }
                // Keep the energy emblem over the glow.
                GraphicAt<RawImage>(batch.orb,"Emblem",0,0,68,68).texture=Resources.Load<Texture2D>("Home/Energy");
                batch.orb.SetAsLastSibling();
            }
            batch.orb.gameObject.SetActive(true);
            var pos=FlightPoint(batch.start,t);
            batch.orb.anchoredPosition=pos;
            batch.orb.localScale=Vector3.one*Mathf.Clamp01(t*6);
            for(int j=0;j<batch.trail.Length;j++)
                batch.trail[j].anchoredPosition=FlightPoint(batch.start,Mathf.Max(0,t-j*.019f))-pos;
        }

        void Update()
        {
            if(converting || losses)Advance(Time.unscaledDeltaTime);
        }

        // Animation only. Always derive the counter from elapsed time, even on slow frames.
        public void Advance(float dt)
        {
            if(!converting && !losses)return;
            age+=dt;
            if(losses)AnimateLosses();
            if(!converting)return;
            long balance=initial;
            float pulse=0;
            float t=(age-Hold)/Travel;
            if(t>=0)
            {
                float flash=Mathf.Clamp01(t*5);
                batch.crystal.color=Color.Lerp(Color.white,new Color(.45f,.54f,.68f,.48f),flash);
                batch.crystal.rectTransform.localScale=Vector3.one*(1+.14f*Mathf.Sin(flash*Mathf.PI)-.2f*flash);
                if(t>=1)
                {
                    balance+=gain;
                    batch.orb.gameObject.SetActive(false);
                    batch.amount.color=Gold;
                    pulse=Mathf.Max(pulse,1-Mathf.Clamp01((t-1)*3));
                }
                else Fly(batch,t);
            }
            energyBar.localScale=Vector3.one*(1+.1f*pulse);
            if(balance!=displayed)
            {
                displayed=balance;
                energyText.text=balance.ToString("N0");
            }
            float elapsed=age-(Hold+Travel);
            if(elapsed<=0)return;
            const float duration=.24f;
            if(elapsed>=duration){FinishConversion();return;}
            float tCollapse=elapsed/duration;
            crystals.alpha=1-Mathf.SmoothStep(0,1,tCollapse*1.8f);
            crystals.transform.localPosition=Vector3.up*(64*(1-crystals.alpha));
            LayoutCards(Mathf.SmoothStep(CompactHeight,FullHeight,tCollapse));
        }

        void FinishConversion()
        {
            converting=false;
            energyText.text=home.Loot.energy.ToString("N0");
            energyBar.localScale=Vector3.one;
            if(!losses)doneText.text="返回仓库";
            crystals.gameObject.SetActive(false);
            LayoutCards(FullHeight);
        }

        void InspectHero(int id)
        {
            var shade=GraphicAt<Image>(transform,"Hero detail",0,0,6000,6000);
            shade.color=new Color(.01f,.02f,.05f,.91f);
            WarehouseUI.BindHero(GraphicAt<RawImage>(shade.transform,"Hero",0,0,748,1091),id);
            Caption(shade.transform,"Lv.1    触击返回",0,-644,38,Gold);
            Click(shade,()=>Remove(shade.gameObject));
        }

        static void Remove(GameObject obj)
        {
            obj.SetActive(false);
            if(Application.isPlaying)Destroy(obj);else DestroyImmediate(obj);
        }

        void OnDisable()=>RestoreInput();

        void RestoreInput()
        {
            if(restoreInput && board)board.enabled=true;
            restoreInput=false;
        }
    }
}
