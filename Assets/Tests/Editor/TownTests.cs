using System;
using System.Linq;
using Sanctuary.World;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Sanctuary.Home.Editor
{
    public static class TownTests
    {
        static void Check(bool value,string reason)
        {
            if(!value)throw new Exception(reason);
        }

        static void Rules()
        {
            var sites=TownSite.All;
            Check(sites.Length==20 && sites.Select(s=>s.id).SequenceEqual(Enumerable.Range(1,20)),"Stable repair IDs");
            var bag=JsonUtility.FromJson<LootBag>("{\"energy\":1}");
            bag.Prepare(BattleData.Load(),Array.Empty<int>());
            int heroes=bag.cards.Count;
            Check(bag.townRepairs==0,"Legacy progress");
            foreach(var s in sites)
            {
                var poor=new LootBag();
                foreach(var cost in s.costs)poor.supplies[cost.item]=cost.quantity;
                poor.supplies[s.costs.Last().item]--;
                string before=JsonUtility.ToJson(poor);
                Check(!s.Repair(poor) && before==JsonUtility.ToJson(poor),"Partial cost "+s.id);
                foreach(var cost in s.costs)bag.supplies[cost.item]+=cost.quantity;
            }
            Check(bag.supplies.Sum()==358 && bag.supplies[Supplies.Stone]==108 && bag.supplies[Supplies.Wood]==70,"Town bill");
            int n=0;
            foreach(var s in sites.Reverse())
            {
                Check(s.Repair(bag) && s.Restored(bag) && TownSite.Progress(bag)==++n,"Repair "+s.id);
                string saved=JsonUtility.ToJson(bag);
                bag=JsonUtility.FromJson<LootBag>(saved);
                Check(!s.Repair(bag) && saved==JsonUtility.ToJson(bag),"Duplicate repair "+s.id);
                Check(bag.supplies[Supplies.Wild]==(n==20?1:0),"Final milestone");
            }
            Check(bag.cards.Count==heroes+4 && bag.cards.Skip(heroes).All(c=>c.level==1 && LootRules.Recruit(c.id))
                && bag.cards.Select(c=>c.key).Distinct().Count()==bag.cards.Count,"Unique recruits");
            Check(bag.shelters.Count(i=>i==1)==5 && bag.shelters.Count(i=>i==2)==2,"Building cards");
            Check(bag.energy==351 && bag.supplies[Supplies.Food]==8 && bag.supplies[Supplies.Water]==0 &&
                bag.supplies[24]==2 && bag.supplies[23]==1 && bag.supplies[2]==2 && bag.supplies[Supplies.Key]==1 &&
                bag.supplies[Supplies.Scanner]==1 && bag.supplies[Supplies.Map]==2 && bag.supplies[Supplies.Magnet]==2,"Repair rewards");
        }

        static void Production()
        {
            var terrace=TownSite.All[TownSite.Terrace-1];
            var well=TownSite.All[TownSite.Well-1];
            var bag=new LootBag();
            const long start=1700000000;
            const int period=TownSite.ProductionMinutes*60;
            Check(!TownSite.StartLegacyProduction(bag,start) && terrace.Collect(bag,start)==0,"No output before repair");
            bag.townRepairs=(1<<(terrace.id-1)) | (1<<(well.id-1));
            Check(TownSite.StartLegacyProduction(bag,start) && !TownSite.StartLegacyProduction(bag,start+1),
                "Initialize old saves just once");
            Check(terrace.Pending(bag,start+period-1)==0 && well.Pending(bag,start+period)==1,"Production boundary");
            long later=start+144*period+period/2;
            bag=JsonUtility.FromJson<LootBag>(JsonUtility.ToJson(bag));
            Check(terrace.Pending(bag,later)==144 && bag.supplies[Supplies.Food]==0,"Offline output waits for tap");
            Check(terrace.Collect(bag,later)==144 && bag.supplies[Supplies.Food]==144 &&
                well.Pending(bag,later)==144 && bag.supplies[Supplies.Water]==0,"Collect separately");
            bag=JsonUtility.FromJson<LootBag>(JsonUtility.ToJson(bag));
            Check(terrace.Collect(bag,later)==0 && terrace.Collect(bag,start)==0 &&
                terrace.Collect(bag,later+period/2)==1,"No duplicate on reload or clock rollback, keep remainder");
            Check(well.Collect(bag,later)==144 && bag.supplies[Supplies.Water]==144,"Collect offline water");
            foreach(var site in new[]{terrace,well})
            {
                long now=start+1500;
                var stock=new LootBag{townRepairs=1<<(site.id-1),terraceUtc=start,wellUtc=start};
                for(int level=1;level<5;level++)
                {
                    foreach(var cost in site.UpgradeCost(level))stock.supplies[cost.item]=cost.quantity;
                    Check(site.Upgrade(stock,level,now),"Upgrade producer");
                    stock=JsonUtility.FromJson<LootBag>(JsonUtility.ToJson(stock));
                    int interval=TownSite.Interval(level+1);
                    Check(interval<TownSite.Interval(level) && site.Pending(stock,now)==2 &&
                        site.NextYield(stock,now)==now+interval/2,"Preserve stored units and half interval");
                }
                Check(site.Collect(stock,now)==2 && site.Pending(stock,now+59)==0 &&
                    site.Collect(stock,now+60)==1 && site.Pending(stock,now+3660)==30,"Max level offline speed");
            }
        }

        static void Services()
        {
            var shop=TownSite.All[0];
            var radio=TownSite.All[2];
            var trade=TownSite.All[14];
            var bag=new LootBag();
            for(int i=0;i<bag.supplies.Length;i++)bag.supplies[i]=1000;
            Check(!shop.Upgrade(bag,0) && shop.Produce(bag,false).Length==0 &&
                radio.Produce(bag,false).Length==0 && !trade.Exchange(bag,0,new int[5],1),"Require repaired site");
            bag.townRepairs=(1<<20)-1;
            bag.townRepairs&=~(1<<11);
            Check(shop.Level(bag)==1 && shop.Produce(bag,true).Length==0,"Legacy level / locked recipe");
            bag.townRepairs|=1<<11;
            Check(shop.Produce(bag,true).Single()==1 && bag.supplies[Supplies.Stone]==995 &&
                bag.supplies[Supplies.Iron]==998 && bag.supplies[Supplies.Wood]==1000,"Stone recipe");
            Check(radio.Produce(bag,false).Length==1 && bag.supplies[Supplies.Food]==990 &&
                bag.supplies[Supplies.Water]==995,"Recruitment recipe");
            var start=(int[])bag.supplies.Clone();
            foreach(var site in TownSite.All.Where(s=>s.IsCore))
            {
                for(int level=1;level<5;level++)
                {
                    if(site==trade)Check(trade.TradePrice(bag,20270101)==6-level,"Rate per level");
                    var costs=site.UpgradeCost(level);
                    int last=costs.Last().item,old=bag.supplies[last];
                    bag.supplies[last]=0;
                    string before=JsonUtility.ToJson(bag);
                    Check(!site.Upgrade(bag,level) && before==JsonUtility.ToJson(bag),"Atomic upgrade");
                    bag.supplies[last]=old;
                    Check(site.Upgrade(bag,level) && !site.Upgrade(bag,level),"No stale confirmations");
                    bag=JsonUtility.FromJson<LootBag>(JsonUtility.ToJson(bag));
                    Check(site.Level(bag)==level+1,"Persist upgrades");
                }
                Check(!site.Upgrade(bag,5),"Level cap");
            }
            var used=start.Zip(bag.supplies,(a,b)=>a-b).ToArray();
            Check(used.Sum()==1155 && used[Supplies.Wood]==375 && used[Supplies.Stone]==225 &&
                used[Supplies.Iron]==225 && used[Supplies.Food]==150 && used[Supplies.Water]==150 &&
                used[24]==5 && used[23]==10 && used[25]==15 && TownSite.Progress(bag)==20,"Upgrade materials");
            bag.tradeLevel=4;
            int wood=bag.supplies[Supplies.Wood];
            Check(!trade.Exchange(bag,0,new[]{1,1,0,0,0},20270101) &&
                !trade.Exchange(bag,0,new[]{0,-1,3,0,0},20270101) && bag.tradeDiscountDay==0,"Invalid exchange");
            Check(trade.Exchange(bag,0,new[]{0,1,1,0,0},20270101) && bag.supplies[Supplies.Wood]==wood+1,"Mixed payment");
            Check(trade.Upgrade(bag,4),"Upgrade after discount");
            bag=JsonUtility.FromJson<LootBag>(JsonUtility.ToJson(bag));
            Check(trade.TradePrice(bag,20270101)==3 && trade.TradePrice(bag,20270102)==1 &&
                trade.Exchange(bag,0,new[]{0,0,0,0,1},20270102) && trade.TradePrice(bag,20270102)==3,"Daily discount");
            var random=UnityEngine.Random.state;
            try
            {
                UnityEngine.Random.InitState(816);
                foreach(int i in TownSite.Basic)bag.supplies[i]=200000;
                bag.cards.Clear();
                bag.shelters.Clear();
                for(int i=0;i<10000;i++){shop.Produce(bag,false);radio.Produce(bag,false);}
                Check(bag.shelters.Count==10000 && Math.Abs(bag.shelters.Count(v=>v==1)-6000)<200 &&
                    Math.Abs(bag.shelters.Count(v=>v==2)-3500)<200 && Math.Abs(bag.shelters.Count(v=>v==3)-500)<100,"Workshop odds");
                Check(Math.Abs(bag.cards.Count-12000)<200 && bag.cards.All(c=>c.level==1 && LootRules.Recruit(c.id)) &&
                    bag.cards.Select(c=>c.key).Distinct().Count()==bag.cards.Count &&
                    bag.cards.Select(c=>c.id).Distinct().Count()==5,"Recruit odds and identity");
                Debug.Log("Town rolls: "+string.Join(",",Enumerable.Range(1,3).Select(n=>bag.shelters.Count(v=>v==n)))+" / "+bag.cards.Count);
            }
            finally{UnityEngine.Random.state=random;}
        }

        public static void Run()
        {
            Rules();
            Production();
            Services();
            EditorSceneManager.OpenScene(HomeBuilder.Scene);
            var home=UnityEngine.Object.FindObjectOfType<HomeScene>();
            home.demo=true;
            home.Initialize();
            var hud=home.hud.transform;
            var cam=home.sceneCamera;
            var input=cam.GetComponent<Physics2DRaycaster>();
            void Click(string path)
            {
                var obj=hud.Find(path);
                Check(obj && obj.gameObject.activeInHierarchy,"Missing "+path);
                var button=obj.GetComponent<Button>();
                Check(button && button.interactable,"Disabled "+path);
                button.onClick.Invoke();
            }
            var rt=new RenderTexture(540,960,24);
            cam.targetTexture=rt;
            cam.orthographicSize=960;
            cam.transform.position=new Vector3(0,0,-100);
            void Shot(string name)
            {
                Canvas.ForceUpdateCanvases();
                if(SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null)return;
                cam.Render();
                var old=RenderTexture.active;
                RenderTexture.active=rt;
                var frame=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
                frame.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);
                frame.Apply();
                System.IO.File.WriteAllBytes("Logs/Town-"+name+".png",frame.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(frame);
                RenderTexture.active=old;
            }
            Shot("Home");
            var house=hud.Find("家园").GetComponent<RawImage>();
            var shelter=hud.Find("Shelter").GetComponent<RawImage>();
            var atlas=house.texture;
            var houseRect=house.uvRect;
            var homeMaterial=house.material;
            var homePosition=house.rectTransform.anchoredPosition;
            Click("家园");
            var map=hud.Find("Town/Map/Restored").GetComponent<TownMap>();
            Check(!input.enabled && map.texture && hud.Find("Town/Map/Ruins").GetComponent<RawImage>().texture,"Town layers");
            Shot("Start");
            Check(house.texture==atlas && shelter.texture==atlas && house.uvRect==houseRect &&
                house.rectTransform.anchoredPosition==homePosition && house.material!=homeMaterial,"Only change selection");
            var ui=typeof(HomeScene).GetField("warehouse",System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.NonPublic).GetValue(home);
            var fit=ui.GetType().GetMethod("Fit");
            void Resize(int height)
            {
                cam.targetTexture=null;
                UnityEngine.Object.DestroyImmediate(rt);
                rt=new RenderTexture(540,height,24);
                cam.targetTexture=rt;
                cam.orthographicSize=height;
                fit.Invoke(ui,new object[]{new Rect(0,0,540,height),2f});
                Canvas.ForceUpdateCanvases();
                var size=map.rectTransform.rect.size;
                Check(Mathf.Abs(size.y/size.x-1338f/982)<.001f,"Keep map aspect");
                Check(Mathf.Abs(map.rectTransform.TransformPoint(map.rectTransform.rect.min).y-
                    house.rectTransform.TransformPoint(house.rectTransform.rect.max).y)<.1f,"Map meets shared tabs");
            }
            Resize(1200);
            Shot("Tall");
            Resize(960);
            var progress=(RectTransform)hud.Find("Town/Map/Progress");
            var stock=(RectTransform)hud.Find("Resources/Stock");
            Check(progress.TransformPoint(progress.rect.max).y<=stock.TransformPoint(stock.rect.min).y+.1f,
                "Rebuild header stays below supply row");
            Click("Resources/Stock");
            Check(hud.Find("Inventory/建筑图纸等高级材料从 4 级战场开始掉落"),"Open materials from town");
            Click("Inventory/Back");
            Check(!input.enabled && map.gameObject.activeInHierarchy,"Town retains input after inventory");
            Canvas.ForceUpdateCanvases();
            for(int i=0;i<20;i++)
                Check(map.SiteAt(TownMap.Centers[i])==i+1,"Wrong lot "+(i+1));
            var raycaster=home.hud.GetComponent<GraphicRaycaster>();
            var pointer=new PointerEventData(UnityEngine.Object.FindObjectOfType<EventSystem>());
            var hits=new System.Collections.Generic.List<RaycastResult>();
            void TapSite(int id)
            {
                Canvas.ForceUpdateCanvases();
                var center=TownMap.Centers[id-1];
                var uv=new Vector2(center.x/TownMap.Width,1-(center.y-TownMap.Top)/TownMap.Height);
                pointer.position=cam.WorldToScreenPoint(map.rectTransform.TransformPoint(
                    Rect.NormalizedToPoint(map.rectTransform.rect,uv)));
                hits.Clear();
                raycaster.Raycast(pointer,hits);
                Check(hits.Count>0 && hits[0].gameObject==map.gameObject,"Town map receives taps over the board");
                pointer.pointerPressRaycast=hits[0];
                map.OnPointerClick(pointer);
            }
            TapSite(20);
            const string panel="Town/Dialog/Panel/";
            void CheckFrame()
            {
                Canvas.ForceUpdateCanvases();
                var plate=hud.Find("Town/Dialog/Panel").GetComponent<WorkbenchButtonPlate>();
                Check(plate,"Use a sliced town frame");
                var mesh=plate.canvasRenderer.GetMesh();
                var v=mesh.vertices;
                var uv=mesh.uv;
                Check(v.Length==16 && mesh.triangles.Length==54,"Nine panel sections");
                Check(Mathf.Abs(v[1].x-v[0].x-(v[4].y-v[0].y))<.01f &&
                    Mathf.Abs((uv[1].x-uv[0].x)*1024-192)<.01f &&
                    Mathf.Abs((uv[4].y-uv[0].y)*1536-192)<.01f,"Preserve panel corners");
            }
            CheckFrame();
            Check(hud.Find(panel+"基地大门与道路"),"Gate tap opens its preview");
            const string dialog="Confirmation/Rim/Dialog/";
            void CheckTownMap()=>Check(hud.Find("Town/Map").gameObject.activeInHierarchy &&
                !hud.Find("Town/Dialog") && !home.Confirmation.IsOpen,"Return to town after construction");
            Check(hud.Find(panel+"Repair") && !hud.Find(panel+"BuyMaterials"),"Repair directly");
            Shot("Gate");
            Click(panel+"Back");
            Click("Shelter");
            Check(input.enabled && !hud.Find("Town").gameObject.activeSelf,"Return to workbench");
            Check(house.material==homeMaterial && house.rectTransform.anchoredPosition==homePosition,"Restore selection");
            home.Loot.supplies[Supplies.Wood]=1;
            home.Loot.energy=49;
            Click("家园");
            Click("Town/Map/Progress");
            Click(panel+"Site 11");
            Click(panel+"Repair");
            Check(!hud.Find(dialog+"Confirm").GetComponent<Button>().interactable,"Cannot spend future repair reward");
            Click(dialog+"Cancel");
            Check(home.Loot.energy==49 && home.Loot.supplies[Supplies.Wood]==1,"No charge when short");
            home.Loot.energy=50;
            Shot("Confirm");
            Click(panel+"Repair");
            Click(dialog+"Confirm");
            Check(!hud.Find("Shop") && !input.enabled && home.Loot.energy==50,"Pay 50 then receive repair reward");
            CheckTownMap();
            Check(home.Loot.supplies[Supplies.Wood]==0 && TownSite.Progress(home.Loot)==1,"First repair");
            Shot("Fire");
            home.Loot.supplies[Supplies.Wood]=1;
            home.Loot.energy=450;
            Click("Town/Map/Progress");
            Click(panel+"Site 12");
            Click(panel+"Repair");
            string quote=hud.Find(dialog+"Message").GetComponent<Text>().text;
            Check(quote.Contains("木材 ×5") && quote.Contains("铁块 ×4") && quote.Contains("450 能量"),"Quote only missing materials");
            Shot("SawmillPurchase");
            Click(dialog+"Cancel");
            Check(home.Loot.energy==450 && home.Loot.supplies[Supplies.Wood]==1 && TownSite.Progress(home.Loot)==1,"Cancel purchase");
            Click(panel+"Repair");
            Click(dialog+"Confirm");
            Check(home.Loot.energy==0 && home.Loot.supplies[Supplies.Wood]==0 && home.Loot.supplies[Supplies.Iron]==0 &&
                TownSite.All[11].Restored(home.Loot),"Buy missing materials and repair in one step");
            CheckTownMap();
            for(int i=0;i<home.Loot.supplies.Length;i++)home.Loot.supplies[i]=200;
            for(int i=1;i<=20;i++)
            {
                if(i==11 || i==12)continue;
                Click("Town/Map/Progress");
                if(i==10){CheckFrame();Shot("List");}
                Click(panel+"Site "+i);
                Click(panel+"Repair");
                CheckTownMap();
                if(i==9)Shot("Half");
            }
            Click("Shelter");
            Click("家园");
            Check(TownSite.Progress(home.Loot)==20 && home.Loot.supplies[Supplies.Wild]==201,"Finished town");
            Shot("Harvest");
            int storedFood=home.Loot.supplies[Supplies.Food],storedWater=home.Loot.supplies[Supplies.Water];
            Click("Town/Map/Collect 5");
            Check(home.Loot.supplies[Supplies.Food]==storedFood+2 && home.Loot.supplies[Supplies.Water]==storedWater &&
                !hud.Find("Town/Map/Collect 5").gameObject.activeSelf,"Manually collect the terrace reward");
            TapSite(5);
            Check(home.Loot.supplies[Supplies.Food]==storedFood+2 && !hud.Find(panel+"Collect").GetComponent<Button>().interactable,"No duplicate harvest");
            Click(panel+"Upgrade");
            Shot("TerraceUpgrade");
            Click(panel+"Confirm");
            CheckTownMap();
            Check(home.Loot.terraceLevel==2 && home.Loot.supplies[Supplies.Water]==storedWater-5,"Upgrade terrace");
            storedWater-=5;
            Click("Town/Map/Progress");
            Click(panel+"Site 7");
            Shot("Well");
            Click(panel+"Upgrade");
            Click(panel+"Confirm");
            CheckTownMap();
            Check(home.Loot.wellLevel==2 && home.Loot.supplies[Supplies.Water]==storedWater,"Do not auto-collect");
            TapSite(7);
            Click(panel+"Collect");
            Check(home.Loot.supplies[Supplies.Water]==storedWater+2 &&
                !hud.Find("Town/Map/Collect 7").gameObject.activeSelf,"Collect water from list");
            CheckTownMap();
            Shot("Complete");
            home.Loot.wellUtc-=TownSite.Interval(2);
            TapSite(7);
            Click(panel+"Collect");
            Check(home.Loot.supplies[Supplies.Water]==storedWater+3,"Tap the well to collect a new unit");
            TapSite(1);
            CheckFrame();
            Shot("Workshop");
            Click(panel+"Stone");
            Click(panel+"Produce");
            Shot("Product");
            Click(panel+"Upgrade");
            Shot("Upgrade");
            Click(panel+"Confirm");
            Check(home.Loot.workshopLevel==2,"Workshop upgrade");
            CheckTownMap();
            TapSite(3);
            Click(panel+"Produce");
            Shot("Radio");
            Click(panel+"Back");
            TapSite(15);
            Click(panel+"Target 3");
            Click(panel+"Plus 0");
            Click(panel+"Plus 0");
            Click(panel+"Minus 0");
            for(int i=0;i<4;i++)Click(panel+"Plus 1");
            Shot("Trade");
            int food=home.Loot.supplies[Supplies.Food];
            Click(panel+"Exchange");
            Check(home.Loot.supplies[Supplies.Food]==food+1,"Trade receipt");
            Check(hud.Find("Resources/Stock/粮食/Value").GetComponent<Text>().text==(food+1).ToString(),"Refresh after trading");
            Click(panel+"Back");
            home.Loot.supplies[Supplies.Food]=0;
            home.Loot.energy=1000;
            TapSite(3);
            Click(panel+"Produce");
            Click(dialog+"Confirm");
            Check(home.Loot.energy==500,"Recruit with missing food");
            Click(panel+"Upgrade");
            Click(panel+"Confirm");
            Click(dialog+"Confirm");
            Check(home.Loot.energy==0 && home.Loot.radioLevel==2,"Buy food and immediately upgrade");
            CheckTownMap();
            TapSite(3);
            Click(panel+"GetMaterial");
            Check(!hud.Find(panel+"Plus 3") && hud.Find(panel+"Target 3"),"Shortcut targets missing food");
            Click(panel+"Back");
            Click("Shelter");
            home.Loot.energy=1500;
            home.Loot.supplies[Supplies.CoreStart]=0;
            for(int i=Supplies.Blueprint;i<Supplies.Wild;i++)home.Loot.supplies[i]=0;
            Click("Special shelters/光");
            Click(dialog+"Confirm");
            Shot("CorePurchase");
            Click(dialog+"Confirm");
            Check(home.Loot.energy==0 && home.Loot.shelterRanks[0]==1 &&
                home.Loot.supplies[Supplies.CoreStart]==0,"Unlock with five advanced materials and a core");
            cam.targetTexture=null;
            UnityEngine.Object.DestroyImmediate(rt);
            Debug.Log("Town repairs and UI checks passed");
        }
    }
}
