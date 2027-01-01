using System.Collections.Generic;
using UnityEngine;

namespace Sanctuary.City
{
    // Each size/layout/damage combination has one shared mesh and a ground-floor plan.
    sealed partial class BuildingModel
    {
        public readonly Mesh mesh;
        public readonly List<Rect> walls=new List<Rect>();
        readonly List<Vector3> points=new List<Vector3>(),uv=new List<Vector3>();
        readonly List<Color32> colors=new List<Color32>();
        readonly List<int> faces=new List<int>();
        readonly int type,variant,accent;
        readonly Vector2 half;
        readonly System.Random random;
        bool overhead;
        float Range(float lo,float hi)=>Mathf.Lerp(lo,hi,(float)random.NextDouble());
        static Color32 Paint(int n)=>new Color32((byte)(n>>16),(byte)(n>>8),(byte)n,255);
        static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
        readonly bool layoutOnly;
        public BuildingModel(CityPlan.Lot lot,int damage,bool layoutOnly=false,bool garden=false)
        {
            this.layoutOnly=layoutOnly;
            type=lot.type;variant=damage;half=lot.half;
            random=new System.Random(type*31+damage+53);
            accent=type<3?0x91AC91:type<6?0x899CAC:0xB58E64;
            float w=half.x,d=half.y;
            Box(V(0,.075f,0),V(2*w,.15f,2*d),0x665848);
            if(lot.Through)Landmark();
            else
            {
                Panel(V(-w,.16f,-d),V(w,.16f,-d),V(w,.16f,d),V(-w,.16f,d),Paint(0xDDD3C1),type==0?1:5);
                OpenPlan();
                if(layoutOnly)return;
                Furnish();
                Front(garden);
                overhead=true;
                if(type<11)Upper();else DistrictRoof();
            }
            if(layoutOnly)return;
            if(garden)GardenFront();
            mesh=new Mesh{name="Ruin "+type+"-"+variant,hideFlags=HideFlags.HideAndDontSave};
            if(points.Count>65535)mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(points);mesh.SetColors(colors);mesh.SetUVs(0,uv);mesh.SetTriangles(faces,0);
            mesh.UploadMeshData(true);
            points.Clear();uv.Clear();colors.Clear();faces.Clear();
            points.TrimExcess();uv.TrimExcess();colors.TrimExcess();faces.TrimExcess();
        }
        void Panel(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color32 tint,int texture=0)
        {
            if(layoutOnly)return;
            int n=points.Count; if(overhead)texture+=10;
            points.Add(a);points.Add(b);points.Add(c);points.Add(d);
            uv.Add(V(0,0,texture));uv.Add(V(1,0,texture));uv.Add(V(1,1,texture));uv.Add(V(0,1,texture));
            for(int i=0;i<4;i++)colors.Add(tint);
            faces.Add(n);faces.Add(n+1);faces.Add(n+2);faces.Add(n);faces.Add(n+2);faces.Add(n+3);
        }
        void Box(Vector3 p,Vector3 size,int color,int texture=0,float roll=0)
        {
            if(layoutOnly)return;
            var q=Quaternion.Euler(0,0,roll);
            var x=q*Vector3.right*size.x*.5f;var y=q*Vector3.up*size.y*.5f;var z=Vector3.forward*size.z*.5f;
            Color tint=Paint(color);
            Color32 Shade(float amount)=>new Color(tint.r*amount,tint.g*amount,tint.b*amount);
            Panel(p-x-y-z,p+x-y-z,p+x+y-z,p-x+y-z,Shade(.94f),texture);
            Panel(p+x-y+z,p-x-y+z,p-x+y+z,p+x+y+z,Shade(.74f),texture);
            Panel(p+x-y-z,p+x-y+z,p+x+y+z,p+x+y-z,Shade(.72f),texture);
            Panel(p-x-y+z,p-x-y-z,p-x+y-z,p-x+y+z,Shade(.85f),texture);
            Panel(p-x+y-z,p+x+y-z,p+x+y+z,p-x+y+z,tint);
        }

        void Wall(float x1,float z1,float x2,float z2,float doorTrim=0)
        {
            var c=new Vector2(x1+x2,z1+z2)/2;
            var size=new Vector2(Mathf.Abs(x2-x1)+.24f,Mathf.Abs(z2-z1)+.24f);
            // Recess only the two entrance colliders. Keep the visible jambs in place.
            var collision=new Rect(c-size/2,size);
            if(doorTrim>0)collision.xMin+=doorTrim;
            if(doorTrim<0)collision.xMax+=doorTrim;
            walls.Add(collision);
            if(layoutOnly)return;
            bool outside=Mathf.Abs(c.x)>half.x-.2f || Mathf.Abs(c.y)>half.y-.2f;
            float h=outside?2.55f:1.46f;
            int tex=type==0 || type==5?2:6;
            if(outside && (type==1 || type==4 || type==7) && c.y>0)
            {
                int n=Mathf.CeilToInt(Mathf.Max(size.x,size.y)/1.5f);
                var axis=size.x>size.y?Vector2.right:Vector2.up;
                var step=Vector2.Scale(axis,size)/n;
                for(int i=0;i<n;i++)
                {
                    var at=c+(i-(n-1)*.5f)*step;
                    float height=Range(.65f,2.56f);
                    var span=size-step*(n-1);
                    Box(V(at.x,.15f+height/2,at.y),V(span.x,height,span.y),0xDDCBB1,tex);
                }
            }
            else Box(V(c.x,.15f+h/2,c.y),V(size.x,h,size.y),0xD8CBB9,tex);
        }
        // The two landmarks share a through aisle and a gate at each end.
        void Landmark()
        {
            bool market=CityPlan.Size(type)==3;
            float w=half.x-.12f,d=half.y-.12f;
            int bays=market?4:6;
            for(int i=0;i<bays;i++)
            for(int j=0;j<bays;j++)
            {
                float x=-half.x+i*7,z=-half.y+j*5.8f;
                Panel(V(x,.16f,z),V(x+7,.16f,z),V(x+7,.16f,z+5.8f),V(x,.16f,z+5.8f),
                    Paint(market?0xD0BB9C:0xA3A8A5),7);
            }
            for(int s=-1;s<=1;s+=2)
            {
                for(int j=0;j<bays;j++)
                {
                    float a=Mathf.Lerp(-d,d,(float)j/bays),b=Mathf.Lerp(-d,d,(j+1f)/bays);
                    Wall(s*w,a+.12f,s*w,b-.12f);
                    Box(V(s*w,1.48f,a),V(.44f,2.92f,.36f),0x695443);
                }
                for(int side=-1;side<=1;side+=2)
                {
                    float gate=market?1.42f:2.15f;
                    for(int i=0;i<bays/2;i++)
                    {
                        float x=Mathf.Lerp(gate,w,i*2f/bays);
                        float end=Mathf.Lerp(gate,w,(i+1)*2f/bays);
                        Wall(side*(x+.12f),s*d,side*(end-.12f),s*d,i==0?side*.3f:0);
                        float mid=side*(x+end)/2;
                        Box(V(mid,1.68f,s*half.y),V(3.7f,1.13f,.13f),0x273438);
                        for(int k=-2;k<=2;k++)
                            Box(V(mid+k*.8f,1.68f,s*(half.y+.08f)),V(.09f,1.17f,.09f),0x77573C);
                    }
                    Box(V(side*gate,1.6f,s*d),V(.27f,3.2f,.48f),0x583927);
                }
                Box(V(0,.11f,s*half.y),V(market?3:4.5f,.22f,.93f),0x9E8253);
            }
            // Clumps of fallen brick along the walls, away from the through aisle.
            for(int j=0;j<bays*4;j++)
            {
                float x=(j%2==0?1:-1)*Range(3.6f,w-1),z=(j%4<2?1:-1)*Range(d-3,d-1);
                for(int k=0;k<7;k++)
                    Box(V(x+Range(-.83f,.83f),.27f,z+Range(-.78f,.78f)),V(Range(.18f,.57f),.19f,.28f),
                        k%3==0?0x955336:0x766B5F,0,Range(-23,23));
            }
            if(type==CityPlan.Market)MarketHall(w,d);
            else if(type==CityPlan.Depot)EngineShed(w,d);
            else
            {
                DistrictInterior();
                if(layoutOnly)return;
                overhead=true;
                DistrictRoof();
            }
            for(int s=-1;s<=1;s+=2)
            {
                Box(V(0,2.97f,s*d),V(market?4:5.4f,.57f,.6f),market?0x8A3927:0xD49A38);
                for(int k=-6;k<=6;k++)
                    Box(V(k*.4f,2.61f,s*(d+.4f)),V(.4f,.14f,1.42f),
                        k%2==0?(market?0xB85A39:0xE2A13A):(market?0xD5BF91:0x383534));
            }
        }

        void MarketHall(float w,float d)
        {
            // Back stores flank a clear centre lane. Four rows of broken counters.
            for(int s=-1;s<=1;s+=2)
            {
                Wall(2*s,6,6*s,6);Wall(8*s,6,w*s,6);Wall(2*s,6,2*s,d);
                for(int i=0;i<4;i++)Shelf(s*(3.65f+2.67f*i),10.66f);
                for(int row=0;row<2;row++)
                for(int j=0;j<3;j++)
                {
                    float x=s*(4.05f+5.84f*row),z=-8.2f+j*5;
                    Box(V(x,.66f,z),V(3.52f,1,1.2f),0xA5794A,2);
                    walls.Add(new Rect(x-1.76f,z-.6f,3.52f,1.2f));
                    for(int k=-1;k<=1;k++)
                    {
                        Box(V(x+k,1.27f,z),V(.91f,.25f,.87f),0x59412C);
                        for(int t=0;t<5;t++)
                            Box(V(x+k+Range(-.34f,.34f),1.44f,z+Range(-.3f,.3f)),V(.21f,.19f,.21f),
                                k==0?0x777536:k>0?0xA04828:0xB48436);
                    }
                    for(int t=-1;t<=1;t+=2)
                        Box(V(x+t*1.76f,1.45f,z+.48f),V(.13f,2.63f,.15f),0x47342B);
                }
            }
            if(layoutOnly)return;
            overhead=true;
            for(int s=-1;s<=1;s+=2)
            {
                Slope(s<0?-w:2,s<0?-2:w,d,6,2.76f,.68f,3,0xAD8666);
                for(int row=0;row<2;row++)
                for(int j=0;j<3;j++)
                {
                    float x=s*(4.05f+5.84f*row),z=-8.2f+j*5;
                    int canvas=(j+row)%2==0?0xA34A2D:0x47776D;
                    if((s<0 && row==0 && j==variant) || (s>0 && row==1 && j==2-variant))
                    {
                        Beam(V(x-1.76f,2.74f,z+.48f),V(x+1.76f,1.46f,z-.24f),.16f,0x58412D);
                        continue;
                    }
                    Beam(V(x-2,2.74f,z+.48f),V(x+2,2.74f,z+.48f),.15f,0x483326);
                    for(int k=-4;k<=4;k++)
                    {
                        if(random.Next(9)==0)continue;
                        float a=x+k*.47f-.23f,b=a+.47f,f=z-Range(1.05f,1.76f);
                        Panel(V(a,2.21f,f),V(b,2.21f,f+.08f),V(b,2.8f,z+.56f),V(a,2.8f,z+.56f),
                              Paint(k%2==0?canvas:0xD0B589));
                    }
                }
            }
            for(int j=-2;j<=1;j++)
            {
                float z=j*5;
                Beam(V(-w,2.74f,z),V(0,4.54f,z),.21f,0x553B2A);
                Beam(V(w,2.74f,z),V(0,4.54f,z),.21f,0x553B2A);
            }
            Beam(V(0,4.54f,-10),V(0,4.54f,5),.23f,0x63402F);
        }

        void EngineShed(float w,float d)
        {
            for(int s=-1;s<=1;s+=2)
            {
                // Maintenance rooms open onto the side aisles.
                for(int j=0;j<3;j++)
                {
                    float a=-d+j*11.52f;
                    Wall(14*s,a,14*s,a+4.45f);
                    Wall(14*s,a+7,14*s,a+11.52f);
                    if(j>0)Wall(14*s,a,w*s,a);
                    Shelf(18*s,a+1.15f);
                    for(int k=0;k<4;k++)
                        Box(V(19.95f*s,1.12f,a+4+k*1.5f),V(1.14f,1.9f,1.18f),0x526263,3);
                }
                float x=s*6.6f;
                for(int j=-16;j<=16;j++)
                    Box(V(x,.19f,j),V(3.74f,.05f,.26f),0x594336);
                for(int k=-1;k<=1;k+=2)
                {
                    Box(V(x+k*1.21f,.25f,0),V(.16f,.12f,33.5f),0x958477);
                    for(int j=-8;j<=8;j++)Box(V(x+k*2.55f,.18f,j*2),V(.14f,.02f,1.14f),0xDC9F45);
                }
                float z=5*s;
                int paint=s<0?0x974832:0x446968;
                walls.Add(new Rect(x-1.79f,z-6.1f,3.58f,12.2f));
                Box(V(x,.59f,z),V(3.5f,.68f,12.2f),0x342F29);
                Box(V(x,1.58f,z),V(3.48f,1.38f,12),paint,3);
                Box(V(x,2.29f,z),V(3.53f,.16f,12),0xCEAB78);
                for(int k=-1;k<=1;k+=2)
                {
                    Box(V(x+1.65f*k,2.68f,z),V(.18f,.72f,12),paint);
                    for(int j=-4;j<=4;j++)
                        Box(V(x+1.75f*k,2.68f,z+j*1.28f),V(.065f,.55f,1.02f),0x223036);
                }
                for(int j=-5;j<=5;j++)
                {
                    if(j==s*2 || j==s*3)continue;
                    Box(V(x,3.08f,z+j*1.08f),V(3.6f,.19f,1.055f),j%2==0?0x776F5D:0x928470);
                }
                for(int j=-2;j<=2;j++)
                    Box(V(13.8f*s,2.4f,j*7),V(.52f,4.5f,.54f),0x6B4836);
            }
            if(layoutOnly)return;
            overhead=true;
            for(int s=-1;s<=1;s+=2)
            {
                float a=s<0?-w:14,b=s<0?-14:w;
                for(int j=0;j<3;j++)
                    Slope(a,b,-d+j*11.52f,-d+(j+1)*11.52f,2.77f,1.68f,3,0x879994);
                Beam(V(13.8f*s,4.53f,-d),V(13.8f*s,4.53f,d),.44f,0x5D4130);
            }
            for(int j=-2;j<=2;j++)
            {
                float z=j*7;
                var peak=V(0,7.45f,z);
                for(int s=-1;s<=1;s+=2)
                {
                    Beam(V(13.8f*s,4.58f,z),peak,.3f,0x553326);
                    Beam(V(13.8f*s,4.58f,z),V(0,4.58f,z),.22f,0x704537);
                    for(int k=1;k<=4;k++)
                        Beam(V(k*2.65f*s,4.58f,z),V((k-1)*2.65f*s,7.45f-(k-1)*.55f,z),.15f,0x62493C);
                }
            }
            Beam(V(0,7.45f,-14),V(0,7.45f,14),.32f,0x503A32);
            for(int s=-1;s<=1;s+=2)
                Box(V(0,4.35f,3.4f+s*.82f),V(28,.69f,.44f),0xC2822D);
            Box(V(-4,4.55f,3.4f),V(2.56f,1.2f,2.42f),0x93502D,3);
            for(int i=0;i<5;i++)Box(V(-4,5.19f,2.56f+i*.42f),V(2.2f,.12f,.24f),0x403A33);
        }

        void OpenPlan()
        {
            float w=half.x-.12f,d=half.y-.12f;
            Wall(-w,-d,-w,d);Wall(w,-d,w,d);Wall(-w,d,w,d);
            float entry=CityPlan.Entry(type);
            const float extraClearance=.37f;
            Wall(-w,-d,entry-.77f,-d,-extraClearance);
            Wall(entry+.77f,-d,w,-d,extraClearance);
            Box(V(entry,.10f,-d-.27f),V(1.4f,.2f,.64f),0x967655,5);
            if(type>=11)DistrictInterior();
        }

        void Beam(Vector3 a,Vector3 b,float width,int tint)
        {
            var axis=(b-a).normalized;
            var u=Vector3.Cross(axis,Mathf.Abs(axis.y)>.98f?Vector3.right:Vector3.up).normalized*width*.5f;
            var v=Vector3.Cross(axis,u);
            Color col=Paint(tint);
            Panel(a-u-v,a+u-v,b+u-v,b-u-v,col*.72f);
            Panel(a-u+v,a+u+v,b+u+v,b-u+v,col);
            Panel(a-u-v,a-u+v,b-u+v,b-u-v,col*.82f);
            Panel(a+u-v,a+u+v,b+u+v,b+u-v,col*.85f);
            Panel(b-u-v,b+u-v,b+u+v,b-u+v,col);
        }
        void Bed(float x,float z,bool bunk=false)
        {
            for(int level=0;level<=(bunk?1:0);level++)
            {
                float y=.45f+level*.92f;
                Box(V(x,y,z),V(1.08f,.3f,2.02f),0x53594C);
                Box(V(x,y+.18f,z-.2f),V(1,.12f,1.46f),type==3?0x7CA2AF:0x93926D);
                Box(V(x,y+.22f,z+.7f),V(.79f,.15f,.4f),0xCFC4A6);
            }
            if(bunk)for(int i=-1;i<=1;i+=2)for(int j=-1;j<=1;j+=2)
                Box(V(x+i*.5f,.9f,z+j*.96f),V(.08f,1.56f,.08f),0x504236);
        }
        void Shelf(float x,float z)
        {
            Box(V(x,.61f,z),V(1.78f,.91f,.61f),0x69513A,2);
            for(int i=0;i<4;i++)Box(V(x+Range(-.7f,.7f),1.16f,z+Range(-.14f,.14f)),V(.23f,.2f,.19f),i%2==0?0xA78354:0x66706C);
        }
        void Furnish()
        {
            switch(type)
            {
                case 1:
                    Shelf(1.84f,2.21f);
                    Box(V(-2,.54f,1.87f),V(1.68f,.8f,.74f),0x876646);
                    for(int i=0;i<2;i++)
                    for(int j=0;j<8;j++)
                    {
                        Vector3 Rim(int k)=>V(2.79f,.81f,1.08f-i*1.27f)+V(0,Mathf.Sin(k*Mathf.PI/4),Mathf.Cos(k*Mathf.PI/4))*.5f;
                        Beam(Rim(j),Rim(j+1),.11f,0x312E29);
                    }
                    break;
                case 2: Bed(-2.42f,1.54f);Bed(2.39f,1.54f);Box(V(-1.63f,.52f,-2),V(2,.66f,.8f),0x865C43);break;
                case 3: Bed(-2.9f,2.8f);Shelf(3,3.6f);
                    Box(V(-2.15f,.64f,-1.4f),V(2.64f,.96f,.68f),0x89A4AB);break;
                case 4: Shelf(-3.4f,3.44f);Shelf(3.32f,3.52f);Shelf(-3.55f,-.4f);Shelf(-3.38f,-1.9f);break;
                case 5: for(int i=-1;i<=1;i+=2)for(int j=-1;j<=1;j+=2)Bed(i*3.91f,j*2.38f,true);break;
                case 6: for(int i=-1;i<=1;i+=2)for(int j=-1;j<=1;j+=2)
                    {Bed(i*5.94f,j*3.91f);Bed(i*3.72f,j*3.91f);}break;
                case 7: for(int i=0;i<12;i++)
                    Box(V(Range(-6,6),.52f,Range(3,5)),V(.7f,.72f,.65f),i%2==0?0x947046:0xC79961,2);
                    Shelf(-4.7f,-4.52f);Shelf(4,-3.55f);break;
                case 8:
                    for(int s=-1;s<=1;s+=2)for(int j=0;j<4;j++)
                        Box(V(6.17f*s,.97f,-1+j*1.8f),V(.81f,1.64f,1.5f),0x586464,3);
                    for(int j=0;j<2;j++){
                        Box(V(-1.28f,.44f,j*4),V(2.73f,.56f,1.75f),0xB68832);
                        for(int i=0;i<6;i++)Box(V(-2.27f+i*.4f,1,j*4),V(.34f,1.15f,1.48f),0x546563);
                    }break;
            }
            for(int i=0;i<22;i++)
            {
                float x=Range(-half.x+.22f,half.x-.22f);
                float z=i%2==0?half.y-Range(.22f,1.17f):-half.y+Range(.32f,1.15f);
                if(Mathf.Abs(x-CityPlan.Entry(type))<.92f)continue;
                Box(V(x,.23f,z),V(Range(.18f,.47f),.13f,.2f),i%3==0?0x9A5138:0x8A8170,0,Range(-24,24));
            }
        }

        void Front(bool garden)
        {
            float x=CityPlan.Entry(type),z=-half.y;
            for(int i=-1;i<=1;i+=2)
            {
                Box(V(x+i*.74f,1.37f,z-.04f),V(.15f,2.48f,.16f),0x513F34);
                float bays=half.x>5?2:1;
                for(int j=0;j<bays;j++)
                {
                    float a=i*(half.x-1.23f-2.14f*j);
                    if(Mathf.Abs(a-x)<1.61f)continue;
                    Box(V(a,1.51f,z-.04f),V(1.57f,1.34f,.12f),0x4B3B2F);
                    Box(V(a,1.51f,z-.12f),V(1.37f,1.14f,.06f),0x29353D);
                    Box(V(a,1.5f,z-.16f),V(.07f,1.17f,.06f),0x978C74);
                    Beam(V(a-.78f,1.19f,z-.2f),V(a+.78f,1.74f,z-.2f),.16f,0x95663A);
                }
            }
            overhead=true;
            Box(V(x,2.51f,z-.02f),V(1.4f,.36f,.25f),0x493D33);
            for(int j=-3;j<=3;j++)
            {
                float depth=Range(.35f,.91f);
                if(garden)continue;
                Box(V(x+j*.28f,2.36f,z-depth/2),V(.27f,.11f,depth),type==4 && j%2==0?0xF1DDBB:accent);
            }
        }

        // A separate, broken raised floor occupies only the rear of a 1½-storey building.
        void Loft(float left,float right,float start)
        {
            float end=half.y;
            for(float x=left;x<right-.1f;x+=.74f)
            {
                float width=Mathf.Min(right-x,.74f);
                float edge=start+Range(-.46f,.31f);
                Box(V(x+width/2,2.77f,(edge+end)/2),V(width-.018f,.2f,end-edge),0x897258,5);
                Beam(V(x,2.61f,end),V(x,2.61f,edge-Range(.03f,.48f)),.15f,0x4A3A2B);
            }
            for(int i=0;i<5;i++)
            {
                float w=(right-left)/5,h=Range(.52f,1.96f);
                Box(V(left+(i+.5f)*w,2.86f+h/2,end-.15f),V(w,h,.26f),0xC4BBA9,6);
            }
            foreach(float x in new[]{left,right})
            {
                Beam(V(x,.16f,start+.32f),V(x,2.7f,start+.32f),.22f,0x5B4737);
                Box(V(x,3.48f,(start+end)/2),V(.23f,1.28f,end-start),0xC5AE90,6);
                Beam(V(x,4.15f,end),V(x,4.12f,start-.25f),.17f,0x513B2C);
            }
            Beam(V(left,2.5f,start+.32f),V(right,2.5f,start+.32f),.21f,0x59422D);
            for(int i=0;i<16;i++)
            {
                float x=Range(left+.35f,right-.35f),z=Range(start+.45f,end-.3f);
                Box(V(x,2.94f,z),V(Range(.12f,.48f),.14f,.19f),i%3==0?0x90472E:0x756B58,0,Range(-14,14));
            }
            Box(V(left+.75f,3.18f,end-.84f),V(.89f,.74f,.83f),0x9A7453,2);
            for(int i=0;i<4;i++)
                Box(V(right-.53f,2.93f,start+.46f+i*.34f),V(.85f,.12f,.27f),0x624634,0,i*4);
        }

        // Each strip has its own torn edge. Missing sections expose the actual interior.
        void Slope(float left,float right,float low,float high,float eave,float rise,int tex,int tint)
        {
            int repeats=Mathf.CeilToInt((right-left)/7);
            int n=repeats*Mathf.CeilToInt((right-left)/(.81f*repeats));
            float hole=variant==0?.27f:variant==1?.72f:.5f;
            Vector3 At(float u,float v)=>V(Mathf.Lerp(left,right,u),eave+rise*v,Mathf.LerpUnclamped(low,high,v));
            Beam(At(0,1),At(1,1),.16f,0x543F34);
            for(int j=0;j<2;j++)
            {
                Vector3 top=At(j,1);
                Vector3 foot=At(j,0);
                Panel(foot,top,V(top.x,eave,top.z),foot,Paint(0x685443),2);
                Beam(foot,top,.14f,0x513B2E);
            }
            if(rise>.5f)Beam(At(0,.67f)-Vector3.up*.28f,At(1,.67f)-Vector3.up*.28f,.15f,0x4F3528);
            for(int i=0;i<n;i++)
            {
                float u=(float)i/n,b=(i+1f)/n;
                float damage=1-Mathf.SmoothStep(0,1,Mathf.Abs((u+b)*.5f-hole)/.36f);
                float a=Mathf.Clamp(damage*Range(.52f,1.05f)+Range(-.12f,.06f),0,.91f);
                if(type==3)a=Mathf.Min(a,.52f);
                float f=Mathf.Clamp(a+Range(-.18f,.17f)*damage,0,type==3?.54f:.96f);
                var p=At(u,a);var q=At(b,f);
                var r=At(b,1);var s=At(u,1);
                if(i%2==0 || i==n-1)
                    Beam(At(u,1)-Vector3.up*.17f,At(u,damage*Range(.06f,.65f))-Vector3.up*.17f,.145f,0x533A2C);
                Color weather=Paint(tint);
                Panel(p,q,r,s,weather*Range(.82f,1.08f),tex);
                float U(float x)=>x*repeats;
                float offset=Mathf.Floor(U((u+b)*.5f));
                for(int k=0;k<4;k++)
                {
                    float t=k==0||k==3?u:b;
                    uv[uv.Count-4+k]=V(U(t)-offset,k==0?a:k==1?f:1,tex+10);
                }
                Beam(p-Vector3.up*.055f,q-Vector3.up*.055f,.115f,0x654533);
                if(a>.18f)
                {
                    float frac=Range(.13f,.74f);
                    var corner=Vector3.Lerp(p,q,frac);
                    var tip=corner+(p-s).normalized*Range(.13f,.45f)-Vector3.up*Range(.05f,.33f);
                    Panel(p,corner,tip,Vector3.Lerp(p,tip,.65f)-Vector3.up*.08f,Paint(0x76563F));
                }
                Beam(p-Vector3.up*.08f,s-Vector3.up*.08f,.085f,0x48372F);
            }
        }

        void Upper()
        {
            float w=half.x,d=half.y;
            switch(type)
            {
                case 0:
                    Slope(-w-.16f,w+.16f,-d-.18f,d+.14f,2.74f,.78f,3,accent);
                    Box(V(1.52f,2.14f,1.28f),V(.58f,3.96f,.55f),0xC27956,6);
                    Box(V(1.52f,4.11f,1.28f),V(.73f,.13f,.69f),0xA7755B);
                    Box(V(1.52f,4.19f,1.28f),V(.49f,.03f,.46f),0x33281F);break;
                case 1: case 4: case 7:
                    // No sheet roofing: workshop, looted shop and parcel depot.
                    int ribs=type==7?5:3;
                    for(int j=0;j<ribs;j++)
                    {
                        float x=Mathf.Lerp(-w+.21f,w-.21f,(float)j/(ribs-1));
                        if(j==1+variant%2)
                            Beam(V(x,2.74f,-d),V(x+.33f,2.12f,-d*.42f),.16f,0x5C4433);
                        else
                        {
                            var peak=V(x,type==4?3.04f:3.91f,0);
                            Beam(V(x,2.71f,-d),peak,.16f,0x5D4534);
                            Beam(peak,V(x,2.69f,d),.16f,0x624336);
                            Beam(V(x,2.69f,d),V(x,.23f,d),.19f,0x51382B);
                        }
                    }
                    if(type==7)Box(V(0,2.94f,-d),V(4.2f,.44f,.4f),0xC48241);
                    break;
                case 2:
                    Loft(-w+.14f,w-.14f,.74f);
                    Slope(-w-.15f,w+.15f,-d,.77f,2.71f,1.48f,4,accent);break;
                case 3:
                    Slope(-w,w,-d,d,2.74f,.06f,5,0xB7C4CF);
                    Box(V(-2.5f,2.93f,d-1.1f),V(1.82f,.48f,1.33f),0x697785,3);
                    Box(V(0,2.81f,d*.5f),V(2.5f,.06f,.75f),0xA9C5A8);
                    for(int s=-1;s<=1;s+=2)Box(V(s*.98f,2.82f,d*.5f),V(.55f,.06f,2.5f),0xA9C5A8);
                    for(int i=-1;i<=1;i+=2)Box(V(i*(w-.14f),2.94f,0),V(.28f,.46f,d*2),accent);
                    break;
                case 5:
                    for(int i=-1;i<=1;i+=2)
                    {
                        float x=i*(w+1.2f)*.5f;
                        Slope(x-1.99f,x+1.99f,-d,0,2.74f,1.07f,4,accent);
                        Slope(x-1.99f,x+1.99f,d,0,2.74f,1.07f,4,0x648EB9);
                    }
                    break;
                case 6:
                    Loft(-w+.2f,-1.52f,.06f);
                    Slope(1.45f,w,-d,d,2.73f,.09f,5,accent);
                    var basePoint=V(-w+1,2.91f,d-1);
                    Beam(basePoint,basePoint+V(.42f,3,0),.14f,0x443B35);
                    for(int j=0;j<3;j++)Beam(basePoint+V(-.48f,2+j*.4f,0),basePoint+V(1.14f,2+j*.4f,0),.09f,0x564C46);
                    break;
                case 8:
                    Loft(-3.32f,3.32f,2.19f);
                    for(int i=-1;i<=1;i+=2)
                    {
                        float x=i*(w+3.4f)*.5f;
                        Slope(x-1.81f,x+1.81f,-d,d,2.72f,.42f,3,accent);
                    }
                    for(int j=0;j<3;j++)Beam(V(-3.4f,2.68f,-2+j*1.9f),V(3.4f,2.68f,-2+j*1.9f),.17f,0x514133);
                    break;
            }
        }
    }
}



