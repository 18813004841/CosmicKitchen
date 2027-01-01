using System.Collections.Generic;
using UnityEngine;
using static Sanctuary.City.CityPlan;

namespace Sanctuary.City
{
    // Shared mesh for streets and cutout props. Heights are in world units.
    sealed partial class CityMesh
    {
        const float Apron=24;
        readonly List<Road> streets=new List<Road>();
        public static Material GardenMaterial(CityPlan plan)
        {
            var material=new Material(Resources.Load<Shader>("World/GardenStreet")){hideFlags=HideFlags.HideAndDontSave};
            material.SetVector("_Extent",new Vector4(plan.Width/2,plan.Depth/2,0,0));
            return material;
        }
        readonly Vector2? shelter;
        public static Material StreetMaterial(CityPlan plan)
        {
            var material=new Material(Resources.Load<Shader>("World/CityWhitebox")){hideFlags=HideFlags.HideAndDontSave};
            foreach(string key in new[]{"Wrecks","Debris"})
                material.SetTexture("_"+key,Resources.Load<Texture2D>("World/Ink"+key));
            material.SetVector("_Extent",new Vector4(plan.Width/2,plan.Depth/2,0,0));
            material.SetFloat("_Apron",Apron);
            return material;
        }
        readonly List<Vector3> vertices=new List<Vector3>();
        readonly List<Color32> colors=new List<Color32>();
        readonly List<int> indices=new List<int>();
        readonly CityPlan plan;
        static Color32 C(int rgb)=>new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
        static Vector3 V(Vector2 v,float h)=>new Vector3(v.x,h,v.y);
        void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color32 color)
        {
            int n=vertices.Count;
            vertices.Add(a);vertices.Add(b);vertices.Add(c);vertices.Add(d);
            for(int j=0;j<4;j++){colors.Add(color);uv.Add(Vector3.zero);offset.Add(Vector2.zero);}
            indices.Add(n);indices.Add(n+1);indices.Add(n+2);
            indices.Add(n);indices.Add(n+2);indices.Add(n+3);
        }
        void Box(Vector2 p,Vector2 right,float w,float d,float y,float height,Color32 color)
        {
            var x=right*w*.5f;var z=Left(right)*d*.5f;
            var a=V(p-x-z,y+height);var b=V(p+x-z,y+height);
            var c=V(p+x+z,y+height);var e=V(p-x+z,y+height);
            Quad(a,b,c,e,color);
            if(height<=0)return;
            var u=Vector3.up*height;
            Color dark=(Color)color*.68f,light=(Color)color*.84f;
            Quad(a,b,b-u,a-u,dark);Quad(b,c,c-u,b-u,dark);
            Quad(c,e,e-u,c-u,light);Quad(e,a,a-u,e-u,light);
        }
        void Disc(Vector2 p,float r,float h,Color32 tint,int sides=12,float peak=0)
        {
            var prev=p+Vector2.right*r;
            for(int j=1;j<=sides;j++)
            {
                float a=j*2*Mathf.PI/sides;
                var next=p+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*r;
                var color=peak==0?tint:(Color32)((Color)tint*(.91f-.12f*Mathf.Cos(a)));
                Quad(V(prev,h),V(next,h),V(p,h+peak),V(p,h+peak),color);
                prev=next;
            }
        }
        void Surface(Road road,bool sidewalk)
        {
            if(sidewalk && gardenRandom!=null){GardenCurb(road);return;}
            float r=road.width/2+(sidewalk?1:0), y=sidewalk?.025f:.055f;
            Color32 color=sidewalk?C(0xC8D3DA):C(0x425269);
            var pts=road.points;
            for(int i=1;i<pts.Count;i++)
            {
                Vector2 v=pts[i]-pts[i-1];
                Box((pts[i]+pts[i-1])/2,v.normalized,v.magnitude,2*r,y,0,color);
                Disc(pts[i],r,y,color);
            }
            Disc(pts[0],r,y,color);
        }
        bool Junction(Vector2 p,Road current)
        {
            foreach(var road in streets)
            {
                if(road==current)continue;
                float reach=road.width*.5f+1.15f;
                foreach(var q in road.points)if((q-p).sqrMagnitude<reach*reach)return true;
            }
            return false;
        }
        void Markings(Road road)
        {
            if(road.width<4)return;
            bool wide=road.width>10;
            var pts=road.points;
            float offset=0;
            for(int j=1;j<pts.Count;j++)
            {
                var a=pts[j-1];var v=pts[j]-a;float len=v.magnitude;
                var tangent=v.normalized;var side=Left(tangent);
                if(wide && !Junction(a+v*.5f,road))
                    for(int s=-1;s<=1;s+=2)
                        Box(a+v*.5f+side*(s*.18f),tangent,len+.06f,.115f,.077f,0,C(0xFFE2A0));
                for(;offset<len;offset+=4.25f)
                {
                    var p=a+tangent*offset;
                    if(Junction(p,road))continue;
                    if(wide)
                        for(int s=-1;s<=1;s+=2)Box(p+side*(s*3.25f),tangent,1.92f,.135f,.08f,0,C(0xEDF1F5));
                    else Box(p,tangent,1.88f,.155f,.08f,0,C(0xFFD788));
                }
                offset-=len;
            }
        }

        // UV.z selects ground, contact shadow, car or debris. Offset is in camera-plane units.
        readonly List<Vector3> uv=new List<Vector3>();
        readonly List<Vector2> offset=new List<Vector2>();
        readonly System.Random random;
        float Range(float a,float b)=>Mathf.Lerp(a,b,(float)random.NextDouble());

        void Shadow(Vector2 p,Vector2 right,float w,float d)
        {
            float y=gardenRandom==null?.092f:.091f+.002f*(gardenShadow++%11);
            Box(p,right,w,d,y,0,C(0xFFFFFF));
            int k=uv.Count-4;
            uv[k]=new Vector3(-1,-1,1);uv[k+1]=new Vector3(1,-1,1);
            uv[k+2]=new Vector3(1,1,1);uv[k+3]=new Vector3(-1,1,1);
        }
        void Sprite(Vector2 p,Rect pixels,float width,float height,float lift,bool car,bool flip,float angle=0)
        {
            // Store expanded bounds on the CPU and rotate the plane with the camera in the shader.
            int k=vertices.Count;
            Box(p,Vector2.right,width,height,.15f,0,C(0xFFFFFF));
            Vector2 axis=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
            for(int j=0;j<4;j++)
            {
                bool right=j==1||j==2,top=j>=2;
                float x=(right!=flip?pixels.xMax:pixels.xMin)/(car?1200f:1254f);
                float y=1-(top?pixels.yMin:pixels.yMax)/(car?1600f:1254f);
                uv[k+j]=new Vector3(x,y,car?2:3);
                var delta=axis*((right?.5f:-.5f)*width)+Left(axis)*((top?.5f:-.5f)*height);
                offset[k+j]=delta;
                vertices[k+j]=V(p+delta,lift);
            }
        }
        void Wreck(Lot lot)
        {
            Vector2 dir=lot.right;
            bool flip=dir.x<0;
            float angle=Mathf.Atan2(dir.y*.819f,Mathf.Abs(dir.x));
            int row=Mathf.Abs(angle)<.32f?0:Mathf.Abs(angle)>1.15f?2:angle<0?1:3;
            float baked=row==0?0:row==2?Mathf.Sign(angle)*Mathf.PI*.5f:row==1?-.64f:.64f;
            int style=random.Next(3);
            var rect=new Rect(style*400+2,row*400+2,396,396);
            float width=style==0?4.95f:5.18f;
            if(gardenRandom!=null){GardenCar(lot,style);return;}
            Shadow(lot.center,dir,width*1.09f,2.8f);
            Sprite(lot.center,rect,width,width,row==0?.65f:.36f,true,flip,(angle-baked)*(flip?-1:1));
            // Independent of the placement RNG so paint changes never move scenery.
            int paint=Mathf.Abs(Mathf.RoundToInt(lot.center.x*19+lot.center.y*31))%5;
            for(int i=colors.Count-4;i<colors.Count;i++)colors[i]=new Color32((byte)(paint*50),0,0,255);
        }
        void Scatter(Vector2 p,int id,float size)
        {
            if(gardenRandom!=null){random.Next(2);GardenPlant(p,id,size);return;}
            bool tree=id<3;
            float height=size*(tree?1.16f:.84f);
            Shadow(p,Vector2.right,size*(tree?.92f:1.08f),size*(id>=6?.5f:.65f));
            Sprite(p,new Rect(id%3*418+4,id/3*418+4,410,410),size,height,
                .14f+height*(tree?.65f:.2f),false,random.Next(2)==0);
        }
        void Prop(Lot lot)
        {
            if(lot.type==Car){Wreck(lot);return;}
            bool tree=lot.type==CityPlan.Tree;
            float radius=lot.half.x;
            int id=tree?random.Next(3):random.Next(3,6);
            if(tree && random.Next(6)==0)id=8;
            Scatter(lot.center,id,radius*(id<3?3.42f:1.78f));
            for(int j=0;j<3;j++)
            {
                float a=Range(0,6.28f);
                Scatter(lot.center+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*radius*.83f,random.Next(6,8),Range(.44f,1.05f));
            }
        }
        void Verge(Road road)
        {
            for(int i=1;i<road.points.Count;i++)
            {
                var a=road.points[i-1];var b=road.points[i];
                var side=Left((b-a).normalized);
                for(int s=-1;s<=1;s+=2)
                {
                    if(random.Next(3)!=0)continue;
                    var p=Vector2.Lerp(a,b,Range(0,1))+side*s*(road.width*.5f+Range(-.18f,1.24f));
                    if(Junction(p,road))continue;
                    for(int j=0;j<3;j++)
                        Scatter(p+new Vector2(Range(-.56f,.56f),Range(-.56f,.56f)),random.Next(6,8),Range(.36f,.94f));
                }
            }
        }
        // Continue only open ends beyond the play area. Never change navigation or the map.
        void ExtendStreets()
        {
            foreach(var source in plan.roads)
            {
                var road=new Road(source.width);
                var pts=road.points;
                pts.AddRange(source.points);
                streets.Add(road);
                if(pts[0]==pts[pts.Count-1])continue;
                for(int end=0;end<2;end++)
                {
                    int last=pts.Count-1;
                    var p=pts[end==0?0:last];
                    var dir=(p-pts[end==0?1:last-1]).normalized;
                    if(Outside(p)<0 || Outside(p-dir)>=Outside(p))continue;
                    for(int j=0;j<24 && Outside(p)<Apron+8;j++)
                    {
                        p+=dir*3;
                        if(end==0)pts.Insert(0,p);else pts.Add(p);
                    }
                }
            }
        }
        float Outside(Vector2 p)=>Mathf.Max(Mathf.Abs(p.x)-plan.Width*.5f,Mathf.Abs(p.y)-plan.Depth*.5f);

        void Outskirts()
        {
            // Keep the four strips disjoint at corners.
            for(int side=0;side<4;side++)
            {
                var axis=side%2==0?Vector2.right:Vector2.up;
                var normal=Left(axis)*(side<2?1:-1);
                float span=side%2==0?plan.Width:plan.Depth;
                var edge=normal*(side%2==0?plan.Depth:plan.Width)*.5f;
                if(side%2==0)span+=2*Apron;
                for(float d=3.8f;d<Apron;d+=4.4f)
                for(float x=-span*.5f+2;x<span*.5f;x+=4.6f)
                {
                    if(random.Next(5)==0)continue;
                    var p=edge+normal*(d+Range(-.9f,.9f))+axis*(x+Range(-1.3f,1.3f));
                    if(Junction(p,null))continue;
                    float r=Range(.74f,1.36f);
                    Prop(new Lot(p,axis,Vector2.one*r,random.Next(5)<2?Rock:CityPlan.Tree));
                }
            }
            foreach(var road in streets)
            {
                if(road.width<5)continue;
                var pts=road.points;
                for(int i=1;i<pts.Count;i++)
                {
                    float d=Outside(pts[i]);
                    if(d<5 || d>Apron || random.Next(4)!=0)continue;
                    var dir=(pts[i]-pts[i-1]).normalized;
                    var p=pts[i]+Left(dir)*Range(-1.6f,1.6f);
                    if(!Junction(p,road))Wreck(new Lot(p,dir,Vector2.zero,Car));
                    i+=3;
                }
            }
        }

        public static Material BarrierMaterial()=>new Material(Resources.Load<Shader>("World/CityBarrier"))
            {hideFlags=HideFlags.HideAndDontSave};

        // A sloped curtain remains visible along both axes in the fixed overhead camera.
        // Adjacent strips share mitered corners so their translucent edges never overlap.
        void Barrier()
        {
            for(int side=0;side<4;side++)
            {
                var axis=side%2==0?Vector2.right:Vector2.up;
                var normal=Left(axis)*(side<2?1:-1);
                float half=(side%2==0?plan.Width:plan.Depth)*.5f;
                var edge=normal*(side%2==0?plan.Depth:plan.Width)*.5f;
                Vector3 Point(float sign,float d)=>V(edge+normal*d+axis*(sign*(half+d)),.12f+Mathf.Max(0,d)*.52f);
                void Strip(float a,float b)
                {
                    int k=vertices.Count;
                    Quad(Point(-1,a),Point(1,a),Point(1,b),Point(-1,b),C(0xFFFFFF));
                    for(int j=0;j<4;j++)
                    {
                        var p=vertices[k+j];
                        uv[k+j]=new Vector3(side%2==0?p.x:p.z,j<2?a:b,0);
                    }
                }
                Strip(-1,0);
                Strip(0,2.8f);
            }
        }

        // Roadside lighting shares the street mesh. Keep it independent of the spawn RNG.
        void StreetLights(Road road)
        {
            if(road.width<4)return;
            float gap=4;
            int side=1;
            for(int i=1;i<road.points.Count;i++)
            {
                Vector2 delta=road.points[i]-road.points[i-1];
                gap-=delta.magnitude;
                if(gap>0)continue;
                Vector2 outward=Left(delta.normalized)*side;
                Vector2 p=road.points[i]+outward*(road.width*.5f+.36f);
                if(Junction(p,road))continue;
                gap=11;
                side=-side;
                if(shelter.HasValue && (p-shelter.Value).sqrMagnitude<16)continue;
                if(gardenRandom!=null){GardenLamp(p,outward);continue;}
                bool flip=outward.x>0;
                var center=p+Vector2.right*(flip?-.43f:.43f);
                int k=vertices.Count;
                Box(center+new Vector2(flip?-.23f:.23f,-.55f),Vector2.right,4.4f,6,.082f,0,C(0xFFFFFF));
                for(int j=0;j<4;j++)uv[k+j]=new Vector3(j==1||j==2?1:-1,j>=2?1:-1,5);
                Sprite(center,new Rect(0,0,1254,1254),1.85f,1.85f,.76f,false,flip);
                for(int j=k+4;j<k+8;j++)uv[j]=new Vector3(uv[j].x,uv[j].y,4);
            }
        }

        public CityMesh(CityPlan plan,Mesh mesh,int seed,bool night=false,bool garden=false,Vector2? shelter=null)
        {
            this.plan=plan;
            this.shelter=shelter;
            if(garden)gardenRandom=new System.Random(seed^321571);
            random=new System.Random(seed);
            ExtendStreets();
            Box(Vector2.zero,Vector2.right,plan.Width+2*Apron,plan.Depth+2*Apron,0,0,C(0x9EAFB6));
            foreach(var road in streets)Surface(road,true);
            foreach(var road in streets)Surface(road,false);
            foreach(var road in streets)Markings(road);
            for(int i=0;i<plan.lots.Count;i++)
            {

                var lot=plan.lots[i];
                if(lot.type<BuildingCount)
                {
                    if(!garden)Box(lot.center+new Vector2(.43f,-.55f),lot.right,2*lot.half.x+.56f,2*lot.half.y+.6f,.016f,0,C(0x718183));
                    if(garden)GardenBorder(lot);
                }
            }
            if(night || garden)foreach(var road in streets)StreetLights(road);
            foreach(var lot in plan.lots)if(lot.type>=BuildingCount)Prop(lot);
            foreach(var road in streets)Verge(road);
            Outskirts();
            int streetIndices=indices.Count;
            Barrier();
            mesh.Clear();
            
            mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetUVs(1,offset);mesh.SetColors(colors);
            mesh.subMeshCount=2;
            mesh.SetTriangles(indices,0,streetIndices,0);
            mesh.SetTriangles(indices,streetIndices,indices.Count-streetIndices,1);
        }
    }
}





