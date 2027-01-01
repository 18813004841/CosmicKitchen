using Sanctuary.World;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static Sanctuary.Home.HomeScene;

namespace Sanctuary.Home
{
    internal sealed partial class WarehouseUI
    {
        RectTransform town,land,townNav,townModal,townFill,townHeader;
        TownMap restored;
        Texture ruins,finished;
        Text townProgress;
        readonly RectTransform[] ready=new RectTransform[TownSite.All.Length];
        const float AtlasScale=WorkbenchFrame.Scale;

        void BindTownTab(RawImage tab)
        {
            Click(tab,OpenTown);
            var inset=Box(tab.transform,"Home",0x191B20,0,0,159,167);
            var house=Node(inset.transform,"House",0,25,126,111).gameObject.AddComponent<Image>();
            house.sprite=home.shelters[2];
            house.preserveAspect=true;
            house.raycastTarget=false;
            WorkbenchArt.Engrave(Label(inset.transform,"家园",0,-51,35,White));
        }

        void FitTown()
        {
            if(!town)return;
            // The original HUD resource strip stays live above the map.
            float height=TownMap.Height*AtlasScale+2*extension;
            land.anchoredPosition=Vector2.up*(836-TownMap.Top-TownMap.Height*.5f)*AtlasScale;
            land.sizeDelta=new Vector2(1080,height);
            townHeader.sizeDelta=new Vector2(582,Mathf.Max(112,height*94/TownMap.Height));
            townNav.anchoredPosition=Vector2.down*(745*AtlasScale+extension);
        }

        static RawImage Picture(Transform p,string key,Texture atlas,Rect uv,float x,float y,float w,float h)
        {
            var image=Node(p,key,x,y,w,h).gameObject.AddComponent<RawImage>();
            image.texture=atlas;
            image.uvRect=uv;
            image.raycastTarget=false;
            return image;
        }

        void OpenTown()
        {
            if(home.Board.Moving || home.Confirmation.IsOpen || bag)return;
            home.sceneCamera.GetComponent<Physics2DRaycaster>().enabled=false;
            if(!town)BuildTown();
            town.SetAsLastSibling();
            town.gameObject.SetActive(true);
            FitTown();
            RefreshTown();
        }

        void CloseTown()
        {
            CloseTownModal();
            town.gameObject.SetActive(false);
            home.sceneCamera.GetComponent<Physics2DRaycaster>().enabled=true;
            home.Refresh();
        }

        void BuildTown()
        {
            town=Node(home.hud.transform,"Town",0,0,1080,1920);
            ruins=Resources.Load<Texture2D>("Home/TownRuins");
            finished=Resources.Load<Texture2D>("Home/TownComplete");
            var uv=TownMap.Region(0,TownMap.Top,TownMap.Width,TownMap.Height);
            land=Node(town,"Map",0,0,1080,1);
            var backing=Box(land,"Outskirts",0x101921,0,0,5200,1);
            backing.sprite=null;
            backing.raycastTarget=true;
            backing.rectTransform.anchorMin=new Vector2(.5f,0);
            backing.rectTransform.anchorMax=new Vector2(.5f,1);
            var ground=Picture(land,"Ruins",ruins,uv,0,0,0,0);
            ground.rectTransform.anchorMin=Vector2.zero;
            ground.rectTransform.anchorMax=Vector2.one;
            restored=Node(land,"Restored",0,0,0,0).gameObject.AddComponent<TownMap>();
            restored.rectTransform.anchorMin=Vector2.zero;
            restored.rectTransform.anchorMax=Vector2.one;
            restored.texture=finished;
            restored.uvRect=uv;
            restored.Init();
            restored.select=id=>{sounds.Play();ShowSite(TownSite.All[id-1]);};

            // Overlay the painted counter with a live, tappable progress plaque.
            var plate=WorkbenchArt.Plate(land,"Progress",WorkbenchArt.Steel,0,0,582,132);
            townHeader=plate.rectTransform;
            townHeader.anchorMin=townHeader.anchorMax=townHeader.pivot=new Vector2(.5f,1);
            Click(plate,TownList);
            townProgress=Label(plate.transform,"家园重建",0,12,34,White);
            WorkbenchArt.Engrave(townProgress);
            var track=Box(plate.transform,"Track",0x091419,0,-20,416,12);
            townFill=Box(track.transform,"Fill",0x3DE8EB,0,0,0,11).rectTransform;
            townFill.anchorMin=townFill.anchorMax=townFill.pivot=new Vector2(0,.5f);
            for(int i=0;i<ready.Length;i++)
            {
                var site=TownSite.All[i];
                var center=TownMap.Centers[i];
                var mark=Box(land,"Repair "+site.id,0xFFCB65,0,0,62,61);
                mark.rectTransform.anchorMin=mark.rectTransform.anchorMax=new Vector2(
                    center.x/941,1-(center.y-TownMap.Top)/TownMap.Height);
                ready[i]=mark.rectTransform;
                var inset=Box(mark.transform,"Inset",0x322110,0,0,54,53);
                inset.rectTransform.anchorMin=Vector2.zero;
                inset.rectTransform.anchorMax=Vector2.one;
                inset.rectTransform.sizeDelta=new Vector2(-8,-8);
                WorkbenchArt.Engrave(Label(mark.transform,"修",0,0,32,Gold));
                Click(mark,()=>ShowSite(site));
            }
            townNav=Picture(town,"Navigation",ruins,TownMap.Region(0,1490,941,182),0,0,
                1080,182*AtlasScale).rectTransform;
            void Tab(string key,int x,int w,UnityEngine.Events.UnityAction action)
            {
                var button=Node(townNav,key,(x+w*.5f-470.5f)*AtlasScale,0,w*AtlasScale,182*AtlasScale)
                    .gameObject.AddComponent<Image>();
                button.color=Color.clear;
                Click(button,action);
            }
            Tab("Shop",0,200,()=>{CloseTown();OpenShop();});
            Tab("Town",200,178,TownList);
            Tab("Shelter",378,184,CloseTown);
            Tab("Backpack",562,183,()=>{CloseTown();OpenBag(0);});
            Tab("Camp",745,196,()=>{
                message.text="营地暂未开放";
                notice.SetAsLastSibling();
                notice.gameObject.SetActive(true);
                until=Time.unscaledTime+1.4f;
            });
        }

        void RefreshTown()
        {
            int n=TownSite.Progress(Inventory);
            townProgress.text="家园重建   <color=#61FFF4>"+n+"/20</color>   清单 >";
            townFill.sizeDelta=new Vector2(416*n/20f,11);
            restored.Show(Inventory.townRepairs);
            for(int i=0;i<ready.Length;i++)
            {
                var site=TownSite.All[i];
                int level=site.Level(Inventory);
                var mark=ready[i];
                if(level>0)
                {
                    mark.sizeDelta=new Vector2(111,53);
                    mark.anchoredPosition=Vector2.down*60;
                    mark.GetComponent<Image>().color=Blue;
                    mark.Find("Inset").GetComponent<Image>().color=ColorOf(0x0E2332);
                    var label=mark.GetComponentInChildren<Text>(true);
                    label.text="Lv."+level;
                    label.color=White;
                }
                mark.gameObject.SetActive(level>0 || site.CanRepair(Inventory));
            }
            home.RefreshResources();
        }

        void CloseTownModal()
        {
            refreshTradeDay=null;
            if(!townModal)return;
            townModal.gameObject.SetActive(false);
            if(Application.isPlaying)Object.Destroy(townModal.gameObject);
            else Object.DestroyImmediate(townModal.gameObject);
            townModal=null;
        }

        RectTransform TownPanel(string title,float height)
        {
            CloseTownModal();
            var shade=Box(town,"Dialog",0,0,0,5200,5200);
            shade.sprite=null;
            shade.color=new Color(.015f,.023f,.037f,.72f);
            townModal=shade.rectTransform;
            Click(shade,CloseTownModal);
            var p=WorkbenchArt.Plate(townModal,"Panel",WorkbenchArt.Panel,0,0,968,height);
            p.raycastTarget=true;
            // Keep clicks on the panel from bubbling to the dismiss backdrop.
            p.gameObject.AddComponent<Button>().transition=Selectable.Transition.None;
            WorkbenchArt.Engrave(Label(p.transform,title,0,height*.5f-104,48,Gold));
            return p.rectTransform;
        }

        void TownList()
        {
            int n=TownSite.Progress(Inventory);
            var p=TownPanel("家园重建   "+n+"/20",1530);
            int next=(n/5+1)*5;
            Label(p,n==20?"家园已全部修复":"修复 "+next+" 处可得 "+TownSite.Milestone(next),0,583,32,Cream);
            for(int i=0;i<20;i++)
            {
                var site=TownSite.All[i];
                bool done=site.Restored(Inventory), can=site.CanRepair(Inventory);
                float x=i%2==0?-213:213,y=488-105*(i/2);
                var row=Box(p,"Site "+site.id,can?0x684420:0x191819,x,y,413,92);
                Click(row,()=>ShowSite(site));
                Label(row.transform,site.name,-45,0,32,can?Gold:White);
                string status=done && site.IsCore?"Lv."+site.Level(Inventory):done?"已修复":can?"可修复":"查看";
                Label(row.transform,status,142,0,25,done?Green:can?Gold:Soft);
            }
            MetalButton(p,"Back","返回家园",0,-608,400,126,CloseTownModal);
        }

        void ShowSite(TownSite site,string receipt=null)
        {
            bool done=site.Restored(Inventory),can=site.CanRepair(Inventory);
            if(done && site.IsCore && receipt==null){OpenService(site);return;}
            var p=TownPanel(site.name,960);
            var uv=TownMap.Preview(site.id);
            foreach(int sign in new[]{-1,1})
            {
                var frame=Box(p,sign<0?"Before":"After",sign<0?0x736355:0xD09D4C,sign*210,172,382,248);
                Picture(frame.transform,"Preview",sign<0?ruins:finished,uv,0,0,372,238);
            }
            Label(p,site.benefit,0,0,36,Cream);
            if(done)
            {
                Label(p,receipt??"已修复",0,-127,36,Green);
                MetalButton(p,"Back","返回家园",site.IsCore?-190:0,-309,350,134,CloseTownModal);
                if(site.IsCore)MetalButton(p,"Use","进入建筑",190,-309,350,134,()=>OpenService(site),true);
                return;
            }
            for(int i=0;i<site.costs.Length;i++)
            {
                var (item,need)=site.costs[i];
                int have=Inventory.supplies[item];
                float x=(i-(site.costs.Length-1)*.5f)*202;
                Supplies.Icon(p,item,x,-84,78,false);
                Label(p,Supplies.Names[item]+" "+have+"/"+need,x,-154,28,have>=need?Green:ColorOf(0xFF9880));
            }
            int pending=TownSite.Progress(Inventory)+1;
            bool advanced=System.Array.Exists(site.costs,c=>Supplies.Advanced(c.item) && Inventory.supplies[c.item]<c.quantity);
            string hint=can?(pending%5==0?"额外获得 "+TownSite.Milestone(pending):"确认消耗以上材料？"):
                advanced?"前往 4 级及以上外界搜寻高级材料":"外出开启宝箱，安全撤离后带回材料";
            Label(p,hint,0,-217,29,Parchment);
            MetalButton(p,"Back","返回",-198,-332,348,120,CloseTownModal);
            if(!can && OfferExchange(p,site.costs,198,-332,348))return;
            MetalButton(p,"Repair",can?"立即修复":"材料不足",198,-332,348,120,()=>{
                if(!site.Repair(Inventory))return;
                home.Save();
                RefreshTown();
                string prize=TownSite.Milestone(TownSite.Progress(Inventory));
                ShowSite(site,prize==""?"修复完成":"重建奖励   "+prize);
            },can,can);
        }
    }
}
