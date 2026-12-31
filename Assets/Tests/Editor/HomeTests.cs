using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEditor.SceneManagement;
using System.Collections.Generic;
using System.Linq;

namespace Sanctuary.Home.Editor
{
    public static class HomeTests
    {
        static void Check(bool ok,string reason) { if(!ok) throw new Exception(reason); }
        const string FormationKey = "Shelter.Formation.v1";

        public static void Run()
        {
            bool hadFormation=PlayerPrefs.HasKey(FormationKey);
            string previous=PlayerPrefs.GetString(FormationKey);
            bool all=World.Expedition.EditorAllHeroes;
            try
            {
                World.Expedition.EditorAllHeroes=false;
                PlayerPrefs.DeleteKey(FormationKey);
                RunIsolated();
            }
            finally
            {
                World.Expedition.EditorAllHeroes=all;
                if(hadFormation)PlayerPrefs.SetString(FormationKey,previous);
                else PlayerPrefs.DeleteKey(FormationKey);
                PlayerPrefs.Save();
            }
        }

        static void RunIsolated()
        {
            EditorSceneManager.OpenScene(HomeBuilder.Scene);
            var scene=UnityEngine.Object.FindObjectOfType<HomeScene>();
            scene.demo=true; // Exercise unlocks without reading or changing player progress.
            scene.Initialize();
            Check(scene.cityBattles,"City is default");
            World.Expedition.Open(scene,1);
            var cityTrip=UnityEngine.Object.FindObjectOfType<World.Expedition>();
            cityTrip.Deploy();
            Check(cityTrip.CityField && cityTrip.CityField.Map && cityTrip.Combat.enemies.Count==4,"City deployment");
            Check(cityTrip.Combat.enemies.All(f=>cityTrip.CityField.Free(f.Pos)),"Open enemy spawns");
            cityTrip.Step(Vector2.right,.2f);
            Check(cityTrip.Combat.party.All(f=>cityTrip.CityField.Free(f.Pos)),"City party movement");
            cityTrip.ReturnHome();
            scene.cityBattles=false; // Retain the original regional terrain regression checks.
            var b=scene.Board;
            Check(!scene.bubble.gameObject.activeSelf,"Closed initially");
            scene.Tap(11);
            Check(scene.bubble.gameObject.activeSelf && scene.bubble.GetComponentsInChildren<UnityEngine.UI.Button>(true).Single()==scene.enter,"Only entry action");
            Check(b.Selected==11 && b.Levels[12]==2,"Tap only selects");
            var cam=scene.sceneCamera;
            cam.orthographicSize=960;
            cam.transform.position=new Vector3(0,0,-100);
            var rt=new RenderTexture(540,960,24);
            cam.targetTexture=rt;
            void Capture(string name)
            {
                Canvas.ForceUpdateCanvases();
                cam.Render();
                RenderTexture.active=rt;
                var t=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
                t.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);
                t.Apply();
                System.IO.File.WriteAllBytes("Logs/"+name+".png",t.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(t);
                RenderTexture.active=null;
            }
            Capture("selection");
            scene.Tap(11);
            Check(scene.shelters.Take(5).All(sprite=>sprite && sprite.texture.name=="ShelterMiniatures"),"All five miniatures");
            Check(scene.slots.All(s=>s.shadow.enabled==(b.Levels[s.index]>0)),"Only occupied sockets cast shadows");
            Capture("warehouse");
            var pane=scene.hud.transform.Find("Rain on glass").GetComponent<UnityEngine.UI.RawImage>();
            Check(!pane.raycastTarget && pane.material.shader.isSupported,"Glass does not intercept taps");
            pane.material.SetFloat("_PreviewTime",1.3f);
            Capture("window-rain");
            pane.material.SetFloat("_PreviewTime",-1);
            var buddy=scene.GetComponent<RadioBuddy>();
            var music=scene.GetComponent<AudioSource>();
            var portrait=scene.hud.transform.Find("Radio buddy").GetComponent<UnityEngine.UI.RawImage>();
            Check(music.clip && music.loop && music.clip.length>47 && !portrait.raycastTarget &&
                portrait.material.shader.isSupported,"Home radio and animated portrait");
            bool listening=buddy.Listening;
            var radioButton=scene.hud.transform.Find("Radio").GetComponent<UnityEngine.UI.Button>();
            radioButton.onClick.Invoke();
            Check(buddy.Listening!=listening,"Radio toggle");
            radioButton.onClick.Invoke();
            buddy.Pose(1.71f,1.71f,1);
            Check(portrait.material.GetVector("_Pose").z<.1f,"Blink");
            buddy.Pose(3,3,1);
            Check(portrait.material.GetVector("_Pose").x<0,"Look left");
            buddy.Pose(7,7,1);
            Check(portrait.material.GetVector("_Pose").x>.5f,"Look right");
            var initial=scene.resources;
            var bar=scene.hud.transform.Find("Resources");
            string Value(string field)=>bar.Find(field+"/Value").GetComponent<UnityEngine.UI.Text>().text;
            var fill=(RectTransform)bar.Find("Experience/Fill");
            scene.resources=new HomeResources {level=7,experience=25,experienceRequired=100,
                stamina=8,staminaMax=90,coins=987654,diamonds=45};
            scene.RefreshResources();
            Check(Value("Level")=="7" && Value("Stamina")=="8/90" &&
                Value("Coins")=="987,654" && Value("Diamonds")=="45" &&
                Mathf.Approximately(fill.rect.width,37.5f),"Dynamic resource values");
            Capture("resources");
            scene.resources.experience=200;
            scene.RefreshResources();
            Check(fill.rect.width==150,"Experience capped");
            scene.resources.experience=0;
            scene.resources.experienceRequired=0;
            scene.RefreshResources();
            Check(fill.rect.width==0,"Empty experience");
            scene.resources=initial;
            scene.RefreshResources();
            var special=scene.hud.transform.Find("Special shelters");
            Check(special.gameObject.activeSelf && !scene.UnlockShelter("无"),"Only elemental shelters");
            foreach(char element in "光暗金木水火土")
            {
                var tile=special.Find(element.ToString());
                var building=tile.Find("Building").GetComponent<UnityEngine.UI.RawImage>();
                var padlock=tile.Find("Lock").GetComponent<UnityEngine.UI.RawImage>();
                Check(building.texture && building.color.maxColorComponent<1 && padlock.enabled,"Locked silhouette");
                Check(scene.UnlockShelter(element.ToString()) && !scene.UnlockShelter(element.ToString()),"Unlock once");
                Check(building.color==Color.white && !padlock.enabled,"Reveal original art");
                if(element=='金') Capture("special-partial");
            }
            Capture("special-unlocked");
            scene.Tap(11);
            Check(special.gameObject.activeSelf,"Selection keeps elemental row visible");
            void Click(string path) => scene.hud.transform.Find(path).GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
            Click("Heroes");
            var gallery=scene.hud.transform.Find("Hero gallery");
            Check(gallery.gameObject.activeSelf && !cam.GetComponent<Physics2DRaycaster>().enabled,"Gallery blocks board");
            Capture("gallery");
            Click("Hero gallery/Next");
            Click("Hero gallery/Card 0");
            Check(gallery.Find("Detail").gameObject.activeSelf &&
                gallery.Find("Detail/Portrait").GetComponent<UnityEngine.UI.RawImage>().texture,"Detail texture");
            Capture("portrait");
            Click("Hero gallery/Detail");
            Click("Hero gallery/Back");
            Check(!gallery.gameObject.activeSelf && cam.GetComponent<Physics2DRaycaster>().enabled &&
                b.Selected==11 && b.Level==2,"Return preserves selection");
            var origin = scene.slots[11];
            var adjacent = scene.slots[12];
            Check(origin.shadow.enabled && origin.house.transform.localPosition.y > 30 &&
                adjacent.shadow.enabled && origin.shadow.color.a<adjacent.shadow.color.a && adjacent.house.transform.localPosition.y == 9,"Only selected lifts");
            Check(scene.slots.Count(s => s.border.enabled)==1,"Single selection");
            scene.Tap(0);
            Check(origin.shadow.enabled && origin.house.transform.localPosition.y == 9 &&
                !origin.border.enabled && scene.slots[0].border.enabled,"Transfer selection");
            scene.Tap(11);
            Physics2D.SyncTransforms();
            foreach (var s in scene.slots)
                Check(Physics2D.OverlapPoint(s.transform.position)==s.GetComponent<BoxCollider2D>(),"Cell "+s.index);
            // Use the actual physics and canvas raycasters, including their layer filters.
            var events=UnityEngine.Object.FindObjectOfType<EventSystem>();
            var pointer=new PointerEventData(events);
            var hits=new List<RaycastResult>();
            pointer.position=cam.WorldToScreenPoint(scene.slots[11].transform.position);
            cam.GetComponent<Physics2DRaycaster>().Raycast(pointer,hits);
            Check(hits.Any(h=>h.gameObject == scene.slots[11].gameObject),"Sprite pointer");
            hits.Clear();
            pointer.position=cam.WorldToScreenPoint(scene.enter.transform.position);
            scene.hud.GetComponent<UnityEngine.UI.GraphicRaycaster>().Raycast(pointer,hits);
            Check(hits.Any(h=>h.gameObject==scene.enter.gameObject),"Button pointer");
            Vector2 At(int i) => cam.WorldToScreenPoint(scene.slots[i].transform.position);
            void Begin(int i)
            {
                pointer.position=At(i);
                pointer.eligibleForClick=true;
                scene.slots[i].OnBeginDrag(pointer);
                Check(!pointer.eligibleForClick && b.Moving && !scene.bubble.gameObject.activeSelf,"Begin drag");
            }
            void Drop(int i, Vector2 point)
            {
                pointer.position=point;
                scene.slots[i].OnEndDrag(pointer);
                Check(!b.Moving && !scene.draggedHouse.enabled && !scene.bubble.gameObject.activeSelf,"Drop cleanup");
            }
            var trash=scene.hud.transform.Find("Trash");
            var dialog=scene.hud.transform.Find("Confirmation");
            var confirm=dialog.Find("Rim/Dialog/Confirm").GetComponent<UnityEngine.UI.Button>();
            var cancel=dialog.Find("Rim/Dialog/Cancel").GetComponent<UnityEngine.UI.Button>();
            Check(!trash.gameObject.activeSelf && !scene.Confirmation.IsOpen,"No idle trash");
            var binPoint=(Vector2)cam.WorldToScreenPoint(trash.position);
            Begin(11);
            Check(trash.gameObject.activeSelf,"Show trash during drag");
            pointer.position=binPoint;
            origin.OnDrag(pointer);
            Capture("trash");
            Drop(11,binPoint);
            Check(!trash.gameObject.activeSelf && scene.Confirmation.IsOpen && b.Levels[11]==2,"Ask before removal");
            Capture("delete-confirm");
            hits.Clear();
            pointer.position=cam.WorldToScreenPoint(confirm.transform.position);
            scene.hud.GetComponent<UnityEngine.UI.GraphicRaycaster>().Raycast(pointer,hits);
            Check(hits.First().gameObject==confirm.gameObject,"Confirmation receives taps");
            scene.Tap(5);
            scene.BeginDrag(5,9,At(5));
            Check(!b.Moving && b.Selected==-1,"Modal blocks board");
            cancel.onClick.Invoke();
            Check(!scene.Confirmation.IsOpen && b.Levels[11]==2,"Cancel keeps card");
            Begin(11);
            pointer.position=At(10);
            origin.OnDrag(pointer);
            Check(!origin.house.enabled && !origin.shadow.enabled && scene.draggedHouse.enabled && scene.slots[7].border.enabled && scene.slots[7].border.color.g==HomeScene.Green.g && scene.slots[7].border.color.a>scene.slots[6].border.color.a,"Drag ghost");
            Check(scene.slots[6].plusH.enabled && scene.slots[6].border.enabled,"Highlight empty drop targets");
            Capture("moving");
            Drop(11,At(11));
            Check(b.Levels[11]==2,"Same slot cancels");
            Begin(11);
            Drop(11,At(0));
            Check(b.Levels[11]==5 && b.Levels[0]==2,"Swap different levels");
            Begin(0);
            Drop(0,At(11));
            Check(b.Levels[11]==2 && b.Levels[0]==5,"Swap back");
            Begin(11);
            Drop(11,new Vector2(-50,-50));
            Check(b.Levels[11]==2,"Outside");
            Begin(11);
            Drop(11,At(10));
            Check(b.Levels[11]==0 && b.Levels[10]==2 && b.Levels[12]==2,"Single move");
            Begin(10);
            Drop(10,At(11));
            Check(b.Levels[11]==2 && b.Levels[12]==2,"No auto merge");
            scene.Tap(24);
            Check(scene.bubble.rectTransform.anchoredPosition.x+scene.bubble.rectTransform.rect.width/2<=510,"Edge");
            Capture("edge");
            scene.Tap(0);
            Check(scene.bubble.rectTransform.anchoredPosition.x-scene.bubble.rectTransform.rect.width/2 >= -510,"Left edge");
            Capture("left");
            Check(scene.slots[5].house.color.a < .5f && !scene.slots[5].badge.enabled &&
                !scene.slots[6].plusH.enabled && scene.slots[9].badge.enabled,"Only fade covered artwork");
            scene.Tap(23);
            Check(scene.slots[5].house.color.a == 1 && scene.slots[5].badge.enabled &&
                !scene.slots[6].plusH.enabled && !scene.slots[6].border.enabled,"Restore empty metal socket");
            Check(!scene.bubble.gameObject.activeSelf,"Empty dismisses");
            Begin(12);
            pointer.position=At(11);
            adjacent.OnDrag(pointer);
            Check(scene.preview.enabled && scene.preview.sprite==scene.shelters[2],"Hover previews upgrade");
            Capture("merge-preview");
            Drop(12,At(11));
            Check(b.Levels[11]==3 && b.Levels[12]==0 && b.Levels[7]==2 && b.Levels.Count(v=>v>0)==11,"Merge only dragged pair at destination");
            scene.Tap(11);
            Capture("merged");
            scene.enter.onClick.Invoke();
            var trip=UnityEngine.Object.FindObjectOfType<World.Expedition>();
            Check(trip && trip.Level==3 && trip.Selection.SequenceEqual(new[]{0}),"Initial hero and difficulty");
            trip.Toggle(0);
            trip.Deploy();
            Check(!trip.Exploring,"Empty party blocked");
            trip.Toggle(0);
            trip.Deploy();
            Check(trip.Exploring,"Deploy");
            var worldCamera=trip.GetComponentInChildren<Camera>();
            float originalSize=Mathf.Max(9.6f*Mathf.Sin(55*Mathf.Deg2Rad),5.4f/worldCamera.aspect);
            Check(Mathf.Approximately(worldCamera.orthographicSize,1.6f*originalSize),"World view scale 1.6");
            var stick=trip.GetComponentInChildren<World.WorldStick>();
            var touch=new PointerEventData(events){pointerId=1,position=new Vector2(125,210)};
            stick.OnPointerDown(touch);
            Check(!stick.pad.gameObject.activeSelf && stick.Value==Vector2.zero,"Tap stays hidden");
            stick.OnPointerUp(touch);
            touch.position=new Vector2(380,320);
            stick.OnPointerDown(touch);
            touch.position+=Vector2.right*150;
            stick.OnDrag(touch);
            Check(stick.pad.gameObject.activeSelf && stick.Value.x>0 && stick.Value.y==0,"Drag from new origin");
            stick.OnPointerUp(new PointerEventData(events){pointerId=2});
            Check(stick.Value.x>0,"Ignore second finger");
            stick.OnPointerUp(touch);
            Check(!stick.pad.gameObject.activeSelf && stick.Value==Vector2.zero,"Release hides and stops");
            var hero=trip.GetComponentsInChildren<StickmanSkin>().Single(s=>s.ModelType==StickmanType.Hero);
            Check(hero.Skin==StickmanSkin.Style.Original,"Default skin");
            var blocks=trip.GetComponentsInChildren<StickmanSkin>().Where(s=>s.ModelType==StickmanType.Block).ToArray();
            Check(blocks.Length==4 && blocks.All(s=>Mathf.Abs(s.transform.position.x)>54 ||
                Mathf.Abs(s.transform.position.z)>48),"Outside spawns");
            float distance=blocks[0].transform.position.magnitude;
            trip.Step(Vector2.zero,.25f);
            Check(blocks[0].transform.position.magnitude<distance,"Chase");
            float speed=trip.Speed, interval=trip.Interval;
            var solo=trip.Combat.party[0];
            var zombie=trip.Combat.enemies[0];
            zombie.body.position=Vector3.right*2.5f;
            trip.Step(Vector2.zero,.35f);
            Check(zombie.Ratio<1,"Default punch connects");
            solo.hp=1;
            solo.cooldown=5;
            zombie.body.position=Vector3.right;
            trip.Step(Vector2.zero,.05f);
            Check(!trip.Exploring && trip.Combat.party.Count==0 && !stick.gameObject.activeSelf,"Defeat");
            trip.ReturnHome();
            Check(scene.gameObject.activeSelf && scene.Board==b,"Warehouse retained");
            World.Expedition.Open(scene,1);
            trip=UnityEngine.Object.FindObjectOfType<World.Expedition>();
            var ground=trip.transform.Find("Quad");
            var meadow=ground.GetComponent<Renderer>().sharedMaterial;
            Check(meadow.shader.name=="Sanctuary/Meadow" && meadow.mainTexture &&
                !ground.GetComponent<Collider>().enabled,"Flat level one meadow");
            trip.Deploy();
            Check(trip.Exploring,"Meadow deployment");
            var decor=trip.GetComponentInChildren<World.MeadowScenery>();
            Check(decor && decor.Circles.Count>0,"Scenery footprints");
            var closest=decor.Circles.OrderBy(c=>new Vector2(c.x,c.y).magnitude-c.z).First();
            var center=new Vector3(closest.x,0,closest.y);
            var heroStart=trip.Combat.party[0].Pos;
            var blocked=decor.Move(heroStart,center*2,trip.Combat.party,new Vector2(53,47));
            Check(Mathf.Abs(Vector3.Distance(blocked,center)-closest.z)<.01f,"Swept contact at visible rim");
            var pursuit=decor.Move(heroStart,center);
            Check(Vector3.Distance(pursuit,center)>=closest.z,"Pursuer respects scenery");
            trip.ReturnHome();
            for(int level=2;level<=4;level++)
            {
                World.Expedition.Open(scene,level);
                trip=UnityEngine.Object.FindObjectOfType<World.Expedition>();
                trip.Deploy();
                var region=trip.GetComponentInChildren<World.MeadowScenery>();
                var groundMaterial=trip.transform.Find("Quad").GetComponent<Renderer>().sharedMaterial;
                Check(groundMaterial.GetFloat("_WorldLevel")==level && region.Level==level &&
                    region.Circles.Count>0,"Regional scenery and ground "+level);
                trip.ReturnHome();
            }
            scene.previewAllHeroes=true;
            World.Expedition.Open(scene,5);
            trip=UnityEngine.Object.FindObjectOfType<World.Expedition>();
            Check(trip.Speed>speed && trip.Interval<interval,"Difficulty");
            var field=trip.transform.Find("Quad");
            var surface=field.GetComponent<Renderer>().sharedMaterial;
            Check(surface.GetFloat("_WorldLevel")==5 && surface.mainTexture &&
                surface.GetVector("_HalfSize")==new Vector4(World.Expedition.Width/2,World.Expedition.Depth/2,0,0) &&
                field.localScale.x>World.Expedition.Width && field.localScale.y>World.Expedition.Depth,
                "Ash field covers the world and camera margins");
            for(int i=1;i<6;i++) trip.Toggle(i);
            Check(trip.Selection.Count==5,"Team limit");
            trip.Toggle(2);
            trip.Toggle(5);
            Check(trip.Selection.SequenceEqual(new[]{0,1,3,4,5}),"Swap hero");
            var strip=trip.GetComponentInChildren<UnityEngine.UI.ScrollRect>();
            Check(strip.horizontal && !strip.vertical && strip.inertia && strip.content.childCount==36,"Scrollable roster");
            Check(trip.transform.Find("Formation").GetComponentsInChildren<StickmanSkin>().Length==5,"Preview all selected");
            var order=strip.content.Cast<RectTransform>().OrderBy(c=>c.anchoredPosition.x).Take(5);
            Check(order.Select(t=>t.name).SequenceEqual(trip.Selection.Select(i=>"Hero "+i)),"Selected first");
            Canvas.ForceUpdateCanvases();
            var drag=new PointerEventData(events){position=strip.transform.position};
            strip.OnBeginDrag(drag);
            drag.position+=Vector2.left*160;
            strip.OnDrag(drag);
            strip.OnEndDrag(drag);
            Check(strip.content.anchoredPosition.x<0 && trip.Selection.Count==5,"Swipe without selecting");
            trip.Toggle(0);
            trip.Toggle(0);
            trip.Deploy();
            var party=trip.GetComponentsInChildren<StickmanSkin>().Where(s=>s.ModelType==StickmanType.Hero).ToArray();
            var before=party.Select(s=>s.transform.position).ToArray();
            trip.Step(Vector2.right,.5f);
            Check(party.Length==5 && party.Select((s,i)=>s.transform.position-before[i]).All(v=>v==Vector3.right*3),"Formation");
            for(int i=0;i<14;i++) trip.Step(Vector2.one.normalized,1);
            Check(party.All(s=>s.transform.position.x<54 && s.transform.position.z<48),"Bounds");
            Check(trip.Combat.enemies.Count<=trip.Capacity && trip.Combat.enemies.Count>0,"Population limit");
            trip.ReturnHome();
            World.Expedition.Open(scene,1);
            trip=UnityEngine.Object.FindObjectOfType<World.Expedition>();
            Check(trip.Selection.SequenceEqual(new[]{1,3,4,5,0}),"Restore deployment order across levels");
            Check(trip.transform.Find("Formation").GetComponentsInChildren<StickmanSkin>().Length==5,"Restore preview");
            foreach(int index in trip.Selection.ToArray())trip.Toggle(index);
            trip.Deploy();
            trip.ReturnHome();
            scene.previewAllHeroes=false;
            scene.extraHeroIds=new[]{1005,1006};
            World.Expedition.Open(scene,2);
            trip=UnityEngine.Object.FindObjectOfType<World.Expedition>();
            Check(trip.Selection.Select(i=>trip.roster[i].id).SequenceEqual(new[]{1005,1006,1001}),
                "Empty deployment preserves saved IDs and unavailable heroes are skipped");
            trip.Toggle(0);
            trip.ReturnHome();
            Check(PlayerPrefs.GetString(FormationKey)=="1002,1004,1005,1006,1001","Cancel preserves last deployment");
            PlayerPrefs.SetString(FormationKey,"bad,9999,1006,1006,1005");
            World.Expedition.Open(scene,2);
            trip=UnityEngine.Object.FindObjectOfType<World.Expedition>();
            Check(trip.Selection.SequenceEqual(new[]{2,1}),"Ignore invalid and duplicate IDs");
            trip.ReturnHome();
            Begin(11);
            Drop(11,binPoint);
            Check(scene.Confirmation.IsOpen && b.Levels[11]==3,"Reopen with upgraded shelter");
            confirm.onClick.Invoke();
            Check(!scene.Confirmation.IsOpen && b.Levels[11]==0 && scene.capacity.text=="10 / 25","Delete and refresh");
            int callbacks=0;
            scene.Confirmation.Show("确认","测试",()=>callbacks++);
            confirm.onClick.Invoke();
            confirm.onClick.Invoke();
            Check(callbacks==1 && !scene.Confirmation.IsOpen,"Dialog reused without stale actions");
            for(int i=0;i<b.Levels.Length;i++)
                if(b.Levels[i]>0)b.Remove(i,b.Levels[i]);
            scene.Refresh();
            var starter=scene.hud.transform.Find("Starter");
            Check(starter.gameObject.activeSelf,"Offer starter after last deletion");
            starter.GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
            Check(!starter.gameObject.activeSelf && b.Levels[12]==1 && scene.capacity.text=="1 / 25","Resume from empty board");
            var last=new ShelterBoard(new int[25]);
            Check(last.RestoreStarter() && !last.RestoreStarter() && last.Remove(12,1) && last.Empty,"Starter only on empty board");
            var a=new int[25];
            a[4]=a[5]=a[10]=a[16]=1;
            var other=new ShelterBoard(a);
            other.Select(5);
            other.StartMove();
            Check(other.Place(16) && other.Levels[5]==0 && other.Levels[16]==2 && other.Levels[10]==1,"Merge distant pair");
            for(int n=1;n<=15;n++)
            {
                Check(scene.shelters[n-1].name=="Shelter"+n,"Sprite order "+n);
                if(n==15)break;
                var pair=new ShelterBoard(new int[25]);
                pair.Levels[1]=pair.Levels[2]=n;
                pair.Select(1);
                pair.StartMove();
                Check(pair.Place(2) && pair.Level==n+1 && pair.Levels[1]==0,"Upgrade level "+n);
            }
            for(int i=0;i<25;i++)b.Levels[i]=i>=5 && i<20?i-4:0;
            scene.Refresh();
            Capture("shelters-15");
            for(int i=17;i<=19;i++)
            {
                var mat=scene.slots[i].house.sharedMaterial;
                Check(mat.shader.isSupported && mat.GetFloat("_Tier")==i-4,"Animated level "+(i-4));
                mat.SetFloat("_Phase",.85f);
            }
            Capture("shelters-phase");
            Begin(18);
            Check(scene.draggedHouse.sharedMaterial.GetFloat("_Tier")==14,"Flight while dragging");
            Drop(18,At(18));
            scene.Tap(19);
            Check(scene.title.text.Contains("恒星王座") && scene.hint.text.Contains("最高"),"Max title");
            scene.enter.onClick.Invoke();
            trip=UnityEngine.Object.FindObjectOfType<World.Expedition>();
            Check(trip.Level==15 && trip.Interval>0 && trip.Interval<1.1f,"Max difficulty");
            trip.Deploy();
            Check(trip.Exploring && trip.Combat.enemies.All(e=>e.level==15) && trip.Combat.enemies.Count>0,"Max expedition");
            trip.ReturnHome();
            var full=new ShelterBoard(Enumerable.Repeat(15,25).ToArray());
            full.Select(0);
            full.StartMove();
            Check(full.Moving && !full.Place(1) && full.Levels.All(v=>v==15),"Keep both max levels");
            full.Levels[1]=full.Levels[23]=14;
            Check(full.Place(1) && full.Levels[0]==14 && full.Levels[1]==15,"Swap on full board");
            full.Select(0);
            full.StartMove();
            Check(full.Place(23) && full.Levels[0]==0 && full.Levels[23]==15,"Merge on full board");
            cam.targetTexture=null;
            rt.Release();
            Debug.Log("HOME TESTS PASSED");
        }

        public static void GenerateAndRun()
        {
            HomeBuilder.Generate();
            Run();
        }
    }
}




