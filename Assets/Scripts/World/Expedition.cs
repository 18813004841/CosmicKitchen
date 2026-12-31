using System.Collections.Generic;
using Sanctuary.Home;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Sanctuary.World
{
    public sealed class Expedition : MonoBehaviour
    {
        // One engine unit is 100 design pixels on the XZ plane.
        public const float Width = 10 * 1080 / 100f, Depth = 5 * 1920 / 100f;
        public const int Limit = 5;
        const string FormationKey = "Shelter.Formation.v1";
        const float WorldViewScale = 1.6f;
        public int Level { get; private set; }
        public float Speed => data.Get(3001).speed + data.Get(3001).speedGain * (Level - 1);
        public float Interval => Level<=5 ? 2.5f - .35f * (Level - 1) : 1.1f / (1 + .12f * (Level - 5));
        public int Capacity => 12 + 4 * Level;
        public IReadOnlyList<int> Selection => selected;
        public bool Exploring { get; private set; }

        readonly List<int> selected = new List<int>();
        Transform preview;
        FormationStage stage;
        GameObject ground;
        bool deployed;
        public readonly List<UnitData> roster = new List<UnitData>();
        public Battle Combat {get;private set;}
        BattleData data;
        BattleAssets assets;
        public BattleView Art {get;private set;}
        BattleData.Item item;
        public int HeroLevel(int index) => home.previewAllHeroes?home.previewLevel:roster[index].level;
        HomeScene home;
        ExpeditionUI ui;
        Camera view;
        Transform squad;
        Material pavement;
        MeadowScenery scenery;
        public City.CityBattlefield CityField {get;private set;}
        readonly Dictionary<Transform,Vector3> offsets=new Dictionary<Transform,Vector3>();
        public Vector3 Heading {get;private set;}=Vector3.forward;
        Scene world;
        float cooldown;
        int edge;
        Vector2 bounds;

        public static void Open(HomeScene source, int level)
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
            source.gameObject.SetActive(false);
            source.sceneCamera.gameObject.SetActive(false);
            trip.Setup();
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
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = HomeScene.ColorOf(0x101D30);
            squad = Child("Squad");
            var floor = GameObject.CreatePrimitive(PrimitiveType.Quad);
            ground=floor;
            ground.SetActive(false);
            floor.transform.SetParent(transform, false);
            floor.transform.localRotation = Quaternion.Euler(90, 0, 0);
            // Extend the verge beyond the playable boundary so the camera can follow to the corners.
            floor.transform.localScale = new Vector3(Width + 60, Depth + 60, 1);
            floor.GetComponent<Collider>().enabled = false;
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
            ui = gameObject.AddComponent<ExpeditionUI>();
            ui.Initialize(this, home);
            preview=Child("Formation");
            stage=new FormationStage(preview,view);
            Preview();
        }

        void LoadRoster()
        {
            roster.Clear();
            foreach(var u in data.units)
                if(u.kind=="Hero" && home.OwnsHero(u))
                    roster.Add(u);
            if(roster.Count==0)roster.Add(data.Get(1001));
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
                int index = roster.FindIndex(unit => unit.id == id);
                if (index >= 0 && !selected.Contains(index)) selected.Add(index);
                if (selected.Count == Limit) break;
            }
        }

#if UNITY_EDITOR
        static string RosterKey => "Sanctuary.AllHeroes."+Application.dataPath;
        public static bool EditorAllHeroes
        {
            get => UnityEditor.EditorPrefs.GetBool(RosterKey,false);
            set => UnityEditor.EditorPrefs.SetBool(RosterKey,value);
        }

        public void RefreshEditorRoster()
        {
            if(deployed || !ui)return;
            var ids=selected.ConvertAll(index=>roster[index].id);
            LoadRoster();
            SelectHeroes(ids);
            if(ids.Count>0 && selected.Count==0)selected.Add(0);
            Preview();
        }
#endif

        Transform Hero(int id, Vector3 offset)
        {
            var actor=assets.Spawn(roster[id],offset,squad,BattleAssets.CombatScale);
            actor.name=roster[id].name;
            if(Exploring)Combat.Add(new Fighter(roster[id],actor,HeroLevel(id)));
            return actor;
        }

        void Preview()
        {
            stage.Update(this,assets,ui);
            ui.Refresh();
        }

        public void Toggle(int id)
        {
            if (deployed || id < 0 || id >= roster.Count) return;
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
            PlayerPrefs.SetString(FormationKey, string.Join(",", selected.ConvertAll(i => roster[i].id)));
            PlayerPrefs.Save();
            Art.Remove(preview.gameObject);
            stage.Dispose();
            stage=null;
            deployed = Exploring = true;
            if(home.cityBattles)
            {
                CityField=Child("City").gameObject.AddComponent<City.CityBattlefield>();
                CityField.Build(view,System.Guid.NewGuid().GetHashCode()&int.MaxValue);
                squad.position=CityField.StartPoint;
                Combat.ClearPath=CityField.Clear;
            }
            else
            {
                ground.SetActive(true);
                scenery=Child("Scenery").gameObject.AddComponent<MeadowScenery>();
                scenery.Build(Level);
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
            ui.ShowMap();
            Follow();
            for (int i = 0; i < 4; i++) Spawn();
            cooldown = Interval;
            Step(Vector2.zero, 0);
        }

        public static Vector3 Outside(int side, float along)
        {
            float sign = side % 2 == 0 ? 1 : -1;
            return side < 2 ? new Vector3(sign * (Width/2 + 1), 0, along * Depth/2)
                            : new Vector3(along * Width/2, 0, sign * (Depth/2 + 1));
        }

        static readonly int[] EnemyPool={2001,3002,2002,3003,2003,3004,2004,3005,2005,3006,3001};
        void Spawn()
        {
            int side=edge++%4;
            float radius=2+view.orthographicSize*Mathf.Sqrt(view.aspect*view.aspect+1.5f);
            Vector3 pos = CityField?CityField.Spawn(squad.position,side,radius):Outside(side,Random.Range(-1f, 1f));
            // First wave preserves the original four Block zombies. Then cycle through all enemies.
            var u=data.Get(edge<=4?3001:EnemyPool[(edge-5)%EnemyPool.Length]);
            var enemy=assets.Spawn(u,pos,transform,BattleAssets.CombatScale);
            enemy.rotation=Quaternion.LookRotation(squad.position-pos);
            Combat.Add(new Fighter(u,enemy,Level));
            ui.SetThreats(Combat.enemies.Count);
        }

        void Update()
        {
            if (Exploring)
            {
                if(Input.GetKeyDown(KeyCode.F))ui.ToggleCityMap();
                var input = ui.Direction;
                if (input == Vector2.zero)
                    input = Vector2.ClampMagnitude(new Vector2(Input.GetAxisRaw("Horizontal"),
                        Input.GetAxisRaw("Vertical")), 1);
                Step(input, Time.deltaTime);
            }
            Follow();
        }

        public void Step(Vector2 input, float dt)
        {
            if (!Exploring) return;
            float speed=float.MaxValue;
            foreach(var f in Combat.party)
                speed=Mathf.Min(speed,f.stun>0 || f.root>0?0:(f.data.speed+item.flat)*(1+item.rate)*(f.slow>0?1-f.slowRate:1));
            var pos = squad.position;
            var deltaMove=new Vector3(input.x,0,input.y)*(speed*dt);
            var next=CityField?CityField.Move(pos,deltaMove):scenery.Move(pos,deltaMove,Combat.party,bounds);
            if (next != pos)
            {
                Heading=(next-pos).normalized;
                foreach (var hero in Combat.party) hero.body.rotation = Quaternion.LookRotation(Heading);
                squad.position = next;
                if(CityField)
                {
                    CityField.Track(next);
                    // Contract the formation against walls and widen again on open streets.
                    foreach(var hero in Combat.party)
                    {
                        var offset=offsets[hero.body];
                        var goal=CityField.Clear(next,next+offset)?offset:offset*.15f;
                        var local=Vector3.MoveTowards(hero.body.localPosition,goal,dt*6);
                        hero.body.localPosition=CityField.Clear(next,next+local)?local:Vector3.zero;
                    }
                }
            }
            cooldown -= dt;
            if (cooldown <= 0 && Combat.enemies.Count < Capacity)
            {
                Spawn();
                cooldown = Interval;
            }
            var enemies=Combat.enemies;
            for(int i=0;i<enemies.Count;i++)
            {
                var f=enemies[i];
                var enemy=f.body;
                var target=Combat.Nearest(f);
                if(target==null)break;
                Vector3 delta=target.Pos-enemy.position;
                float distance=delta.magnitude;
                float stop=Mathf.Max(1.05f,f.data.range*.78f);
                if(CityField && !CityField.Clear(enemy.position,enemy.position+delta))
                {
                    delta=CityField.Pursue(enemy.position)-enemy.position;
                    distance=delta.magnitude;
                    stop=.01f;
                }
                if (distance > stop)
                {
                    enemy.rotation = Quaternion.LookRotation(delta);
                    var move = delta * (Mathf.Min(distance - stop, f.Speed * dt) / distance);
                    // Keep nearby zombies from stacking on the same point.
                    for (int j = 0; j < i; j++)
                    {
                        var gap = enemy.position + move - enemies[j].Pos;
                        if (gap.sqrMagnitude < .81f)
                            move += gap.normalized * (.9f - gap.magnitude);
                    }
                    move=Vector3.ClampMagnitude(move,f.Speed*dt);
                    enemy.position=CityField?CityField.Move(enemy.position,move):scenery.Move(enemy.position,move);
                }
            }
            Combat.Step(dt);
            if(scenery)scenery.ShowNearby(Combat.party);
            ui.SetThreats(enemies.Count);
            ui.Track(-1,next);
            for(int i=0;i<enemies.Count;i++)ui.Track(i,enemies[i].Pos);
            ui.Score(Combat.Kills,Combat.party.Count);
            if(Combat.party.Count==0) Exploring=false;
        }

        void Follow()
        {
            if(!deployed){stage.Fit();return;}
            if(!Exploring)return;
            FrameWorld(view, squad.position);
            if(CityField)view.orthographicSize*=.5f;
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

        public void ReturnHome()
        {
            gameObject.SetActive(false);
            home.sceneCamera.gameObject.SetActive(true);
            home.gameObject.SetActive(true);
            home.Refresh();
            if (world.IsValid()) SceneManager.UnloadSceneAsync(world);
            else DestroyImmediate(gameObject);
        }

        void OnDestroy()
        {
            stage?.Dispose();
            if (Application.isPlaying) Destroy(pavement);
            else DestroyImmediate(pavement);
        }
    }
}

