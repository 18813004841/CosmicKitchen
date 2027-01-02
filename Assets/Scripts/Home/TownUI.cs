using Sanctuary.World;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static Sanctuary.Home.HomeScene;

namespace Sanctuary.Home
{
    internal sealed partial class WarehouseUI
    {
        RectTransform town,land,townModal,townFill;
        RawImage townTab,shelterTab,townSky;
        TownMap restored;
        Texture ruins,finished;
        Text townProgress;
        readonly RectTransform[] ready=new RectTransform[TownSite.All.Length];
        System.Action<long> refreshYields;
        float nextYieldCheck;
        const float AtlasScale=WorkbenchFrame.Scale;

        void BuildNavigation(Transform hud)
        {
            var atlas=Resources.Load<Texture2D>("Home/HomeNavigation");
            RawImage Tab(string name,int x,int width,UnityEngine.Events.UnityAction action)
            {
                var image=Picture(hud,name,atlas,new Rect(x/941f,0,width/941f,1),
                    (x+width*.5f-470.5f)*AtlasScale,-745*AtlasScale,width*AtlasScale,182*AtlasScale);
                lower.Add(image.rectTransform);
                Click(image,action);
                return image;
            }
            Tab("商店",0,200,()=>{if(InTown)CloseTown();OpenShop();});
            townTab=Tab("家园",200,178,()=>{if(InTown)TownList();else OpenTown();});
            shelterTab=Tab("Shelter",378,184,()=>{if(InTown)CloseTown();else home.Tap(-1);});
            Tab("Backpack",562,183,()=>{if(InTown)CloseTown();else OpenBag(0);});
            Tab("营地",745,196,()=>{
                message.text="营地暂未开放";
                notice.SetAsLastSibling();
                notice.gameObject.SetActive(true);
                until=Time.unscaledTime+1.4f;
            });
            SelectTown(false);
        }

        bool InTown=>town && town.gameObject.activeSelf;
        void SelectTown(bool selected)
        {
            townTab.material=shelterTab.material=selected?null:home.ShelterSelection;
        }

        void FitTown()
        {
            if(!town)return;
            float height=1080*TownMap.MapAspect;
            float bottom=-654*AtlasScale-extension;
            land.anchoredPosition=Vector2.up*(bottom+height*.5f);
            land.sizeDelta=new Vector2(1080,height);
            float gap=TownMap.Height*AtlasScale+2*extension-height;
            const float overlap=44;
            townSky.rectTransform.sizeDelta=new Vector2(1080,gap+overlap);
            townSky.rectTransform.anchoredPosition=Vector2.up*((height+gap-overlap)*.5f);
            townSky.uvRect=new Rect(0,-overlap,1080,gap+overlap);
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
            SelectTown(true);
            FitTown();
            RefreshTown();
        }

        void CloseTown()
        {
            CloseTownModal();
            town.gameObject.SetActive(false);
            SelectTown(false);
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
            townSky=Picture(land,"Sky",ruins,new Rect(0,0,1,1),0,0,1080,1);
            townSky.material=home.TownSky;
            townSky.raycastTarget=true;

            // Overlay the painted counter with a live, tappable progress plaque.
            var plate=WorkbenchArt.Plate(land,"Progress",WorkbenchArt.Steel,0,0,582,104);
            var townHeader=plate.rectTransform;
            townHeader.anchorMin=townHeader.anchorMax=townHeader.pivot=new Vector2(.5f,1);
            townHeader.anchoredPosition=Vector2.up*8;
            Click(plate,TownList);
            townProgress=Label(plate.transform,"家园重建",-100,2,32,White);
            WorkbenchArt.Engrave(townProgress);
            WorkbenchArt.Engrave(Label(plate.transform,"清单  >",179,2,30,Cream));
            var track=Box(plate.transform,"Track",0x46515B,59,0,116,9);
            track.sprite=null;
            townFill=Box(track.transform,"Fill",0x8CDED2,0,0,0,9).rectTransform;
            townFill.GetComponent<Image>().sprite=null;
            townFill.anchorMin=townFill.anchorMax=townFill.pivot=new Vector2(0,.5f);
            for(int i=0;i<ready.Length;i++)
            {
                var site=TownSite.All[i];
                var center=TownMap.Centers[i];
                var mark=Box(land,"Repair "+site.id,0,0,0,62,61);
                mark.color=Color.clear;
                mark.rectTransform.anchorMin=mark.rectTransform.anchorMax=new Vector2(
                    center.x/941,1-(center.y-TownMap.Top)/TownMap.Height);
                ready[i]=mark.rectTransform;
                var pin=Box(mark.transform,"Pin",0x392615,0,0,28,28);
                pin.sprite=null;
                pin.rectTransform.localRotation=Quaternion.Euler(0,0,45);
                Box(pin.transform,"Gold",0xFFCD63,0,0,20,20).sprite=null;
                Box(pin.transform,"Center",0xFFF2BB,0,0,10,10).sprite=null;
                Click(mark,()=>ShowSite(site));
                if(site.Product>=0)BuildYieldMarker(site,mark.rectTransform.anchorMin);
            }
        }

        void BuildYieldMarker(TownSite site,Vector2 anchor)
        {
            var badge=Box(land,"Collect "+site.id,0x15232A,site.id==TownSite.Well?-102:0,
                site.id==TownSite.Terrace?41:0,110,62);
            badge.rectTransform.anchorMin=badge.rectTransform.anchorMax=anchor;
            Supplies.Icon(badge.transform,site.Product,-27,0,46,false);
            var count=Label(badge.transform,"",22,0,28,Cream);
            count.rectTransform.sizeDelta=new Vector2(58,44);
            Click(badge,()=>CollectYield(site));
            int last=-1;
            refreshYields+=now=>{
                int amount=site.Pending(Inventory,now);
                if(amount==last)return;
                last=amount;
                badge.gameObject.SetActive(amount>0);
                count.text=amount>99?"99+":amount.ToString();
            };
        }

        void CollectYield(TownSite site)
        {
            long now=TownSite.UtcNow;
            int amount=site.Collect(Inventory,now);
            string name=Supplies.Names[site.Product];
            if(amount>0)
            {
                home.Save();
                CloseTownModal();
                RefreshTown();
                message.text=name+" +"+amount;
            }
            else
            {
                long wait=site.NextYield(Inventory,now)-now;
                message.text=Inventory.supplies[site.Product]==int.MaxValue?name+"库存已满":$"下一份{name}还需 {wait/60:00}:{wait%60:00}";
            }
            notice.SetAsLastSibling();
            notice.gameObject.SetActive(true);
            until=Time.unscaledTime+1.5f;
        }

        void RefreshTown()
        {
            int n=TownSite.Progress(Inventory);
            townProgress.text="重建   "+n+"/20";
            townFill.sizeDelta=new Vector2(116*n/20f,9);
            restored.Show(Inventory.townRepairs);
            for(int i=0;i<ready.Length;i++)
                ready[i].gameObject.SetActive(TownSite.All[i].CanRepair(Inventory));
            refreshYields?.Invoke(TownSite.UtcNow);
            home.RefreshResources();
        }

        void CloseTownModal()
        {
            refreshService=null;
            if(!townModal)return;
            townModal.gameObject.SetActive(false);
            if(Application.isPlaying)Object.Destroy(townModal.gameObject);
            else Object.DestroyImmediate(townModal.gameObject);
            townModal=null;
        }

        RectTransform TownPanel(string title,float height)
        {
            CloseTownModal();
            notice.gameObject.SetActive(false);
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

        void ShowSite(TownSite site)
        {
            bool done=site.Restored(Inventory),can=site.CanRepair(Inventory);
            if(done && site.IsCore){OpenService(site);return;}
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
                Label(p,"已修复",0,-127,36,Green);
                MetalButton(p,"Back","返回家园",0,-309,350,134,CloseTownModal);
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
            string hint=can?(pending%5==0?"额外获得 "+TownSite.Milestone(pending):"确认消耗以上材料？"):
                "材料不足，可用能量补齐";
            Label(p,hint,0,-217,29,Parchment);
            MaterialButtons(p,site.costs,-332,CloseTownModal,"Repair","修复",()=>site.Repair(Inventory));
        }
    }
}
