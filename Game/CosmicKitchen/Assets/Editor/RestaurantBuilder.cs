using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using CosmicKitchen;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using Object=UnityEngine.Object;

public static class RestaurantBuilder
{
    const string Folder="Assets/Prefabs/Restaurant/";
    const string Main="Assets/Scenes/MainScene.scene";
    static readonly Dictionary<string,Sprite> sprites=new Dictionary<string,Sprite>();

    static void Slice(string texture,params (string name,float x,float y,float w,float h)[] cells)
    {
        var file="Assets/Art/Resources/"+texture+".png";
        var importer=(TextureImporter)AssetImporter.GetAtPath(file);
        importer.GetSourceTextureWidthAndHeight(out int w,out int h);
        importer.textureType=TextureImporterType.Sprite;
        importer.spriteImportMode=SpriteImportMode.Multiple;
        importer.mipmapEnabled=false;
        importer.alphaIsTransparency=true;
        importer.textureCompression=TextureImporterCompression.Uncompressed;
        importer.maxTextureSize=4096;
        importer.npotScale=TextureImporterNPOTScale.None;
        var settings=new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.spriteMeshType=SpriteMeshType.FullRect;
        importer.SetTextureSettings(settings);
        var regions=new List<SpriteMetaData>();
        foreach(var r in cells)
        {
            int left=Mathf.RoundToInt(r.x*w),bottom=Mathf.RoundToInt((1-r.y-r.h)*h);
            var rect=new Rect(left,bottom,Mathf.RoundToInt((r.x+r.w)*w)-left,Mathf.RoundToInt((1-r.y)*h)-bottom);
            regions.Add(new SpriteMetaData{name=r.name,rect=rect,pivot=Vector2.one*.5f});
        }
#pragma warning disable 0618
        importer.spritesheet=regions.ToArray();
#pragma warning restore 0618
        importer.SaveAndReimport();
        foreach(var s in AssetDatabase.LoadAllAssetsAtPath(file).OfType<Sprite>())sprites[s.name]=s;
        foreach(var cell in cells)if(!sprites.ContainsKey(cell.name))throw new Exception("Slice missing "+cell.name);
    }
    static Transform Node(string name,Transform parent=null)
    {
        var t=new GameObject(name).transform;
        if(parent)t.SetParent(parent,false);
        return t;
    }
    static SpriteRenderer Part(Transform parent,string name,string sprite,int order)
    {
        var sr=Node(name,parent).gameObject.AddComponent<SpriteRenderer>();
        sr.sprite=sprites[sprite];sr.sortingOrder=order;
        return sr;
    }
    static T Save<T>(T item) where T:Component
    {
        var prefab=PrefabUtility.SaveAsPrefabAsset(item.gameObject,Folder+item.name+".prefab");
        Object.DestroyImmediate(item.gameObject);
        return prefab.GetComponent<T>();
    }
    static T Spawn<T>(T prefab,Transform parent,string name) where T:Component
    {
        var result=((GameObject)PrefabUtility.InstantiatePrefab(prefab.gameObject,parent)).GetComponent<T>();
        result.name=name;
        return result;
    }
    static RestaurantTable Table(bool kitchen)
    {
        var table=Node(kitchen?"BarSeat":"DiningTable").gameObject.AddComponent<RestaurantTable>();
        table.chair=Part(table.transform,kitchen?"Stool":"Chair",kitchen?"Stool":"Chair",kitchen?33:10);
        if(!kitchen)table.desk=Part(table.transform,"Tabletop","Tabletop",50);
        table.seat=Node("Seat",table.transform);
        table.servicePoint=Node("ServicePoint",table.transform);
        table.Place(0,0,1,RestaurantFloor.PrefabHeight(kitchen),false,kitchen);
        return Save(table);
    }
    static RestaurantFloor Floor(bool kitchen)
    {
        var prefab=Table(kitchen);
        var floor=Node(kitchen?"KitchenFloor":"DiningFloor").gameObject.AddComponent<RestaurantFloor>();
        floor.kitchen=kitchen;
        var wall=Node("Background",floor.transform);
        floor.overview=Part(wall,"Overview",kitchen?"Ground":"DiningRoom",-1100);
        floor.detailWall=Part(wall,"Detail",kitchen?"KitchenWall":"DiningWall",-1100);
        var lift=Node("Elevator",floor.transform);
        floor.door=Part(lift,"Door",kitchen?"GroundDoor":"DiningDoor",-1100);
        floor.doorOpen=Part(lift,"Open","DoorShade",1);
        floor.doorOpen.color=Color.white;
        floor.doorOpen.enabled=false;
        floor.deck=Node("Deck",floor.transform);
        if(kitchen)
        {
            var bar=Node("Kitchen",floor.transform);
            floor.counter=Part(bar,"Counter","Counter",30);
            floor.lip=Part(bar,"Worktop","Worktop",30);
            floor.rim=Part(bar,"Trim","Trim",31);
            floor.stool=sprites["Stool"];
            floor.closeStools=new[]{floor.stool,floor.stool,floor.stool};
            floor.chefs=Node("Chefs",bar);
        }
        var tables=Node("Tables",floor.transform);
        floor.tables=new RestaurantTable[kitchen?3:4];
        for(int i=0;i<floor.tables.Length;i++)
            floor.tables[i]=Spawn(prefab,tables,"Table_0"+(i+1));
        floor.customers=Node("Customers",floor.transform);
        floor.servers=Node("Waiters",floor.transform);
        floor.Layout(0,RestaurantFloor.PrefabHeight(kitchen),false);
        foreach(var table in floor.tables)
        {
            PrefabUtility.RecordPrefabInstancePropertyModifications(table.transform);
            PrefabUtility.RecordPrefabInstancePropertyModifications(table.chair.transform);
            if(table.desk)PrefabUtility.RecordPrefabInstancePropertyModifications(table.desk.transform);
        }
        return Save(floor);
    }
    public static void AddNavigation()
    {
        var file=Folder+"HUD.prefab";
        var root=PrefabUtility.LoadPrefabContents(file);
        try
        {
            var panel=root.GetComponent<RestaurantPanel>();
            if(root.transform.Find("Navigation"))return;
            RectTransform RectNode(Transform parent,string name,float x,float y,float w,float h)
            {
                var t=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
                t.gameObject.layer=5;
                t.SetParent(parent,false);
                t.anchorMin=t.anchorMax=t.pivot=Vector2.zero;
                t.anchoredPosition=new Vector2(x,y);
                t.sizeDelta=new Vector2(w,h);
                return t;
            }
            var nav=RectNode(root.transform,"Navigation",0,0,720,112);
            panel.navigation=new Button[4];
            var titles=new[]{"单层","员工","菜谱","商店"};
            var colors=new[]{"62ECD7","FFD34A","FF849A","B7EB87"};
            var names=new[]{"ViewMode","Recruit","Recipes","Ingredients"};
            var icons=Resources.Load<Texture2D>("DinerIcons");
            for(int i=0;i<4;i++)
            {
                var r=RectNode(nav,names[i],14+176*i,20,164,78);
                var button=r.gameObject.AddComponent<Button>();
                panel.navigation[i]=button;
                button.navigation=new Navigation{mode=Navigation.Mode.None};
                var shadow=RectNode(r,"Shadow",-3,-8,170,89).gameObject.AddComponent<Image>();
                shadow.color=new Color32(16,20,50,255);
                shadow.raycastTarget=false;
                var face=RectNode(r,"Face",0,0,164,78).gameObject.AddComponent<Image>();
                ColorUtility.TryParseHtmlString("#"+colors[i],out var color);
                face.color=color;
                button.targetGraphic=face;
                var shine=RectNode(r,"Highlight",20,70,124,4).gameObject.AddComponent<Image>();
                shine.color=new Color(1,1,1,.6f);
                shine.raycastTarget=false;
                var icon=RectNode(r,"Icon",7,10,58,58).gameObject.AddComponent<RawImage>();
                icon.raycastTarget=false;
                icon.texture=icons;
                icon.uvRect=new Rect(i==2?.657f:(i%3)/3f,i==0?0:i==3?1/3f:2/3f,i==2?.343f:i==1?.322f:1/3f,1/3f);
                var label=RectNode(r,"Title",58,0,106,78).gameObject.AddComponent<Text>();
                label.text=titles[i];
                label.raycastTarget=false;
                label.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                label.fontSize=25;
                label.fontStyle=FontStyle.Bold;
                label.alignment=TextAnchor.MiddleCenter;
                label.color=shadow.color;
            }
            PrefabUtility.SaveAsPrefabAsset(root,file);
        }
        finally{PrefabUtility.UnloadPrefabContents(root);}
    }

    static void UI(RestaurantMainScene game)
    {
        var canvas=new GameObject("Canvas",typeof(RectTransform),typeof(Canvas),typeof(GraphicRaycaster)).GetComponent<Canvas>();
        canvas.renderMode=RenderMode.ScreenSpaceOverlay;
        canvas.gameObject.layer=5;
        var safe=new GameObject("SafeArea",typeof(RectTransform),typeof(RectMask2D)).GetComponent<RectTransform>();
        safe.SetParent(canvas.transform,false);
        safe.pivot=safe.anchorMin=safe.anchorMax=Vector2.zero;
        safe.sizeDelta=new Vector2(720,1280);
        game.safeRoot=safe;
        var names=new[]{"HUD","StaffPanel","MenuPanel","PantryPanel","OfflinePanel","CookingPanel"};
        game.panels=new RestaurantPanel[names.Length];
        for(int i=0;i<names.Length;i++)
        {
            var r=new GameObject(names[i],typeof(RectTransform),typeof(RestaurantPanel)).GetComponent<RectTransform>();
            r.gameObject.layer=5;
            r.SetParent(safe,false);
            r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;
            r.offsetMin=r.offsetMax=Vector2.zero;
            if(i==0)r.gameObject.AddComponent<CanvasGroup>();
            else
            {
                var blocker=r.gameObject.AddComponent<Image>();
                blocker.color=Color.clear;
            }
            var prefab=Save(r.GetComponent<RestaurantPanel>());
            var panel=Spawn(prefab,safe,names[i]);
            game.panels[i]=panel;
            panel.gameObject.SetActive(i==0);
            PrefabUtility.RecordPrefabInstancePropertyModifications(panel.gameObject);
        }
        AddNavigation();
        new GameObject("EventSystem",typeof(EventSystem),typeof(StandaloneInputModule));
    }
    [MenuItem("Tools/Cosmic Kitchen/Create restaurant hierarchy in legacy scene")]
    public static void Build()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)throw new Exception("Exit play mode first");
        var original=SceneManager.GetActiveScene();
        var existing=SceneManager.GetSceneByPath(Main);
        bool loaded=existing.isLoaded;
        if(loaded&&existing.isDirty)throw new Exception("Save pending MainScene edits first");
        Directory.CreateDirectory(Folder);
        AssetDatabase.Refresh();
        var scene=loaded?existing:EditorSceneManager.OpenScene(Main,OpenSceneMode.Additive);
        SceneManager.SetActiveScene(scene);
        try
        {
            var game=scene.GetRootGameObjects().Select(g=>g.GetComponent<RestaurantMainScene>()).Single(g=>g);
            if(game.restaurant)throw new Exception("Scene already assembled. Edit existing prefabs directly.");
            sprites.Clear();
            const float cut=5/6f;
            Slice("Orbital",("Roof",0,0,1,.337f),("Ground",0,.647f,cut,.353f),("GroundDoor",cut,.647f,1-cut,.353f),
                ("DiningRoom",0,.337f,cut,.31f),("DiningDoor",cut,.337f,1-cut,.31f));
            Slice("Furnishing",("Counter",0,.68f,1,.225f),("Stool",.625f,.272f,.25f,.165f),
                ("Chair",.625f,.06f,.25f,.38f),("Tabletop",.025f,.19f,.505f,.23f),("DoorShade",.7f,.2f,.01f,.01f));
            Slice("Dining",("DiningWall",0,0,1,1));
            const float a=942f/1672,b=1072f/1672,c=1136f/1672;
            Slice("Kitchen",("KitchenWall",0,0,1,a),("Worktop",0,a,1,b-a),("Trim",0,b,1,c-b),
                ("Seat1",0,c,1/3f,1-c),("Seat2",1/3f,c,1/3f,1-c),("Seat3",2/3f,c,1/3f,1-c));
            // The preview is sliced by the same baker as the runtime suites.
            Sprite Preview(string name)=>AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/DeckPreview/"+name+".png")
                ?? throw new Exception("Missing "+name+". Run Tools/Suites.mjs to bake the room art.");
            foreach(string name in new[]{"Chair","Stool","Tabletop","Counter"})sprites[name]=Preview(name);
            sprites["Ground"]=Preview("Kitchen");
            sprites["DiningRoom"]=Preview("Dining");
            sprites["GroundDoor"]=sprites["DiningDoor"]=Preview("Door");
            sprites["DoorShade"]=Preview("Open");
            var cast=JsonUtility.FromJson<RestaurantMainScene.Cast>(Resources.Load<TextAsset>("KitchenRigs/Cast").text);
            var actors=new RestaurantActor[cast.rigs.Length];
            for(int i=0;i<actors.Length;i++)
            {
                string id=cast.rigs[i].id,dir="Assets/KitchenRigs/"+id+"/";
                KitchenRig.Bake(dir+"model.rig.json");
                actors[i]=AssetDatabase.LoadAssetAtPath<GameObject>(dir+id+".prefab").GetComponent<RestaurantActor>();
            }
            var ground=Floor(true);
            game.diningPrefab=Floor(false);
            game.name="GameManager";
            var camera=Node("MainCamera").gameObject.AddComponent<Camera>();
            camera.tag="MainCamera";
            camera.orthographic=true;camera.orthographicSize=6.4f;
            camera.clearFlags=CameraClearFlags.SolidColor;
            camera.backgroundColor=new Color32(16,20,50,255);
            camera.transform.position=new Vector3(3.6f,-6.4f,-10);
            game.mainCamera=camera;
            game.restaurant=Node("Restaurant");
            game.roof=Part(game.restaurant,"Roof","Roof",-1200);
            RestaurantFloor.Fit(game.roof,360,300,720,262);
            game.groundFloor=Spawn(ground,game.restaurant,"Floor_01");
            game.groundFloor.transform.localPosition=new Vector3(0,-5.62f,0);
            PrefabUtility.RecordPrefabInstancePropertyModifications(game.groundFloor.transform);
            game.staffManager=Node("StaffManager").gameObject.AddComponent<StaffManager>();
            game.staffManager.prefabs=actors;
            var chef=Spawn(actors[10],game.groundFloor.chefs,"Chef_01");
            chef.transform.localPosition=new Vector3(3.02f,-1.925f,0);
            chef.transform.localScale=new Vector3(.784f,.784f,1);
            var group=chef.GetComponent<UnityEngine.Rendering.SortingGroup>();
            group.sortingOrder=20;
            PrefabUtility.RecordPrefabInstancePropertyModifications(group);
            PrefabUtility.RecordPrefabInstancePropertyModifications(chef.transform);
            game.staffManager.firstChef=chef;
            game.elevatorManager=Node("ElevatorManager").gameObject.AddComponent<ElevatorManager>();
            UI(game);
            EditorSceneManager.MarkSceneDirty(scene);
            AssetDatabase.SaveAssets();
            if(!EditorSceneManager.SaveScene(scene))throw new Exception("Scene save failed");
        }
        finally
        {
            SceneManager.SetActiveScene(original);
            if(!loaded)EditorSceneManager.CloseScene(scene,true);
            sprites.Clear();
        }
    }
}
