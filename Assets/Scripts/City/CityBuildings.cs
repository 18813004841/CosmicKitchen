using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sanctuary.City
{
    public sealed partial class CityBuildings
    {
        public static readonly string[] Names={"S1 看守小屋","S2 自行车修理铺","S3 双卧民居","M1 社区诊所",
            "M2 街角杂货店","M3 护林员宿舍","L1 民防营房","L2 邮政分拣站","L3 发电机房","XL1 农贸市场","XXL1 机车检修库",
            "S4 杂货亭","S5 木工棚","S6 露天岗哨","S7 泵站","S8 林间小屋","S9 电台","S10 残墙小院",
            "M4 五金铺","M5 小旅舍","M6 旧车间","M7 旧公寓","M8 办公楼","M9 通讯塔楼","M10 烧毁楼房",
            "L4 货运仓","L5 救护站","L6 装配间","L7 单元楼","L8 写字楼","L9 广播大楼","L10 半塌酒店",
            "XL2 物流仓库","XL3 临时医院","XL4 汽修车间","XL5 露天货场","XL6 工业厂房","XL7 住宅楼群","XL8 商务楼","XL9 通信中心","XL10 酒店废墟",
            "XXL2 集散中心","XXL3 战地医院","XXL4 装配工厂","XXL5 集装箱场","XXL6 重型厂房","XXL7 公寓街区","XXL8 金融中心","XXL9 广电中心","XXL10 双塔遗址"};
        readonly BuildingModel[] models=new BuildingModel[CityPlan.BuildingCount*3];
        sealed class House
        {
            public CityPlan.Lot lot;
            public BuildingModel model;
            public int variant;
            public bool cast;
            public MeshRenderer renderer;
            public Vector2 Door=>new Vector2(CityPlan.Entry(lot.type),-lot.half.y);
            public Vector2 NearestDoor(Vector2 p)=>lot.Through && p.y>0 ? -Door : Door;
            public Vector2 Local(Vector2 point)
            {
                var d=point-lot.center;
                return new Vector2(Vector2.Dot(d,lot.right),Vector2.Dot(d,lot.Back));
            }
            public Vector2 World(Vector2 point)=>lot.At(point.x,point.y);
            public bool Contains(Vector2 p)=>Mathf.Abs(p.x)<=lot.half.x && Mathf.Abs(p.y)<=lot.half.y;
        }
        readonly House[] samples=new House[CityPlan.BuildingCount];
        readonly List<House> houses=new List<House>();
        House current;
        Vector2 position;
        const float Radius=.21f;
        readonly Material material;
        readonly Transform parent;
        readonly MaterialPropertyBlock cutaway=new MaterialPropertyBlock();
        Transform group,visitor;
        public int Type {get;private set;}
        public Transform Active=>current.renderer.transform;
        public Vector3 VisitorPosition=>visitor.position;
        public Vector3 VisitorForward=>visitor.forward;
        public float Openness {get;private set;}
        public Vector2 Feet=>current.Local(position);
        Vector2 Door=>current.NearestDoor(Feet);
        Vector2 Inward=>Door.y>0?Vector2.down:Vector2.up;
        public bool Inside=>current!=null && current.Contains(Feet);
        internal Vector2? InteriorCenter=>Inside ? current.lot.center : (Vector2?)null;
        const float InteractRange=3.6f;
        public bool CanInteract=>Inside || (Feet-Door).sqrMagnitude<=InteractRange*InteractRange;
        public bool HasVisitor=>visitor!=null;
        static Vector3 V(Vector2 p,float y=0)=>new Vector3(p.x,y,p.y);
        static Transform Child(string name,Transform parent)
        {
            var t=new GameObject(name){hideFlags=HideFlags.HideAndDontSave}.transform;
            t.SetParent(parent,false);
            return t;
        }
        readonly Camera camera;
        Material highlight;
        Material doorMaterial;
        MeshRenderer doorMarker;
        SkinnedMeshRenderer visitorBody;
        StickmanSkin visitorPrefab;
        readonly CommandBuffer silhouette=new CommandBuffer{name="City visitor visibility"};
        readonly bool garden;
        public CityBuildings(Transform parent,Camera camera,bool garden=false)
        {
            this.garden=garden;
            this.parent=parent;
            this.camera=camera;
            camera.AddCommandBuffer(CameraEvent.AfterForwardOpaque,silhouette);
            material=new Material(Resources.Load<Shader>(garden?"World/GardenShop":"World/S1Cabin")){hideFlags=HideFlags.HideAndDontSave};
        }
        Vector2 bounds;
        readonly Stack<MeshRenderer> idle=new Stack<MeshRenderer>();
        readonly List<House> nearby=new List<House>();
        bool streaming;
        Vector2 streamedAt;

        void ShowHouse(House item)
        {
            var lot=item.lot;
            int key=lot.type*3+item.variant;
            var model=models[key]??(models[key]=new BuildingModel(lot,item.variant,garden:garden));
            MeshRenderer renderer;
            if(idle.Count>0)renderer=idle.Pop();
            else
            {
                var obj=Child(Names[lot.type],group).gameObject;
                obj.AddComponent<MeshFilter>();
                renderer=obj.AddComponent<MeshRenderer>();
                renderer.sharedMaterial=material;
            }
            var house=renderer.transform;
            house.name=Names[lot.type];
            house.localPosition=V(lot.center);
            house.localRotation=Quaternion.LookRotation(V(lot.Back));
            house.GetComponent<MeshFilter>().sharedMesh=model.mesh;
            // The battlefield uses its persistent wall grid even when no renderer exists.
            if(!streaming)foreach(var wall in model.walls)
            {
                var box=house.gameObject.AddComponent<BoxCollider>();
                box.center=V(wall.center,1.425f);
                box.size=V(wall.size,2.55f);
            }
            item.renderer=renderer;
            house.gameObject.SetActive(true);
        }

        void Stream()
        {
            if((streamedAt-position).sqrMagnitude<4)return;
            streamedAt=position;
            nearby.Clear();
            foreach(var house in houses)
            {
                float radius=house.lot.half.magnitude+27+(house.renderer?6:0);
                if((house.lot.center-position).sqrMagnitude<radius*radius)
                {
                    nearby.Add(house);
                    continue;
                }
                if(!house.renderer)continue;
                house.renderer.SetPropertyBlock(null);
                house.renderer.gameObject.SetActive(false);
                idle.Push(house.renderer);
                house.renderer=null;
            }
            foreach(var house in nearby)if(!house.renderer)ShowHouse(house);
            CastNewHouses();
        }
        public void Place(CityPlan plan,StickmanSkin prefab=null,bool stream=false)
        {
            streaming=stream;
            streamedAt=Vector2.positiveInfinity;
            nearby.Clear();idle.Clear();
            var layouts=new BuildingModel[CityPlan.BuildingCount];
            bounds=plan.WalkLimit;
            visitorPrefab=prefab;
            silhouette.Clear();
            if(group){group.gameObject.SetActive(false);Release(group.gameObject);}
            visitor=null;
            visitorBody=null;
            doorMarker=null;
            current=null;
            houses.Clear();
            group=Child("City buildings",parent);
            System.Array.Clear(samples,0,samples.Length);
            int[] counts=new int[CityPlan.BuildingCount];
            foreach(var lot in plan.lots)
            {
                int t=lot.type;
                if(t>=CityPlan.BuildingCount)continue;
                int variant=lot.Through?Mathf.FloorToInt(lot.center.magnitude)%3:counts[t]++%3;
                var item=new House{lot=lot,variant=variant};
                if(streaming)item.model=layouts[t]??(layouts[t]=new BuildingModel(lot,0,true));
                else
                {
                    ShowHouse(item);
                    item.model=models[t*3+variant];
                }
                houses.Add(item);
                // The fixed walkthrough camera sees south-facing storefronts most clearly.
                if(samples[t]==null || (garden ? lot.right.x>samples[t].lot.right.x :
                    samples[t].lot.center.sqrMagnitude>lot.center.sqrMagnitude))samples[t]=item;
            }
        }
        public void ShowVisitor(bool visible,int type=0)
        {
            material.SetVector("_Viewer",Vector4.zero);
            material.SetVector("_RoomBounds",Vector4.zero);
            silhouette.Clear();
            if(doorMarker)doorMarker.enabled=false;
            if(current!=null)current.renderer.SetPropertyBlock(null);
            path.Clear();
            if(visitor)visitor.gameObject.SetActive(visible);
            if(!visible)return;
            Type=samples[type]!=null?type:System.Array.FindIndex(samples,r=>r!=null);
            current=samples[Type];
            if(!visitor)
            {
                var profile=StickmanModel.Load(StickmanType.Hero);
                var hero=Object.Instantiate(visitorPrefab ? visitorPrefab : profile.prefab,Active.position,Active.rotation,group);
                hero.Configure(profile,.9f);
                visitor=hero.transform;
                visitor.gameObject.hideFlags=HideFlags.HideAndDontSave;
                visitorBody=hero.BodyRenderer;
                visitorBody.enabled=true;
                visitorBody.updateWhenOffscreen=true;
                hero.GetComponent<Animator>().cullingMode=AnimatorCullingMode.AlwaysAnimate;
            }
            visitor.localRotation=Active.localRotation;
            position=current.World(current.Door-Vector2.up*2);
            Highlight();
            Refresh();
        }
        void Highlight()
        {
            silhouette.Clear();
            // Draw the actual body, never a disabled outfit from the same skeleton.
            // Keep the player visible even when the scene culler skips the skinned mesh.
            silhouette.DrawRenderer(visitorBody,visitorBody.sharedMaterial);
            if(!highlight)
            {
                var shader=Resources.Load<Shader>("World/CityVisitor");
                if(!shader || !shader.isSupported)return;
                highlight=new Material(shader){hideFlags=HideFlags.HideAndDontSave};
            }
            silhouette.DrawRenderer(visitorBody,highlight);
        }
        public void Resume()
        {
            visitor.gameObject.SetActive(true);
            Highlight();
            Refresh();
        }
        bool Blocked(Vector2 point)
        {
            if(Mathf.Abs(point.x)>bounds.x || Mathf.Abs(point.y)>bounds.y)return true;
            foreach(var house in houses)
            {
                if((point-house.lot.center).sqrMagnitude>(house.lot.Through?800:100))continue;
                var p=house.Local(point);
                if(Mathf.Abs(p.x)>house.lot.half.x+Radius || Mathf.Abs(p.y)>house.lot.half.y+Radius)continue;
                foreach(var rect in house.model.walls)
                {
                    float x=p.x-Mathf.Clamp(p.x,rect.xMin,rect.xMax);
                    float z=p.y-Mathf.Clamp(p.y,rect.yMin,rect.yMax);
                    if(x*x+z*z<Radius*Radius)return true;
                }
            }
            return false;
        }
        public void MoveWorld(Vector2 delta)
        {
            path.Clear();
            if(delta.sqrMagnitude==0)return;
            Slide(delta);
            Refresh();
        }
        public void Move(Vector2 delta)=>MoveWorld(current.lot.right*delta.x+current.lot.Back*delta.y);
        void Slide(Vector2 delta)
        {
            int n=Mathf.Max(1,Mathf.CeilToInt(delta.magnitude/.12f));
            var step=delta/n;
            for(int i=0;i<n;i++)
            {
                if(!Blocked(position+step)){position+=step;continue;}
                var x=Vector2.right*step.x;
                if(!Blocked(position+x))position+=x;
                if(!Blocked(position+step-x))position+=step-x;
            }
            if(delta.sqrMagnitude>.000001f)visitor.localRotation=Quaternion.LookRotation(V(delta));
        }
        void Refresh()
        {
            visitor.localPosition=V(position,.16f);
            Track(visitor.position);
        }
        public void Track(Vector3 center)
        {
            position=new Vector2(center.x,center.z);
            Vector3 view=center+Vector3.up*.85f;
            material.SetVector("_Viewer",new Vector4(view.x,view.y,view.z,1));
            if(streaming)Stream();
            House nearest=null;
            float best=float.PositiveInfinity;
            foreach(var house in streaming?nearby:houses)
            {
                var local=house.Local(position);
                if(house.Contains(local)){nearest=house;break;}
                float distance=(local-house.NearestDoor(local)).sqrMagnitude;
                if(distance<best){best=distance;nearest=house;}
            }
            if(current!=null && current.renderer && current!=nearest)current.renderer.SetPropertyBlock(null);
            current=nearest;
            if(current==null)
            {
                material.SetVector("_RoomBounds",Vector4.zero);
                if(doorMarker)doorMarker.enabled=false;
                return;
            }
            Type=current.lot.type;
            float range=Vector2.Distance(Feet,Door);
            Openness=Inside?1:Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.92f,.86f,range));
            // All streamed facades share this sightline. Only the occupied house
            // gets _Open, so a foreground tower keeps its own floor concealed.
            var lot=current.lot;
            if(Openness>0)
                material.SetVector("_RoomFrame",new Vector4(lot.center.x,lot.center.y,lot.right.x,lot.right.y));
            material.SetVector("_RoomBounds",new Vector4(lot.half.x,lot.half.y,Openness,0));
            cutaway.SetFloat("_Open",Openness);
            current.renderer.SetPropertyBlock(cutaway);
            UpdateDoorMarker(range);
        }
        public void MarkWalls(System.Action<CityPlan.Lot,Rect> mark)
        {
            foreach(var house in houses)
                foreach(var rect in house.model.walls)mark(house.lot,rect);
        }
        void UpdateDoorMarker(float range)
        {
            // Only the nearest doorway is marked. Leave the player clear while crossing.
            float fade=Mathf.SmoothStep(0,1,Mathf.InverseLerp(4.6f,InteractRange,range))
                      *Mathf.SmoothStep(0,1,Mathf.InverseLerp(.45f,1.1f,range));
            if(fade<=0)
            {
                if(doorMarker)doorMarker.enabled=false;
                return;
            }
            if(!doorMarker)
            {
                if(!doorMaterial)
                {
                    var shader=Resources.Load<Shader>("World/CityDoor");
                    if(!shader || !shader.isSupported)return;
                    doorMaterial=new Material(shader){hideFlags=HideFlags.HideAndDontSave};
                }
                var marker=Child("Door indicator",group).gameObject;
                marker.AddComponent<MeshFilter>().sharedMesh=Resources.GetBuiltinResource<Mesh>("Quad.fbx");
                doorMarker=marker.AddComponent<MeshRenderer>();
                doorMarker.sharedMaterial=doorMaterial;
                doorMarker.shadowCastingMode=ShadowCastingMode.Off;
                doorMarker.receiveShadows=false;
            }
            doorMarker.transform.localPosition=V(current.World(Door-Inward*.18f),.24f);
            doorMaterial.SetFloat("_Fade",fade);
            doorMarker.enabled=true;
        }

        // Search backwards from the doorway goal so each cell points to its next step.
        readonly Queue<Vector2> path=new Queue<Vector2>();
        static readonly Vector2Int[] directions={Vector2Int.left,Vector2Int.right,Vector2Int.up,Vector2Int.down};
        bool walkingIn;
        void Route(bool entering)
        {
            walkingIn=entering;
            path.Clear();
            Vector2 goal=Door+Inward*(entering?(Type==0?2.23f:1.5f):-2);
            Vector2 Point(Vector2Int cell)=>goal+(Vector2)cell*.25f;
            var queue=new Queue<Vector2Int>();
            var next=new Dictionary<Vector2Int,Vector2Int>();
            queue.Enqueue(Vector2Int.zero);
            next.Add(Vector2Int.zero,Vector2Int.zero);
            while(queue.Count>0)
            {
                var cell=queue.Dequeue();
                if((Point(cell)-Feet).sqrMagnitude<.13f)
                {
                    while(cell!=Vector2Int.zero){path.Enqueue(Point(cell));cell=next[cell];}
                    path.Enqueue(goal);
                    return;
                }
                foreach(var dir in directions)
                {
                    var neighbor=cell+dir;
                    var p=Point(neighbor);
                    var half=current.lot.half;
                    // Only automatic door navigation needs a bounded search.
                    if(next.ContainsKey(neighbor)||Mathf.Abs(p.x)>half.x+InteractRange || Mathf.Abs(p.y)>half.y+InteractRange ||
                        Blocked(current.World(p)))continue;
                    queue.Enqueue(neighbor);
                    next.Add(neighbor,cell);
                }
            }
        }
        public bool WalkToDoor(bool entering,float step)
        {
            if(path.Count==0 || walkingIn!=entering)
            {
                if(!CanInteract)return true;
                Route(entering);
            }
            while(path.Count>0 && step>0)
            {
                var target=path.Peek();
                var delta=Vector2.MoveTowards(Feet,target,step)-Feet;
                var before=Feet;
                Slide(current.lot.right*delta.x+current.lot.Back*delta.y);
                step-=delta.magnitude;
                if((Feet-target).sqrMagnitude<.00001f)path.Dequeue();
                else if(Feet==before){path.Clear();break;}
                else break;
            }
            Refresh();
            return path.Count==0;
        }
        static void Release(Object item)
        {
            if(Application.isPlaying)Object.Destroy(item);else Object.DestroyImmediate(item);
        }
        public void Dispose()
        {
            if(camera)camera.RemoveCommandBuffer(CameraEvent.AfterForwardOpaque,silhouette);
            silhouette.Release();
            if(canopy){canopy.Release();Release(canopy);}
            if(sunPass)Release(sunPass);
            if(highlight)Release(highlight);
            if(doorMaterial)Release(doorMaterial);
            if(group)Release(group.gameObject);
            foreach(var model in models)if(model!=null)Release(model.mesh);
            Release(material);
        }
    }
}




