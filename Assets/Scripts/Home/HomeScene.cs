using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;

namespace Sanctuary.Home
{
    public class HomeScene : MonoBehaviour
    {
        public void RefreshResources() => warehouse?.ResourcesBar.Display(Loot);

        [Header("Window rain")]
        [Range(0,2)] public float rainSpeed = 1;
        [Range(0,1.5f)] public float rainStrength = 1;

        [Header("Launch")]
        public bool cityBattles=true;
        public World.LootRules lootRules=new World.LootRules();
        [InspectorName("怪物警戒半径"),Range(2,14)]
        public float enemyAlertRadius=8f;
        [InspectorName("统一覆盖所有等级尺寸")]
        public bool overrideCitySize;
        [InspectorName("统一尺寸 (宽 × 深)"),Tooltip("X 为宽度，Y 为纵深。每轴 50–520，下一次出战生效。")]
        public Vector2Int citySize=City.CityPlan.DefaultSize;
        static readonly Vector2Int[] DefaultCitySizes={
            new Vector2Int(50,50), // Lv.1
            new Vector2Int(70,56), // Lv.2
            new Vector2Int(64,88), // Lv.3
            new Vector2Int(104,76), // Lv.4
            new Vector2Int(92,124), // Lv.5
            new Vector2Int(144,112), // Lv.6
            new Vector2Int(132,168), // Lv.7
            new Vector2Int(192,160), // Lv.8
            new Vector2Int(184,224), // Lv.9
            new Vector2Int(260,216), // Lv.10
            new Vector2Int(246,300), // Lv.11
            new Vector2Int(340,284), // Lv.12
            new Vector2Int(320,396), // Lv.13
            new Vector2Int(456,364), // Lv.14
            new Vector2Int(520,420), // Lv.15
        };
        [SerializeField] Vector2Int[] citySizes=(Vector2Int[])DefaultCitySizes.Clone();
        readonly Vector2[] lastCitySizes=new Vector2[ShelterBoard.MaxLevel];
        public Vector2Int CitySizeForLevel(int level)
        {
            if(overrideCitySize)return City.CityPlan.ClampSize(citySize);
            int index=Mathf.Clamp(level,1,ShelterBoard.MaxLevel)-1;
            var size=citySizes!=null && index<citySizes.Length?citySizes[index]:Vector2Int.zero;
            return size==Vector2Int.zero?DefaultCitySizes[index]:City.CityPlan.ClampSize(size);
        }
        public Vector2 RollCitySize(int level,int seed)
        {
            var basis=CitySizeForLevel(level);
            if(overrideCitySize || level==1)return basis;
            int index=Mathf.Clamp(level,1,ShelterBoard.MaxLevel)-1;
            // Factor the area in tenths of a world unit. Keep the building tier of the reference map.
            int area=basis.x*basis.y*100;
            int shortSide=Math.Min(basis.x,basis.y);
            int minimum=shortSide>=160?1600:shortSide>=90?900:500;
            var random=new System.Random(seed);
            Vector2 result=basis;
            int count=0;
            for(int width=minimum;width<=5200;width++)
            {
                if(area%width!=0)continue;
                int depth=area/width;
                if(depth<minimum || depth>5200)continue;
                if(Math.Max(width,depth)>2*Math.Min(width,depth) && Math.Min(width,depth)!=shortSide*10)continue;
                var candidate=new Vector2(width*.1f,depth*.1f);
                if(candidate==lastCitySizes[index])continue;
                if(random.Next(++count)==0)result=candidate;
            }
            lastCitySizes[index]=result;
            return result;
        }
        void OnValidate()
        {
            citySize=City.CityPlan.ClampSize(citySize);
            Array.Resize(ref citySizes,ShelterBoard.MaxLevel);
            for(int i=0;i<citySizes.Length;i++)
                citySizes[i]=citySizes[i]==Vector2Int.zero?DefaultCitySizes[i]:City.CityPlan.ClampSize(citySizes[i]);
        }
        public bool demo;
        public int[] demoLayout = {
            5,4,0,3,
            1,0,2,1,
            0,2,2,3,
            1,1,0,4
        };
        public Camera sceneCamera;
        public Canvas hud;
        public Font chineseFont;
        public ShelterSlot[] slots;
        public Sprite[] shelters;
        public Text[] labels;
        public Text capacity, title, hint, result, enterLabel;
        public Image current, preview;
        public Button enter;
        public OrbitMenu bubble;
        public SpriteRenderer draggedHouse;
        int? dragPointer;
        int hover = -1;
        bool overTrash;
        public ConfirmDialog Confirmation { get; private set; }

        public UnityEvent<int> onEnter = new UnityEvent<int>();
        public ShelterBoard Board { get; private set; }
        public static readonly Color Gold = ColorOf(0xFFCA4B), Green = ColorOf(0x61FFC3),
            Blue = ColorOf(0x63CFFF), White = ColorOf(0xF6F8FF), Soft = ColorOf(0xADBEDB);
        internal static readonly string[] Names = {"避难所仓库","茅草屋","小木屋","小土屋","小平房","加固瓦房",
            "红砖哨屋","钢箱堡垒","远望通讯站","柴油动力站","双塔要塞",
            "黑曜熔核堡","苍穹之城","引力星环","浮空方舟","恒星王座"};
        const string SaveKey = "Shelter.Home.v1";
        const string SpecialKey = "Shelter.Special.v1";
        // Stable bit order shared with the two rows of the Elements texture.
        internal const string Elements = World.Supplies.Elements;
        int specialMask;

        public bool UnlockShelter(string element)
        {
            if (string.IsNullOrEmpty(element) || element.Length != 1) return false;
            int i = Elements.IndexOf(element[0]);
            if (i < 0 || (specialMask & (1 << i)) != 0) return false;
            specialMask |= 1 << i;
            if (!demo)
            {
                PlayerPrefs.SetInt(SpecialKey,specialMask);
                PlayerPrefs.Save();
            }
            warehouse.ShowShelters(specialMask);
            return true;
        }
        [Serializable] class SaveData { public int[] levels; public World.LootBag loot; }
        public World.LootBag Loot {get;private set;}=new World.LootBag();
        [Header("Battle • V3")]
        public int[] extraHeroIds = new int[0];
        [Tooltip("仅在 Demo 初始化时添加测试卡，不影响正式存档")]
        public bool previewAllHeroes;
        public int teamSpeedItem;
        [Range(1,20)] public int previewLevel = 1;
        Rect safe;
        int width, height;
        WarehouseUI warehouse;
        Material defaultHouse;
        internal Material WindowRain {get;private set;}
        internal Material ShelterSelection {get;private set;}
        internal Material TownSky {get;private set;}
        readonly Material[] animated = new Material[3];

        internal Material HouseMaterial(int level) => level>=13 ? animated[level-13] : defaultHouse;

        void OnDestroy()
        {
            void Release(Material material)
            {
                if(!material)return;
                if(Application.isPlaying) Destroy(material);
                else DestroyImmediate(material);
            }
            Release(ShelterSelection);
            Release(TownSky);
            Release(WindowRain);
            foreach(var material in animated)Release(material);
        }

        public bool OwnsHero(World.UnitData unit) => Loot.Strongest(unit.id)!=null;

        void InitializeCards()
        {
            var data=World.BattleData.Load();
            Loot.Prepare(data,extraHeroIds);
            if(!demo)return;
            bool all=previewAllHeroes;
#if UNITY_EDITOR
            all|=World.Expedition.EditorAllHeroes;
#endif
            if(!all)return;
            foreach(var unit in data.units)
                if(unit.kind=="Hero" && !OwnsHero(unit))
                    Loot.cards.Add(new World.HeroCard{key=unit.id,id=unit.id,
                        level=previewAllHeroes?previewLevel:unit.level});
        }

        public static Color ColorOf(int rgb) => new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);

        void Awake() { Initialize(); }

#if UNITY_EDITOR
        public interface IArtPreview { void Bind(HomeScene home); }
#endif
        public void Initialize()
        {
#if UNITY_EDITOR
            if (ResourcesAPI.overrideAPI is IArtPreview previewArt) previewArt.Bind(this);
#endif
            chineseFont = World.Supplies.Font;
            foreach (var text in hud.GetComponentsInChildren<Text>(true)) text.font = chineseFont;
            enter.onClick.AddListener(Enter);
            var start = new int[ShelterBoard.Size];
            start[ShelterBoard.Starter] = 1;
            if (demo) start = demoLayout;
            else if (PlayerPrefs.HasKey(SaveKey))
            {
                var data = JsonUtility.FromJson<SaveData>(PlayerPrefs.GetString(SaveKey));
                if (data != null && data.levels != null &&
                    (data.levels.Length==start.Length || data.levels.Length==ShelterBoard.LegacySize) &&
                    Array.TrueForAll(data.levels, v=>v>=0 && v<=ShelterBoard.MaxLevel))
                {
                    if(data.loot!=null) Loot=data.loot;
                    Loot.shelters ??= new System.Collections.Generic.List<int>();
                    start=data.levels.Length==ShelterBoard.LegacySize
                        ?ShelterBoard.Migrate(data.levels,Loot.shelters):data.levels;
                }
            }
            InitializeCards();
            Loot.RememberStock(start);
            defaultHouse=slots[0].house.sharedMaterial;
            var shader=Resources.Load<Shader>("Home/ShelterEnergy");
            for(int i=0;i<animated.Length;i++)
            {
                var sprite=shelters[12+i];
                var r=sprite.rect;
                float w=sprite.texture.width,h=sprite.texture.height;
                var mat=animated[i]=new Material(shader){name=sprite.name+" Energy",hideFlags=HideFlags.HideAndDontSave};
                mat.SetFloat("_Tier",13+i);
                mat.SetVector("_Region",new Vector4(r.x/w,r.y/h,r.width/w,r.height/h));
            }
            Board = new ShelterBoard(start);
            if(TownSite.StartLegacyProduction(Loot,TownSite.UtcNow))Save();
            WindowRain = new Material(Resources.Load<Shader>("Home/WindowRain")) { hideFlags=HideFlags.HideAndDontSave };
            ApplyRain();
            ShelterSelection=new Material(Resources.Load<Shader>("Home/ShelterSelection")){hideFlags=HideFlags.HideAndDontSave};
            TownSky=new Material(Resources.Load<Shader>("Home/TownSky")){hideFlags=HideFlags.HideAndDontSave};
            warehouse = new WarehouseUI(this);
            Confirmation = new ConfirmDialog(hud,chineseFont);
            RefreshResources();
            specialMask = demo ? 0 : PlayerPrefs.GetInt(SpecialKey,0);
            for(int i=0;i<Elements.Length;i++)if(Loot.shelterRanks[i]>0)specialMask|=1<<i;
            warehouse.ShowShelters(specialMask);
            Fit();
            Refresh();
        }

        void ApplyRain()
        {
            WindowRain.SetFloat("_Speed",rainSpeed);
            WindowRain.SetFloat("_Strength",rainStrength);
        }

        void Update()
        {
            ApplyRain();
            RefreshResources();
            warehouse.Tick();
            if (width != Screen.width || height != Screen.height || safe != GameViewport.SafeArea) Fit();
        }

        void Fit()
        {
            width = Screen.width;
            height = Screen.height;
            safe = GameViewport.SafeArea;
            if (safe.width <= 0 || safe.height <= 0) return;
            float units = Mathf.Max(1080 / safe.width, 1920 / safe.height);
            warehouse.Fit(safe,units);
            sceneCamera.orthographicSize = height * units / 2;
            sceneCamera.transform.position = new Vector3((width/2f-safe.center.x)*units,
                (height/2f-safe.center.y)*units,-100);
        }

        internal void Receive(World.LootBag bag)
        {
            Loot.heroes.AddRange(bag.heroes);
            Loot.Prepare(World.BattleData.Load(),extraHeroIds);
            Loot.shelters.AddRange(bag.shelters);
            Loot.RememberFinds(bag);
            Loot.bankedChestMaterials|=bag.bankedChestMaterials;
            for(int i=0;i<World.Supplies.Count;i++)Loot.supplies[i]+=bag.supplies[i];
            // Settle before playing the receipt. Previously stored cores remain available.
            Loot.energy+=bag.CoreEnergy;
            Save();
            RefreshResources();
        }

        internal bool PlaceStored(int index)
        {
            int slot=Array.IndexOf(Board.Levels,0);
            if(Board.Moving || slot<0 || index<0 || index>=Loot.shelters.Count)return false;
            Board.Levels[slot]=Loot.shelters[index];
            Loot.shelters.RemoveAt(index);
            Board.Select(slot);
            Save();
            Refresh();
            return true;
        }

        internal void Save()
        {
            Loot.RememberStock(Board.Levels);
            if (demo) return;
            PlayerPrefs.SetString(SaveKey,JsonUtility.ToJson(new SaveData {levels=Board.Levels,loot=Loot}));
            PlayerPrefs.Save();
        }

        public void Tap(int index)
        {
            if (Board.Moving || Confirmation.IsOpen) return;
            Board.Select(index == Board.Selected ? -1 : index);
            Refresh();
        }

        public void BeginDrag(int index, int pointer, Vector2 screen)
        {
            if (Confirmation.IsOpen || Board.Moving || Board.Levels[index] == 0) return;
            Board.Select(index);
            Board.StartMove();
            Refresh();
            if (!Board.Moving) return;
            dragPointer = pointer;
            draggedHouse.sharedMaterial=HouseMaterial(Board.Level);
            draggedHouse.sprite = shelters[Board.Level-1];
            Drag(pointer,screen);
        }

        public void Drag(int pointer, Vector2 screen)
        {
            if (dragPointer != pointer) return;
            var world = sceneCamera.ScreenToWorldPoint(new Vector3(screen.x,screen.y,-sceneCamera.transform.position.z));
            bool wasOverTrash=overTrash;
            overTrash=warehouse.HoverTrash(world);
            draggedHouse.transform.position = world + Vector3.up * (overTrash ? 144 : 40);
            // The finger, not the raised sprite, determines the destination.
            int target=-1;
            for(int i=0;i<slots.Length;i++)
            {
                var local=slots[i].transform.InverseTransformPoint(world);
                if(Mathf.Abs(local.x)>98 || Mathf.Abs(local.y)>98)continue;
                target=i;
                break;
            }
            if (hover == target && wasOverTrash==overTrash) return;
            hover = target;
            Refresh();
        }

        public void EndDrag(int pointer, Vector2 screen)
        {
            if (dragPointer != pointer) return;
            Drag(pointer,screen);
            if (overTrash)
            {
                int index=Board.Selected, level=Board.Level;
                FinishDrag();
                Confirmation.Show("删除避难所",Names[level]+"  Lv."+level+"\n删除后无法恢复，确定删除？",
                    ()=>{
                        if (!Board.Remove(index,level)) return;
                        Save();
                        Refresh();
                    },confirmText:"确认删除",illustration:shelters[level-1],destructive:true);
                return;
            }
            var action=Board.ActionAt(hover);
            if (Board.Place(hover))
            {
                Save();
                if(action==ShelterBoard.Drop.Merge)warehouse.PlayMerge();
            }
            FinishDrag();
        }

        internal void RestoreStarter()
        {
            if (Confirmation.IsOpen || !Board.RestoreStarter()) return;
            Save();
            Refresh();
        }

        void FinishDrag()
        {
            dragPointer = null;
            overTrash = false;
            hover = -1;
            Board.Select(-1);
            Refresh();
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused && dragPointer.HasValue) FinishDrag();
        }

        void OnApplicationPause(bool paused)
        {
            if (paused && dragPointer.HasValue) FinishDrag();
        }

        void Enter()
        {
            if (Confirmation.IsOpen || Board.Level == 0 || Board.Moving) return;
            if (onEnter.GetPersistentEventCount() > 0) onEnter.Invoke(Board.Level);
            else World.Expedition.Open(this, Board.Level);
        }

        public void Refresh()
        {
            int count = 0, level = Board.Level;
            bool moving = Board.Moving, selected = level != 0;
            // Keep the socket surface visible, fading only artwork behind the entry button.
            var action = Board.ActionAt(hover);
            int menuRow = selected && !moving ? Board.Selected/ShelterBoard.Width + 1 : -1;
            int menuCol = Board.Selected%ShelterBoard.Width;
            for (int i=0; i<slots.Length; i++)
            {
                var s = slots[i];
                bool behindMenu = i/ShelterBoard.Width == menuRow &&
                    i%ShelterBoard.Width==menuCol;
                int lv = Board.Levels[i];
                bool main = i == Board.Selected;
                bool match = Board.ActionAt(i)==ShelterBoard.Drop.Merge;
                bool target = i==hover && !main;
                bool available = moving && lv==0;
                if (lv>0) count++;
                s.border.enabled=s.face.enabled=main || match || available || target;
                s.border.color = target ? (action==ShelterBoard.Drop.MaxLevel ? Color.red : Gold) :
                    main ? ColorOf(0x26FFFF) : match ? Green : Blue;
                s.face.color = main ? ColorOf(0x093E46) : match ? ColorOf(0x185644) : ColorOf(0x123E64);
                s.face.size = Vector2.one * (match || main || target || available ? 174 : 182);
                if (moving)
                {
                    var edge=s.border.color;
                    edge.a=target ? .95f : match || main ? .65f : .12f;
                    s.border.color=edge;
                    s.face.color=new Color(.025f,.04f,.055f,target ? .72f : .38f);
                }
                s.Focus(main && !moving);
                s.house.sharedMaterial=HouseMaterial(lv);
                s.SetHouse(lv>0 ? shelters[lv-1] : null, !moving || !main, behindMenu);
                labels[i].color = main ? Gold : lv>0 ? WarehouseUI.LevelColors[lv-1] : White;
                s.badge.enabled = lv>0 && !behindMenu && !(moving && main);
                labels[i].text = s.badge.enabled ? "Lv."+lv : "";
                s.plusH.enabled = s.plusV.enabled = available;
                s.plusH.color = s.plusV.color = target ? Gold : new Color(.68f,.85f,.89f,.52f);
            }
            capacity.text = count+" / "+ShelterBoard.Size;
            if(Loot.shelters.Count>0)capacity.text+="  +"+Loot.shelters.Count;
            warehouse.Refresh(selected);
            current.enabled = selected;
            if (selected) current.sprite = shelters[level-1];
            preview.enabled = action==ShelterBoard.Drop.Merge;
            if (preview.enabled) preview.sprite = shelters[level];
            title.text = Names[level]+(selected ? "  Lv."+level : "");
            hint.color = moving ? Blue : Soft;
            hint.text = level==ShelterBoard.MaxLevel ? "已达最高等级" : "拖到同级避难所合成";
            result.color = Gold;
            switch(action)
            {
                case ShelterBoard.Drop.Merge:
                    result.text = "松手合成\nLv."+(level+1);
                    result.color = Green;
                    break;
                case ShelterBoard.Drop.Swap: result.text = "松手互换"; break;
                case ShelterBoard.Drop.Move: result.text = "松手移动"; break;
                case ShelterBoard.Drop.MaxLevel: result.text = "无法合成"; break;
                default: result.text = "异级互换"; break;
            }
            if (overTrash)
            {
                hint.text = "松手后弹窗确认";
                result.text = "删除避难所";
                result.color = ColorOf(0xFF8B6F);
            }
            draggedHouse.enabled = moving;
            if (!selected || moving)
            {
                bubble.Hide(moving);
                return;
            }
            enterLabel.text = "进入外界";
            bubble.Show(hud.transform.InverseTransformPoint(slots[Board.Selected].transform.position));
        }
    }
}

