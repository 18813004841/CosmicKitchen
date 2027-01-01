using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using System.Linq;
using static Sanctuary.Home.HomeScene;

namespace Sanctuary.Home.Editor
{
    public static class HomeBuilder
    {
        public const string Scene = "Assets/Scenes/ShelterHome.unity";
        public const string Startup = "Assets/Scenes/FirstScene.scene";
        const string Art = "Assets/Art/Home/";
        static Sprite plate;
        static HomeScene home;

        static void Import()
        {
            const string atlas = Art+"Shelters.png";
            var tex = (TextureImporter)AssetImporter.GetAtPath(atlas);
            tex.textureType = TextureImporterType.Sprite;
            tex.spriteImportMode = SpriteImportMode.Multiple;
            tex.spritePixelsPerUnit = 100;
            tex.mipmapEnabled = true;
            tex.filterMode = FilterMode.Trilinear;
            tex.alphaIsTransparency = true;
            tex.textureCompression = TextureImporterCompression.CompressedHQ;
            var regions = new SpriteMetaData[6];
            for (int i=0;i<6;i++)
                regions[i] = new SpriteMetaData {name = i==5?"Warrior":"Shelter"+(i+1),
                    rect = new Rect(i%3*512,i<3?550:30,512,464),pivot = Vector2.one*.5f};
            // Tuanjie 1.11 supports this importer without the optional 2D Sprite package.
#pragma warning disable CS0618
            tex.spritesheet = regions;
#pragma warning restore CS0618
            tex.SaveAndReimport();
            var warrior = AssetDatabase.LoadAllAssetsAtPath(atlas).OfType<Sprite>().Single(s=>s.name=="Warrior");
            home.shelters = new[]{"ShelterMiniatures","ShelterIndustry","ShelterOrbit"}
                .SelectMany(name=>AssetDatabase.LoadAllAssetsAtPath(Art+name+".png").OfType<Sprite>())
                .OrderBy(s=>int.Parse(s.name.Substring("Shelter".Length))).Concat(new[]{warrior}).ToArray();

            // White rounded nine-slice shared by the board, buttons and captions.
            const string path = Art+"Panel.png";
            var panel = new Texture2D(64,64,TextureFormat.RGBA32,false);
            for (int y=0;y<64;y++)
            for (int x=0;x<64;x++)
            {
                var corner = new Vector2(Mathf.Max(0,Mathf.Abs(x-31.5f)-12),Mathf.Max(0,Mathf.Abs(y-31.5f)-12));
                panel.SetPixel(x,y,new Color(1,1,1,Mathf.Clamp01(20.5f-corner.magnitude)));
            }
            System.IO.File.WriteAllBytes(path,panel.EncodeToPNG());
            Object.DestroyImmediate(panel);
            AssetDatabase.ImportAsset(path);
            tex = (TextureImporter)AssetImporter.GetAtPath(path);
            tex.textureType = TextureImporterType.Sprite;
            tex.spriteImportMode = SpriteImportMode.Single;
            tex.spritePixelsPerUnit = 1;
            tex.spriteBorder = Vector4.one*22;
            tex.mipmapEnabled = true;
            tex.filterMode = FilterMode.Trilinear;
            tex.textureCompression = TextureImporterCompression.Uncompressed;
            var settings = new TextureImporterSettings();
            tex.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            tex.SetTextureSettings(settings);
            tex.SaveAndReimport();
            plate = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        static Transform Node(Transform parent,string name,float x=0,float y=0)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent,false);
            t.localPosition = new Vector3(x,y);
            return t;
        }

        static SpriteRenderer Panel(Transform p,string name,int order,int rgb,float w,float h,float x=0,float y=0)
        {
            var r=Node(p,name,x,y).gameObject.AddComponent<SpriteRenderer>();
            r.sprite=plate;
            r.drawMode=SpriteDrawMode.Sliced;
            r.size=new Vector2(w,h);
            r.color=ColorOf(rgb);
            r.sortingOrder=order;
            return r;
        }

        static SpriteRenderer Icon(Transform p,string name,Sprite asset,float width,float x,float y)
        {
            var r=Node(p,name,x,y).gameObject.AddComponent<SpriteRenderer>();
            r.sprite=asset;
            r.transform.localScale=Vector3.one*(width/5.12f);
            r.sortingOrder=6;
            return r;
        }

        static RectTransform RectNode(Transform parent,string name,float x,float y,float w,float h)
        {
            var t=(RectTransform)new GameObject(name,typeof(RectTransform)).transform;
            t.SetParent(parent,false);
            t.sizeDelta=new Vector2(w,h);
            t.anchoredPosition=new Vector2(x,y);
            return t;
        }

        static Text Caption(Transform p,string name,string value,float x,float y,float w,int size,Color color,bool left=false,bool outline=false)
        {
            var text=RectNode(p,name,x,y,w,size*2.8f).gameObject.AddComponent<Text>();
            text.raycastTarget=false;
            text.font=home.chineseFont ? home.chineseFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize=size;
            text.fontStyle=FontStyle.Bold;
            text.alignment=left ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter;
            text.color=color;
            text.text=value;
            text.horizontalOverflow=HorizontalWrapMode.Overflow;
            text.verticalOverflow=VerticalWrapMode.Overflow;
            if (outline)
            {
                var stroke=text.gameObject.AddComponent<Outline>();
                stroke.effectDistance=new Vector2(2,-2);
                stroke.effectColor=ColorOf(0x091428);
            }
            else text.gameObject.AddComponent<Shadow>().effectDistance=new Vector2(1,-2);
            return text;
        }

        static Image Picture(Transform p,string name,int x,Sprite sprite)
        {
            var image=RectNode(p,name,x,-663,146,136).gameObject.AddComponent<Image>();
            image.raycastTarget=false;
            image.sprite=sprite;
            image.preserveAspect=true;
            return image;
        }

        static Button Action(Transform p,string name,string label,float x,out Text caption)
        {
            var t=RectNode(p,name,x,-10,210,144);
            t.gameObject.AddComponent<Image>().color=Color.clear;
            var button=t.gameObject.AddComponent<Button>();
            button.navigation=new Navigation {mode=Navigation.Mode.None};
            caption=Caption(t,"Label",label,0,-38,204,36,White,outline:true);
            button.targetGraphic=caption;
            var colors=button.colors;
            colors.pressedColor=Gold;
            colors.disabledColor=Soft;
            button.colors=colors;
            return button;
        }

        static void Grid(Transform hud)
        {
            const int width=ShelterBoard.Width;
            var grid=Node(home.transform,$"Board {width}x{width}",0,135);
            Panel(grid,"Frame",-2,0x536C94,1032,1032);
            Panel(grid,"Tray",-1,0x0C152A,1018,1018);
            home.slots=new ShelterSlot[ShelterBoard.Size];
            home.labels=new Text[ShelterBoard.Size];
            for (int i=0;i<ShelterBoard.Size;i++)
            {
                int x=(2*(i%width)-width+1)*98, y=(width-1-2*(i/width))*98;
                var t=Node(grid,"Cell "+(i/width+1)+"-"+(i%width+1),x,y);
                var cell=t.gameObject.AddComponent<ShelterSlot>();
                cell.index=i;
                cell.home=home;
                home.slots[i]=cell;
                t.gameObject.AddComponent<BoxCollider2D>().size=Vector2.one*192;
                cell.border=Panel(t,"Selection",1,0x455C84,188,188);
                cell.face=Panel(t,"Socket",2,0x1D2C49,182,182);
                cell.plusH=Panel(t,"Horizontal",3,0x425B81,47,9);
                cell.plusV=Panel(t,"Vertical",3,0x425B81,9,47);
                cell.shadow=Panel(t,"Lift shadow",5,0x050C18,135,20,0,-45);
                cell.shadow.color=new Color(0,0,0,.55f);
                int lv=home.demoLayout[i];
                cell.house=Icon(t,"Shelter",lv==0?null:home.shelters[lv-1],182,0,9);
                cell.badge=Panel(t,"Level plate",7,0x0B1324,100,36,0,-70);
                cell.badge.enabled=lv>0;
                cell.plusH.enabled=cell.plusV.enabled=lv==0;
                cell.shadow.enabled=false;
                home.labels[i]=Caption(hud,"Level "+i,lv>0?"Lv."+lv:"",x,y+65,110,28,White);
            }
        }

        static void Interface(Transform hud)
        {
            var root=home.transform;
            Panel(root,"Banner",-5,0x1B3455,1032,163,0,754);
            Icon(root,"Warrior",home.shelters[ShelterBoard.MaxLevel],225,-395,766);
            Caption(hud,"Title","避难所仓库",-40,767,460,64,White);
            Panel(root,"Counter",-4,0x0D1D36,204,72,351,752);
            home.capacity=Caption(hud,"Capacity",home.demoLayout.Count(v=>v>0)+" / "+ShelterBoard.Size,351,752,200,39,Gold);
            Panel(root,"Selection Card",-2,0x364E73,1020,184,0,-665);
            Panel(root,"Card body",-1,0x182944,1012,176,0,-665);
            home.current=Picture(hud,"Selected",-404,home.shelters[1]);
            home.title=Caption(hud,"Selected name","小木屋  Lv.2",-118,-634,388,40,White,true);
            home.hint=Caption(hud,"Hint","拖到同级避难所合成",-118,-699,388,34,Green,true);
            home.preview=Picture(hud,"Upgrade",189,home.shelters[2]);
            home.result=Caption(hud,"Result","异级互换",365,-666,260,34,Gold);
            home.draggedHouse=Icon(root,"Drag preview",null,202,0,0);
            home.draggedHouse.sortingOrder=80;
            home.draggedHouse.enabled=false;

            var menu=RectNode(hud,"Orbit actions",0,0,450,180);
            home.bubble=menu.gameObject.AddComponent<OrbitMenu>();
            home.bubble.raycastTarget=false;
            home.enter=Action(menu,"Explore","进入外界",0,out home.enterLabel);
            home.bubble.gameObject.SetActive(false);
        }

        [MenuItem("Sanctuary/Generate Home Scene")]
        public static void Generate()
        {
            if (!Application.isBatchMode && (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo() ||
                !EditorUtility.DisplayDialog("重建避难所","将覆盖 ShelterHome.unity 中的手动修改。","重建","取消"))) return;
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            home=new GameObject("Shelter Home").AddComponent<HomeScene>();
            home.chineseFont=AssetDatabase.LoadAssetAtPath<Font>(Art+"ShelterUI.ttf");
            Import();
            var cam=new GameObject("Main Camera").AddComponent<Camera>();
            cam.tag="MainCamera";
            cam.orthographic=true;
            cam.orthographicSize=960;
            cam.transform.position=new Vector3(0,0,-100);
            cam.clearFlags=CameraClearFlags.SolidColor;
            cam.backgroundColor=ColorOf(0x0C1527);
            cam.gameObject.AddComponent<Physics2DRaycaster>();
            home.sceneCamera=cam;
            var hud=RectNode(home.transform,"HUD",0,0,1080,1700);
            home.hud=hud.gameObject.AddComponent<Canvas>();
            home.hud.renderMode=RenderMode.WorldSpace;
            home.hud.worldCamera=cam;
            home.hud.sortingOrder=50;
            hud.gameObject.AddComponent<GraphicRaycaster>();
            new GameObject("EventSystem",typeof(EventSystem),typeof(StandaloneInputModule));
            Grid(hud);
            Interface(hud);
            if(!EditorSceneManager.SaveScene(scene,Scene)) throw new System.Exception("Scene save failed");
            EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(Startup,true),new EditorBuildSettingsScene(Scene,true)}
                .Concat(EditorBuildSettings.scenes.Where(s=>s.path!=Scene && s.path!=Startup)).ToArray();
            AssetDatabase.SaveAssets();
        }
    }
}




