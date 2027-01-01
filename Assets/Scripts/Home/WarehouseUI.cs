using Sanctuary.World;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using static Sanctuary.Home.HomeScene;

namespace Sanctuary.Home
{
    // Uses the same 1080 x 1920 safe-area space as the board and its action menu.
    internal sealed partial class WarehouseUI
    {
        public static readonly Color[] LevelColors = { White, Green, Blue, ColorOf(0xD7A6FF), Gold,
            ColorOf(0xFF976B), Gold, White, Green, Blue, ColorOf(0xFF9A45), ColorOf(0x90F8FF),
            ColorOf(0xEE9BFF), Green, Gold };
        public readonly ResourceBar ResourcesBar;
        readonly HomeScene home;
        readonly WorkbenchFrame room;
        readonly RawImage upperWindow;
        readonly System.Collections.Generic.List<RectTransform> upper=new System.Collections.Generic.List<RectTransform>();
        readonly System.Collections.Generic.List<RectTransform> lower=new System.Collections.Generic.List<RectTransform>();
        float extension;

        public void Fit(Rect safe,float units)
        {
            float extra=Mathf.Max(0,safe.height*units*.5f-960);
            Vector2 shift=Vector2.up*(extra-extension);
            foreach(var item in upper)item.anchoredPosition+=shift;
            foreach(var item in lower)item.anchoredPosition-=shift;
            extension=extra;
            FitTown();
            room.Fit(safe,units,extra);
            // Continue the resource bar's atlas coordinates above its top edge.
            float height=Mathf.Max(0,((Screen.height-safe.center.y)*units-960-extra)/WorkbenchFrame.Scale+1);
            upperWindow.rectTransform.sizeDelta=new Vector2(941,height);
            upperWindow.uvRect=new Rect(0,1,1,height/1672);
            home.WindowRain.SetFloat("_LintelHeight",height);
        }
        readonly Font font;
        readonly Sprite panel;
        readonly RectTransform info, specials, notice;
        readonly RawImage[] buildings = new RawImage[Elements.Length];
        readonly RawImage[] locks = new RawImage[Elements.Length];
        readonly Text unlocked;
        readonly Text coreTotal;
        readonly Image coreIcon;
        readonly Button heroes;
        readonly Text message, trashText;
        readonly RawImage trash, starter;
        bool trashHot;
        float until;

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

        Button Click(Graphic img,UnityAction action)
        {
            img.raycastTarget = true;
            var button = img.gameObject.AddComponent<Button>();
            button.targetGraphic = img;
            button.navigation = new Navigation {mode=Navigation.Mode.None};
            button.onClick.AddListener(action);
            button.onClick.AddListener(sounds.Play);
            return button;
        }

        public WarehouseUI(HomeScene source)
        {
            home = source;
            sounds=new InterfaceSounds(home.sceneCamera);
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
            room=Node(bg.transform,"Desk",0,0,1080,1920).gameObject.AddComponent<WorkbenchFrame>();
            room.texture=Resources.Load<Texture2D>("Home/Workbench");
            room.raycastTarget=false;
            RawImage Slice(string name,int x,int y,int w,int h)
            {
                const float k=WorkbenchFrame.Scale;
                var img=Node(hud,name,(x+w*.5f-470.5f)*k,(836-y-h*.5f)*k,w*k,h*k).gameObject.AddComponent<RawImage>();
                (y<450 || name=="Heroes" ? upper : lower).Add(img.rectTransform);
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
            upper.Add(radio.rectTransform);
            var light=Box(radio.transform,"Power",0xFFCC44,26,-35,7,7);
            var buddy=home.gameObject.AddComponent<RadioBuddy>();
            buddy.Initialize(portrait,light,home.sceneCamera);
            Click(radio,buddy.Toggle);
            ResourcesBar=new ResourceBar(hud,room.texture,font);
            Slice("Rain on glass",177,120,638,173).material=home.WindowRain;
            var bar=(RectTransform)ResourcesBar.Avatar.transform.parent;
            upper.Add(bar);
            upperWindow=Node(bar,"Window above resources",0,0,941,0).gameObject.AddComponent<RawImage>();
            var edge=upperWindow.rectTransform;
            edge.anchorMin=edge.anchorMax=new Vector2(.5f,1);
            edge.pivot=new Vector2(.5f,0);
            upperWindow.texture=room.texture;
            home.WindowRain.SetTexture("_Lintel",Resources.Load<Texture2D>("Home/WorkshopLintel"));
            upperWindow.material=home.WindowRain;
            upperWindow.raycastTarget=false;
            Click(ResourcesBar.Avatar,Open);
            Click(ResourcesBar.Stock,()=>OpenBag(3));
            Click(Slice("设置",860,22,77,80),()=>OpenSettings(buddy));
            Pending("签到",20,125,112,99);
            Pending("活动",20,228,112,99);
            Pending("任务",20,332,112,100);
            Pending("邮件",817,121,112,103);
            Pending("排行",817,228,112,99);
            Click(Slice("商店",0,1490,200,182),OpenShop);
            BindTownTab(Slice("家园",200,1490,178,182));
            Click(Slice("Shelter",378,1490,184,182),()=>home.Tap(-1));
            var book=Slice("Heroes",562,1490,183,182);
            book.rectTransform.anchoredPosition=new Vector2(402.5f,454)*WorkbenchFrame.Scale;
            book.rectTransform.sizeDelta=new Vector2(112,101)*WorkbenchFrame.Scale;
            heroes=Click(book,Open);
            var pack=Slice("Backpack",200,1490,178,182);
            pack.rectTransform.anchoredPosition=new Vector2(183,-745)*WorkbenchFrame.Scale;
            pack.rectTransform.sizeDelta=new Vector2(183,182)*WorkbenchFrame.Scale;
            Click(pack,()=>OpenBag(0));
            // Tuck two cards into the pack.
            for(int i=0;i<2;i++)
            {
                var mini=Node(pack.transform,"Card",34+i*28,15,44,64).gameObject.AddComponent<RawImage>();
                BindHero(mini,1001+i);
                mini.rectTransform.localRotation=Quaternion.Euler(0,0,8-22*i);
                mini.raycastTarget=false;
            }
            var caption=Box(pack.transform,"Caption",0x17191D,0,-45,112,47);
            WorkbenchArt.Engrave(Label(caption.transform,"背包",0,1,34,White));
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
                home.labels[i].fontSize=23;
                cell.badge.color=new Color(.04f,.04f,.05f,.87f);
            }
            home.draggedHouse.transform.localScale*=.93f;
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
            Click(home.current,()=>{
                if(!home.Board.Moving && home.Board.Level>0 && !home.Confirmation.IsOpen)
                    ShelterCardView.Show(home,home.Board.Level);
            });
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
            lower.Add(specials);
            lower.Add(home.capacity.rectTransform);
            lower.Add(trash.rectTransform);
            var specialFont = Resources.Load<Font>("Home/Special");
            var sheet = Resources.Load<Texture2D>("Home/Elements");
            unlocked=Label(specials,"Unlocked",-305,121,25,White,specialFont);
            unlocked.gameObject.AddComponent<Shadow>();
            coreIcon=Node(specials,"Crystal",-60,121,51,51).gameObject.AddComponent<Image>();
            coreIcon.sprite=Resources.Load<Sprite>("World/MonsterCore");
            Click(coreIcon,ExchangeLegacyCores);
            coreTotal=Label(specials,"",34,121,27,Green);
            coreTotal.gameObject.AddComponent<Shadow>();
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
                rankLabels[i]=Label(tile.transform,Elements[i].ToString(),0,-46,26,tint,Supplies.Font);
                int index=i;
                Click(tile,()=>BuildSpecial(index));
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

        readonly Text[] rankLabels=new Text[Elements.Length];

        void BuildSpecial(int index)
        {
            if(home.Board.Moving || home.Confirmation.IsOpen)return;
            int rank=Inventory.shelterRanks[index];
            string name=Elements[index]+"属性避难所";
            System.Action fight=rank>0?()=>Expedition.OpenArena(home,index):(System.Action)null;
            int left=Inventory.ArenaRemaining;
            int best=Inventory.bestWave?[index]??0;
            string challenge=$"Lv.{rank}  "+(left>0?$"挑战 10 波   今日 {left}/3": "练习 10 波   无奖励")+$"   最高 {best} 波";
            if(rank>=ShelterBoard.MaxLevel)
            {
                home.Confirmation.Show(name,"已达到最高等级",null,typeface:Supplies.Font,
                    challengeAction:fight,challengeLabel:challenge);
                return;
            }
            int next=rank+1;
            int core=Supplies.CoreStart+index;
            int owned=Inventory.supplies[core];
            string color=owned>=next?"#89F4BD":"#FF927A";
            string costs=$"<color={color}>{Supplies.Names[core]} {owned}/{next}</color>\n";
            bool enough=owned>=next;
            for(int i=Supplies.Blueprint;i<Supplies.Wild;i++)
            {
                int have=Inventory.supplies[i];
                enough&=have>=next;
                costs+=Supplies.Names[i]+" "+have+"/"+next+(i==Supplies.Blueprint+1?"\n":"  ");
            }
            string action=rank==0?"解锁":"升级";
            string hint=owned<next?"击败"+Elements[index]+"属性怪物可获得"+Supplies.Names[core]:
                enough?"确认消耗以上材料？":"材料不足，前往 4 级及以上战场收集";
            home.Confirmation.Show(name+"  Lv."+next,costs+"\n"+hint,()=>{
                if(!enough || Inventory.shelterRanks[index]!=rank || Inventory.supplies[core]<next)return;
                for(int i=Supplies.Blueprint;i<Supplies.Wild;i++)if(Inventory.supplies[i]<next)return;
                for(int i=Supplies.Blueprint;i<Supplies.Wild;i++)Inventory.supplies[i]-=next;
                Inventory.supplies[core]-=next;
                Inventory.shelterRanks[index]=next;
                if(rank==0)home.UnlockShelter(Elements[index].ToString());
                else rankLabels[index].text=Elements[index]+" Lv."+next;
                home.Save();
            },confirmText:enough?action:"知道了",typeface:Supplies.Font,
                materialIndex:core,challengeAction:fight,challengeLabel:challenge);
        }

        public void ShowShelters(int mask)
        {
            int count=0;
            for(int i=0;i<buildings.Length;i++)
            {
                bool open=(mask & (1<<i))!=0;
                buildings[i].color=open ? Color.white : new Color(.56f,.56f,.56f);
                locks[i].enabled=!open;
                if(open)Inventory.shelterRanks[i]=Mathf.Max(1,Inventory.shelterRanks[i]);
                rankLabels[i].text=Elements[i]+(open?" Lv."+Inventory.shelterRanks[i]:"");
                if(open)count++;
            }
            unlocked.text="已解锁  "+count+" / "+buildings.Length;
        }

        public void Tick()
        {
            refreshTradeDay?.Invoke();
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

        void ExchangeLegacyCores()
        {
            if(home.Board.Moving || home.Confirmation.IsOpen || Inventory.CoreEnergy<=0)return;
            home.Confirmation.Show("晶核兑换","消耗全部晶核\n获得 "+Inventory.CoreEnergy+" 能量",()=>{
                if(!Inventory.ConvertStoredCores())return;
                home.Save();
                home.RefreshResources();
                home.Refresh();
            },confirmText:"兑换",illustration:coreIcon.sprite);
        }

        public void Refresh(bool selected)
        {
            long total=home.Loot.coreCount;
            coreIcon.enabled=coreTotal.enabled=total>0;
            coreTotal.text=total.ToString("N0");
            trash.gameObject.SetActive(home.Board.Moving);
            specials.gameObject.SetActive(!home.Board.Moving);
            starter.gameObject.SetActive(home.Board.Empty);
            heroes.interactable = !home.Board.Moving;
            info.gameObject.SetActive(selected);
        }

        internal static void BindHero(RawImage img,int id)
        {
            img.texture=Resources.Load<Texture2D>("Home/Cards");
            img.uvRect=HeroUV(id);
        }
        internal static Rect HeroUV(int id)
        {
            int n=LootRules.GalleryId(id)-1001;
            // home.cjs packs from the upper left. RawImage uses bottom-left UVs.
            return new Rect((2+n%8*256)/2048f,1-(370+n/8*372)/2048f,252/2048f,368/2048f);
        }
    }
}
