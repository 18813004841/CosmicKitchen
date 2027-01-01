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
            Check(bag.energy==351 && bag.supplies[Supplies.Food]==10 && bag.supplies[Supplies.Water]==2 &&
                bag.supplies[24]==2 && bag.supplies[23]==1 && bag.supplies[2]==2 && bag.supplies[Supplies.Key]==1 &&
                bag.supplies[Supplies.Scanner]==1 && bag.supplies[Supplies.Map]==2 && bag.supplies[Supplies.Magnet]==2,"Repair rewards");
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
            Check(used.Sum()==693 && used[Supplies.Wood]==225 && used[Supplies.Stone]==75 &&
                used[Supplies.Iron]==150 && used[Supplies.Food]==150 && used[Supplies.Water]==75 &&
                used[24]==3 && used[23]==6 && used[25]==9 && TownSite.Progress(bag)==20,"Upgrade materials");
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
                var frame=new Texture2D(540,960,TextureFormat.RGB24,false);
                frame.ReadPixels(new Rect(0,0,540,960),0,0);
                frame.Apply();
                System.IO.File.WriteAllBytes("Logs/Town-"+name+".png",frame.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(frame);
                RenderTexture.active=old;
            }
            Shot("Home");
            Click("家园");
            var map=hud.Find("Town/Map/Restored").GetComponent<TownMap>();
            Check(!input.enabled && map.texture && hud.Find("Town/Map/Ruins").GetComponent<RawImage>().texture,"Town layers");
            Shot("Start");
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
            var gate=TownMap.Centers[19];
            var uv=new Vector2(gate.x/TownMap.Width,1-(gate.y-TownMap.Top)/TownMap.Height);
            pointer.position=cam.WorldToScreenPoint(map.rectTransform.TransformPoint(
                Rect.NormalizedToPoint(map.rectTransform.rect,uv)));
            raycaster.Raycast(pointer,hits);
            Check(hits.Count>0 && hits[0].gameObject==map.gameObject,"Town map receives taps over the board");
            pointer.pointerPressRaycast=hits[0];
            map.OnPointerClick(pointer);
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
            Check(!hud.Find(panel+"Repair").GetComponent<Button>().interactable,"Insufficient materials");
            Shot("Gate");
            Click(panel+"Back");
            Click("Town/Navigation/Shelter");
            Check(input.enabled && !hud.Find("Town").gameObject.activeSelf,"Return to workbench");
            home.Loot.supplies[Supplies.Wood]=2;
            Click("家园");
            Click("Town/Map/Repair 11");
            Shot("Confirm");
            Click(panel+"Repair");
            Click(panel+"Back");
            Check(home.Loot.supplies[Supplies.Wood]==0 && TownSite.Progress(home.Loot)==1,"First repair");
            Shot("Fire");
            for(int i=0;i<home.Loot.supplies.Length;i++)home.Loot.supplies[i]=200;
            for(int i=1;i<=20;i++)
            {
                if(i==11)continue;
                Click("Town/Map/Progress");
                if(i==10){CheckFrame();Shot("List");}
                Click(panel+"Site "+i);
                Click(panel+"Repair");
                Click(panel+"Back");
                if(i==9)Shot("Half");
            }
            Click("Town/Navigation/Shelter");
            Click("家园");
            Check(TownSite.Progress(home.Loot)==20 && home.Loot.supplies[Supplies.Wild]==201,"Finished town");
            Shot("Complete");
            Click("Town/Map/Repair 1");
            CheckFrame();
            Shot("Workshop");
            Click(panel+"Stone");
            Click(panel+"Produce");
            Shot("Product");
            Click(panel+"Upgrade");
            Shot("Upgrade");
            Click(panel+"Confirm");
            Check(home.Loot.workshopLevel==2,"Workshop upgrade");
            Click(panel+"Back");
            Click("Town/Map/Repair 3");
            Click(panel+"Produce");
            Shot("Radio");
            Click(panel+"Back");
            Click("Town/Map/Repair 15");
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
            Click("Town/Map/Repair 3");
            Click(panel+"GetMaterial");
            Check(!hud.Find(panel+"Plus 3") && hud.Find(panel+"Target 3"),"Shortcut targets missing food");
            Click(panel+"Back");
            Click("Town/Navigation/Shelter");
            cam.targetTexture=null;
            UnityEngine.Object.DestroyImmediate(rt);
            Debug.Log("Town repairs and UI checks passed");
        }
    }
}
