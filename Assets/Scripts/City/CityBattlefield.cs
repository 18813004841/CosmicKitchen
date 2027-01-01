using UnityEngine;

namespace Sanctuary.City
{
    // Shared walkability grid. One reverse search serves all pursuing enemies.
    public sealed class CityBattlefield : MonoBehaviour
    {
        const int Scale=3;
        int W,H;
        bool[] solid;
        int[] next,queue,neighbors;
        public Vector2 Dimensions=>plan.Dimensions;
        int head,tail,target=-1;
        CityBuildings buildings;
        CityMinimap map;
        CityPlan plan;
        Mesh mesh;
        Material surface,barrier;
        public Texture2D Map=>map.PlanTexture;
        public System.Collections.Generic.IReadOnlyList<CityPlan.Lot> Lots=>plan.lots;
        internal Vector2? InteriorCenter=>buildings.InteriorCenter;
        public Vector3 StartPoint {get;private set;}
        public struct Encounter
        {
            public Vector3 position;
            public int lotIndex; // -1 is an outdoor spawn
            internal CityPlan.Road street;
            internal int waypoint;
        }
        bool[] indoors;
        internal bool Indoors(Vector3 p)
        {
            int i=Cell(p);
            return i>=0 && indoors[i];
        }
        readonly System.Collections.Generic.List<Encounter> encounters=new System.Collections.Generic.List<Encounter>();
        public System.Collections.Generic.IReadOnlyList<Encounter> Encounters=>encounters;

        public void Build(Camera camera,int seed,Vector2 dimensions)
        {
            plan=new CityPlan(seed,dimensions);
            var main=plan.roads[0].points;
            Vector2 p=main[0];
            var right=World.ShelterGate.Rotation*Vector3.right;
            CityPlan.Lot Footprint(Vector2 start)=>new CityPlan.Lot(start+Vector2.up*World.ShelterGate.Offset,
                new Vector2(right.x,right.z),World.ShelterGate.HalfSize,CityPlan.Car);
            // Prefer a clear stretch of the main road, with room for the building to the north.
            float best=float.PositiveInfinity;
            foreach(var road in plan.roads)
            foreach(var point in road.points)
            {
                float cost=point.sqrMagnitude+(road==plan.roads[0]?0:200);
                if(cost>=best || Mathf.Abs(point.x)>plan.Width*.5f-6 || Mathf.Abs(point.y)>plan.Depth*.5f-8)continue;
                var site=Footprint(point);
                if(plan.lots.Exists(l=>l.type<CityPlan.BuildingCount && l.Overlaps(site,1)))continue;
                best=cost;
                p=point;
            }
            if(float.IsInfinity(best))
                foreach(var point in main)if(point.sqrMagnitude<p.sqrMagnitude)p=point;
            StartPoint=new Vector3(p.x,.2f,p.y);
            // Reserve the return zone before baking the street mesh and radar.
            var shelter=Footprint(p);
            plan.lots.RemoveAll(lot=>lot.type>=CityPlan.BuildingCount &&
                (lot.Overlaps(shelter,.7f) || (lot.center-p).magnitude<World.Expedition.ExitRadius+lot.half.magnitude ||
                 (lot.center-shelter.center).magnitude<World.Expedition.ExitRadius+lot.half.magnitude));
            W=Mathf.CeilToInt(Dimensions.x*Scale);H=Mathf.CeilToInt(Dimensions.y*Scale);
            solid=new bool[W*H];indoors=new bool[W*H];next=new int[W*H];queue=new int[W*H];
            foreach(var lot in plan.lots)
                if(lot.type>=0 && lot.type<CityPlan.BuildingCount)
                    MarkGrid(lot,new Rect(-lot.half,lot.half*2),indoors);
            neighbors=new[]{1,-1,W,-W};
            mesh=new Mesh{name="Battle streets"};
            new CityMesh(plan,mesh,seed,garden:true,shelter:shelter.center);
            gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            surface=CityMesh.GardenMaterial(plan);
            barrier=CityMesh.BarrierMaterial();
            gameObject.AddComponent<MeshRenderer>().sharedMaterials=new[]{surface,barrier};
            buildings=new CityBuildings(transform,camera,garden:true);
            buildings.Place(plan,stream:true);
            buildings.BakeSun(plan,mesh,surface);
            buildings.MarkWalls(Mark);
            Mark(shelter,new Rect(-shelter.half,2*shelter.half));
            map=new CityMinimap(Dimensions,camera,Resources.Load<Shader>("World/CityMinimap"));
            map.Bake(plan,buildings);
            Populate(seed);
            Track(StartPoint);
        }

        static int Occupants(int tier,System.Random rng)
        {
            int roll=rng.Next(100);
            switch(tier)
            {
                case 0:return roll<40?0:rng.Next(1,4);
                case 1:return roll<22?0:rng.Next(1,6);
                case 2:return roll<25?rng.Next(1,6):rng.Next(6,11);
                case 3:return roll<25?rng.Next(2,11):rng.Next(11,19);
                default:return roll<25?rng.Next(3,20):rng.Next(20,31);
            }
        }

        void Populate(int seed)
        {
            var rng=new System.Random(seed^0x5AC31);
            float Signed()=>(float)(rng.NextDouble()*2-1);
            bool Place(Vector2 p,int lotIndex,int first)
            {
                var pos=new Vector3(p.x,.2f,p.y);
                if(!Free(pos))return false;
                for(int i=first;i<encounters.Count;i++)
                    if((encounters[i].position-pos).sqrMagnitude<1.35f)return false;
                encounters.Add(new Encounter{position=pos,lotIndex=lotIndex});
                return true;
            }
            for(int i=0;i<plan.lots.Count;i++)
            {
                var lot=plan.lots[i];
                if(lot.type>=CityPlan.BuildingCount)continue;
                int first=encounters.Count;
                int count=Occupants(CityPlan.Size(lot.type),rng);
                var reach=lot.half-Vector2.one*1.05f;
                for(int j=0;j<count*30 && encounters.Count-first<count;j++)
                {
                    float x=Signed()*reach.x,z=Signed()*reach.y;
                    if(Mathf.Abs(x-CityPlan.Entry(lot.type))<1.2f &&
                       (z<2.25f-lot.half.y || lot.Through && z>lot.half.y-2.25f))continue;
                    var point=lot.At(x,z);
                    if((point-new Vector2(StartPoint.x,StartPoint.z)).sqrMagnitude<100)continue;
                    Place(point,i,first);
                }
                // Keep large sites occupied even when their entrance is near the start.
                if(encounters.Count==first && CityPlan.Size(lot.type)>=2)
                    Place(lot.center,i,first);
            }
            PopulateOutdoors(rng);
        }

        void PopulateOutdoors(System.Random rng)
        {
            // Temporary half-unit occupancy grid. Reserve whole buildings, not just walls,
            // so an outdoor group can never bypass the room exploration check.
            int width=Mathf.CeilToInt(plan.Width*2),depth=Mathf.CeilToInt(plan.Depth*2);
            var reserved=new bool[width*depth];
            int Col(float x)=>Mathf.FloorToInt(x*2+width*.5f);
            int Row(float z)=>Mathf.FloorToInt(z*2+depth*.5f);
            foreach(var lot in plan.lots)
            {
                var half=lot.half+Vector2.one*(lot.type<CityPlan.BuildingCount?1.05f:.75f);
                float r=half.magnitude;
                int left=Mathf.Max(0,Col(lot.center.x-r)),right=Mathf.Min(width-1,Col(lot.center.x+r));
                int bottom=Mathf.Max(0,Row(lot.center.y-r)),top=Mathf.Min(depth-1,Row(lot.center.y+r));
                for(int y=bottom;y<=top;y++)
                for(int x=left;x<=right;x++)
                {
                    var d=new Vector2(x+.5f-width*.5f,y+.5f-depth*.5f)*.5f-lot.center;
                    if(Mathf.Abs(Vector2.Dot(d,lot.right))<=half.x && Mathf.Abs(Vector2.Dot(d,lot.Back))<=half.y)
                        reserved[y*width+x]=true;
                }
            }
            float Signed()=>(float)(rng.NextDouble()*2-1);
            CityPlan.Road street=null;
            int waypoint=0;
            bool Place(Vector2 p)
            {
                var pos=new Vector3(p.x,.2f,p.y);
                if((pos-StartPoint).sqrMagnitude<100 || Mathf.Abs(p.x)>plan.Width*.5f-1.5f ||
                   Mathf.Abs(p.y)>plan.Depth*.5f-1.5f || !Free(pos))return false;
                int col=Col(p.x),row=Row(p.y);
                if(reserved[row*width+col])return false;
                encounters.Add(new Encounter{position=pos,lotIndex=-1,street=street,waypoint=waypoint});
                for(int y=row-2;y<=row+2;y++)
                for(int x=col-2;x<=col+2;x++)reserved[y*width+x]=true;
                return true;
            }
            bool Group(Vector2 p,int count)
            {
                if(!Place(p))return false;
                for(int j=0;j<8 && count>1;j++)
                    if(Place(p+new Vector2(Signed(),Signed())*2.8f))count--;
                return true;
            }
            foreach(var road in plan.roads)
            {
                street=road;
                float gap=rng.Next(2,7);
                for(int i=1;i<road.points.Count;i++)
                {
                    var delta=road.points[i]-road.points[i-1];
                    gap-=delta.magnitude;
                    if(gap>0)continue;
                    waypoint=i;
                    var p=road.points[i]+CityPlan.Left(delta.normalized)*Signed()*road.width*.32f;
                    if(Group(p,rng.Next(1,road.width>=7?5:4)))gap=rng.Next(5,10);
                }
            }
            // Jittered patches fill the open ground between roads, including outer blocks.
            street=null;
            for(float y=0;y<plan.Depth;y+=14)
            for(float x=0;x<plan.Width;x+=14)
                Group(new Vector2(x+7+Signed()*6-plan.Width*.5f,y+7+Signed()*6-plan.Depth*.5f),rng.Next(1,4));
        }
        int X(float x)=>Mathf.FloorToInt(x*Scale+W*.5f);
        int Z(float z)=>Mathf.FloorToInt(z*Scale+H*.5f);
        int Cell(Vector3 p)
        {
            var limit=plan.WalkLimit;
            if(Mathf.Abs(p.x)>limit.x || Mathf.Abs(p.z)>limit.y)return -1;
            int x=X(p.x),z=Z(p.z);
            return x<2||x>=W-2||z<2||z>=H-2?-1:z*W+x;
        }
        Vector3 Center(int cell)=>new Vector3((cell%W+.5f-W*.5f)/Scale,.2f,(cell/W+.5f-H*.5f)/Scale);
        void Mark(CityPlan.Lot lot,Rect rect)=>MarkGrid(lot,rect,solid);
        void MarkGrid(CityPlan.Lot lot,Rect rect,bool[] grid)
        {
            var p=lot.At(rect.center.x,rect.center.y);
            float radius=rect.size.magnitude*.5f+.6f;
            for(int y=Mathf.Max(0,Z(p.y-radius));y<=Mathf.Min(H-1,Z(p.y+radius));y++)
            for(int x=Mathf.Max(0,X(p.x-radius));x<=Mathf.Min(W-1,X(p.x+radius));x++)
            {
                var v=Center(y*W+x);
                var delta=new Vector2(v.x-p.x,v.z-p.y);
                if(Mathf.Abs(Vector2.Dot(delta,lot.right))<=rect.width*.5f+.205f &&
                   Mathf.Abs(Vector2.Dot(delta,lot.Back))<=rect.height*.5f+.205f)grid[y*W+x]=true;
            }
        }
        public bool Free(Vector3 p)
        {
            int cell=Cell(p);
            return cell>=0 && !solid[cell];
        }
        // Test up to the nearest edge. The centre itself is blocked by the shelter walls.
        internal bool CanReachShelter(Vector3 from,Vector3 centre)
        {
            var rot=World.ShelterGate.Rotation;
            var local=Quaternion.Inverse(rot)*(from-centre);
            var half=World.ShelterGate.HalfSize+Vector2.one*.48f;
            local.x=Mathf.Clamp(local.x,-half.x,half.x);
            local.z=Mathf.Clamp(local.z,-half.y,half.y);
            return Clear(from,centre+rot*local);
        }
        public bool Clear(Vector3 a,Vector3 b)
        {
            int n=Mathf.Max(1,Mathf.CeilToInt((b-a).magnitude*7));
            for(int i=1;i<=n;i++)if(!Free(Vector3.Lerp(a,b,(float)i/n)))return false;
            return true;
        }
        public Vector3 Move(Vector3 p,Vector3 delta)
        {
            int count=Mathf.Max(1,Mathf.CeilToInt(delta.magnitude*8));
            var step=delta/count;
            for(int i=0;i<count;i++)
            {
                if(Free(p+step))p+=step;
                else
                {
                    var x=Vector3.right*step.x;
                    if(Free(p+x))p+=x;
                    if(Free(p+step-x))p+=step-x;
                }
            }
            return p;
        }
        public void Track(Vector3 p)
        {
            buildings.Track(p);
            int cell=Cell(p);
            if(cell==target || cell<0)return;
            for(int i=0;i<tail;i++)next[queue[i]]=0;
            head=tail=0;
            target=cell;
            queue[tail++]=cell;
            next[cell]=cell;
        }
        internal bool Reachable(Vector3 from)
        {
            int start=Cell(from);
            if(start<0 || solid[start])return false;
            while(next[start]==0 && head<tail)
            {
                int cell=queue[head++];
                foreach(var offset in neighbors)
                {
                    int n=cell+offset;
                    if(n<2*W || n>=(H-2)*W || n%W<2 || n%W>=W-2 || solid[n] || next[n]!=0)continue;
                    next[n]=cell;
                    queue[tail++]=n;
                }
            }
            return next[start]!=0;
        }
        public Vector3 Pursue(Vector3 from)
        {
            if(!Reachable(from))return from;
            int at=next[Cell(from)];
            for(int i=0;i<8 && at!=target && Clear(from,Center(next[at]));i++)at=next[at];
            return Center(at);
        }
        void OnDestroy()
        {
            map?.Dispose();buildings?.Dispose();
            if(Application.isPlaying){Destroy(mesh);Destroy(surface);Destroy(barrier);}
            else {DestroyImmediate(mesh);DestroyImmediate(surface);DestroyImmediate(barrier);}
        }
    }
}
