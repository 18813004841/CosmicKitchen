using UnityEngine;

namespace Sanctuary.City
{
    // Shared walkability grid. One reverse search serves all pursuing enemies.
    public sealed class CityBattlefield : MonoBehaviour
    {
        const int Scale=3,W=(int)CityPlan.Width*Scale,H=(int)CityPlan.Depth*Scale;
        readonly bool[] solid=new bool[W*H];
        readonly int[] next=new int[W*H],queue=new int[W*H];
        readonly int[] neighbors={1,-1,W,-W};
        int head,tail,target=-1;
        CityBuildings buildings;
        CityMinimap map;
        CityPlan plan;
        Mesh mesh;
        Material surface;
        public Texture2D Map=>map.PlanTexture;
        internal System.Collections.Generic.IReadOnlyList<CityPlan.Lot> Lots=>plan.lots;
        internal Vector2? InteriorCenter=>buildings.InteriorCenter;
        public Vector3 StartPoint {get;private set;}

        public void Build(Camera camera,int seed)
        {
            plan=new CityPlan(seed);
            mesh=new Mesh{name="Battle streets"};
            new CityMesh(plan,mesh,seed);
            gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            surface=CityMesh.StreetMaterial();
            gameObject.AddComponent<MeshRenderer>().sharedMaterial=surface;
            buildings=new CityBuildings(transform,camera);
            buildings.Place(plan);
            buildings.MarkWalls(Mark);
            map=new CityMinimap(camera,Resources.Load<Shader>("World/CityMinimap"));
            map.Bake(plan);
            var main=plan.roads[0].points;
            Vector2 p=main[0];
            foreach(var point in main)if(point.sqrMagnitude<p.sqrMagnitude)p=point;
            StartPoint=new Vector3(p.x,.2f,p.y);
            Track(StartPoint);
        }
        static int X(float x)=>Mathf.FloorToInt(x*Scale+W/2);
        static int Z(float z)=>Mathf.FloorToInt(z*Scale+H/2);
        static int Cell(Vector3 p)
        {
            int x=X(p.x),z=Z(p.z);
            return x<2||x>=W-2||z<2||z>=H-2?-1:z*W+x;
        }
        static Vector3 Center(int cell)=>new Vector3((cell%W+.5f-W/2)/Scale,.2f,(cell/W+.5f-H/2)/Scale);
        void Mark(CityPlan.Lot lot,Rect rect)
        {
            var p=lot.At(rect.center.x,rect.center.y);
            float radius=rect.size.magnitude*.5f+.6f;
            for(int y=Mathf.Max(0,Z(p.y-radius));y<=Mathf.Min(H-1,Z(p.y+radius));y++)
            for(int x=Mathf.Max(0,X(p.x-radius));x<=Mathf.Min(W-1,X(p.x+radius));x++)
            {
                var v=Center(y*W+x);
                var delta=new Vector2(v.x-p.x,v.z-p.y);
                if(Mathf.Abs(Vector2.Dot(delta,lot.right))<=rect.width*.5f+.205f &&
                   Mathf.Abs(Vector2.Dot(delta,lot.Back))<=rect.height*.5f+.205f)solid[y*W+x]=true;
            }
        }
        public bool Free(Vector3 p)
        {
            int cell=Cell(p);
            return cell>=0 && !solid[cell];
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
        public Vector3 Pursue(Vector3 from)
        {
            int start=Cell(from);
            if(start<0)return from;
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
            if(next[start]==0)return from;
            int at=next[start];
            for(int i=0;i<8 && at!=target && Clear(from,Center(next[at]));i++)at=next[at];
            return Center(at);
        }
        public Vector3 Spawn(Vector3 center,int side,float radius)
        {
            float angle=side*Mathf.PI*.5f+Random.Range(-.55f,.55f);
            for(int i=0;i<80;i++)
            {
                float a=angle+i*2.4f;
                var p=center+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*(radius+i*.22f);
                if(!Free(p))continue;
                bool inside=false;
                foreach(var lot in plan.lots)
                {
                    if(lot.type>=CityPlan.BuildingCount)break;
                    var v=new Vector2(p.x,p.z)-lot.center;
                    if(Mathf.Abs(Vector2.Dot(v,lot.right))<lot.half.x+.4f &&
                       Mathf.Abs(Vector2.Dot(v,lot.Back))<lot.half.y+.4f){inside=true;break;}
                }
                if(!inside)return p;
            }
            return StartPoint;
        }
        void OnDestroy()
        {
            map?.Dispose();buildings?.Dispose();
            if(Application.isPlaying){Destroy(mesh);Destroy(surface);}
            else {DestroyImmediate(mesh);DestroyImmediate(surface);}
        }
    }
}
