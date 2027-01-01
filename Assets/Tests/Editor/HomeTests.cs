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

        static void CheckWorkshopInsets(Transform panel,string button)
        {
            var frame=panel.Find("Workshop").GetComponent<BackpackFrame>();
            var header=(RectTransform)panel.Find("Header");
            var control=(RectTransform)panel.Find(button);
            var screen=new Vector2(1080,2376);
            var safe=Rect.MinMaxRect(0,84,1080,2125);
            frame.Fit(safe,screen);
            Canvas.ForceUpdateCanvases();
            var bounds=frame.canvasRenderer.GetMesh().bounds;
            var sky=panel.Find("Rain sky").GetComponent<UnityEngine.UI.RawImage>();
            Check(sky.enabled && sky.texture && sky.rectTransform.anchoredPosition.y+
                sky.rectTransform.rect.yMax>=screen.y-safe.center.y && bounds.min.y<=-safe.center.y &&
                Mathf.Approximately(bounds.max.y,960),"Extend sky without stretching the workshop");
            float gap=safe.height*.5f-control.anchoredPosition.y-control.rect.height*.5f;
            Check(gap>=0 && gap<=30 && header.anchoredPosition.y>60,"Header follows the safe top");
            frame.Fit(new Rect(0,0,1080,1920),new Vector2(1080,1920));
            Check(header.anchoredPosition==Vector2.zero && !sky.enabled,"Reset header on standard screens");
            frame.Fit(Screen.safeArea,new Vector2(Screen.width,Screen.height));
        }

        static void CheckCityPopulation(World.Expedition trip)
        {
            var city=trip.CityField;
            var occupants=new int[city.Lots.Count];
            foreach(var spawn in city.Encounters)
            {
                Check(city.Free(spawn.position),"Spawn in a wall");
                if(spawn.lotIndex>=0)occupants[spawn.lotIndex]++;
            }
            for(int i=0;i<occupants.Length;i++)
            {
                int type=city.Lots[i].type;
                if(type<City.CityPlan.BuildingCount && City.CityPlan.Size(type)>=2)
                    Check(occupants[i]>0,"Empty large building");
            }
            var active=trip.Combat.enemies.ToArray();
            Check(active.All(e=>!e.alert),"Starting safe zone");
            Check(active.All(e=>city.Encounters.Any(s=>s.lotIndex<0 && s.position==e.Pos)),
                "Unexplored indoor enemies must stay out of combat");
            foreach(var spawn in city.Encounters.Where(s=>s.lotIndex<0))
            {
                Check((spawn.position-city.StartPoint).sqrMagnitude>=100,"Outdoor safe zone");
                foreach(var lot in city.Lots)
                {
                    if(lot.type>=City.CityPlan.BuildingCount)continue;
                    var offset=new Vector2(spawn.position.x,spawn.position.z)-lot.center;
                    Check(Mathf.Abs(Vector2.Dot(offset,lot.right))>lot.half.x ||
                          Mathf.Abs(Vector2.Dot(offset,lot.Back))>lot.half.y,"Outdoor spawn inside house");
                }
            }
            trip.Step(Vector2.zero,5);
            Check(trip.Combat.enemies.SequenceEqual(active),"No timed reinforcements");
        }

        static void RunIsolated()
        {
            EditorSceneManager.OpenScene(HomeBuilder.Scene);
            var scene=UnityEngine.Object.FindObjectOfType<HomeScene>();
            scene.demo=true; // Exercise unlocks without reading or changing player progress.
            scene.Initialize();
            void FinishTrip(World.Expedition expedition)
            {
                var shelter=expedition.transform.Find("Shelter entrance/Shelter "+expedition.Level);
                var house=shelter.GetComponent<SpriteRenderer>();
                var portal=shelter.parent.Find("Portal").GetComponent<MeshRenderer>();
                Check(house.sprite==scene.shelters[expedition.Level-1] && !shelter.GetComponent<MeshFilter>() &&
                    portal.sharedMaterial.shader.isSupported && portal.sharedMaterial.shader.name=="Sanctuary/ShelterPortal",
                    "Warehouse artwork and live portal for tier "+expedition.Level);
                expedition.transform.Find("Squad").position=expedition.Entrance;
                if(expedition.CityField)expedition.CityField.Track(expedition.Entrance);
                expedition.ReturnHome();
                expedition.Step(Vector2.zero,World.Expedition.ExitSeconds);
                var done=scene.hud.transform.Find("Harvest/Done");
                Check(done,"Expedition summary");
                done.GetComponentInParent<HarvestView>().Advance(10);
                done.GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
            }
            Check(scene.cityBattles,"City is default");
            int previousArea=0;
            for(int level=1;level<=ShelterBoard.MaxLevel;level++)
            {
                var dimensions=scene.CitySizeForLevel(level);
                int area=dimensions.x*dimensions.y;
                Check(area>previousArea && dimensions==City.CityPlan.ClampSize(dimensions),"City progression "+level);
                previousArea=area;
                Vector2 previousSize=Vector2.zero;
                for(int seed=0;seed<32;seed++)
                {
                    var rolled=scene.RollCitySize(level,seed);
                    Check(Mathf.RoundToInt(rolled.x*10)*Mathf.RoundToInt(rolled.y*10)==area*100,"Fixed area "+level);
                    Check(rolled.x>=50 && rolled.y>=50 && rolled.x<=520 && rolled.y<=520,"Size bounds "+level);
                    if(level==1)Check(rolled==new Vector2(50,50),"Fixed starter map");
                    else Check(rolled!=previousSize,"Repeated city dimensions "+level);
                    previousSize=rolled;
                }
            }
            // Neither preview switch nor an obsolete formation can supply a missing card.
            scene.previewAllHeroes=true;
            World.Expedition.EditorAllHeroes=true;
            PlayerPrefs.SetString(FormationKey,"1002,1010,1101");
            World.Expedition.Open(scene,1);
            var cityTrip=UnityEngine.Object.FindObjectOfType<World.Expedition>();
            Check(cityTrip.roster.Single().id==1001 && cityTrip.Selection.Single()==0,"Only owned starter");
            cityTrip.ReturnHome();
            scene.previewAllHeroes=false;
            World.Expedition.EditorAllHeroes=false;
            var temporary=new World.HeroCard{id=1002,key=-99,level=1};
            scene.Loot.cards.Add(temporary);
            World.Expedition.Open(scene,1);
            cityTrip=UnityEngine.Object.FindObjectOfType<World.Expedition>();
            Check(cityTrip.Selection.Single()==1,"Restore owned card");
            scene.Loot.cards.Remove(temporary);
            cityTrip.Deploy();
            Check(!cityTrip.Exploring && cityTrip.Selection.Count==0 && cityTrip.roster.Single().id==1001,
                "Reject removed card before deployment");
            cityTrip.Toggle(0);
            cityTrip.Deploy();
            Check(cityTrip.CityField && cityTrip.CityField.Map && cityTrip.CityField.Encounters.Count>0,"City deployment");
            var street=cityTrip.CityField.GetComponent<MeshRenderer>().sharedMaterial;
            var shop=cityTrip.CityField.GetComponentsInChildren<MeshRenderer>()
                .Select(r=>r.sharedMaterial).FirstOrDefault(m=>m && m.shader.name=="Sanctuary/GardenShop");
            Check(street.shader.name=="Sanctuary/GardenStreet" && shop,"Garden city battle materials");
            var room=cityTrip.CityField.Lots.First(l=>l.type==0);
            cityTrip.CityField.Track(new Vector3(room.center.x,.2f,room.center.y));
            Check(shop.GetVector("_RoomBounds")==new Vector4(room.half.x,room.half.y,1,0) &&
                  shop.GetVector("_RoomFrame")==new Vector4(room.center.x,room.center.y,room.right.x,room.right.y),
                  "Foreground cutaway covers the oriented interior");
            cityTrip.CityField.Track(cityTrip.Entrance);
            Check(shop.GetVector("_RoomBounds").z==0,"Foreground restored on exit");
            if(SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RHalf))
                Check(street.GetTexture("_GardenSun") && street.GetTexture("_GardenSun")==shop.GetTexture("_GardenSun"),
                    "Streamed houses share street sunlight");
            CheckCityPopulation(cityTrip);
            var actual=cityTrip.CityField.Dimensions;
            var basis=scene.CitySizeForLevel(1);
            Check(Mathf.Approximately(actual.x*actual.y,basis.x*basis.y),"City level area");
            var cityGround=cityTrip.CityField.GetComponent<MeshFilter>().sharedMesh;
            Check(cityGround.bounds.size.x>=actual.x+40 && cityGround.bounds.size.z>=actual.y+40,"City scenery apron");
            foreach(var direction in new[]{Vector3.forward,Vector3.back,Vector3.left,Vector3.right})
            {
                float edge=(direction.x==0?actual.y:actual.x)*.5f;
                var start=direction*(edge-.85f);
                var stopped=cityTrip.CityField.Move(start,direction*8);
                Check(cityTrip.CityField.Free(start) && cityTrip.CityField.Free(stopped) &&
                    Vector3.Dot(stopped,direction)<=edge-City.CityPlan.WallInset+.001f &&
                    !cityTrip.CityField.Free(direction*(edge+2)),"City perimeter "+direction);
            }
            Check(cityTrip.Combat.enemies.All(f=>cityTrip.CityField.Free(f.Pos)),"Open enemy spawns");
            cityTrip.Step(Vector2.right,.2f);
            Check(cityTrip.Combat.party.All(f=>cityTrip.CityField.Free(f.Pos)),"City party movement");
            FinishTrip(cityTrip);
            scene.cityBattles=false; // Retain the original regional terrain regression checks.
            var b=scene.Board;
            Check(scene.slots.Length==16 && scene.labels.Length==16 && b.Levels.Length==16 &&
                scene.capacity.text=="12 / 16","Four by four board");
            var legacy=Enumerable.Range(0,25).Select(i=>1+i%15).ToArray();
            var pending=new List<int>{15};
            var migrated=ShelterBoard.Migrate(legacy,pending);
            Check(migrated[10]==legacy[12] && pending.Count==10 && pending.Last()==15 &&
                migrated.Concat(pending.Take(9)).OrderBy(v=>v).SequenceEqual(legacy.OrderBy(v=>v)),
                "Preserve legacy shelters and queue");
            var sparse=new int[25];sparse[24]=8;sparse[4]=6;
            pending.Clear();
            var compact=ShelterBoard.Migrate(sparse,pending);
            Check(compact[0]==6 && compact[1]==8 && pending.Count==0,"Recover fifth row and column");
            Check(!scene.bubble.gameObject.activeSelf,"Closed initially");
            scene.Tap(9);
            Check(scene.bubble.gameObject.activeSelf && scene.bubble.GetComponentsInChildren<UnityEngine.UI.Button>(true).Single()==scene.enter,"Only entry action");
            Check(b.Selected==9 && b.Levels[10]==2,"Tap only selects");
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
            scene.Tap(9);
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
            var effects=scene.sceneCamera.GetComponent<AudioSource>();
            bool muted=effects.mute;
            var input=scene.sceneCamera.GetComponent<Physics2DRaycaster>();
            Click("设置");
            var settings=scene.hud.transform.Find("Settings");
            Check(settings.gameObject.activeSelf && !input.enabled && effects.clip && effects!=music,
                "Audio settings open above board with independent sources");
            Click("Settings/Panel/Effects");
            Check(effects.mute!=muted && buddy.Listening==listening,"Effects independent of radio");
            Capture("sound-settings");
            Click("Settings/Panel/Music");
            Check(effects.mute!=muted && buddy.Listening!=listening,"Music independent of effects");
            Click("Settings/Panel/Done");
            Check(!settings.gameObject.activeSelf && input.enabled,"Close settings restores board");
            Click("设置");
            Check(settings.Find("Panel/Music/Rim/Track").GetComponentInChildren<UnityEngine.UI.Text>().text==
                (buddy.Listening?"开启":"关闭"),"Settings reflect radio");
            Click("Settings/Panel/Effects");
            Click("Settings/Panel/Music");
            Click("Settings");
            Check(effects.mute==muted && buddy.Listening==listening && input.enabled,"Restore sound preferences");
            buddy.Pose(1.71f,1.71f,1);
            Check(portrait.material.GetVector("_Pose").z<.1f,"Blink");
            buddy.Pose(3,3,1);
            Check(portrait.material.GetVector("_Pose").x<0,"Look left");
            buddy.Pose(7,7,1);
            Check(portrait.material.GetVector("_Pose").x>.5f,"Look right");
            var initial=scene.resources;
            long beforeEnergy=scene.Loot.energy;
            var bar=scene.hud.transform.Find("Resources");
            string Value(string field)=>bar.Find(field+"/Value").GetComponent<UnityEngine.UI.Text>().text;
            var fill=(RectTransform)bar.Find("Experience/Fill");
            scene.resources=new HomeResources {level=7,experience=25,experienceRequired=100,
                stamina=8,staminaMax=90,diamonds=45};
            scene.Loot.energy=987654;
            scene.RefreshResources();
            Check(Value("Level")=="7" && Value("Stamina")=="8/90" &&
                Value("Energy")=="987,654" && Value("Diamonds")=="45" &&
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
            scene.Loot.energy=beforeEnergy;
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
            scene.Tap(9);
            Check(special.gameObject.activeSelf,"Selection keeps elemental row visible");
            void Click(string path) => scene.hud.transform.Find(path).GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
            Click("Backpack");
            CheckWorkshopInsets(scene.hud.transform.Find("Inventory"),"Back");
            Capture("backpack");
            Click("Inventory/Back");
            var originalCards=scene.Loot.cards;
            long originalEnergy=scene.Loot.energy;
            int[] demoIds={1001,1007,1013,1033,1016,1009,1003,1003,1034,1004,1006,1011,1014,1017,1019,1021,1029,1031};
            int[] demoLevels={6,5,4,3,2,2};
            scene.Loot.cards=demoIds.Concat(Enumerable.Repeat(1007,24)).Select((id,i)=>new World.HeroCard{
                id=id,key=-i-1,level=i<demoLevels.Length?demoLevels[i]:1}).ToList();
            scene.Loot.energy=2480;
            Click("Backpack");
            string FirstLevel()=>scene.hud.transform.Find("Inventory/Cards/Content/Slot 0/Level rim")
                .GetComponentInChildren<UnityEngine.UI.Text>().text;
            Check(FirstLevel()=="Lv.6","Highest level first");
            Capture("backpack-full");
            Click("Inventory/Sort");
            Check(FirstLevel()=="Lv.1" && scene.Loot.cards[0].level==6,"Sort only changes display order");
            Click("Inventory/Cards/Content/Slot 0");
            Check(scene.hud.transform.Find("Inventory/Cards/Content").childCount==1,"Only same hero and level");
            Click("Inventory/Cards/Content/Slot 0");
            Capture("backpack-upgrade");
            Click("Inventory/Back");
            Click("Inventory/Sort");
            var bagScroll=scene.hud.transform.Find("Inventory/Cards").GetComponent<UnityEngine.UI.ScrollRect>();
            Check(bagScroll.vertical && !bagScroll.horizontal && bagScroll.content.childCount==42 &&
                !scene.hud.transform.Find("Inventory/Next"),"Continuous vertical inventory");
            Canvas.ForceUpdateCanvases();
            var swipe=new PointerEventData(UnityEngine.Object.FindObjectOfType<EventSystem>()){
                position=bagScroll.transform.position};
            bagScroll.OnBeginDrag(swipe);
            swipe.position+=Vector2.up*180;
            bagScroll.OnDrag(swipe);
            bagScroll.OnEndDrag(swipe);
            Check(bagScroll.content.anchoredPosition.y>0,"Drag cards upward");
            bagScroll.verticalNormalizedPosition=0;
            // Edit-mode captures need the normal end-of-frame scroll notification.
            bagScroll.SendMessage("LateUpdate");
            float offset=bagScroll.content.anchoredPosition.y;
            Check(offset>1000 && scene.hud.transform.Find("Inventory/Scroll track/Thumb")
                .GetComponent<RectTransform>().anchoredPosition.y<0,"Scroll to last row and update thumb");
            Capture("backpack-scrolled");
            Click("Inventory/Cards/Content/Slot 41");
            Click("Inventory/Back");
            Check(Mathf.Abs(scene.hud.transform.Find("Inventory/Cards").GetComponent<UnityEngine.UI.ScrollRect>()
                .content.anchoredPosition.y-offset)<1,"Return to last row");
            var originalShelters=scene.Loot.shelters;
            scene.Loot.shelters=new List<int>{13,10,8,5,3,1};
            Click("Inventory/Tab 1");
            Capture("backpack-shelters");
            scene.Loot.shelters=originalShelters;
            var originalSupplies=scene.Loot.supplies;
            scene.Loot.supplies=Enumerable.Range(1,World.Supplies.Count).ToArray();
            Click("Inventory/Tab 2");
            Capture("backpack-items");
            Click("Inventory/Tab 3");
            Capture("backpack-materials");
            Click("Inventory/Back");
            scene.Loot.cards=originalCards;
            scene.Loot.energy=originalEnergy;
            scene.Loot.supplies=originalSupplies;
            Click("Heroes");
            var gallery=scene.hud.transform.Find("Hero gallery");
            Check(gallery.gameObject.activeSelf && !cam.GetComponent<Physics2DRaycaster>().enabled,"Gallery blocks board");
            var galleryScroll=gallery.Find("Cards").GetComponent<UnityEngine.UI.ScrollRect>();
            var galleryGrid=galleryScroll.content;
            Check(galleryScroll.vertical && !galleryScroll.horizontal && !gallery.Find("Next") &&
                !gallery.Find("Previous"),"Continuous vertical gallery");
            Check(galleryGrid.Find("Card 0").GetComponent<UnityEngine.UI.RawImage>().texture.name=="Cards" &&
                galleryGrid.Find("Card 1").GetComponent<UnityEngine.UI.RawImage>().texture.name=="HeroMasks","Owned art and silhouette");
            CheckWorkshopInsets(gallery,"Back");
            Capture("gallery");
            Canvas.ForceUpdateCanvases();
            swipe.position=galleryScroll.transform.position;
            galleryScroll.OnBeginDrag(swipe);
            swipe.position+=Vector2.up*180;
            galleryScroll.OnDrag(swipe);
            galleryScroll.OnEndDrag(swipe);
            Check(galleryGrid.anchoredPosition.y>0 && !gallery.Find("Detail").gameObject.activeSelf,"Scroll gallery");
            galleryScroll.verticalNormalizedPosition=0;
            float galleryBottom=galleryGrid.anchoredPosition.y;
            var finalCard=(RectTransform)galleryGrid.Find("Card 40");
            Check(galleryBottom>0 && Mathf.Abs(finalCard.anchoredPosition.y+galleryBottom)+finalCard.rect.height/2
                <=galleryScroll.viewport.rect.height,"Final gallery card visible");
            galleryScroll.onValueChanged.Invoke(galleryScroll.normalizedPosition);
            Capture("gallery-bottom");
            Click("Hero gallery/Cards/Content/Card 40");
            Check(gallery.Find("Detail").gameObject.activeSelf &&
                gallery.Find("Detail/Portrait").GetComponent<UnityEngine.UI.RawImage>().texture.name=="HeroMasks","Detail silhouette");
            Capture("portrait");
            Click("Hero gallery/Detail");
            Check(Mathf.Abs(galleryGrid.anchoredPosition.y-galleryBottom)<1,"Detail preserves gallery offset");
            Click("Hero gallery/Back");
            // Duplicate cards affect the badge, never the number of collected types.
            scene.Loot.cards=new[]{1001,1003,1003,1005,1007,1007,1007,1009,1011,1012,1013,1014,1015,1016,1017}
                .Select((id,i)=>new World.HeroCard{id=id,key=-i-1,level=1}).ToList();
            scene.Loot.energy=2480;
            Click("Heroes");
            var meter=(RectTransform)gallery.Find("Meter/Progress");
            Check(Mathf.Approximately(meter.sizeDelta.x,530f*12/41) &&
                galleryGrid.Find("Card 2/Copies").GetComponentInChildren<UnityEngine.UI.Text>().text=="×2",
                "Count distinct gallery types and individual copies");
            Capture("gallery-workshop");
            Click("Hero gallery/Filter 1");
            Check(galleryGrid.Find("Card 11").gameObject.activeSelf && !galleryGrid.Find("Card 12").gameObject.activeSelf &&
                galleryGrid.anchoredPosition.y==0,"Owned list");
            galleryScroll.verticalNormalizedPosition=0;
            Click("Hero gallery/Filter 2");
            Check(galleryGrid.anchoredPosition.y==0 &&
                galleryGrid.Find("Card 0/Locked").gameObject.activeSelf &&
                Mathf.Approximately(meter.sizeDelta.x,530f*12/41),"Filter resets scroll without changing progress");
            Click("Hero gallery/Filter 1");
            Click("Hero gallery/Cards/Content/Card 0");
            Check(gallery.Find("Detail/Portrait").GetComponent<UnityEngine.UI.RawImage>().texture.name=="Cards",
                "Detail follows filtered selection");
            Click("Hero gallery/Detail/Dismiss");
            Click("Hero gallery/Back");
            foreach(int id in Enumerable.Range(1001,36).Concat(Enumerable.Range(1101,5)))
                if(scene.Loot.Strongest(id)==null)scene.Loot.cards.Add(new World.HeroCard{id=id,key=id,level=1});
            Click("Heroes");
            Click("Hero gallery/Filter 2");
            Check(meter.sizeDelta.x==530 && !galleryGrid.Find("Card 0").gameObject.activeSelf &&
                !gallery.Find("Scroll track").gameObject.activeSelf &&
                gallery.GetComponentsInChildren<UnityEngine.UI.Text>().Any(t=>t.text=="已收集全部英雄"),
                "Full collection shows empty missing list");
            Click("Hero gallery/Back");
            scene.Loot.cards=originalCards;
            scene.Loot.energy=originalEnergy;
            Check(!gallery.gameObject.activeSelf && cam.GetComponent<Physics2DRaycaster>().enabled &&
                b.Selected==9 && b.Level==2,"Return preserves selection");
            var origin = scene.slots[9];
            var adjacent = scene.slots[10];
            Check(origin.shadow.enabled && origin.house.transform.localPosition.y > 30 &&
                adjacent.shadow.enabled && origin.shadow.color.a<adjacent.shadow.color.a && adjacent.house.transform.localPosition.y == 9,"Only selected lifts");
            Check(scene.slots.Count(s => s.border.enabled)==1,"Single selection");
            scene.Tap(0);
            Check(origin.shadow.enabled && origin.house.transform.localPosition.y == 9 &&
                !origin.border.enabled && scene.slots[0].border.enabled,"Transfer selection");
            scene.Tap(9);
            Physics2D.SyncTransforms();
            foreach (var s in scene.slots)
                Check(Physics2D.OverlapPoint(s.transform.position)==s.GetComponent<BoxCollider2D>(),"Cell "+s.index);
            // Use the actual physics and canvas raycasters, including their layer filters.
            var events=UnityEngine.Object.FindObjectOfType<EventSystem>();
            var pointer=new PointerEventData(events);
            var hits=new List<RaycastResult>();
            pointer.position=cam.WorldToScreenPoint(scene.slots[9].transform.position);
            cam.GetComponent<Physics2DRaycaster>().Raycast(pointer,hits);
            Check(hits.Any(h=>h.gameObject == scene.slots[9].gameObject),"Sprite pointer");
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
            Begin(9);
            Check(trash.gameObject.activeSelf,"Show trash during drag");
            pointer.position=binPoint;
            origin.OnDrag(pointer);
            Capture("trash");
            Drop(9,binPoint);
            Check(!trash.gameObject.activeSelf && scene.Confirmation.IsOpen && b.Levels[9]==2,"Ask before removal");
            Capture("delete-confirm");
            hits.Clear();
            pointer.position=cam.WorldToScreenPoint(confirm.transform.position);
            scene.hud.GetComponent<UnityEngine.UI.GraphicRaycaster>().Raycast(pointer,hits);
            Check(hits.First().gameObject==confirm.gameObject,"Confirmation receives taps");
            scene.Tap(4);
            scene.BeginDrag(4,9,At(4));
            Check(!b.Moving && b.Selected==-1,"Modal blocks board");
            cancel.onClick.Invoke();
            Check(!scene.Confirmation.IsOpen && b.Levels[9]==2,"Cancel keeps card");
            Begin(9);
            pointer.position=At(8);
            origin.OnDrag(pointer);
            Check(!origin.house.enabled && !origin.shadow.enabled && scene.draggedHouse.enabled && scene.slots[6].border.enabled && scene.slots[6].border.color.g==HomeScene.Green.g && scene.slots[6].border.color.a>scene.slots[5].border.color.a,"Drag ghost");
            Check(scene.slots[5].plusH.enabled && scene.slots[5].border.enabled,"Highlight empty drop targets");
            Capture("moving");
            Drop(9,At(9));
            Check(b.Levels[9]==2,"Same slot cancels");
            Begin(9);
            Drop(9,At(0));
            Check(b.Levels[9]==5 && b.Levels[0]==2,"Swap different levels");
            Begin(0);
            Drop(0,At(9));
            Check(b.Levels[9]==2 && b.Levels[0]==5,"Swap back");
            Begin(9);
            Drop(9,new Vector2(-50,-50));
            Check(b.Levels[9]==2,"Outside");
            Begin(9);
            Drop(9,At(8));
            Check(b.Levels[9]==0 && b.Levels[8]==2 && b.Levels[10]==2,"Single move");
            Begin(8);
            Drop(8,At(9));
            Check(b.Levels[9]==2 && b.Levels[10]==2,"No auto merge");
            scene.Tap(15);
            Check(scene.bubble.rectTransform.anchoredPosition.x+scene.bubble.rectTransform.rect.width/2<=510,"Edge");
            Capture("edge");
            scene.Tap(0);
            Check(scene.bubble.rectTransform.anchoredPosition.x-scene.bubble.rectTransform.rect.width/2 >= -510,"Left edge");
            Capture("left");
            Check(scene.slots[4].house.color.a < .5f && !scene.slots[4].badge.enabled &&
                !scene.slots[5].plusH.enabled && scene.slots[7].badge.enabled,"Only fade covered artwork");
            scene.Tap(14);
            Check(scene.slots[4].house.color.a == 1 && scene.slots[4].badge.enabled &&
                !scene.slots[5].plusH.enabled && !scene.slots[5].border.enabled,"Restore empty metal socket");
            Check(!scene.bubble.gameObject.activeSelf,"Empty dismisses");
            Begin(10);
            pointer.position=At(9);
            adjacent.OnDrag(pointer);
            Check(scene.preview.enabled && scene.preview.sprite==scene.shelters[2],"Hover previews upgrade");
            Capture("merge-preview");
            Drop(10,At(9));
            Check(b.Levels[9]==3 && b.Levels[10]==0 && b.Levels[6]==2 && b.Levels.Count(v=>v>0)==11,"Merge only dragged pair at destination");
            scene.Tap(9);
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
            Check(trip.PopulationSize==trip.Capacity && trip.Combat.enemies.All(e=>!e.alert),"Finite meadow population");
            var zombie=trip.Combat.enemies.First(e=>e.data.id==3001);
            var dormantPosition=zombie.Pos;
            trip.Step(Vector2.zero,.25f);
            Check(zombie.Pos==dormantPosition && !zombie.alert,"No distant chase");
            float speed=trip.Speed;
            int capacity=trip.Capacity;
            var solo=trip.Combat.party[0];
            zombie.body.position=Vector3.right*2.5f;
            trip.Step(Vector2.zero,.35f);
            Check(zombie.alert && zombie.Pos.magnitude<2.5f,"Chase on approach");
            Check(zombie.Ratio<1,"Default punch connects");
            solo.hp=1;
            solo.cooldown=5;
            zombie.cooldown=0; // A faster spawn may have attacked during the approach.
            zombie.body.position=Vector3.right;
            trip.Step(Vector2.zero,.05f);
            var defeat=scene.hud.transform.Find("Harvest");
            Check(!trip && defeat && defeat.Find("Fallen/Lost 1001"),"Defeat shows starter loss");
            defeat.GetComponent<HarvestView>().Advance(2);
            defeat.Find("Done").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
            Check(scene.gameObject.activeSelf && scene.Board==b,"Warehouse retained");
            World.Expedition.Open(scene,1);
            trip=UnityEngine.Object.FindObjectOfType<World.Expedition>();
            var ground=trip.transform.Find("Quad");
            var meadow=ground.GetComponent<Renderer>().sharedMaterial;
            Check(meadow.shader.name=="Sanctuary/Meadow" && meadow.mainTexture &&
                !ground.GetComponent<Collider>(),"Flat level one meadow");
            void ToggleStage()=>trip.transform.Find("HUD/Safe/Deployment/出战阵容")
                .GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
            Check(!trip.transform.Find("Formation"),"Portrait mode needs no second camera");
            ToggleStage();
            var autumn=trip.transform.Find("Formation/Autumn");
            var display=ground.GetComponent<MeshFilter>().sharedMesh;
            Check(autumn && !autumn.GetComponent<Collider>() && display && display.vertexCount==4 &&
                display.uv.Length==4 && autumn.GetComponent<MeshFilter>().sharedMesh==display,
                "Formation and ground share a display mesh without physics");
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
            FinishTrip(trip);
            for(int level=2;level<=4;level++)
            {
                World.Expedition.Open(scene,level);
                trip=UnityEngine.Object.FindObjectOfType<World.Expedition>();
                trip.Deploy();
                var region=trip.GetComponentInChildren<World.MeadowScenery>();
                var groundMaterial=trip.transform.Find("Quad").GetComponent<Renderer>().sharedMaterial;
                Check(groundMaterial.GetFloat("_WorldLevel")==level && region.Level==level &&
                    region.Circles.Count>0,"Regional scenery and ground "+level);
                FinishTrip(trip);
            }
            var testCards=Enumerable.Range(1002,35).Select(id=>new World.HeroCard{id=id,key=id,level=1}).ToList();
            scene.Loot.cards.AddRange(testCards);
            World.Expedition.Open(scene,5);
            trip=UnityEngine.Object.FindObjectOfType<World.Expedition>();
            Check(trip.Speed>speed && trip.Capacity>capacity,"Difficulty");
            var field=trip.transform.Find("Quad");
            var surface=field.GetComponent<Renderer>().sharedMaterial;
            Check(surface.GetFloat("_WorldLevel")==5 && surface.mainTexture &&
                surface.GetVector("_HalfSize")==new Vector4(World.Expedition.Width/2,World.Expedition.Depth/2,0,0) &&
                field.localScale.x>World.Expedition.Width && field.localScale.y>World.Expedition.Depth,
                "Ash field covers the world and camera margins");
            var deployment=trip.transform.Find("HUD/Safe/Deployment");
            CheckWorkshopInsets(deployment,"探索道具");
            Canvas.ForceUpdateCanvases();
            foreach(string title in new[]{"进入外界","返回仓库"})
            {
                var plate=deployment.Find(title).GetComponent<UnityEngine.UI.RawImage>();
                var mesh=plate.canvasRenderer.GetMesh();
                var vertices=mesh.vertices;
                Check(mesh.vertexCount==16 && mesh.triangles.Length==54 &&
                    Mathf.Abs((vertices[1].x-vertices[0].x)-(vertices[4].y-vertices[0].y))<.1f,
                    "Nine-sliced button with square corners: "+title);
            }
            var deck=deployment.Find("Cards/Content");
            void SelectCard(int i)=>deck.Find("Hero "+i).GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
            SelectCard(6);
            SelectCard(12);
            Check(deck.Find("Hero 6/Selected").GetComponent<UnityEngine.UI.Image>().enabled &&
                deployment.Find("Portrait 1").GetComponent<UnityEngine.UI.RawImage>().texture.name=="Lineup" &&
                !deployment.Find("Portrait 3").gameObject.activeSelf,"Gold selection and three illustrations");
            SelectCard(6);
            SelectCard(12);
            for(int i=1;i<6;i++) trip.Toggle(i);
            Check(trip.Selection.Count==5,"Team limit");
            trip.Toggle(2);
            trip.Toggle(5);
            Check(trip.Selection.SequenceEqual(new[]{0,1,3,4,5}),"Swap hero");
            var strip=trip.GetComponentInChildren<UnityEngine.UI.ScrollRect>();
            Check(!strip.horizontal && strip.vertical && strip.inertia && strip.content.childCount==36,"Vertical roster");
            ToggleStage();
            Check(trip.transform.Find("Formation").GetComponentsInChildren<StickmanSkin>().Length==5,"Preview all selected");
            ToggleStage();
            Check(deployment.Find("Portrait 4").GetComponent<UnityEngine.UI.RawImage>().texture.name=="Lineup",
                "Switch back to illustrated team");
            var order=strip.content.Cast<RectTransform>()
                .OrderByDescending(c=>c.anchoredPosition.y).ThenBy(c=>c.anchoredPosition.x).Take(5);
            Check(order.Select(t=>t.name).SequenceEqual(trip.Selection.Select(i=>"Hero "+i)),"Selected first");
            Canvas.ForceUpdateCanvases();
            var drag=new PointerEventData(events){position=strip.transform.position};
            strip.OnBeginDrag(drag);
            drag.position+=new Vector2(-50,160);
            strip.OnDrag(drag);
            strip.OnEndDrag(drag);
            Check(strip.content.anchoredPosition.y>0 && strip.content.anchoredPosition.x==0 &&
                trip.Selection.Count==5,"Swipe vertically without selecting");
            strip.verticalNormalizedPosition=0;
            float bottomOffset=strip.content.anchoredPosition.y;
            var lastRosterCard=(RectTransform)deck.Find("Hero 35");
            Check(bottomOffset>0 && Mathf.Abs(lastRosterCard.anchoredPosition.y+bottomOffset)+lastRosterCard.rect.height/2
                <=strip.viewport.rect.height+1,"Last card fully visible");
            trip.Toggle(0);
            SelectCard(35);
            Check(trip.Selection.Last()==35 && Mathf.Abs(strip.content.anchoredPosition.y-bottomOffset)<1,
                "Selecting from last row keeps scroll position");
            strip.verticalNormalizedPosition=1;
            SelectCard(35);
            trip.Toggle(0);
            trip.Deploy();
            var party=trip.GetComponentsInChildren<StickmanSkin>().Where(s=>s.ModelType==StickmanType.Hero).ToArray();
            var before=party.Select(s=>s.transform.position).ToArray();
            trip.Step(Vector2.right,.5f);
            Check(party.Length==5 && party.Select((s,i)=>s.transform.position-before[i]).All(v=>v==Vector3.right*2.1f),"Formation at 70% speed");
            // Keep all five transforms alive during the level-five bounds sweep.
            foreach(var member in trip.Combat.party)member.cloakTime=20;
            for(int i=0;i<14;i++) trip.Step(Vector2.one.normalized,1);
            Check(party.All(s=>s.transform.position.x<54 && s.transform.position.z<48),"Bounds");
            Check(trip.Combat.enemies.Count+trip.Combat.Kills<=trip.PopulationSize && trip.PopulationSize==trip.Capacity,"Population limit");
            FinishTrip(trip);
            World.Expedition.Open(scene,1);
            trip=UnityEngine.Object.FindObjectOfType<World.Expedition>();
            Check(trip.Selection.SequenceEqual(new[]{1,3,4,5,0}),"Restore deployment order across levels");
            Check(trip.transform.Find("HUD/Safe/Deployment/Portrait 4").gameObject.activeSelf,"Restore preview");
            foreach(int index in trip.Selection.ToArray())trip.Toggle(index);
            trip.Deploy();
            trip.ReturnHome();
            scene.Loot.cards.RemoveAll(testCards.Contains);
            scene.extraHeroIds=new[]{1005,1006};
            scene.Loot.Prepare(World.BattleData.Load(),scene.extraHeroIds);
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
            Begin(9);
            Drop(9,binPoint);
            Check(scene.Confirmation.IsOpen && b.Levels[9]==3,"Reopen with upgraded shelter");
            confirm.onClick.Invoke();
            Check(!scene.Confirmation.IsOpen && b.Levels[9]==0 && scene.capacity.text=="10 / 16","Delete and refresh");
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
            Check(!starter.gameObject.activeSelf && b.Levels[10]==1 && scene.capacity.text=="1 / 16","Resume from empty board");
            var last=new ShelterBoard(new int[ShelterBoard.Size]);
            Check(last.RestoreStarter() && !last.RestoreStarter() && last.Remove(ShelterBoard.Starter,1) && last.Empty,"Starter only on empty board");
            var a=new int[ShelterBoard.Size];
            a[4]=a[5]=a[10]=a[15]=1;
            var other=new ShelterBoard(a);
            other.Select(5);
            other.StartMove();
            Check(other.Place(15) && other.Levels[5]==0 && other.Levels[15]==2 && other.Levels[10]==1,"Merge distant pair");
            for(int n=1;n<=15;n++)
            {
                Check(scene.shelters[n-1].name=="Shelter"+n,"Sprite order "+n);
                if(n==15)break;
                var pair=new ShelterBoard(new int[ShelterBoard.Size]);
                pair.Levels[1]=pair.Levels[2]=n;
                pair.Select(1);
                pair.StartMove();
                Check(pair.Place(2) && pair.Level==n+1 && pair.Levels[1]==0,"Upgrade level "+n);
            }
            for(int i=0;i<ShelterBoard.Size;i++)b.Levels[i]=i;
            scene.Refresh();
            Capture("shelters-15");
            for(int i=13;i<=15;i++)
            {
                var mat=scene.slots[i].house.sharedMaterial;
                Check(mat.shader.isSupported && mat.GetFloat("_Tier")==i,"Animated level "+i);
                mat.SetFloat("_Phase",.85f);
            }
            Capture("shelters-phase");
            Begin(14);
            Check(scene.draggedHouse.sharedMaterial.GetFloat("_Tier")==14,"Flight while dragging");
            Drop(14,At(14));
            scene.Tap(15);
            Check(scene.title.text.Contains("恒星王座") && scene.hint.text.Contains("最高"),"Max title");
            scene.enter.onClick.Invoke();
            trip=UnityEngine.Object.FindObjectOfType<World.Expedition>();
            Check(trip.Level==15 && trip.Capacity==72,"Max difficulty");
            trip.Deploy();
            Check(trip.Exploring && trip.Combat.enemies.All(e=>e.level>=14 && e.level<=15) && trip.Combat.enemies.Count>0,"Max expedition");
            FinishTrip(trip);
            var full=new ShelterBoard(Enumerable.Repeat(15,ShelterBoard.Size).ToArray());
            full.Select(0);
            full.StartMove();
            Check(full.Moving && !full.Place(1) && full.Levels.All(v=>v==15),"Keep both max levels");
            full.Levels[1]=full.Levels[15]=14;
            Check(full.Place(1) && full.Levels[0]==14 && full.Levels[1]==15,"Swap on full board");
            full.Select(0);
            full.StartMove();
            Check(full.Place(15) && full.Levels[0]==0 && full.Levels[15]==15,"Merge on full board");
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




