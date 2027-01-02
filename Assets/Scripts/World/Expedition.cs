using System.Collections.Generic;
using Sanctuary.Home;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Sanctuary.World
{
    public sealed partial class Expedition : MonoBehaviour
    {
        // One engine unit is 100 design pixels on the XZ plane.
        public const float Width = 10 * 1080 / 100f, Depth = 5 * 1920 / 100f;
        public const int Limit = 5;
        const string FormationKey = "Shelter.Formation.v1";
        const float WorldViewScale = 1.6f;
        public int Level { get; private set; }
        // 40% weaker, 50% matching, 10% stronger. Excess at either cap stays local.
        public static int EnemyLevel(int shelter,int percentile) =>
            Mathf.Clamp(shelter+(percentile<40?-1:percentile<90?0:1),1,ShelterBoard.MaxLevel);
        public float Speed => data.Get(3001).speed + data.Get(3001).speedGain * (Level - 1);
        public int Capacity => 12 + 4 * Level;
        public IReadOnlyList<int> Selection => selected;
        public bool Exploring { get; private set; }
        public const float ExitRadius=5, ExitSeconds=3;
        public Vector3 Entrance {get;private set;}
        public Vector3 ExitCenter=>Entrance+Vector3.forward*ShelterGate.Offset;
        public bool Extracting {get;private set;}
        public float ExitProgress {get;private set;}
        ShelterGate gate;
        internal Vector3 ExitScreenPoint=>view.WorldToScreenPoint(gate.ButtonPoint);
        bool AtEntrance => (squad.position-ExitCenter).sqrMagnitude<=ExitRadius*ExitRadius &&
            (!CityField || CityField.CanReachShelter(squad.position,ExitCenter));

        readonly List<int> selected = new List<int>();
        Transform preview;
        FormationStage stage;
        GameObject ground;
        Mesh displayMesh;
        bool deployed,leaving;
        public readonly List<UnitData> roster = new List<UnitData>();
        public Battle Combat {get;private set;}
        BattleData data;
        BattleAssets assets;
        public BattleView Art {get;private set;}
        BattleData.Item item;
        public int HeroLevel(int index) => roster[index].level;
        HomeScene home;
        ExpeditionUI ui;
        Camera view;
        Transform squad;
        Material pavement;
        MeadowScenery scenery;
        public City.CityBattlefield CityField {get;private set;}
        WorldPopulation population;
        CityRescue rescue;
        ExpeditionLoot loot;
        internal int RoomCount=>loot.RoomCount;
        internal int VisitedRooms=>loot.VisitedRooms;
        readonly List<HeroCard> fallen=new List<HeroCard>();
        const float PartySpeedScale=.7f;
        public int PopulationSize=>population?.Count??0;
        public int RemainingPopulation=>population?.Remaining??0;
#if UNITY_EDITOR
        public Vector3? EditorRescueSite=>rescue?.FirstSite;
#endif
        readonly Dictionary<Transform,Vector3> offsets=new Dictionary<Transform,Vector3>();
        public Vector3 Heading {get;private set;}=Vector3.forward;
        Scene world;
        Vector2 bounds;

        public static void Open(HomeScene source,int level)=>Open(source,level,-1);
        static void Open(HomeScene source, int level,int element)
        {
            var root = new GameObject("Expedition");
            var trip = root.AddComponent<Expedition>();
            if (Application.isPlaying)
            {
                trip.world = SceneManager.CreateScene("Outside");
                SceneManager.MoveGameObjectToScene(root, trip.world);
            }
            trip.home = source;
            trip.Level = level;
            trip.ArenaElement=element;
            try
            {
                trip.Setup();
            }
            catch
            {
                root.SetActive(false);
                trip.UnloadWorld();
                throw;
            }
            source.gameObject.SetActive(false);
            source.sceneCamera.gameObject.SetActive(false);
            if(Application.isPlaying && !FindObjectOfType<AudioListener>())
                trip.view.gameObject.AddComponent<AudioListener>();
            trip.PlayBattleMusic();
        }

        Transform Child(string label)
        {
            var child = new GameObject(label).transform;
            child.SetParent(transform, false);
            return child;
        }

        void Setup()
        {
            view = Child("World Camera").gameObject.AddComponent<Camera>();
            view.tag = "MainCamera";
            view.orthographic = true;
            view.allowHDR = false;
            view.allowMSAA = false;
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = HomeScene.ColorOf(0x101D30);
            squad = Child("Squad");
            // Display only. A primitive quad requests MeshCollider, stripped in the mini game.
            displayMesh = new Mesh {
                name = "Expedition display",
                vertices = new[] { new Vector3(-.5f,-.5f), new Vector3(-.5f,.5f),
                    new Vector3(.5f,.5f), new Vector3(.5f,-.5f) },
                uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right },
                triangles = new[] { 0,1,2, 0,2,3 }
            };
            var floor = new GameObject("Quad",typeof(MeshFilter),typeof(MeshRenderer));
            floor.GetComponent<MeshFilter>().sharedMesh = displayMesh;
            ground=floor;
            ground.SetActive(false);
            floor.transform.SetParent(transform, false);
            floor.transform.localRotation = Quaternion.Euler(90, 0, 0);
            // Extend the verge beyond the playable boundary so the camera can follow to the corners.
            floor.transform.localScale = new Vector3(Width + 60, Depth + 60, 1);
            pavement = new Material(Resources.Load<Shader>("World/Meadow"));
            // Draw the meadow and its decorations before opaque combatants.
            pavement.renderQueue = 1998;
            pavement.mainTexture = Resources.Load<Texture2D>("World/MeadowGrass");
            pavement.SetFloat("_WorldLevel",Level);
            pavement.SetVector("_HalfSize", new Vector4(Width * .5f, Depth * .5f, 0, 0));
            floor.GetComponent<Renderer>().sharedMaterial = pavement;
            data=BattleData.Load();
            assets=Resources.Load<BattleAssets>("BattleAssets");
            item=System.Array.Find(data.items,x=>x.id==home.teamSpeedItem)??data.items[0];
            LoadRoster();
            RestoreFormation();
            Art=gameObject.AddComponent<BattleView>();
            Combat=new Battle(Art);
            Combat.HeroKilled+=fighter=>{
                if(IsArena)return;
                fallen.Add(new HeroCard{id=fighter.data.id,level=fighter.level,key=fighter.data.cardKey});
                if(fighter.data.cardKey!=0 && home.Loot.LoseHero(fighter.data.cardKey))home.Save();
            };
            ui = gameObject.AddComponent<ExpeditionUI>();
            ui.Initialize(this, home,view);
            Preview();
        }

        void LoadRoster()
        {
            roster.Clear();
            foreach(var u in data.units)
            {
                if(u.kind!="Hero")continue;
                var best=home.Loot.Strongest(u.id);
                if(best!=null)roster.Add(best.Unit(data));
            }
            for(int id=LootRules.RecruitStart;LootRules.Recruit(id);id++)
            {
                var best=home.Loot.Strongest(id);
                if(best!=null)roster.Add(best.Unit(data));
            }
        }

        // Roster indices change when heroes become available. Save stable IDs in slot order.
        void RestoreFormation()
        {
            var ids = new List<int>(Limit);
            foreach (string token in PlayerPrefs.GetString(FormationKey, "").Split(','))
                if (int.TryParse(token, out int id)) ids.Add(id);
            SelectHeroes(ids);
            if (selected.Count == 0) selected.Add(0);
        }

        void SelectHeroes(List<int> ids)
        {
            selected.Clear();
            foreach (int id in ids)
            {
                int index = roster.FindIndex(unit => unit.FormationId == id);
                if(index<0)
                {
                    int type=home.Loot.cards.Find(c=>c.key==id)?.id ?? id;
                    index=roster.FindIndex(unit=>unit.id==type);
                }
                if (index >= 0 && !selected.Contains(index)) selected.Add(index);
                if (selected.Count == Limit) break;
            }
        }

#if UNITY_EDITOR
        static string RosterKey => "Sanctuary.DemoAllHeroes."+Application.dataPath;
        public static bool EditorAllHeroes
        {
            get => UnityEditor.EditorPrefs.GetBool(RosterKey,false);
            set => UnityEditor.EditorPrefs.SetBool(RosterKey,value);
        }

#endif

        void RefreshRoster()
        {
            if(deployed || !ui)return;
            var ids=selected.ConvertAll(index=>roster[index].FormationId);
            LoadRoster();
            SelectHeroes(ids);
            Preview();
        }

        bool Available(int index)
        {
            if(index<0 || index>=roster.Count)return false;
            var unit=roster[index];
            var best=home.Loot.Strongest(unit.id);
            return best!=null && best.key==unit.cardKey && best.level==unit.level;
        }

        Transform Hero(int id, Vector3 offset)
        {
            var actor=assets.Spawn(roster[id],offset,squad,BattleAssets.CombatScale);
            actor.name=roster[id].name;
            if(Exploring)Combat.Add(new Fighter(roster[id],actor,HeroLevel(id)));
            return actor;
        }

        internal void ToggleStage()
        {
            if(deployed)return;
            if(!preview)
            {
                preview=Child("Formation");
                stage=new FormationStage(preview,view,displayMesh);
            }
            else preview.gameObject.SetActive(!preview.gameObject.activeSelf);
            Preview();
        }

        void Preview()
        {
            ui.Refresh();
            if(preview && preview.gameObject.activeSelf)stage.Update(this,assets,ui);
        }

        public void Toggle(int id)
        {
            if (deployed || id < 0 || id >= roster.Count) return;
            if(!Available(id)){RefreshRoster();return;}
            if (!selected.Remove(id))
            {
                if(selected.Count==Limit){ui.Full();return;}
                selected.Add(id);
            }
            Preview();
        }

        public void Deploy()
        {
            if (deployed || selected.Count == 0) return;
            if(!selected.TrueForAll(Available)){RefreshRoster();return;}
            PlayerPrefs.SetString(FormationKey, string.Join(",", selected.ConvertAll(i => roster[i].FormationId)));
            PlayerPrefs.Save();
            if(preview)Art.Remove(preview.gameObject);
            stage?.Dispose();
            stage=null;
            deployed = Exploring = true;
            int seed=System.Guid.NewGuid().GetHashCode()&int.MaxValue;
            if(IsArena)BuildArena();
            else if(home.cityBattles)
            {
                CityField=Child("City").gameObject.AddComponent<City.CityBattlefield>();
                CityField.Build(view,seed,home.RollCitySize(Level,seed));
                squad.position=CityField.StartPoint;
                Combat.ClearPath=CityField.Clear;
            }
            else
            {
                ground.SetActive(true);
                scenery=Child("Scenery").gameObject.AddComponent<MeadowScenery>();
                scenery.Build(Level);
                scenery.ReserveEntrance();
            }
            // Center each row independently so even a two-person party stays symmetric.
            int front = Mathf.Min(3, selected.Count);
            const float spacing = 1.55f * BattleAssets.CombatScale;
            float rowOffset = selected.Count > 3 ? .9f * BattleAssets.CombatScale : 0f;
            for (int i = 0; i < selected.Count; i++)
            {
                bool rear = i >= front;
                int count = rear ? selected.Count - front : front;
                float x = (i - (rear ? front : 0) - (count-1)*.5f) * spacing;
                float z = rear ? -rowOffset : rowOffset;
                var offset=new Vector3(x,0,z);
                var actor=Hero(selected[i],squad.position+offset);
                offsets.Add(actor,offset);
            }
            bounds = new Vector2(Width/2 - .75f - (front-1)*spacing*.5f,
                Depth/2 - .75f - rowOffset);
            Entrance=squad.position;
            CreateFormationGuide();
            Follow();
            if(!IsArena)gate=new ShelterGate(Child("Shelter entrance"),Entrance,Level,displayMesh,home,view);
            ui.ShowMap();
            population=new WorldPopulation(this,assets,data,seed,scenery);
            loot=new ExpeditionLoot(this,ui,view,home.lootRules,seed,!home.Loot.bankedChestMaterials);
            if(CityField)rescue=new CityRescue(this,assets,data,ui,view,seed);
            Art.EnableSounds();
            Step(Vector2.zero, 0);
        }

        void PlayBattleMusic()
        {
            if(!Application.isPlaying)return;
            var radio=home.GetComponent<RadioBuddy>();
            if(radio && !radio.Listening)return;
            var clip=Resources.Load<AudioClip>("World/EmberPatrol");
            if(!clip)return;
            var music=gameObject.AddComponent<AudioSource>();
            music.playOnAwake=false;
            music.spatialBlend=0;
            music.loop=true;
            music.volume=.23f;
            music.clip=clip;
            music.Play();
        }

        void Update()
        {
            if (Exploring && !ui.HoldingPack)
            {
                if(IsArena && Input.GetKeyDown(KeyCode.Escape))ui.PauseArena();
                if(Input.GetKeyDown(KeyCode.F) || (ui.MapOpen && Input.GetKeyDown(KeyCode.Escape)))ui.ToggleCityMap();
                var input = ui.Direction;
                if (input == Vector2.zero)
                    input = Vector2.ClampMagnitude(new Vector2(Input.GetAxisRaw("Horizontal"),
                        Input.GetAxisRaw("Vertical")), 1);
                Step(input, Time.deltaTime);
            }
            else Follow();
        }

        public void Step(Vector2 input, float dt)
        {
            if (!Exploring || ui.HoldingPack || ui.MapOpen || ui.ArenaPaused) return;
            float speed=float.MaxValue;
            foreach(var f in Combat.party)
                speed=Mathf.Min(speed,f.stun>0 || f.root>0?0:(f.data.speed+item.flat)*(1+item.rate)*(f.slow>0?1-f.slowRate:1)*(f.bootsTime>0?1.3f:1));
            var pos = squad.position;
            var deltaMove=new Vector3(input.x,0,input.y)*(speed*PartySpeedScale*dt);
            // Leave time to reach the portal even from a far corner with a slow party.
            if(IsArena && Waves.PortalOpen && speed>0)
                deltaMove=new Vector3(input.x,0,input.y)*Mathf.Max(speed*PartySpeedScale,ArenaHalf.magnitude/5f)
                    *Mathf.Min(dt,Waves.PortalTime);
            var next=IsArena?ArenaPoint(pos+deltaMove,2.15f):CityField?CityField.Move(pos,deltaMove):scenery.Move(pos,deltaMove,Combat.party,bounds);
            if (next != pos)
            {
                Heading=(next-pos).normalized;
                foreach (var hero in Combat.party) hero.body.rotation = Quaternion.LookRotation(Heading);
                squad.position = next;
                if(CityField)CityField.Track(next);
            }
            formationInk.SetFloat("_Moving",next!=pos?1:0);
            population.Update(next,dt);
            TickFieldItems(dt);
            UpdateFormation(next,dt);
            var enemies=Combat.enemies;
            rescue?.Step(next,dt);
            if(CityField)population.Roam(dt,home.enemyAlertRadius);
            else MoveEnemies(enemies,dt);
            Combat.Step(dt);
            if(Combat.party.Count==0)
            {
                if(IsArena){EndArena(false);return;}
                Leave(false);
                return;
            }
            Follow();
            loot.Step(next,dt);
            if(IsArena)
            {
                Waves.OpenIfCleared();
                pavement.SetFloat("_PortalRadius",Waves.PortalOpen?PortalRadius:0);
                ui.WaveStatus(population.Waves,Combat.Kills,Combat.party.Count);
                if(population.Waves.Finished && enemies.Count==0)EndArena(true);
                return;
            }
            if(scenery)scenery.ShowNearby(Combat.party);
            ui.SetThreats(enemies.Count);
            rescue?.Display(next);
            ui.Track(-1,next);
            for(int i=0;i<enemies.Count;i++)ui.Track(i,enemies[i].Pos);
            ui.Score(Combat.Kills,Combat.party.Count);
            bool inRange=AtEntrance;
            if(!inRange)Extracting=false;
            ExitProgress=Extracting?Mathf.Min(1,ExitProgress+dt/ExitSeconds):0;
            if(ExitProgress>=1){Leave(true);return;}
            gate.Update(next,ExitProgress,dt);
            ui.ShowEntrance(ExitCenter-next,inRange);
        }

        void MoveEnemies(List<Fighter> enemies,float dt)
        {
            var enemyPositions=Combat.enemyPositions;
            enemyPositions.Clear();
            for(int i=0;i<enemies.Count;i++)
            {
                var f=enemies[i];
                var enemy=f.body;
                var position=enemy.position;
                enemyPositions.Add(position);
                if(!f.Alive)continue;
                var target=IsArena || f.alert?Combat.Nearest(f):Combat.Nearest(f,home.enemyAlertRadius);
                float disengage=home.enemyAlertRadius+5;
                f.alert=target!=null && (IsArena || (target.Pos-position).sqrMagnitude<=disengage*disengage);
                if(!f.alert || f.stun>0 || Combat.StopsToAttack(f,dt))continue;
                Vector3 delta=target.Pos-position;
                float distance=delta.magnitude;
                float stop=Mathf.Max(1.05f,f.data.range*.78f);
                if (distance > stop)
                {
                    enemy.rotation = Quaternion.LookRotation(delta);
                    var move = delta * (Mathf.Min(distance - stop, f.Speed * dt) / distance);
                    move=Combat.AvoidEarlierEnemies(i,position,move);
                    move=Vector3.ClampMagnitude(move,f.Speed*dt);
                    enemyPositions[i]=enemy.position=IsArena?position+move:scenery.Move(position,move);
                }
            }
        }

        void Follow()
        {
            if(!deployed){if(preview && preview.gameObject.activeSelf)stage.Fit();return;}
            if(!Exploring)return;
            if(IsArena){FrameArena();return;}
            // Zoom around the movement pivot, even when the gate is off to one side.
            float distance=(squad.position-ExitCenter).magnitude;
            float nearby=1-Mathf.SmoothStep(0,1,(distance-ExitRadius)/8);
            FrameWorld(view,squad.position-Vector3.up*.8f);
            if(CityField)view.orthographicSize*=Mathf.Lerp(.5f,.62f,nearby);
        }

        // Keep the city prototype and playable expedition on the same world-space camera.
        public static void FrameWorld(Camera camera, Vector3 target)
        {
            const float pitch = 55f;
            float sin = Mathf.Sin(pitch * Mathf.Deg2Rad);
            camera.orthographicSize = WorldViewScale * Mathf.Max(9.6f * sin, 5.4f / camera.aspect);
            var rotation = Quaternion.Euler(pitch, 0, 0);
            camera.transform.SetPositionAndRotation(target + Vector3.up * .8f - rotation * Vector3.forward * 70, rotation);
        }

        public int Tool {get;private set;}=-1;
        public void SelectTool(int i)
        {
            if(deployed || IsArena && i!=-1 && i!=Supplies.Magnet)return;
            if(i==-1 || Tool==i)Tool=-1;
            else if(Supplies.Exploration(i) && home.Loot.supplies[i]>0 &&
                (home.cityBattles || i!=Supplies.Map && i!=Supplies.Scanner))Tool=i;
        }

        internal int AvailableSupply(int i)=>Supplies.Exploration(i)?
            (Tool==i && home.Loot.supplies[i]>0?1:0):home.Loot.supplies[i]+loot.Bag.supplies[i]-(practiceSpent?[i]??0);

        readonly List<(Vector3 point,float damage,float time,int ticks)> fires=new List<(Vector3,float,float,int)>();
        public float MagnetTime {get;private set;}
        bool InBlast(Fighter f,Vector3 point)=>f.Alive && (f.Pos-point).sqrMagnitude<=25 &&
            (!CityField || CityField.Clear(point,f.Pos));

        void TickFieldItems(float dt)
        {
            MagnetTime=Mathf.Max(0,MagnetTime-dt);
            for(int i=fires.Count-1;i>=0;i--)
            {
                var fire=fires[i];
                fire.time+=dt;
                while(fire.ticks<5 && fire.time>=fire.ticks)
                {
                    foreach(var enemy in Combat.enemies)
                        if(InBlast(enemy,fire.point))enemy.Hurt(fire.damage);
                    fire.ticks++;
                }
                if(fire.time>=5)fires.RemoveAt(i);
                else
                {
                    Art.Skills.FieldItem(Supplies.Fire,fire.point,fire.time);
                    fires[i]=fire;
                }
            }
            foreach(var f in Combat.party)
                if(f.cloakTime>0 || f.shield>0 || f.rageTime>0)
                    Art.Skills.ItemAura(f);
        }

        bool Activate(int i)
        {
            var p=squad.position;
            switch(i)
            {
                case Supplies.Key:return loot.Unlock(p);
                case Supplies.Scanner:return loot.Scan(p);
                case Supplies.Map:return ui.RevealCity();
                case Supplies.Magnet:MagnetTime=15;return true;
                case Supplies.Fire:
                    float damage=0;
                    foreach(var hero in Combat.party)damage=Mathf.Max(damage,hero.Attack);
                    fires.Add((p,damage,0,0));
                    return true;
                case Supplies.Frost:case Supplies.Pulse:
                    bool hit=false;
                    foreach(var enemy in Combat.enemies)
                    {
                        if(!InBlast(enemy,p))continue;
                        enemy.stun=Mathf.Max(enemy.stun,i==Supplies.Frost?3:2);
                        hit=true;
                    }
                    if(hit)Art.Skills.FieldItem(i,p,0);
                    return hit;
                default:return Supplies.Apply(i,Combat.party);
            }
        }

        internal void UseSupply(int i)
        {
            if(!Exploring || leaving || ui.ArenaPaused || !Supplies.Usable(i) ||
                AvailableSupply(i)<=0)return;
            if(!Activate(i))
            {
                ui.ItemNotice(i==Supplies.Key?"请靠近未开启的宝箱":i==Supplies.Scanner?"附近没有未开启的宝箱":
                    i==Supplies.Map?"城市地图已点亮":i<3?"全队生命已满":"附近没有敌人");
                return;
            }
            if(Supplies.Exploration(i))ui.ItemNotice(Supplies.Names[i]+" 已使用");
            if(Supplies.Exploration(i))Tool=-1;
            else if(loot.Bag.supplies[i]>0){loot.Bag.supplies[i]--;return;}
            if(Practice){practiceSpent[i]++;return;}
            home.Loot.supplies[i]--;
            home.Save();
        }

        internal int ChestReward(System.Random random)
        {
            if(home.Loot.openedFirstChest)return LootRules.Reward(Level,random);
            home.Loot.openedFirstChest=true;
            home.Save();
            return 1;
        }

        public void ReturnHome()
        {
            if(leaving || ui.HoldingPack)return;
            if(IsArena && deployed){ui.PauseArena();return;}
            if(!deployed || Combat.party.Count==0){Leave(false);return;}
            if(!AtEntrance)return;
            Extracting=!Extracting;
            ExitProgress=0;
            ui.ShowEntrance(ExitCenter-squad.position,true);
        }

        void Leave(bool settle,string arenaResult=null)
        {
            if(leaving)return;
            leaving=true;
            Exploring=false;
            var haul=settle && (IsArena || Combat.party.Exists(f=>f.Alive))?loot?.Bag:null;
            if(haul!=null)rescue?.Extract(haul);
            if(haul!=null)home.Receive(haul);
            gameObject.SetActive(false);
            home.sceneCamera.gameObject.SetActive(true);
            home.gameObject.SetActive(true);
            home.Refresh();
            if(arenaResult!=null)HarvestView.Show(home,haul??new LootBag(),arenaResult:arenaResult);
            else if(haul!=null)HarvestView.Show(home,haul,fallen);
            else if(deployed && fallen.Count>0)HarvestView.Show(home,new LootBag(),fallen,defeated:true);
            UnloadWorld();
        }

        void UnloadWorld()
        {
            if(!world.IsValid()){DestroyImmediate(gameObject);return;}
            // Wait for scene references to disappear before scanning for unused assets.
            var unloading=SceneManager.UnloadSceneAsync(world);
            if(unloading!=null)unloading.completed+=_=>Resources.UnloadUnusedAssets();
        }

        void OnDestroy()
        {
            loot?.Dispose();
            gate?.Dispose();
            stage?.Dispose();
            if(formationInk)
            {
                if(Application.isPlaying)Destroy(formationInk);
                else DestroyImmediate(formationInk);
            }
            if (Application.isPlaying) Destroy(displayMesh);
            else DestroyImmediate(displayMesh);
            if (Application.isPlaying) Destroy(pavement);
            else DestroyImmediate(pavement);
        }
    }
}

