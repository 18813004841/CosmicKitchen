using System;
using System.Linq;
using Sanctuary.City;
using Sanctuary.World;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using Object=UnityEngine.Object;

namespace Sanctuary.Home.Editor
{
    public static class LootTests
    {
        static void Check(bool ok,string reason)
        {
            if(!ok)throw new Exception(reason);
        }

        public static void Run()
        {
            Rules();
            var rolls=Enumerable.Range(0,100).Select(i=>Expedition.EnemyLevel(5,i)).ToArray();
            Check(rolls.Count(l=>l==4)==40 && rolls.Count(l=>l==5)==50 && rolls.Count(l=>l==6)==10,
                "Enemy level weights");
            Check(Expedition.EnemyLevel(1,0)==1 && Expedition.EnemyLevel(15,99)==15,"Enemy level caps");
            const string key="Shelter.Formation.v1";
            bool had=PlayerPrefs.HasKey(key);
            bool all=Expedition.EditorAllHeroes;
            string previous=PlayerPrefs.GetString(key);
            try
            {
                Expedition.EditorAllHeroes=false;
                EditorSceneManager.OpenScene(HomeBuilder.Scene);
                var home=Object.FindObjectOfType<HomeScene>();
                home.demo=true;
                home.Initialize();
                CheckInventory(home);
                SpecialMaterials(home);
                home.cityBattles=true;
                var rules=home.lootRules;
                rules.roomChance=-.08f; // Offset the level-five bonus for a guaranteed-only run.
                rules.monsterChance=rules.zombieChance=1;
                home.Loot.coreCount=10;
                long before=home.Loot.energy;
                home.Loot.supplies[Supplies.Key]=2;
                home.Loot.supplies[Supplies.Map]=2;
                Expedition.Open(home,5);
                var trip=Object.FindObjectOfType<Expedition>();
                trip.SelectTool(Supplies.Key);
                trip.SelectTool(Supplies.Map);
                Check(trip.Tool==Supplies.Map,"Last exploration selection wins");
                trip.Deploy();
                trip.SelectTool(Supplies.Key);
                Check(trip.Tool==Supplies.Map,"Tool locked after deployment");
                var city=trip.CityField;
                var squad=trip.transform.Find("Squad");
                var status=trip.transform.Find("HUD/Safe/Status");
                var map=status.Find("Radar/Streets").GetComponent<Button>();
                var frame=status.Find("Radar").GetComponent<Image>();
                var small=frame.rectTransform.sizeDelta;
                var bag=trip.transform.Find("HUD/Safe/Field pack").gameObject;
                Check(frame.sprite && frame.type==Image.Type.Sliced &&
                    status.Find("Level").GetComponent<RawImage>().texture.name=="FieldHUD" &&
                    !status.Find("撤离") && status.parent.Find("撤离").GetComponent<RawImage>().texture.name=="WorkbenchControls",
                    "Workshop battle controls");
                Check(trip.Entrance==city.StartPoint && squad.position==trip.Entrance &&
                    city.Lots.All(l=>l.type!=CityPlan.Car ||
                        (l.center-new Vector2(trip.Entrance.x,trip.Entrance.z)).magnitude>=Expedition.ExitRadius+l.half.magnitude) &&
                    trip.transform.Find("Shelter entrance/Shelter 5").GetComponent<SpriteRenderer>().sprite==home.shelters[4] &&
                    !city.Free(trip.ExitCenter) &&
                    Vector3.Distance(trip.transform.Find("Shelter entrance/Return zone").position,trip.ExitCenter)<.05f &&
                    status.Find("Radar/Shelter marker/Home").GetComponent<Image>().sprite==home.shelters[4],
                    "Return through the selected shelter");
                float mapScale=Time.timeScale;
                map.onClick.Invoke();
                Check(!bag.activeSelf && frame.rectTransform.sizeDelta!=small,"Full map hides field pack");
                var atlas=status.parent.Find("City atlas");
                var streets=map.GetComponent<RawImage>();
                var mist=map.transform.Find("Unexplored").GetComponent<RawImage>();
                Check(Time.timeScale==0 && atlas && streets.uvRect==mist.uvRect &&
                    Mathf.Approximately(streets.uvRect.width,1),"Paused full city overview");
                trip.Step(Vector2.right,1);
                Check(squad.position==trip.Entrance,"Map prevents movement");
                atlas.Find("Legend/放大").GetComponent<Button>().onClick.Invoke();
                Check(streets.uvRect==mist.uvRect && (streets.uvRect.width<1 || streets.uvRect.height<1),"Zoom keeps fog aligned");
                var gesture=new PointerEventData(EventSystem.current){position=Vector2.one*200,delta=Vector2.one*5000,eligibleForClick=true};
                map.GetComponent<CityMapInput>().OnDrag(gesture);
                Check(!gesture.eligibleForClick && streets.uvRect==mist.uvRect && streets.uvRect.xMin>=-.001f &&
                    streets.uvRect.yMin>=-.001f,"Drag clamps at city edge without closing map");
                atlas.Find("Legend/定位").GetComponent<Button>().onClick.Invoke();
                Check(frame.transform.Find("Squad").gameObject.activeInHierarchy,"Recenter brings squad into view");
                atlas.Find("Legend/全图").GetComponent<Button>().onClick.Invoke();
                atlas.Find("Survey/关闭").GetComponent<Button>().onClick.Invoke();
                Check(bag.activeSelf && frame.rectTransform.sizeDelta==small && frame.transform.parent==status &&
                    Time.timeScale==mapScale,"Restore minimap and field pack");
                CheckFullWheel(home,trip);
                Use(trip,Supplies.Key);
                Check(home.Loot.supplies[Supplies.Key]==2,"Cannot use an unequipped tool");
                Use(trip,Supplies.Map);
                Check(trip.Tool==-1 && home.Loot.supplies[Supplies.Map]==1,"Map uses exactly one tool");
                Use(trip,Supplies.Map);
                Check(home.Loot.supplies[Supplies.Map]==1,"Tool stack inaccessible after use");
                trip.ReturnHome();
                CheckPack(home,trip,squad);
                Check(trip.Extracting && trip.ExitProgress==0,"Backpack pauses extraction");
                trip.ReturnHome();
                Check(!trip.Extracting,"Cancel without leaving");
                // The pickup test teleports a starter into a random level-five room.
                // Keep combat from ending the trip during the extraction assertions.
                foreach(var member in trip.Combat.party)member.cloakTime=30;
                var enemy=trip.Combat.enemies.FirstOrDefault();
                if(enemy==null)
                {
                    var first=city.Encounters[0];
                    squad.position=first.position;
                    city.Track(squad.position);
                    trip.Step(Vector2.zero,0);
                    enemy=trip.Combat.enemies.First();
                }
                Check(trip.Combat.enemies.All(e=>e.level>=4 && e.level<=6),"City enemy levels");
                var labels=trip.Art.GetComponentsInChildren<TextMesh>().Where(t=>t.name=="LevelText").Select(t=>t.text);
                Check(labels.OrderBy(x=>x).SequenceEqual(trip.Combat.party.Concat(trip.Combat.enemies)
                    .Select(f=>f.level.ToString()).OrderBy(x=>x)),"Active level badges");
                var expectedEnergy=before+LootBag.EnergyPerCore*enemy.level;
                int fire=Supplies.CoreStart+Supplies.Elements.IndexOf('火');
                int previousFire=home.Loot.supplies[fire];
                string original=enemy.data.element;
                enemy.data.element="火";
                enemy.body.position=squad.position;
                enemy.hp=0;
                float oldRations=rules.rationChance;
                rules.rationChance=1;
                trip.Combat.Step(0);
                rules.rationChance=oldRations;
                Check(trip.transform.Find("粮食") || trip.transform.Find("净化水"),"Extra ration alongside normal drops");
                enemy.data.element=original;
                Check(trip.transform.Find("火核心").GetComponent<SpriteRenderer>().sprite,"Matching elemental core on ground");
                Check(trip.transform.Find("火核心/Facet glint") && !trip.transform.Find("MonsterCore/Facet glint"),
                    "Only elemental loot receives facet highlights");
                var pile=trip.GetComponentsInChildren<SpriteRenderer>().Where(x=>x.name=="MonsterCore").ToArray();
                Check(pile.Length==enemy.level &&
                    pile.All(x=>Mathf.Approximately(x.sprite.bounds.size.y*x.transform.localScale.y,.37f)),
                    "One field core per enemy level at the expected size");
                var launch=pile[0].transform.position;
                trip.Step(Vector2.zero,.15f);
                Check(pile.All(x=>x.transform.position.y>launch.y) &&
                    pile.Any(x=>Vector3.ProjectOnPlane(x.transform.position-launch,Vector3.up).magnitude>.1f) &&
                    !trip.transform.Find("HUD/Safe/Crystals"),"Scatter before attraction");
                for(int tick=0;tick<16;tick++)trip.Step(Vector2.zero,.05f);
                Check(pile.All(x=>!x.gameObject.activeSelf) && !trip.transform.Find("火核心"),"Collect both nearby cores");
                var chest=trip.transform.Find("EmberChestClosed");
                Check(chest && city.Free(chest.position),"Guaranteed chest at zero room chance");
                var art=chest.GetComponent<SpriteRenderer>();
                Check(art.sprite && art.sprite.name=="EmberChestClosed","Closed chest artwork");
                var at=chest.position;
                at.y=.2f;
                squad.position=at;
                city.Track(at);
                trip.Step(Vector2.zero,.1f);
                Check(art.enabled && art.bounds.size.sqrMagnitude>0,"Visible chest inside room");
                map.onClick.Invoke();
                Check(atlas.Find("Survey").GetComponentsInChildren<Text>().Any(t=>t.text=="已开宝箱  0/1") &&
                    map.GetComponentsInChildren<RawImage>().Any(i=>i.name=="Supply" && i.texture.name=="SurveyPanel") &&
                    frame.transform.Find("Bearing halo").gameObject.activeSelf &&
                    mist.material.shader.name=="Sanctuary/SurveyMist","Map presents discovered chest and heading");
                map.onClick.Invoke();
                Check(!frame.transform.Find("Bearing halo").gameObject.activeSelf &&
                    mist.material.shader.name!="Sanctuary/SurveyMist","Compact radar restores standard fog");
                var ring=trip.GetComponentsInChildren<Image>().Single(x=>x.name=="Progress" && x.type==Image.Type.Filled);
                Check(ring.fillAmount>0 && ring.fillAmount<1,"Hack progress");
                squad.position=city.StartPoint;
                city.Track(squad.position);
                trip.Step(Vector2.zero,0);
                Check(!art.enabled && !ring.gameObject.activeInHierarchy,"Hide chest and cancel when outside");
                squad.position=at;
                city.Track(at);
                trip.Step(Vector2.zero,0);
                Check(ring.fillAmount==0,"Restart on re-entry");
                Check(!home.Loot.openedFirstChest,"Interrupted hack preserves first chest");
                int priorCards=home.Loot.shelters.Count;
                int priorWood=home.Loot.supplies[Supplies.Wood];
                rules.hackSeconds=.1f;
                trip.Step(Vector2.zero,.15f);
                Check(chest.GetComponent<SpriteRenderer>().sprite.name=="EmberChestOpen","Open chest");
                Check(trip.transform.Find("HUD/Safe/Mini drop/Shelter mini") && home.Loot.openedFirstChest &&
                    home.Loot.shelters.Count==priorCards,"First card pending extraction");
                Check(trip.transform.Find("HUD/Safe/Mini drop/Chest materials") &&
                    !home.Loot.bankedChestMaterials && home.Loot.supplies[Supplies.Wood]==priorWood,
                    "First wood bundle pending extraction");
                var marker=trip.GetComponentsInChildren<Image>(true).Single(i=>i.name=="Chest" && i.sprite.name=="EmberChestOpen");
                Check(!marker.transform.parent.GetComponent<Image>().enabled,"Extinguish marker");
                trip.Step(Vector2.zero,.2f);
                Check(!ring.gameObject.activeInHierarchy,"Do not hack twice");
                const string complete="HUD/Safe/Exploration complete";
                Check(!trip.transform.Find(complete),"Opened chest alone does not complete the city");
                foreach(var lot in city.Lots)
                {
                    if(lot.type<0 || lot.type>=CityPlan.BuildingCount)continue;
                    foreach(var room in LootRules.Rooms(lot))
                    {
                        var spot=lot.At(room.center.x,room.center.y);
                        squad.position=new Vector3(spot.x,.2f,spot.y);
                        city.Track(squad.position);
                        trip.Step(Vector2.zero,0);
                    }
                }
                Check(trip.transform.Find(complete) && !trip.Extracting,"Last empty room offers voluntary return");
                map.onClick.Invoke();
                Check(atlas.Find("Survey").GetComponentsInChildren<RectTransform>()
                    .Count(t=>t.name=="Fill" && Mathf.Approximately(t.sizeDelta.x,334))==2,"Both map progress bars full");
                map.onClick.Invoke();
                rules.roomChance=0;
                var back=status.parent.Find("撤离").GetComponent<Button>();
                squad.position=trip.ExitCenter-Vector3.forward*(Expedition.ExitRadius+.1f);
                trip.Step(Vector2.zero,0);
                back.onClick.Invoke();
                Check(!back.gameObject.activeSelf && !trip.Extracting &&
                    trip.transform.Find("HUD/Safe/Entrance direction").gameObject.activeSelf,"No remote extraction");
                squad.position=trip.Entrance;
                city.Track(squad.position);
                trip.Step(Vector2.zero,0);
                Check(back.gameObject.activeSelf && !trip.Extracting,"No automatic departure");
                back.onClick.Invoke();
                trip.Step(Vector2.zero,1);
                Check(trip.ExitProgress>0 && home.Loot.energy==before,"Keep loot in field until completion");
                Check(back.transform.Find("Countdown").gameObject.activeSelf &&
                    trip.transform.Find("Shelter entrance/Portal").GetComponent<Renderer>()
                        .sharedMaterial.GetFloat("_Charge")==trip.ExitProgress,"Door and countdown synchronized");
                squad.position+=Vector3.right*6;
                trip.Step(Vector2.zero,2);
                Check(!trip.Extracting && trip.ExitProgress==0,"Leaving cancels before settlement");
                squad.position=trip.Entrance;
                trip.Step(Vector2.zero,0);
                back.onClick.Invoke();
                trip.Step(Vector2.zero,2.5f);
                Check(trip.Exploring && trip.Extracting,"Re-entry requires full countdown");
                trip.Step(Vector2.zero,.5f);
                Check(home.Loot.coreCount==10 && home.Loot.energy==expectedEnergy,"Convert only the defeated enemy's cores");
                Check(home.Loot.shelters.Count==priorCards+1 && home.Loot.shelters.Last()==1,"First chest returns level one shelter");
                Check(home.Loot.bankedChestMaterials && home.Loot.supplies[Supplies.Wood]==priorWood+2 &&
                    JsonUtility.FromJson<LootBag>(JsonUtility.ToJson(home.Loot)).bankedChestMaterials,
                    "Wood is banked once and its guarantee survives reload");
                Check(home.Loot.supplies[fire]==previousFire+1,"Keep fire core as material after settlement");
                var harvest=home.hud.transform.Find("Harvest");
                Check(harvest && harvest.Find("Crystals/Crystal"),"Present expedition haul");
                harvest.Find("Done").GetComponent<Button>().onClick.Invoke();
                harvest.Find("Done").GetComponent<Button>().onClick.Invoke();
                Check(home.Loot.energy==expectedEnergy && home.hud.transform.Find("Resources/Energy/Value")
                    .GetComponent<Text>().text==expectedEnergy.ToString("N0"),"Skip credits exactly once");
                CheckHarvest(home);
                for(int id=1101;id<=1105;id++)home.Loot.heroes.Add(id);
                home.Loot.heroes.Add(1101);
                home.Loot.Prepare(BattleData.Load(),home.extraHeroIds);
                var strongest=home.Loot.cards.Last();
                strongest.level=4;
                home.previewAllHeroes=true;
                home.previewLevel=9;
                Expedition.Open(home,1);
                trip=Object.FindObjectOfType<Expedition>();
                Check(trip.roster.All(u=>home.Loot.Strongest(u.id)?.key==u.cardKey),"Every fighter needs an owned card");
                foreach(int index in trip.Selection.ToArray())trip.Toggle(index);
                for(int id=1101;id<=1105;id++)
                {
                    int index=trip.roster.FindIndex(u=>u.id==id);
                    Check(index>=0 && trip.roster.Count(u=>u.id==id)==1 &&
                        trip.HeroLevel(index)==(id==1101?4:1),"Only highest copy selectable");
                    trip.Toggle(index);
                }
                home.Loot.supplies[Supplies.Scanner]=1;
                trip.SelectTool(Supplies.Scanner);
                home.Loot.supplies[Supplies.Food]=6;
                home.Loot.supplies[Supplies.Water]=5;
                var deployment=trip.transform.Find("HUD/Safe/Deployment");
                deployment.Find("进入外界").GetComponent<Button>().onClick.Invoke();
                var rationPanel=deployment.Find("Rations/Frame/Panel");
                Check(!trip.Exploring && home.Loot.supplies[Supplies.Water]==5,"Preview does not spend rations");
                rationPanel.Find("补给出战").GetComponent<Button>().onClick.Invoke();
                Check(trip.Stamina==180 && home.Loot.supplies[Supplies.Food]==1 &&
                    home.Loot.supplies[Supplies.Water]==0,"Five heroes consume five paired meals");
                CheckFocus(trip);
                var firstChest=trip.transform.Find("EmberChestClosed");
                Check(firstChest && trip.CityField.Free(firstChest.position),"Level 1 chest guarantee");
                var scout=trip.transform.Find("Squad");
                scout.position=firstChest.position;
                Use(trip,Supplies.Scanner);
                Check(trip.Tool==-1 && home.Loot.supplies[Supplies.Scanner]==0 &&
                    trip.GetComponentsInChildren<Image>(true).Any(i=>i.name=="Chest marker"),
                    "Scanner marks an unopened chest before room entry");
                scout.position=trip.Entrance;
                Check(trip.Combat.party.Count==5 && trip.Combat.party.All(f=>f.data.element=="无"),
                    "Five neutral recruits can deploy");
                trip.Combat.party.Single(f=>f.data.id==1101).hp=0;
                trip.Combat.Step(0);
                Check(!home.Loot.cards.Contains(strongest) && home.Loot.Strongest(1101).level==1,
                    "Death destroys only deployed copy before return");
                trip.ReturnHome();
                trip.Step(Vector2.zero,Expedition.ExitSeconds);
                var receipt=home.hud.transform.Find("Harvest").GetComponent<HarvestView>();
                var lost=receipt.transform.Find("Fallen/Lost 1101").GetComponent<ShatteredCard>();
                Check(lost.texture && receipt.transform.Find("Fallen/Lv.4"),"Fallen card retains deployed level");
                receipt.Advance(.58f);
                Canvas.ForceUpdateCanvases();
                Check(lost.canvasRenderer.GetMesh().vertexCount>4,"Card breaks into shards");
                receipt.Advance(.6f);
                Check(!receipt.transform.Find("Fallen") && home.hud.transform.Find("Harvest/本次探索暂无收获"),"Empty expedition");
                home.hud.transform.Find("Harvest/Done").GetComponent<Button>().onClick.Invoke();
                Expedition.Open(home,1);
                Object.FindObjectOfType<Expedition>().ReturnHome();
                Check(!home.hud.transform.Find("Harvest"),"No harvest for formation cancellation");
                home.cityBattles=false;
                Expedition.Open(home,1);
                trip=Object.FindObjectOfType<Expedition>();
                foreach(int index in trip.Selection.ToArray())trip.Toggle(index);
                trip.Toggle(trip.roster.FindIndex(u=>u.id==1001));
                home.Loot.supplies[Supplies.Key]=1;
                trip.SelectTool(Supplies.Key);
                trip.Deploy();
                squad=trip.transform.Find("Squad");
                Use(trip,Supplies.Key);
                Check(trip.Tool==Supplies.Key && home.Loot.supplies[Supplies.Key]==1,"Key preserved away from chest");
                var chestArt=trip.transform.Find("EmberChestClosed").GetComponent<SpriteRenderer>();
                chestArt.transform.position=squad.position+Vector3.right;
                trip.Step(Vector2.zero,0);
                Check(!trip.transform.Find(complete),"Locked outdoor chest blocks completion");
                Use(trip,Supplies.Key);
                Check(trip.transform.Find(complete),"Key unlock completes exploration");
                Check(chestArt.sprite.name=="EmberChestOpen" && home.Loot.supplies[Supplies.Key]==0,"Instant key unlock");
                enemy=trip.Combat.enemies.First();
                enemy.body.position=squad.position+Vector3.right*2;
                for(int i=Supplies.Frost;i<=Supplies.Pulse;i++)home.Loot.supplies[i]=1;
                float beforePulse=enemy.hp;
                Use(trip,Supplies.Pulse);
                Check(enemy.stun==2 && enemy.hp<beforePulse,"EMP stun and damage");
                // Keep the impact test independent of denser groups on random maps.
                foreach(var other in trip.Combat.enemies)
                    if(other!=enemy)other.body.position=squad.position+Vector3.forward*20;
                float hp=enemy.hp;
                trip.Combat.party.Single().cooldown=2;
                Use(trip,Supplies.Fire);
                trip.Step(Vector2.zero,.1f);
                Check(enemy.hp==hp && home.Loot.supplies[Supplies.Fire]==0,"Bottle consumed before impact");
                trip.Step(Vector2.zero,.45f);
                Check(enemy.hp<hp,"Fire burns on impact");
                enemy.body.position=squad.position+Vector3.right*4;
                enemy.hp=0;
                trip.Step(Vector2.zero,0);
                var crystal=trip.transform.Find("MonsterCore");
                trip.Step(Vector2.zero,.6f);
                var landed=crystal.position;
                trip.Step(Vector2.zero,.1f);
                Check(crystal.position==landed && !trip.transform.Find("HUD/Safe/Crystals"),"Wait for nearby hero");
                squad.position=new Vector3(landed.x-1,squad.position.y,landed.z);
                trip.Step(Vector2.zero,.12f);
                Check(crystal.position.x<landed.x && crystal.gameObject.activeSelf,"Fly towards hero");
                squad.position+=Vector3.forward*.3f;
                trip.Step(Vector2.zero,.15f);
                Check(trip.transform.Find("HUD/Safe/Crystals") && !crystal.gameObject.activeSelf,"Pickup before defeat");
                squad.position=trip.Entrance;
                long bank=home.Loot.energy;
                trip.ReturnHome();
                trip.Step(Vector2.zero,2.5f);
                Check(trip.Extracting,"Meadow entrance countdown");
                trip.Combat.party.Single().hp=0;
                trip.Step(Vector2.zero,.5f);
                var defeat=home.hud.transform.Find("Harvest");
                Check(!trip && home.gameObject.activeSelf && home.sceneCamera.gameObject.activeSelf &&
                    defeat && defeat.Find("全队阵亡") && !defeat.Find("Crystals") && home.Loot.energy==bank,
                    "Defeat forfeits picked core");
                var broken=defeat.Find("Fallen/Lost 1001").GetComponent<ShatteredCard>();
                defeat.GetComponent<HarvestView>().Advance(.58f);
                Canvas.ForceUpdateCanvases();
                Check(broken.canvasRenderer.GetMesh().vertexCount>4,"Defeat fractures the last card");
                defeat.GetComponent<HarvestView>().Advance(1);
                Check(defeat.Find("本次探索暂无收获") && !defeat.Find("Cards"),"Defeat has no rewards");
                defeat.Find("Done").GetComponent<Button>().onClick.Invoke();
                CheckRescue(home);
                CheckRescue(home,loseEscort:true);
                CheckRescue(home,loseParty:true);
                CheckArenas(home);
            }
            finally
            {
                Expedition.EditorAllHeroes=all;
                if(had)PlayerPrefs.SetString(key,previous);else PlayerPrefs.DeleteKey(key);
                PlayerPrefs.Save();
            }
            Debug.Log("Expedition loot checks passed");
        }

        static void CheckFocus(Expedition trip)
        {
            var center=trip.transform.Find("Squad");
            var camera=trip.transform.Find("World Camera").GetComponent<Camera>();
            Vector2 screen=camera.WorldToViewportPoint(center.position);
            Check(Vector2.Distance(screen,Vector2.one*.5f)<.0001f,"Camera stays centered on squad");
            Check(center.Find("Formation center").GetComponent<MeshRenderer>().sharedMaterial.shader.isSupported,
                "Visible formation guide");
            Check(trip.Combat.party.All(f=>(f.Pos-center.position).sqrMagnitude<=1.251f*1.251f),"Compact party");
        }

        static void CheckArenas(HomeScene home)
        {
            foreach(var receipt in home.hud.GetComponentsInChildren<HarvestView>())
            {
                receipt.Advance(10);
                receipt.transform.Find("Done").GetComponent<Button>().onClick.Invoke();
            }
            var rng=new System.Random(321);
            int drops=0;
            for(int i=0;i<300000;i++)
            {
                Check(ArenaWaves.Reward(i%4+1,1,rng)==0,"Early wave item");
                if(ArenaWaves.Reward(i%6+5,1,rng)!=0)drops++;
            }
            Check(Math.Abs(drops-10000)<500,"Expected ten items per complete run");
            var bag=home.Loot;
            bag.arenaEntries=0;
            for(int i=0;i<7;i++)
            {
                bag.shelterRanks[i]=1+i;
                home.hud.transform.Find("Special shelters/"+Supplies.Elements[i]).GetComponent<Button>().onClick.Invoke();
                home.hud.transform.Find("Confirmation/Rim/Dialog/Challenge").GetComponent<Button>().onClick.Invoke();
                var trip=Object.FindObjectOfType<Expedition>();
                Check(trip && trip.ArenaElement==i && trip.Level==1+i && bag.arenaEntries==Math.Min(i,3),"Arena entry");
                foreach(int index in trip.Selection.ToArray())trip.Toggle(index);
                trip.Toggle(trip.roster.FindIndex(u=>u.id==1001));
                if(i==2)
                    for(int id=1102;id<=1103;id++)trip.Toggle(trip.roster.FindIndex(u=>u.id==id));
                if(i==3)
                    for(int id=1102;id<=1105;id++)trip.Toggle(trip.roster.FindIndex(u=>u.id==id));
                int cards=bag.cards.Count,cores=bag.supplies[Supplies.CoreStart+i];
                bag.supplies[Supplies.Food]=bag.supplies[Supplies.Water]=5;
                if(i==0)trip.Deploy(false);
                else if(i==1)
                {
                    bag.supplies[Supplies.Water]=0;
                    trip.Deploy(true);
                    Check(!trip.Exploring && bag.supplies[Supplies.Food]==5,"Missing water never spends food");
                    trip.Deploy();
                }
                else trip.Deploy();
                float initialTime=i<2?60:180;
                Check(trip.Stamina==initialTime && bag.supplies[Supplies.Food]==(i==2?2:5) &&
                    bag.supplies[Supplies.Water]==(i==1?0:i==2?2:5),"Initial stamina and practice inventory");
                var waves=trip.Waves;
                var battle=trip.Combat;
                Check(trip.Practice==(i>=3) && battle.enemies.Single().data.element==trip.ElementName,"Element and daily limit");
                float scale=Time.timeScale;
                trip.ReturnHome();
                trip.Step(Vector2.zero,4);
                Check(waves.Remaining==30 && trip.Stamina==initialTime,"Pause stops wave and stamina timers");
                if(i==2)
                {
                    trip.ReturnHome();
                    CheckPortalCost(trip,home);
                    trip.ReturnHome();
                    trip.transform.Find("HUD/Safe/Confirmation/Rim/Dialog/Confirm").GetComponent<Button>().onClick.Invoke();
                    Check(home.gameObject.activeSelf && !trip,"Abandon returns to home");
                    Check(!home.hud.transform.Find("Harvest"),"No settlement on abandon");
                    Check(bag.arenaEntries==3 && bag.cards.Count==cards,"No refund or card loss on abandon");
                    Check(Time.timeScale==scale,"Abandon restores clock");
                    continue;
                }
                trip.ReturnHome();
                long arenaEnergy=bag.energy;
                if(i==0 || i==6)
                {
                    battle.party.Single().cloakTime=1000;
                    var runner=battle.party.Single();
                    float baseAttack=runner.Attack,baseSpeed=runner.Speed;
                    for(int step=0;step<30;step++)
                    {
                        if(step%3==0)
                        {
                            var first=battle.enemies.Single();
                            first.body.position=Vector3.zero;
                            first.hp=0;
                            trip.Step(Vector2.zero,0);
                            Check(trip.GetComponentsInChildren<SpriteRenderer>().Count(r=>r.name=="MonsterCore" &&
                                Mathf.Approximately(r.sprite.bounds.size.y*r.transform.localScale.y,1.16f))>=first.level,
                                "First kill scatters arena crystals");
                        }
                        trip.Step(Vector2.zero,10);
                        if(step==0)Check(trip.transform.Find("HUD/Safe/Crystals"),"Arena crystals fly to hero");
                        foreach(var f in battle.enemies)
                        {
                            Check(f.data.element==trip.ElementName && f.SpawnWave<=waves.Wave,"Wave source");
                            f.hp=0;
                        }
                        trip.Step(Vector2.zero,0);
                        if(step%3==2 && step<29)
                        {
                            int wave=waves.Wave;
                            Check(waves.PortalOpen && waves.PortalTime==5 && battle.enemies.Count==0,"Wave cleared");
                            if(wave==2)
                            {
                                if(i==0)Check(trip.Stamina==0 && Mathf.Approximately(runner.Attack,baseAttack*.3f)
                                    && Mathf.Approximately(runner.Speed,baseSpeed*.3f),"Exhaustion weakens without ending combat");
                                var portal=trip.transform.Find("HUD/Safe/传送回基地");
                                var meal=portal.Find("补给").GetComponent<Button>();
                                float left=trip.Stamina;
                                meal.onClick.Invoke();
                                meal.onClick.Invoke();
                                Check(!meal.interactable && trip.Stamina==left+120 &&
                                    runner.Attack==baseAttack && runner.Speed==baseSpeed,"One paired meal per wave");
                                if(trip.Practice)Check(bag.supplies[Supplies.Food]==5 && bag.supplies[Supplies.Water]==5,
                                    "Practice meals do not spend warehouse inventory");
                            }
                            float remainingStamina=trip.Stamina;
                            trip.Step(Vector2.zero,4.75f);
                            Check(trip.Stamina==remainingStamina,"Intermission pauses stamina");
                            Check(waves.Wave==wave && waves.PortalOpen && battle.enemies.Count==0,"Portal holds spawns");
                            trip.Step(Vector2.zero,.25f);
                            Check(waves.Wave==wave+1 && !waves.PortalOpen && battle.enemies.Count==1,"Portal timeout");
                        }
                    }
                    Check(waves.Finished && waves.Wave==10 && battle.Kills==370,"Ten complete waves");
                    Check(i==0?bag.energy>arenaEnergy:bag.energy==arenaEnergy,"Only rewarded runs bank crystals");
                    Check(i==0?bag.supplies[Supplies.CoreStart+i]>cores:bag.supplies[Supplies.CoreStart+i]==cores,"Win core");
                }
                else if(i==1)
                {
                    battle.party.Single().cloakTime=1000;
                    var squad=trip.transform.Find("Squad");
                    var portal=trip.transform.Find("HUD/Safe/传送回基地").GetComponent<Button>();
                    trip.Step(Vector2.up,30);
                    CheckFocus(trip);
                    Check(squad.position.z>15 && !waves.PortalOpen,"Extra space and no portal with survivors");
                    foreach(var f in battle.enemies)f.hp=0;
                    trip.Step(Vector2.zero,0);
                    Check(waves.PortalOpen && !portal.gameObject.activeSelf,"Outside portal");
                    portal.onClick.Invoke();
                    Check(trip && trip.Exploring,"Cannot teleport remotely");
                    for(int n=0;n<45 && !portal.gameObject.activeSelf;n++)trip.Step(Vector2.down,.1f);
                    Check(portal.gameObject.activeSelf && waves.Wave==1,"Can reach center before timeout");
                    CheckFocus(trip);
                    portal.onClick.Invoke();
                    Check(!trip && bag.supplies[Supplies.CoreStart+i]==cores && bag.cards.Count==cards,"Early return without victory core");
                }
                else
                {
                    if(i==4)CheckFieldWeapons(trip,home);
                    if(i==3)
                    {
                        Check(battle.party.Count==5,"Five fighters for combat formation");
                        var target=battle.enemies.Single();
                        target.body.position=Vector3.right*4;
                        target.stun=5;
                        target.hp=1000000;
                        for(int tick=0;tick<12;tick++)
                        {
                            trip.Step(Vector2.up,.05f);
                            CheckFocus(trip);
                        }
                    }
                    foreach(var fighter in battle.party)fighter.hp=0;
                    trip.Step(Vector2.zero,0);
                    Check(bag.cards.Count==cards,"Arena defeat protects heroes");
                }
                var result=home.hud.transform.Find("Harvest");
                result.GetComponent<HarvestView>().Advance(10);
                result.Find("Done").GetComponent<Button>().onClick.Invoke();
            }
            Debug.Log("Arena checks passed, mean items "+drops/1000f);
        }

        static void CheckPortalCost(Expedition trip,HomeScene home)
        {
            var battle=trip.Combat;
            foreach(var member in battle.party)member.cloakTime=100;
            battle.party[2].hp=0;
            trip.Step(Vector2.zero,30);
            float chance=home.lootRules.rationChance;
            try
            {
                // Exactly one carried ration is available when two survivors reach the gate.
                home.lootRules.rationChance=1;
                var nearby=battle.enemies[0];
                nearby.body.position=Vector3.zero;
                nearby.hp=0;
                trip.Step(Vector2.zero,0);
                home.lootRules.rationChance=0;
                foreach(var enemy in battle.enemies)enemy.hp=0;
                trip.Step(Vector2.zero,0);
                var portal=trip.transform.Find("HUD/Safe/传送回基地");
                Check(portal.gameObject.activeSelf && battle.party.Count==2,"Two survivors at portal");
                var stock=home.Loot.supplies;
                var meal=portal.Find("补给").GetComponent<Button>();
                stock[Supplies.Food]=0;
                meal.onClick.Invoke();
                Check(stock[Supplies.Water]==2 && trip.Stamina==150,"Missing food never spends water");
                stock[Supplies.Food]=2;
                meal.onClick.Invoke();
                Check(stock[Supplies.Food]+stock[Supplies.Water]==1 && trip.Stamina==270,
                    "Pay four portions with one pickup and three stored portions");
            }
            finally{home.lootRules.rationChance=chance;}
        }

        static void CheckFieldWeapons(Expedition trip,HomeScene home)
        {
            var battle=trip.Combat;
            var hero=battle.party.Single();
            hero.cloakTime=100;
            var stock=home.Loot.supplies;
            stock[Supplies.Fire]=stock[Supplies.Frost]=stock[Supplies.Pulse]=1;
            Use(trip,Supplies.Fire);
            Check(!trip.transform.Find("燃烧瓶"),"No target preserves bottle");
            Use(trip,Supplies.Frost);
            Use(trip,Supplies.Pulse);
            trip.Step(Vector2.zero,10);
            var crew=battle.enemies;
            Check(crew.Count==4,"Four enemies for targeting");
            Vector3 origin=trip.transform.Find("Squad").position;
            crew[0].body.position=origin-Vector3.forward*5;
            for(int j=1;j<=3;j++)
                crew[j].body.position=origin+Vector3.forward*8+Vector3.right*((j-2)*3.5f);
            var before=crew.Select(f=>f.hp).ToArray();
            battle.ClearPath=(a,b)=>false;
            Use(trip,Supplies.Fire);
            Check(!trip.transform.Find("燃烧瓶"),"Wall blocks bottle");
            Use(trip,Supplies.Frost);
            Use(trip,Supplies.Pulse);
            Check(!trip.transform.Find("冰冻手雷") && crew[0].hp==before[0],"Walls block both items");
            battle.ClearPath=null;
            Use(trip,Supplies.Pulse);
            Check(crew[0].hp<before[0] && crew[0].stun==2 && crew.Skip(1).All(f=>f.stun<=0),
                "Pulse centered on formation includes five metre edge only");
            Use(trip,Supplies.Frost);
            trip.Step(Vector2.zero,.2f);
            var grenade=trip.transform.Find("冰冻手雷");
            Check(grenade && grenade.position.y>1 && crew[2].hp==before[2],"Arcing grenade before impact");
            trip.Step(Vector2.zero,.25f);
            Check(!grenade.gameObject.activeSelf && crew[0].Frozen==0,"Grenade ignores isolated enemy");
            for(int j=1;j<=3;j++)
                Check(crew[j].Frozen>2.9f && crew[j].stun>2.9f && crew[j].hp<before[j],"Freeze and hurt dense cluster");
            trip.Step(Vector2.zero,3.1f);
            Check(crew.All(f=>f.Frozen==0 && f.stun<=0),"Freeze expires");
            before=crew.Select(f=>f.hp).ToArray();
            Use(trip,Supplies.Fire);
            trip.Step(Vector2.zero,.2f);
            var bottle=trip.transform.Find("燃烧瓶");
            Check(bottle && bottle.position.y>1 && bottle.position.z>origin.z && crew[2].hp==before[2],
                "Bottle arcs toward densest group before igniting");
            trip.Step(Vector2.zero,.25f);
            Check(!bottle.gameObject.activeSelf && crew[0].hp==before[0] && crew[1].hp<before[1] &&
                crew[2].hp<before[2] && crew[3].hp<before[3],"Fire lands on the cluster, not the squad");
            float tick=before[2]-crew[2].hp;
            float left=crew[3].hp;
            crew[3].body.position=origin;
            crew[0].body.position=origin+Vector3.forward*8;
            trip.Step(Vector2.down,.5f);
            Check(crew[0].hp<before[0] && crew[3].hp==left,"Enemies may enter or leave a stationary fire");
            trip.Step(Vector2.zero,4.45f);
            Check(Mathf.Abs(before[2]-crew[2].hp-10*tick)<.05f,"Five seconds produce ten half-strength ticks");
            float after=crew[2].hp;
            trip.Step(Vector2.zero,.6f);
            Check(crew[2].hp==after,"Fire expires");
            stock[Supplies.Fire]=stock[Supplies.Frost]=stock[Supplies.Pulse]=0;
        }

        static void CheckRescue(HomeScene home,bool loseEscort=false,bool loseParty=false)
        {
            home.cityBattles=true;
            Expedition.Open(home,7);
            var trip=Object.FindObjectOfType<Expedition>();
            foreach(int index in trip.Selection.ToArray())trip.Toggle(index);
            trip.Toggle(trip.roster.FindIndex(u=>u.id==1001));
            trip.Deploy();
            var battle=trip.Combat;
            var city=trip.CityField;
            var squad=trip.transform.Find("Squad");
            var hero=battle.party.Single();
            Check(trip.EditorRescueSite.HasValue && battle.escorts.Count==0,"Guaranteed high tier survivor");
            var site=trip.EditorRescueSite.Value;
            void MoveTo(Vector3 point)
            {
                squad.position=point;
                city.Track(point);
                trip.Step(Vector2.zero,0);
                foreach(var enemy in battle.enemies)enemy.stun=60;
            }
            if(battle.enemies.Count==0)MoveTo(city.Encounters.First(s=>s.lotIndex<0).position);
            var resident=battle.enemies.First();
            resident.body.position=hero.Pos;
            hero.stun=60;
            resident.stun=60;
            trip.Step(Vector2.zero,0);
            Check(resident.alert,"Visible player triggers chase");
            var sight=battle.ClearPath;
            battle.ClearPath=(a,b)=>false;
            trip.Step(Vector2.zero,0);
            Check(!resident.alert,"Breaking line of sight stops attacks");
            battle.ClearPath=sight;
            hero.cloakTime=60;
            MoveTo(site);
            trip.Step(Vector2.zero,1.6f);
            Check(battle.escorts.Count==0 && trip.transform.Find("HUD/Safe/Rescue"),"Hold for rescue");
            MoveTo(trip.Entrance);
            MoveTo(site);
            trip.Step(Vector2.zero,1.6f);
            Check(battle.escorts.Count==0,"Leaving resets rescue");
            trip.Step(Vector2.zero,1.5f);
            var npc=battle.escorts.Single();
            Check(trip.Art.GetComponentsInChildren<TextMesh>().Count(t=>t.name=="LevelText")==
                battle.party.Count+battle.enemies.Count,"Escorts have no level label");
            var escortBar=trip.Art.GetComponentsInChildren<SpriteRenderer>().Single(r=>r.name=="Bar" && !r.transform.Find("LevelText"));
            var props=new MaterialPropertyBlock();
            escortBar.GetPropertyBlock(props);
            Check(props.GetFloat("_HideLevel")==1 && props.GetVector("_Vitals").x>0,"Escort health without badge");
            int cards=home.Loot.cards.Count;
            int recruits=home.Loot.cards.Count(c=>LootRules.Recruit(c.id));
            Check(battle.party.Count==1 && npc.data.job=="Civilian" && LootRules.Recruit(npc.data.id),"Civilian uses no hero slot");
            if(loseParty)
            {
                hero.hp=0;
                trip.Step(Vector2.zero,.1f);
                Check(!trip && home.Loot.cards.Count(c=>LootRules.Recruit(c.id))==recruits &&
                    home.hud.transform.Find("Harvest/全队阵亡"),"Escort cannot prevent defeat or award a card");
                home.hud.transform.Find("Harvest").GetComponent<HarvestView>().Advance(10);
                return;
            }
            if(loseEscort)
            {
                int kills=battle.Kills;
                npc.hp=0;
                trip.Step(Vector2.zero,0);
                Check(battle.escorts.Count==0 && battle.party.Count==1 && battle.Kills==kills,"Escort death is not a party or enemy death");
                MoveTo(trip.Entrance);
                trip.ReturnHome();
                trip.Step(Vector2.zero,Expedition.ExitSeconds);
                Check(!trip && home.Loot.cards.Count==cards,"No card for dead escort");
                home.hud.transform.Find("Harvest").GetComponent<HarvestView>().Advance(10);
                return;
            }
            MoveTo(trip.Entrance);
            for(int i=0;i<500 && Vector3.Distance(npc.Pos,trip.Entrance)>3;i++)
            {
                foreach(var e in battle.enemies)e.stun=60;
                trip.Step(Vector2.zero,.1f);
            }
            Check(Vector3.Distance(npc.Pos,trip.Entrance)<=3 && city.Free(npc.Pos),"Escort follows through city");
            Check(home.Loot.cards.Count==cards,"No card before extraction");
            trip.ReturnHome();
            trip.Step(Vector2.zero,Expedition.ExitSeconds);
            Check(!trip && home.Loot.cards.Count==cards+1 && home.Loot.cards.Last().id==npc.data.id &&
                home.Loot.cards.Last().level==1,"Surviving escort awards one level-one hero");
            home.hud.transform.Find("Harvest").GetComponent<HarvestView>().Advance(10);
        }

        static void CheckFullWheel(HomeScene home,Expedition trip)
        {
            int[] stock=home.Loot.supplies;
            var prior=(int[])stock.Clone();
            var pack=trip.transform.Find("HUD/Safe/Field pack").GetComponent<WorldPack>();
            var touch=new PointerEventData(EventSystem.current){position=pack.transform.position};
            try
            {
                foreach(int index in Supplies.Equipment)stock[index]=1;
                pack.OnPointerDown(touch);
                var slots=pack.transform.Find("Wheel").GetComponentsInChildren<Image>()
                    .Where(icon=>icon.name.StartsWith("Item ")).Select(icon=>icon.rectTransform.anchoredPosition).ToArray();
                Check(slots.Length==14 && slots.All(p=>slots.Count(q=>Vector2.Distance(p,q)<152)==1),
                    "Full wheel fits all combat supplies and one selected tool");
            }
            finally
            {
                pack.OnPointerUp(touch);
                Array.Copy(prior,stock,stock.Length);
            }
        }

        static void CheckPack(HomeScene home,Expedition trip,Transform squad)
        {
            var inventory=home.Loot.supplies;
            for(int i=0;i<inventory.Length;i++)inventory[i]=1;
            var pack=trip.transform.Find("HUD/Safe/Field pack").GetComponent<WorldPack>();
            var wheel=pack.transform.Find("Wheel");
            var hero=trip.Combat.party[0];
            var point=squad.position;
            float scale=Time.timeScale;
            var e=new PointerEventData(EventSystem.current);
            try
            {
                pack.OnPointerDown(e);
                trip.Step(Vector2.right,1);
                Check(wheel.gameObject.activeSelf && Time.timeScale==0 && squad.position==point &&
                    wheel.Find("Item 5") && !wheel.Find("Item 6"),"Pause and exclude materials");
                var kit=wheel.Find("Item "+Supplies.Medkit);
                Check(kit.gameObject.activeSelf && kit.Find("医疗箱").GetComponent<RawImage>().texture,
                    "Medkit on full wheel");
                e.position=kit.position;
                pack.OnPointerUp(e);
                Check(inventory[Supplies.Medkit]==1,"Preserve kit at full health");
                hero.hp=hero.Max*.4f;
                pack.OnPointerDown(e);
                e.position=kit.position;
                pack.OnPointerUp(e);
                Check(inventory[Supplies.Medkit]==0 && Mathf.Approximately(hero.Ratio,.7f),"Use one kit");
                pack.OnPointerDown(e);
                e.position=wheel.Find("Item 0").position;
                pack.OnDrag(e);
                e.position=pack.transform.position;
                pack.OnPointerUp(e);
                Check(inventory[0]==1 && Time.timeScale==scale,"Cancel restores time");
                hero.hp=hero.Max*.5f;
                pack.OnPointerDown(e);
                e.position=wheel.Find("Item 2").position;
                pack.OnDrag(e);
                e.position=wheel.Find("Item 5").position;
                pack.OnPointerUp(e);
                Check(inventory[2]==1 && inventory[5]==0 && hero.guardTime==10,"Release on outer ring only");
                pack.OnPointerDown(e);
                e.position=wheel.Find("Item 2").position;
                pack.OnPointerUp(e);
                Check(inventory[2]==0 && hero.hp==hero.Max,"Large potion caps at full health");
                hero.guardTime=0;
                hero.hp=hero.Max;
            }
            finally
            {
                Time.timeScale=scale;
                Array.Clear(inventory,0,inventory.Length);
            }
        }

        static void Use(Expedition trip,int item)
        {
            var pack=trip.transform.Find("HUD/Safe/Field pack").GetComponent<WorldPack>();
            var e=new PointerEventData(EventSystem.current);
            pack.OnPointerDown(e);
            var slot=pack.transform.Find("Wheel/Item "+item);
            e.position=slot.gameObject.activeSelf?slot.position:pack.transform.position;
            pack.OnPointerUp(e);
        }

        static void SpecialMaterials(HomeScene home)
        {
            var bag=home.Loot;
            void Click(string path)=>home.hud.transform.Find(path).GetComponent<Button>().onClick.Invoke();
            bag.supplies[Supplies.CoreStart+1]=99;
            for(int rank=1;rank<=15;rank++)
            {
                for(int i=Supplies.Blueprint;i<Supplies.Wild;i++)bag.supplies[i]=rank;
                bag.supplies[Supplies.CoreStart]=rank-1;
                Click("Special shelters/光");
                Click("Confirmation/Rim/Dialog/Confirm");
                Check(home.Confirmation.IsOpen && !home.hud.transform.Find("Shop") &&
                    home.hud.transform.Find("Confirmation/Rim/Dialog/Message").GetComponent<Text>().text.Contains("500 能量"),
                    "Quote one missing core");
                home.Confirmation.Cancel();
                Check(home.Confirmation.IsOpen,"Restore shelter after cancelling");
                home.Confirmation.Cancel();
                Check(bag.shelterRanks[0]==rank-1 && bag.supplies.Skip(Supplies.Blueprint).Take(5).All(q=>q==rank)
                    && bag.supplies[Supplies.CoreStart]==rank-1,"Reject insufficient matching cores without spending materials");
                bag.supplies[Supplies.CoreStart]=rank;
                Click("Special shelters/光");
                Click("Confirmation/Rim/Dialog/Confirm");
                Check(bag.shelterRanks[0]==rank && bag.supplies.Skip(Supplies.Blueprint).Take(5).All(q=>q==0),
                    "Special shelter rank and costs");
                Check(bag.supplies[Supplies.CoreStart]==0 && bag.supplies[Supplies.CoreStart+1]==99,"Only matching cores spent");
            }
            Click("Special shelters/光");
            Click("Confirmation/Rim/Dialog/Confirm");
            Check(bag.shelterRanks[0]==15,"Cap special shelter at 15");
        }

        static void CheckInventory(HomeScene home)
        {
            var bag=home.Loot;
            var data=BattleData.Load();
            var old=JsonUtility.FromJson<LootBag>("{\"heroes\":[1101,1101],\"shelters\":[5]}");
            old.Prepare(data,new int[0]);
            Check(old.supplies.Length==Supplies.Count,"Legacy save receives empty supply stacks");
            var legacy=new LootBag{supplies=new[]{1,2,3,4,5,6,7,8,9},energy=100};
            legacy.Prepare(data,new int[0]);
            Check(legacy.supplies[8]==9 && legacy.supplies.Skip(9).All(n=>n==0),"Preserve old item IDs");
            var wildTarget=legacy.cards.First();
            legacy.supplies[Supplies.Wild]=4;
            var none=new System.Collections.Generic.HashSet<HeroCard>();
            Check(!legacy.Upgrade(wildTarget,none,2) && !legacy.Upgrade(wildTarget,none,4) &&
                legacy.Upgrade(wildTarget,none,3) && legacy.supplies[Supplies.Wild]==1 &&
                wildTarget.level==2 && legacy.energy==0,"Wild card substitution");
            old.supplies[2]=4;
            old.supplies[8]=7;
            var restored=JsonUtility.FromJson<LootBag>(JsonUtility.ToJson(old));
            restored.Prepare(data,new int[0]);
            Check(restored.supplies.SequenceEqual(old.supplies),"Persist unused supplies and materials");
            var team=new System.Collections.Generic.List<Fighter>{
                new Fighter(data.Get(1001),null,1),new Fighter(data.Get(1002),null,1)};
            Check(!Supplies.Apply(0,team),"Full health preserves potion");
            Check(!Supplies.Apply(Supplies.Medkit,team),"Full health preserves medkit");
            team[0].hp=team[0].Max*.2f;
            team[1].hp=team[1].Max*.8f;
            team.Add(new Fighter(data.Get(1003),null,1){hp=0});
            Check(Supplies.Apply(Supplies.Medkit,team) && Mathf.Approximately(team[0].Ratio,.5f)
                && team[1].Ratio==1 && !team[2].Alive,"Medkit heals every survivor, capped at max");
            team.RemoveAt(2);
            team[0].hp=0;
            Check(!Supplies.Apply(2,team) && team[0].hp==0,"Potion ignores fallen heroes");
            for(int i=0;i<3;i++)
            {
                team[0].hp=team[0].Max*.35f;
                team[1].hp=team[1].Max*.3f;
                Check(team[0].hp<team[1].hp && Supplies.Apply(i,team) &&
                    Mathf.Approximately(team[0].Ratio,.35f) && Mathf.Approximately(team[1].Ratio,.3f+.2f*(i+1)),
                    "Potion targets lowest percentage, not lowest HP");
            }
            foreach(var f in team)f.hp=f.Max*.5f;
            Check(Supplies.Apply(0,team) && Mathf.Approximately(team[0].Ratio,.7f) && team[1].Ratio==.5f,
                "Ties follow party order");
            Check(Supplies.Apply(1,team) && Mathf.Approximately(team[1].Ratio,.9f),"Recheck target after healing");
            for(int i=3;i<6;i++)Check(Supplies.Apply(i,team),"Consumable "+i);
            foreach(int i in Supplies.Materials)Check(!Supplies.Apply(i,team),"Material is never usable");
            foreach(int i in new[]{Supplies.Rage,Supplies.Cloak,Supplies.Barrier})
                Check(Supplies.Apply(i,team),"Group supply "+i);
            Check(team.All(f=>f.rageTime==10 && f.cloakTime==5 && f.shieldTime==10 &&
                Mathf.Approximately(f.shield,.3f*f.Max)),"New timed effects");
            foreach(var f in team)
            {
                Check(f.bootsTime==10 && f.guardTime==10 && f.swordTime==10,"Team buffs");
                f.Tick(10);
                Check(f.bootsTime<=0 && f.guardTime<=0 && f.swordTime<=0,"Timed effects expire");
            }
            old.Prepare(data,new int[0]);
            Check(old.cards.Count==3 && old.cards.Select(c=>c.key).Distinct().Count()==3,"Migrate duplicates once");
            var black=old.Strongest(1001);
            Check(!old.LoseHero(black.key) && black.level==1,"Last starter protected");
            black.level=6;
            Check(old.LoseHero(black.key) && black.level==1 && old.cards.Contains(black),"Downgrade lone starter");
            old.heroes.Add(1001);
            old.Prepare(data,new int[0]);
            black.level=4;
            Check(old.LoseHero(black.key) && !old.cards.Contains(black) && old.Strongest(1001).level==1,
                "Spare starter remains");
            var starter=bag.cards.Single();
            for(int i=0;i<11;i++)bag.heroes.Add(1101);
            bag.coreCount=10;
            void Click(string path)=>home.hud.transform.Find(path).GetComponent<Button>().onClick.Invoke();
            Click("Backpack");
            var hero=bag.cards[1];
            var materials=new System.Collections.Generic.HashSet<HeroCard>(bag.cards.Skip(9));
            Check(!bag.Upgrade(hero,materials) && bag.cards.Count==12,"No energy");
            var initialStock=bag.supplies;
            bag.supplies=new int[Supplies.Count];
            Click("Inventory/Tab 2");
            Check(home.hud.transform.Find("Inventory/Cards/Content").childCount==0 &&
                home.hud.transform.Find("Inventory/暂无道具"),"Empty inventory hides all items");
            bag.supplies[Supplies.Rage]=2;
            bag.supplies[Supplies.Wild]=1;
            bag.supplies[Supplies.Wood]=1;
            Click("Inventory/Tab 2");
            var items=home.hud.transform.Find("Inventory/Cards/Content");
            Check(items.childCount==2 && items.Find("Slot 0/狂暴针剂") && items.Find("Slot 1/万能英雄卡"),
                "Only owned items in catalog order");
            Click("Inventory/Cards/Content/Slot 0");
            Check(home.hud.transform.Find("Inventory/Supply detail/Panel").GetComponentsInChildren<Text>()
                .Any(t=>t.text==Supplies.Effects[Supplies.Rage]),"Filtered item opens matching effect");
            Click("Inventory/Supply detail/Panel/Dismiss");
            Check(bag.supplies[Supplies.Rage]==2 && items.gameObject.activeInHierarchy,"Inspect without spending");
            bag.supplies=initialStock;
            Click("Inventory/Tab 3");
            Check(home.hud.transform.Find("Inventory/Cards/Content/Slot 0/粮食") &&
                !home.hud.transform.Find("Inventory/Tab 4"),"Materials are the last tab");
            Click("Inventory/Back");
            Click("Special shelters/Crystal");
            Click("Confirmation/Rim/Dialog/Confirm");
            Check(bag.energy==100 && !bag.ConvertStoredCores(),"Exchange legacy stock once");
            Click("Backpack");
            bag.cards.Last().id=1102;
            Check(!bag.Upgrade(hero,materials) && bag.energy==100 && bag.cards.Count==12 &&
                hero.level==1,"Reject different hero without consuming cards or energy");
            bag.cards.Last().id=1101;
            bag.cards.Last().level=2;
            Check(!bag.Upgrade(hero,materials) && bag.energy==100,"Reject mixed levels");
            bag.cards.Last().level=1;
            bag.supplies[Supplies.Wild]=3;
            Click("Inventory/Tab 0");
            Click("Inventory/Compact");
            Check(home.hud.transform.Find("Inventory/Cards/Content").childCount==2,"One tile per hero");
            Click("Inventory/Cards/Content/Slot 1");
            var grid=home.hud.transform.Find("Inventory/Cards").GetComponent<ScrollRect>();
            Check(grid.content.childCount==11 && grid.vertical,"All matching materials plus wild stack");
            bool Ready()=>home.hud.transform.Find("Inventory/Upgrade").GetComponent<Button>().interactable;
            Click("Inventory/Cards/Content/Slot 0/Plus");
            Click("Inventory/Cards/Content/Slot 1");
            Check(!Ready(),"No implicit wild consumption");
            Click("Inventory/Cards/Content/Slot 2");
            Check(Ready(),"Manual mixed selection");
            Click("Inventory/Cards/Content/Slot 0/Minus");
            Check(!Ready(),"Deselect wild");
            Click("Inventory/AutoSelect");
            Check(Ready(),"Auto select three heroes");
            Click("Inventory/Upgrade");
            Click("Confirmation/Rim/Dialog/Confirm");
            Check(bag.cards.Count==9 && hero.level==2 && starter.level==1 && bag.energy==0 &&
                bag.supplies[Supplies.Wild]==3,"Prefer heroes and preserve target");
            var saved=JsonUtility.FromJson<LootBag>(JsonUtility.ToJson(bag));
            saved.Prepare(data,new int[0]);
            Check(saved.cards.Single(c=>c.key==hero.key).Unit(data).level==2,"Persist individual level");
            bag.cards.Last().level=2;
            bag.energy=200;
            Click("Inventory/Sort");
            Click("Inventory/Cards/Content/Slot 1");
            Check(home.hud.transform.Find("Inventory/Cards/Content").childCount==2,"Highest even when ascending");
            Click("Inventory/AutoSelect");
            Click("Inventory/Upgrade");
            Click("Confirmation/Rim/Dialog/Confirm");
            Check(hero.level==3 && bag.supplies[Supplies.Wild]==1 && bag.energy==0,"Fill only two missing cards");
            Click("Inventory/All");
            Check(home.hud.transform.Find("Inventory/Cards/Content").childCount==8,"Restore full list");
            bag.cards.RemoveAll(c=>c!=starter);
            bag.supplies[Supplies.Wild]=0;
            int free=Array.IndexOf(home.Board.Levels,0);
            if(free>=0)
            {
                bag.shelters.Add(5);
                Click("Inventory/Tab 1");
                Click("Inventory/Cards/Content/Slot 0");
                Click("Confirmation/Rim/Dialog/Confirm");
                Check(home.Board.Levels[free]==5 && bag.shelters.Count==0,"Place stored card");
                home.Board.Remove(free,5);
                home.Refresh();
            }
            else Click("Inventory/Back");
            var levels=home.Board.Levels;
            var original=(int[])levels.Clone();
            for(int i=0;i<levels.Length;i++)levels[i]=1;
            levels[13]=0;
            bag.shelters.AddRange(new[]{3,8});
            home.Refresh();
            Click("Backpack");
            Click("Inventory/Tab 1");
            Click("Inventory/Cards/Content/Slot 1/Apply");
            Check(levels[13]==8 && home.Board.Selected==13 && bag.shelters.SequenceEqual(new[]{3}),
                "Apply chosen shelter to last vacancy");
            Click("Backpack");
            Click("Inventory/Tab 1");
            Check(!home.hud.transform.Find("Inventory/Cards/Content/Slot 0/Apply").GetComponent<Button>().interactable,
                "Disable apply on full board");
            Click("Inventory/Cards/Content/Slot 0/Apply");
            Check(bag.shelters.SequenceEqual(new[]{3}) && levels[13]==8,"Full board preserves card");
            Click("Inventory/Back");
            bag.shelters.Clear();
            original.CopyTo(levels,0);
            home.Refresh();
        }

        static void CheckHarvest(HomeScene home)
        {
            var bag=new LootBag();
            bag.heroes.AddRange(new[]{1101,1101,1105});
            bag.shelters.AddRange(new[]{1,2,3,4,5,6,7,8,15});
            bag.coreCount=32;
            bag.supplies[6]=2;
            long initial=home.Loot.energy;
            Check(bag.CoreEnergy==320,"Unified core value");
            home.Loot.energy+=bag.CoreEnergy;
            var input=home.sceneCamera.GetComponent<Physics2DRaycaster>();
            HarvestView.Show(home,bag);
            var panel=home.hud.transform.Find("Harvest");
            string Balance()=>panel.Find("Energy/Value").GetComponent<Text>().text;
            var view=panel.GetComponent<HarvestView>();
            var scroll=panel.Find("Card viewport").GetComponent<ScrollRect>();
            var cards=scroll.content;
            var cores=panel.Find("Crystals").GetComponentsInChildren<Image>();
            Check(cores.Length==1 && panel.Find("Crystals/x32") &&
                Balance()==initial.ToString("N0"),"One total before conversion");
            Check(cards.childCount==12 && cards.Find("Reward 20007/粮食") &&
                !cards.Find("Reward 20007").GetComponent<Button>() && scroll.vertical && !scroll.horizontal &&
                cards.rect.height>scroll.viewport.rect.height,"All cards scroll during conversion");
            float compact=scroll.viewport.rect.height;
            Check(cards.GetChild(0).position.y==cards.GetChild(2).position.y &&
                cards.GetChild(3).position.y<cards.GetChild(2).position.y,"Three cards per row");
            bool Visible(string name)
            {
                var slot=(RectTransform)cards.Find(name);
                float center=scroll.viewport.InverseTransformPoint(slot.position).y;
                return center+slot.rect.yMax<=scroll.viewport.rect.yMax &&
                    center+slot.rect.yMin-50>=scroll.viewport.rect.yMin;
            }
            Canvas.ForceUpdateCanvases();
            Check(Visible("Reward 1") && !Visible("Reward 1105"),"First row visible on entry");
            scroll.verticalNormalizedPosition=0;
            Canvas.ForceUpdateCanvases();
            view.Advance(.6f);
            Check(Balance()==initial.ToString("N0") && scroll.viewport.rect.height==compact,"Wait for crystal arrival");
            view.Advance(.25f);
            Check(Balance()==(initial+320).ToString("N0"),"Credit combined stack on arrival");
            float middle=scroll.viewport.rect.height;
            Check(middle>compact && Visible("Reward 1105"),"Expand without losing last row");
            view.Advance(5);
            Check(Balance()==(initial+320).ToString("N0") && home.Loot.energy==initial+320,"No double credit");
            Check(!input.enabled && !cores[0].gameObject.activeInHierarchy && scroll.viewport.rect.height>middle &&
                Mathf.Abs(cards.anchoredPosition.y-(cards.rect.height-scroll.viewport.rect.height))<.1f &&
                Visible("Reward 1105"),"Keep last row after crystal collapse");
            scroll.verticalNormalizedPosition=1;
            Check(cards.Find("Reward 5/Card/Armored rim"),"Full shelter scene");
            cards.Find("Reward 5").GetComponent<Button>().onClick.Invoke();
            var inspection=home.hud.transform.Find("Shelter inspection").GetComponent<ShelterCardView>();
            inspection.OnPointerClick(new PointerEventData(EventSystem.current));
            Check(!input.enabled,"Detail keeps modal input locked");
            var hero=cards.Find("Reward 1101");
            Check(hero.Find("Hero").GetComponent<RawImage>().texture==Resources.Load<Texture2D>("Home/Cards"),"Gallery atlas");
            Check(hero.GetComponentInChildren<Text>().text.Contains("x2"),"Group duplicate cards");
            hero.GetComponent<Button>().onClick.Invoke();
            panel.Find("Hero detail").GetComponent<Button>().onClick.Invoke();
            panel.Find("Done").GetComponent<Button>().onClick.Invoke();
            Check(input.enabled && !home.hud.transform.Find("Harvest"),"Release warehouse input");
        }

        static void EnemyProgression(BattleData data)
        {
            var rng=new System.Random(912);
            var rules=new LootRules();
            var seen=new System.Collections.Generic.HashSet<int>();
            var items=new System.Collections.Generic.HashSet<int>();
            var elements=new System.Collections.Generic.HashSet<int>();
            for(int level=1;level<=15;level++)
            {
                var roster=new EnemyRoster(data,level);
                var active=new System.Collections.Generic.HashSet<int>();
                int elemental=0,cores=0;
                for(int i=0;i<20000;i++)
                {
                    var unit=roster.Roll(rng);
                    active.Add(unit.id);
                    var reward=rules.EnemyReward(unit,level,rng);
                    int bonus=LootRules.ElementReward(unit);
                    if(unit.element=="无")
                    {
                        Check(bonus==0 && unit.kind=="Zombie" && (reward==0 || reward==level),"Normal zombie loot");
                        continue;
                    }
                    Check(Supplies.IsItem(bonus) && Supplies.Names[bonus-Supplies.First]==unit.element+"核心","Matching core");
                    elements.Add(bonus);
                    elemental++;
                    Check(level>=6 && (reward==level || Supplies.IsItem(reward)),"Guaranteed elemental drop");
                    if(reward==level)cores++;else items.Add(reward);
                }
                int tier=Math.Min(level,10);
                Check(seen.IsSubsetOf(active) && active.Count==tier+Math.Max(0,tier-5)+(tier>=6?1:0),"Unlocks at "+level);
                Check(Math.Abs(elemental/200f-(tier<6?0:tier-1))<1,"Rare population at "+level);
                if(elemental>0)Check(Math.Abs(cores/(float)elemental-.6f)<.08f,"Elemental core split");
                seen=active;
            }
            Check(elements.Count==7 && items.Count==28 && items.Contains(Supplies.First+Supplies.Medkit),
                "All supply and elemental drops reachable");
        }

        static void ChestBundles()
        {
            int[] ids={Supplies.Wood,Supplies.Stone,Supplies.Iron,Supplies.Water,Supplies.Food};
            int[] counts=new int[5],weights={27,21,26,12,14};
            for(int seed=0;seed<10000;seed++)
            {
                var bundles=new ChestMaterials(seed,false);
                for(int box=1;box<=10;box++)
                {
                    var (item,count)=bundles.Next();
                    Check(count==(box<=4?2:box<=8?1:0),"Bundle quantity and cap");
                    if(count==0)continue;
                    int index=Array.IndexOf(ids,item);
                    Check(index>=0,"Only basic materials in bundles");
                    counts[index]++;
                }
            }
            for(int i=0;i<5;i++)Check(Math.Abs(counts[i]-weights[i]*800)<800,"Bundle weight within 1 point");
            var legacy=JsonUtility.FromJson<LootBag>("{\"openedFirstChest\":true}");
            Check(!legacy.bankedChestMaterials,"Opening a chest alone cannot consume the guarantee");
            for(int seed=0;seed<10;seed++)
                Check(new ChestMaterials(seed,true).Next()==(Supplies.Wood,2),"Retry first wood until banked");
        }

        static void Rules()
        {
            ChestBundles();
            var custom=new LootWeights{entries=new[]{
                new LootWeights.Entry{id=Supplies.First,weight=1},
                new LootWeights.Entry{id=Supplies.First+Supplies.Medkit,weight=3},
                new LootWeights.Entry{id=Supplies.First+1,weight=0},
                new LootWeights.Entry{id=Supplies.First+Supplies.Blueprint,weight=100}}};
            var sample=new System.Random(86);
            int kits=0;
            for(int n=0;n<20000;n++)
            {
                int id=custom.Draw(LootWeights.Pool.Chest,3,sample);
                if(id==Supplies.First+Supplies.Medkit)kits++;
                else Check(id==Supplies.First,"Exclude disabled and locked drops");
            }
            Check(Math.Abs(kits-15000)<300,"Weight 3 out of 4");
            foreach(var entry in LootWeights.Current.entries)
                if(Supplies.IsItem(entry.id))Check(entry.name==Supplies.Names[entry.id-Supplies.First],"Loot table ID");
            foreach(int tier in new[]{3,4})
            {
                int slots=tier==3?26:31;
                var rolls=new System.Random(142+tier);
                var totals=new System.Collections.Generic.Dictionary<int,int>();
                for(int n=0;n<slots*10000;n++)
                {
                    int reward=LootRules.Reward(tier,rolls);
                    // Group professions and shelter levels back into their original draw slots.
                    int slot=LootRules.Recruit(reward)?LootRules.RecruitStart:
                        Supplies.IsItem(reward)?reward:reward==0?0:1;
                    totals.TryGetValue(slot,out int previous);
                    totals[slot]=previous+1;
                }
                Check(totals.Count==slots && totals.Values.All(n=>Math.Abs(n-10000)<500),
                    "Equal weights for each supply, both card categories and empty chests");
            }
            var data=BattleData.Load();
            EnemyProgression(data);
            var rules=new LootRules();
            Check(rules.zombieChance==.20f && rules.monsterChance==.60f && rules.roomChance==.20f,"Loot chances");
            Check(!rules.DropsCore("Zombie",rules.zombieChance) && rules.DropsCore("Monster",0),"Drop threshold");
            for(int tier=2;tier<=15;tier++)
                Check(rules.ChestChance(tier)>rules.ChestChance(tier-1),"Rising chest odds");
            var legacy=JsonUtility.FromJson<LootBag>("{\"cores\":[2,0,0,0,3,0,0,0,0,0,0,0,0,0,1]}");
            legacy.Prepare(data,new int[0]);
            legacy.openedFirstChest=true;
            var saved=JsonUtility.FromJson<LootBag>(JsonUtility.ToJson(legacy));
            saved.Prepare(data,new int[0]);
            Check(saved.coreCount==32 && saved.CoreEnergy==320 && saved.openedFirstChest,"Persist first chest and migrate once");
            var rng=new System.Random(123);
            for(int level=1;level<=15;level++)
            {
                int min=Math.Max(1,level-5);
                var seen=new System.Collections.Generic.HashSet<int>();
                for(int i=0;i<2000;i++)
                {
                    int reward=LootRules.Reward(level,rng);
                    seen.Add(reward);
                    if(LootRules.Recruit(reward))
                    {
                        var unit=LootRules.Hero(data,reward);
                        Check(unit.kind=="Hero" && unit.element=="无" && unit.level==1,"Neutral recruits");
                    }
                    else Check(Supplies.IsItem(reward) || reward==0 || (reward>=min && reward<=level),"Shelter reward bounds");
                }
                Check(level>3 || seen.All(id=>!Supplies.Advanced(id-Supplies.First)),"Advanced drops require level four");
                Check(!seen.Any(id=>Supplies.IsCore(id-Supplies.First)) && seen.Contains(Supplies.First+Supplies.Medkit),
                    "Medkits available, elemental cores excluded");
                int supplyCount=level<=3?23:28;
                Check(seen.Count==level-min+7+supplyCount,"Every reward reachable");
            }
            var depot=new CityPlan.Lot(Vector2.zero,Vector2.right,new Vector2(21,17.4f),CityPlan.Depot);
            var rooms=new System.Collections.Generic.HashSet<Rect>();
            foreach(int x in new[]{-17,0,17})
            foreach(int z in new[]{-12,0,12})rooms.Add(LootRules.Room(depot,new Vector2(x,z)));
            Check(rooms.Count==7,"Six maintenance rooms and one hall");
            Check(rooms.SetEquals(LootRules.Rooms(depot)),"Completion includes each maintenance room");
            Check(Resources.LoadAll<Sprite>("World/ShelterDrops").Length==15,"Shelter sprites");
            Check(Resources.LoadAll<Sprite>("World/EmberChest").Length==2,"Chest states");
            Check(Resources.Load<Texture2D>("Home/Cards"),"Recruit art");
        }
    }
}
