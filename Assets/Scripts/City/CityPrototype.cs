using UnityEngine;

namespace Sanctuary.City
{
    [ExecuteAlways,RequireComponent(typeof(MeshFilter),typeof(MeshRenderer))]
    public sealed class CityPrototype : MonoBehaviour
    {
        public Camera mapCamera;
        [SerializeField] StickmanSkin visitorPrefab;
        [InspectorName("地形尺寸 (宽 × 深)"),Tooltip("X 为宽度，Y 为纵深。每轴 50–520，单位为世界单位。")]
        public Vector2Int citySize=CityPlan.DefaultSize;
        void OnValidate()=>citySize=CityPlan.ClampSize(citySize);
        public int seed=70931;
        [InspectorName("藤蔓商业街")] public bool gardenStreet=true;
        bool builtGarden;
        public bool randomOnPlay=true;
        public CityPlan Plan {get;private set;}
        public CityBuildings Cabin {get;private set;}
        public bool Inspecting {get;private set;}
        bool autoWalk,entering;
        Mesh mesh;
        Material material,barrier;
        CityMinimap minimap;
        int builtSeed;
        float zoom=1;
        Vector2 focus;
        Vector3 lastMouse;
        bool dragging;
        Font font;

        void OnEnable()
        {
            if(!mapCamera)return;
            if(Application.IsPlaying(gameObject) && randomOnPlay)seed=System.Guid.NewGuid().GetHashCode()&int.MaxValue;
            Inspecting=true;
            Generate();
        }
        public void Randomize()
        {
            seed=System.Guid.NewGuid().GetHashCode()&int.MaxValue;
            Generate();
        }
        public void Generate()
        {
            if(Plan==null || Plan.Dimensions!=citySize)
            {
                minimap?.Dispose();
                minimap=null;
            }
            Plan=new CityPlan(seed,citySize);
            if(mesh && builtGarden!=gardenStreet)
            {
                Cabin?.Dispose();
                Cabin=null;
                if(Application.IsPlaying(gameObject))Destroy(material);else DestroyImmediate(material);
                material=null;
            }
            if(!mesh)
            {
                mesh=new Mesh{name="Ruined streets",hideFlags=HideFlags.HideAndDontSave};
                GetComponent<MeshFilter>().sharedMesh=mesh;
                barrier=CityMesh.BarrierMaterial();
            }
            builtGarden=gardenStreet;
            if(!material)
            {
                material=gardenStreet?CityMesh.GardenMaterial(Plan):CityMesh.StreetMaterial(Plan);
                GetComponent<MeshRenderer>().sharedMaterials=new[]{material,barrier};
            }
            builtSeed=seed;
            material.SetVector("_Extent",new Vector4(Plan.Width/2,Plan.Depth/2,0,0));
            new CityMesh(Plan,mesh,seed,garden:gardenStreet);
            if(Cabin==null)Cabin=new CityBuildings(transform,mapCamera,gardenStreet);
            Cabin.Place(Plan,visitorPrefab);
            if(gardenStreet)Cabin.BakeSun(Plan,mesh,material);
            if(minimap==null)
            {
                var shader=Resources.Load<Shader>("World/CityMinimap");
                if(shader)minimap=new CityMinimap(Plan.Dimensions,mapCamera,shader);
            }
            minimap?.Bake(Plan);
            if(Inspecting)Visit(Plan.counts[Cabin.Type]>0?Cabin.Type:0);
            else
            {
                Cabin.ShowVisitor(true,Cabin.Type);
                ResetView();
            }
        }
        public void Visit(int type=0)
        {
            // Preview a missing landmark in an equal-sized footprint without moving the street.
            if(Plan.counts[type]==0)
            {
                int size=CityPlan.Size(type);
                int index=Plan.lots.FindLastIndex(l=>l.type<CityPlan.BuildingCount && l.type!=0 && CityPlan.Size(l.type)==size);
                if(index<0)return;
                var lot=Plan.lots[index];
                Plan.counts[lot.type]--;
                lot.type=type;
                Plan.lots[index]=lot;
                Plan.counts[type]++;
                Cabin.Place(Plan,visitorPrefab);
                if(gardenStreet)Cabin.BakeSun(Plan,mesh,material);
                minimap?.Bake(Plan);
            }
            Inspecting=true;autoWalk=false;dragging=false;
            Cabin.ShowVisitor(true,type);
            Frame();
        }
        public void ResetView()
        {
            Inspecting=false;autoWalk=false;
            Cabin?.ShowVisitor(false);
            zoom=1;focus=Vector2.zero;Frame();
        }
        public void ToggleMap()
        {
            if(Inspecting){ResetView();return;}
            if(!Cabin.HasVisitor){Visit();return;}
            Inspecting=true;
            dragging=false;
            Cabin.Resume();
            Frame();
        }
        public void Frame()
        {
            if(!mapCamera)return;
            float aspect=mapCamera.aspect;
            if(Inspecting)
            {
                World.Expedition.FrameWorld(mapCamera,Cabin.VisitorPosition);
                mapCamera.orthographicSize *= .5f; // 2x zoom for the city walkthrough.
                minimap?.Show(Cabin.VisitorPosition,Cabin.VisitorForward);
                return;
            }
            mapCamera.transform.rotation=Quaternion.Euler(90,0,0);
            mapCamera.orthographicSize=Mathf.Max(Plan.Depth/2+5,(Plan.Width/2+5)/aspect)/zoom;
            float x=Mathf.Max(0,Plan.Width/2+4-mapCamera.orthographicSize*aspect);
            float y=Mathf.Max(0,Plan.Depth/2+4-mapCamera.orthographicSize);
            focus=new Vector2(Mathf.Clamp(focus.x,-x,x),Mathf.Clamp(focus.y,-y,y));
            mapCamera.transform.position=new Vector3(focus.x,180,focus.y);
            if(Cabin.HasVisitor)minimap?.ShowLocation(Cabin.VisitorPosition,Cabin.VisitorForward);
            else minimap?.Hide();
        }
        void Update()
        {
            if(!mapCamera)return;
            if(!Application.IsPlaying(gameObject))
            {
                if(builtSeed!=seed || !mesh || Plan==null || Plan.Dimensions!=citySize || builtGarden!=gardenStreet)Generate();
                return;
            }
            if(builtGarden!=gardenStreet)Generate();
            if(Input.GetKeyDown(KeyCode.R))Randomize();
            if(Input.GetKeyDown(KeyCode.F))ToggleMap();
            if(Input.GetKeyDown(KeyCode.H))Visit();
            for(int i=0;i<9;i++)if(Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha1+i)))Visit(i);
            if(Input.GetKeyDown(KeyCode.Alpha0))Visit(CityPlan.Market);
            if(Input.GetKeyDown(KeyCode.Minus))Visit(CityPlan.Depot);
            if(Inspecting)
            {
                if(Cabin.CanInteract && Input.GetKeyDown(KeyCode.E))BeginWalk();
                var input=Vector2.ClampMagnitude(new Vector2(Input.GetAxisRaw("Horizontal"),Input.GetAxisRaw("Vertical")),1);
                if(input.sqrMagnitude>0)autoWalk=false;
                if(autoWalk)
                {
                    autoWalk=!Cabin.WalkToDoor(entering,Time.deltaTime*2.5f);
                }
                else Cabin.MoveWorld(input*(Time.deltaTime*3));
                Frame();
                return;
            }
            if(Input.touchCount==2)
            {
                var a=Input.GetTouch(0);var b=Input.GetTouch(1);
                var gap=a.position-b.position;
                zoom*=gap.magnitude/Mathf.Max(1,(gap-a.deltaPosition+b.deltaPosition).magnitude);
                dragging=false;
            }
            else
            {
                var mouse=Input.mousePosition;
                if(Input.GetMouseButtonDown(0))dragging=mouse.y<Screen.height-70;
                if(!Input.GetMouseButton(0))dragging=false;
                if(dragging)focus-=(Vector2)(mouse-lastMouse)*(2*mapCamera.orthographicSize/Screen.height);
                lastMouse=mouse;
                zoom*=Mathf.Pow(1.22f,Input.mouseScrollDelta.y);
            }
            zoom=Mathf.Clamp(zoom,1,9);
            Frame();
        }
        void BeginWalk()
        {
            entering=!Cabin.Inside;
            autoWalk=true;
        }
        void OnGUI()
        {
            if(!Application.IsPlaying(gameObject) || Plan==null)return;
            if(!font)font=Resources.Load<Font>("BattleUI");
            float available=Screen.width;
            if(Inspecting && minimap!=null)
            {
                var bounds=minimap.Bounds;
                available=bounds.xMin;
                if(GUI.Button(bounds,GUIContent.none,GUIStyle.none))ToggleMap();
            }
            float scale=Mathf.Clamp(Screen.width/800f,.7f,1.55f);
            scale=Mathf.Min(scale,available/(Inspecting?358f:454f));
            var matrix=GUI.matrix;
            GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));
            var style=new GUIStyle(GUI.skin.button){font=font,fontSize=17};
            if(GUI.Button(new Rect(12,12,128,40),"重新生成  R",style))Randomize();
            if(GUI.Button(new Rect(146,12,94,40),Inspecting?"全图  F":"返回  F",style))ToggleMap();
            if(Inspecting)
            {
                if(GUI.Button(new Rect(12,58,70,38),"上一栋",style))Cycle(-1);
                GUI.Box(new Rect(86,58,186,38),Cabin.CanInteract?CityBuildings.Names[Cabin.Type]:"自由探索",new GUIStyle(GUI.skin.box)
                    {font=font,fontSize=17,alignment=TextAnchor.MiddleCenter});
                if(GUI.Button(new Rect(276,58,70,38),"下一栋",style))Cycle(1);
                if(Cabin.CanInteract && GUI.Button(new Rect(246,12,100,40),!Cabin.Inside?"进屋  E":"出屋  E",style))BeginWalk();
            }
            else
            {
                if(GUI.Button(new Rect(246,12,100,40),"S1  H",style))Visit();
                if(GUI.Button(new Rect(352,12,42,40),"−",style))zoom=Mathf.Max(1,zoom/1.4f);
                if(GUI.Button(new Rect(400,12,42,40),"+",style))zoom=Mathf.Min(9,zoom*1.4f);
            }
            if(available/scale>685)GUI.Box(new Rect(450,12,222,40),"Seed   "+seed,new GUIStyle(GUI.skin.box)
                {fontSize=16,alignment=TextAnchor.MiddleCenter});
            GUI.matrix=matrix;
        }
        void Cycle(int step)
        {
            int n=(CityPlan.Size(Cabin.Type)*10+CityPlan.Slot(Cabin.Type)+step+CityPlan.BuildingCount)%CityPlan.BuildingCount;
            Visit(CityPlan.Style(n/10,n%10));
        }
        void OnDisable()
        {
            minimap?.Dispose();minimap=null;
            Cabin?.Dispose();Cabin=null;
            if(Application.IsPlaying(gameObject)){Destroy(mesh);Destroy(material);Destroy(barrier);}
            else {DestroyImmediate(mesh);DestroyImmediate(material);DestroyImmediate(barrier);}
            mesh=null;material=null;
        }
    }
}




