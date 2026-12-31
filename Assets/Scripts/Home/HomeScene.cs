using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;

namespace Sanctuary.Home
{
    public class HomeScene : MonoBehaviour
    {
        [Header("Player resources")]
        public HomeResources resources = new HomeResources {
            level=18, experience=80, experienceRequired=100,
            stamina=36, staminaMax=50, coins=12680, diamonds=320
        };

        public void RefreshResources() => warehouse?.ResourcesBar.Display(resources);

        [Header("Window rain")]
        [Range(0,2)] public float rainSpeed = 1;
        [Range(0,1.5f)] public float rainStrength = 1;

        [Header("Launch")]
        public bool cityBattles=true;
        public bool demo;
        public int[] demoLayout = {
            5,4,0,3,0,
            1,0,2,0,1,
            0,2,2,0,3,
            0,0,0,1,0,
            1,0,0,0,4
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
        static readonly string[] Names = {"避难所仓库","茅草屋","小木屋","小土屋","小平房","加固瓦房",
            "红砖哨屋","钢箱堡垒","远望通讯站","柴油动力站","双塔要塞",
            "黑曜熔核堡","苍穹之城","引力星环","浮空方舟","恒星王座"};
        const string SaveKey = "Shelter.Home.v1";
        const string SpecialKey = "Shelter.Special.v1";
        // Stable bit order shared with the two rows of the Elements texture.
        internal const string Elements = "光暗金木水火土";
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
        [Serializable] class SaveData { public int[] levels; }
        [Header("Battle • V3")]
        public int[] extraHeroIds = new int[0];
        public bool previewAllHeroes;
        public int teamSpeedItem;
        [Range(1,20)] public int previewLevel = 1;
        Rect safe;
        int width, height;
        WarehouseUI warehouse;
        Material defaultHouse;
        internal Material WindowRain {get;private set;}
        readonly Material[] animated = new Material[3];

        Material HouseMaterial(int level) => level>=13 ? animated[level-13] : defaultHouse;

        void OnDestroy()
        {
            if(WindowRain)
            {
                if(Application.isPlaying) Destroy(WindowRain);
                else DestroyImmediate(WindowRain);
            }
            foreach(var material in animated)
                if(material)
                {
                    if(Application.isPlaying) Destroy(material);
                    else DestroyImmediate(material);
                }
        }

        public bool OwnsHero(World.UnitData unit)
        {
            bool all = previewAllHeroes;
#if UNITY_EDITOR
            all |= World.Expedition.EditorAllHeroes;
#endif
            return unit.owned || all || Array.IndexOf(extraHeroIds,unit.id)>=0;
        }

        public static Color ColorOf(int rgb) => new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);

        void Awake() { Initialize(); }

        public void Initialize()
        {
            chineseFont = Resources.Load<Font>("Home/WorkbenchUI") ?? chineseFont;
            if (!chineseFont)
                chineseFont = Font.CreateDynamicFontFromOSFont(new[] {"Microsoft YaHei","PingFang SC","Noto Sans CJK SC","SimHei","Arial"},40);
            foreach (var text in hud.GetComponentsInChildren<Text>(true)) text.font = chineseFont;
            enter.onClick.AddListener(Enter);
            var start = new int[ShelterBoard.Size];
            start[12] = 1;
            if (demo) start = demoLayout;
            else if (PlayerPrefs.HasKey(SaveKey))
            {
                var data = JsonUtility.FromJson<SaveData>(PlayerPrefs.GetString(SaveKey));
                if (data != null && data.levels != null && data.levels.Length == start.Length &&
                    Array.TrueForAll(data.levels, v=>v>=0 && v<=ShelterBoard.MaxLevel)) start = data.levels;
            }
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
            WindowRain = new Material(Resources.Load<Shader>("Home/WindowRain")) { hideFlags=HideFlags.HideAndDontSave };
            ApplyRain();
            warehouse = new WarehouseUI(this);
            Confirmation = new ConfirmDialog(hud,chineseFont);
            RefreshResources();
            specialMask = demo ? 0 : PlayerPrefs.GetInt(SpecialKey,0);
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
            sceneCamera.orthographicSize = height * units / 2;
            sceneCamera.transform.position = new Vector3((width/2f-safe.center.x)*units,
                (height/2f-safe.center.y)*units,-100);
        }

        void Save()
        {
            if (demo) return;
            PlayerPrefs.SetString(SaveKey,JsonUtility.ToJson(new SaveData {levels=Board.Levels}));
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
            if (hover >= 0 && Board.Place(hover)) Save();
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
            capacity.text = count+" / 25";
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

