using System;
using Sanctuary.World;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static Sanctuary.Home.HomeScene;

namespace Sanctuary.Home
{
    // Uses the same 1080 x 1920 safe-area space as the board and its action menu.
    internal sealed class WarehouseUI
    {
        public static readonly Color[] LevelColors = { White, Green, Blue, ColorOf(0xD7A6FF), Gold,
            ColorOf(0xFF976B), Gold, White, Green, Blue, ColorOf(0xFF9A45), ColorOf(0x90F8FF),
            ColorOf(0xEE9BFF), Green, Gold };
        public readonly ResourceBar ResourcesBar;
        readonly HomeScene home;
        readonly Font font;
        readonly Sprite panel;
        readonly RectTransform info, specials, notice;
        readonly RawImage[] buildings = new RawImage[Elements.Length];
        readonly RawImage[] locks = new RawImage[Elements.Length];
        readonly Text unlocked;
        readonly Button heroes;
        readonly Text message, trashText;
        readonly RawImage trash, starter;
        bool trashHot;
        float until;
        RectTransform gallery, detail;
        readonly RawImage[] cards = new RawImage[9];
        UnitData[] roster;
        Texture2D atlas;
        Text pageText, skill, ownership;
        RawImage portrait;
        int page;

        static RectTransform Node(Transform parent,string name,float x,float y,float w,float h)
        {
            var t = (RectTransform)new GameObject(name,typeof(RectTransform)).transform;
            t.SetParent(parent,false);
            t.sizeDelta = new Vector2(w,h);
            t.anchoredPosition = new Vector2(x,y);
            return t;
        }

        Image Box(Transform p,string name,int color,float x,float y,float w,float h)
        {
            var img = Node(p,name,x,y,w,h).gameObject.AddComponent<Image>();
            img.sprite = panel;
            img.type = Image.Type.Sliced;
            // The shared SpriteRenderer panel is authored at one pixel per unit.
            img.pixelsPerUnitMultiplier = home.hud.referencePixelsPerUnit / panel.pixelsPerUnit;
            img.color = ColorOf(color);
            img.raycastTarget = false;
            return img;
        }

        Text Label(Transform p,string value,float x,float y,int size,Color color,Font face=null)
        {
            var t = Node(p,value,x,y,900,size*1.6f).gameObject.AddComponent<Text>();
            t.font = face ? face : font;
            t.fontSize = size;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = color;
            t.raycastTarget = false;
            t.text = value;
            return t;
        }

        static Button Click(Graphic img,UnityAction action)
        {
            img.raycastTarget = true;
            var button = img.gameObject.AddComponent<Button>();
            button.targetGraphic = img;
            button.navigation = new Navigation {mode=Navigation.Mode.None};
            button.onClick.AddListener(action);
            return button;
        }

        public WarehouseUI(HomeScene source)
        {
            home = source;
            font = home.chineseFont;
            panel = home.slots[0].face.sprite;
            var hud = home.hud.transform;
            var root = home.transform;
            home.sceneCamera.backgroundColor = ColorOf(0x161313);
            foreach(string name in new[]{"Banner","Warrior","Counter","Selection Card","Card body"})
                root.Find(name).gameObject.SetActive(false);
            hud.Find("Title").gameObject.SetActive(false);
            var bg=Node(root,"Workshop",0,0,1080,1920).gameObject.AddComponent<Canvas>();
            bg.renderMode=RenderMode.WorldSpace;
            bg.worldCamera=home.sceneCamera;
            bg.sortingOrder=-20;
            var room=Node(bg.transform,"Desk",0,0,1080,1920).gameObject.AddComponent<WorkbenchFrame>();
            room.texture=Resources.Load<Texture2D>("Home/Workbench");
            room.raycastTarget=false;
            RawImage Slice(string name,int x,int y,int w,int h)
            {
                const float k=WorkbenchFrame.Scale;
                var img=Node(hud,name,(x+w*.5f-470.5f)*k,(836-y-h*.5f)*k,w*k,h*k).gameObject.AddComponent<RawImage>();
                img.texture=room.texture;
                img.uvRect=new Rect(x/941f,1-(y+h)/1672f,w/941f,h/1672f);
                img.raycastTarget=false;
                return img;
            }
            void Pending(string name,int x,int y,int w,int h)
            {
                Click(Slice(name,x,y,w,h),()=>{
                    message.text=name+"暂未开放";
                    notice.gameObject.SetActive(true);
                    until=Time.unscaledTime+1.4f;
                });
            }
            var portrait=Slice("Radio buddy",378,293,176,126);
            var radio=Node(hud,"Radio",332,510,204,131).gameObject.AddComponent<Image>();
            radio.color=Color.clear;
            var light=Box(radio.transform,"Power",0xFFCC44,26,-35,7,7);
            var buddy=home.gameObject.AddComponent<RadioBuddy>();
            buddy.Initialize(portrait,light,home.sceneCamera);
            Click(radio,buddy.Toggle);
            ResourcesBar=new ResourceBar(hud,room.texture,font);
            // Window openings in the shared 941 x 1672 workbench atlas.
            // Do not add raycast targets over the HUD.
            void Glass(int x,int y,int w,int h)
            {
                Slice("Rain on glass",x,y,w,h).material=home.WindowRain;
            }
            Glass(177,120,638,173);
            Glass(177,0,92,58);
            Glass(295,0,217,29);
            Glass(538,0,220,29);
            Glass(782,0,77,29);
            Click(ResourcesBar.Avatar,Open);
            Pending("设置",860,22,77,80);
            Pending("签到",20,125,112,99);
            Pending("活动",20,228,112,99);
            Pending("任务",20,332,112,100);
            Pending("邮件",817,121,112,103);
            Pending("排行",817,228,112,99);
            Pending("商店",0,1490,200,182);
            Pending("装备",200,1490,178,182);
            Click(Slice("Shelter",378,1490,184,182),()=>home.Tap(-1));
            heroes=Click(Slice("Heroes",562,1490,183,182),Open);
            Pending("营地",745,1490,196,182);

            var grid = home.slots[0].transform.parent;
            grid.localPosition=Vector3.zero;
            grid.Find("Frame").gameObject.SetActive(false);
            grid.Find("Tray").gameObject.SetActive(false);
            for(int i=0;i<home.slots.Length;i++)
            {
                var cell=home.slots[i];
                cell.transform.localPosition=WorkbenchFrame.Cell(i);
                cell.transform.localScale=WorkbenchFrame.CellScale(i);
                cell.badge.transform.localPosition=new Vector3(42,-73,0);
                cell.badge.size=new Vector2(90,35);
                home.labels[i].rectTransform.anchoredPosition=cell.badge.transform.position;
                home.labels[i].fontSize=19;
                cell.badge.color=new Color(.04f,.04f,.05f,.87f);
            }
            home.draggedHouse.transform.localScale*=.75f;
            info=Node(hud,"Selection",0,390,688,112);
            var steel=WorkbenchArt.Steel;
            float cap=steel.width*.18f;
            WorkbenchArt.Plate(info,"Left",new Rect(steel.x,steel.y,cap,steel.height),-323,0,42,112);
            WorkbenchArt.Plate(info,"Middle",new Rect(steel.x+cap,steel.y,steel.width-2*cap,steel.height),0,0,604,112);
            WorkbenchArt.Plate(info,"Right",new Rect(steel.xMax-cap,steel.y,cap,steel.height),323,0,42,112);
            void Position(Graphic g,int x,int y,int w,int h,int size)
            {
                g.transform.SetParent(info,false);
                g.rectTransform.sizeDelta=new Vector2(w,h);
                g.rectTransform.anchoredPosition=new Vector2(x,y);
                if(g is Text text)text.fontSize=size;
            }
            Position(home.current,-241,0,78,74,0);
            Position(home.title,-65,16,242,38,25);
            Position(home.hint,-65,-16,242,35,21);
            Position(home.preview,104,0,78,74,0);
            Position(home.result,207,0,157,72,21);
            notice=Box(hud,"Notice",0x181A1D,0,390,610,78).rectTransform;
            message=Label(notice,"",0,0,31,Gold);
            notice.gameObject.SetActive(false);
            home.capacity.rectTransform.anchoredPosition=new Vector2(315,-513);
            home.capacity.fontSize=27;
            trash=WorkbenchArt.Plate(hud,"Trash",WorkbenchArt.Bin,0,-617,566,174);
            trashText=Label(trash.transform,"拖至此处删除",44,0,40,White);
            WorkbenchArt.Engrave(trashText);
            starter=WorkbenchArt.Plate(hud,"Starter",WorkbenchArt.Steel,0,-40,492,150);
            Click(starter,home.RestoreStarter);
            WorkbenchArt.Engrave(Label(starter.transform,"领取初始避难所",0,2,37,Gold));
            specials=Node(hud,"Special shelters",0,-634,1080,160);
            var specialFont = Resources.Load<Font>("Home/Special");
            var sheet = Resources.Load<Texture2D>("Home/Elements");
            unlocked=Label(specials,"Unlocked",-305,121,25,White,specialFont);
            unlocked.gameObject.AddComponent<Shadow>();
            int[] colors = {0x9EFFF4,0xDBA5FF,0xFFE176,0xADFA7B,0x77D4FF,0xFF8860,0xF8BF91};
            for(int i=0;i<Elements.Length;i++)
            {
                int x=(i-3)*134;
                var tint=ColorOf(colors[i]);
                var tile=Box(specials,Elements[i].ToString(),0x162137,x,0,129,146);
                tile.color=Color.Lerp(Color.black,tint,.82f);
                Box(tile.transform,"Well",0x23334E,0,0,121,138).color=Color.Lerp(ColorOf(0x111113),tint,.18f);
                buildings[i]=Symbol(tile.transform,sheet,i,12,120);
                locks[i]=Symbol(tile.transform,sheet,7,6,42);
                Label(tile.transform,Elements[i].ToString(),0,-46,29,tint,specialFont);
            }
        }

        static RawImage Symbol(Transform parent,Texture2D sheet,int index,int y,int size)
        {
            var icon=Node(parent,index==7?"Lock":"Building",0,y,size,size).gameObject.AddComponent<RawImage>();
            icon.texture=sheet;
            icon.raycastTarget=false;
            icon.uvRect=new Rect((index%4)*.25f,index<4?.5f:0,.25f,.5f);
            return icon;
        }

        public void ShowShelters(int mask)
        {
            int count=0;
            for(int i=0;i<buildings.Length;i++)
            {
                bool open=(mask & (1<<i))!=0;
                buildings[i].color=open ? Color.white : new Color(.56f,.56f,.56f);
                locks[i].enabled=!open;
                if(open)count++;
            }
            unlocked.text="已解锁  "+count+" / "+buildings.Length;
        }

        public void Tick()
        {
            if(notice.gameObject.activeSelf && Time.unscaledTime>=until)notice.gameObject.SetActive(false);
        }

        public bool HoverTrash(Vector3 world)
        {
            bool hot=trash.rectTransform.rect.Contains(trash.rectTransform.InverseTransformPoint(world));
            if(hot!=trashHot)
            {
                trashHot=hot;
                trash.color=hot ? ColorOf(0xFFC573) : Color.white;
                trashText.color=hot ? Gold : White;
                trashText.text=hot?"松手确认删除":"拖至此处删除";
            }
            return hot;
        }

        public void Refresh(bool selected)
        {
            trash.gameObject.SetActive(home.Board.Moving);
            specials.gameObject.SetActive(!home.Board.Moving);
            starter.gameObject.SetActive(home.Board.Empty);
            heroes.interactable = !home.Board.Moving;
            info.gameObject.SetActive(selected);
        }

        void Open()
        {
            if(home.Board.Moving || home.Confirmation.IsOpen)return;
            if(!gallery) BuildGallery();
            home.sceneCamera.GetComponent<Physics2DRaycaster>().enabled=false;
            gallery.gameObject.SetActive(true);
            ShowPage(page);
        }

        void Close()
        {
            gallery.gameObject.SetActive(false);
            home.sceneCamera.GetComponent<Physics2DRaycaster>().enabled=true;
        }

        void BuildGallery()
        {
            roster=Array.FindAll(BattleData.Load().units,d=>d.kind=="Hero");
            atlas=Resources.Load<Texture2D>("Home/Cards");
            var bg=Box(home.hud.transform,"Hero gallery",0x0D1528,0,0,1080,1920);
            bg.sprite=null;
            bg.raycastTarget=true;
            gallery=bg.rectTransform;
            Label(gallery,"英雄",-388,775,62,Gold);
            ownership=Label(gallery,"",0,770,34,Green);
            var back=Box(gallery,"Back",0x293C59,386,774,226,102);
            Click(back,Close);
            Label(back.transform,"返回",0,0,42,White);
            for(int i=0;i<cards.Length;i++)
            {
                int slot=i;
                var card=Node(gallery,"Card "+i,(i%3-1)*336,454-i/3*464,303,442).gameObject.AddComponent<RawImage>();
                cards[i]=card;
                Click(card,()=>ShowDetail(roster[page*cards.Length+slot]));
                var status=Box(card.transform,"Level",0x102034,91,188,107,48);
                Label(status.transform,"",0,0,29,Green);
            }
            pageText=Label(gallery,"",0,-773,40,White);
            foreach(int step in new[]{-1,1})
            {
                var arrow=Box(gallery,step<0?"Previous":"Next",0x293C59,step*316,-773,280,100);
                Click(arrow,()=>ShowPage(page+step));
                Label(arrow.transform,step<0?"<":">",0,0,50,Gold);
            }
            var shade=Box(gallery,"Detail",0x070D1A,0,0,1080,1920);
            shade.sprite=null;
            detail=shade.rectTransform;
            Click(shade,()=>detail.gameObject.SetActive(false));
            portrait=Node(detail,"Portrait",0,164,748,1091).gameObject.AddComponent<RawImage>();
            portrait.raycastTarget=false;
            skill=Label(detail,"",0,-506,44,White);
            Box(detail,"Dismiss",0x293C59,0,-682,340,108);
            Label(detail,"返回",0,-682,42,Gold);
            detail.gameObject.SetActive(false);
        }

        static int HeroIndex(UnitData d) => d.id-1001;
        void Bind(RawImage img,UnitData d)
        {
            int n=HeroIndex(d);
            img.texture=atlas;
            // home.cjs packs from the upper left. RawImage uses bottom-left UVs.
            img.uvRect=new Rect((2+n%8*256)/2048f,1-(370+n/8*372)/2048f,252/2048f,368/2048f);
        }

        void ShowPage(int index)
        {
            int pages=(roster.Length+cards.Length-1)/cards.Length;
            page=(index+pages)%pages;
            pageText.text=(page+1)+" / "+pages;
            ownership.text="已入库  "+Array.FindAll(roster,home.OwnsHero).Length+" / "+roster.Length;
            for(int i=0;i<cards.Length;i++)
            {
                int n=page*cards.Length+i;
                var img=cards[i];
                img.gameObject.SetActive(n<roster.Length);
                if(n>=roster.Length)continue;
                var d=roster[n];
                Bind(img,d);
                bool owned=home.OwnsHero(d);
                var label=img.GetComponentInChildren<Text>();
                label.text=owned?"Lv."+(home.previewAllHeroes?home.previewLevel:d.level):"未入库";
                label.font=owned?font:home.chineseFont;
                label.color=owned?Green:Soft;
            }
        }

        void ShowDetail(UnitData d)
        {
            Bind(portrait,d);
            skill.text=d.element+"  ·  "+d.role+"     /     "+d.skill;
            detail.gameObject.SetActive(true);
        }
    }
}
