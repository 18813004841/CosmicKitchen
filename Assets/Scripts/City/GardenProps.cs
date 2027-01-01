using UnityEngine;
using static UnityEngine.Mathf;

namespace Sanctuary.City
{
    sealed partial class CityMesh
    {
        System.Random gardenRandom;
        int gardenShadow;
        GardenShapes gardenShapes;
        Vector3 leafCenter;
        float Pick(float a,float b)=>Lerp(a,b,(float)gardenRandom.NextDouble());
        static Vector3 Pt(float x,float y,float z)=>new Vector3(x,y,z);
        void GardenCurb(CityPlan.Road road)
        {
            var path=road.points;
            Vector2 Outer(int i)
            {
                var a=(path[i]-path[Max(0,i-1)]).normalized;
                var b=(path[Min(path.Count-1,i+1)]-path[i]).normalized;
                var normal=CityPlan.Left((a+b).normalized);
                return normal/Max(.82f,Vector2.Dot(normal,CityPlan.Left(i==0?b:a)));
            }
            float distance=0,r=road.width*.5f;
            float h=.023f+.0015f*(streets.IndexOf(road)%9);
            for(int i=1;i<path.Count;i++)
            {
                var a=path[i-1];var b=path[i];
                float next=distance+Vector2.Distance(a,b);
                for(int s=-1;s<=1;s+=2)
                {
                    var u=Outer(i-1)*s;var v=Outer(i)*s;
                    // Windblown leaves collect against the gutter in loose drifts.
                    if(Pick(0,1)<.51f)
                    {
                        float t=Pick(.12f,.88f);
                        var cluster=Vector2.Lerp(a,b,t)+Vector2.Lerp(u,v,t)*(r-.43f);
                        var m=Shapes(cluster);
                        for(int j=0;j<13;j++)
                        {
                            var center=Pt(Pick(-.74f,.74f),.121f+.001f*j,Pick(-.61f,.61f));
                            float angle=Pick(0,6.28f);
                            var dir=Pt(Cos(angle),0,Sin(angle))*Pick(.053f,.144f);
                            var cross=Pt(-dir.z,.022f,dir.x)*.64f;
                            m.Face(center-dir,center+cross,center+dir,center-cross,j%3==0?0xD39332:0xFFCC39);
                        }
                        GardenPlant(cluster+Vector2.Lerp(u,v,t)*.38f,6,.58f);
                    }
                    int k=vertices.Count;
                    Quad(V(a+u*(r-.19f),h),V(b+v*(r-.19f),h),
                        V(b+v*(r+1),h),V(a+u*(r+1),h),C(0xFFFFFF));
                    uv[k]=new Vector3(distance,-.19f);
                    uv[k+1]=new Vector3(next,-.19f);
                    uv[k+2]=new Vector3(next,1);
                    uv[k+3]=new Vector3(distance,1);
                }
                distance=next;
            }
        }
        void GardenBorder(CityPlan.Lot lot)
        {
            // A worn landing between the step and the road, with the curb's paving material.
            float entry=CityPlan.Entry(lot.type);
            for(int j=-2;j<=2;j++)
            for(int row=0;row<2;row++)
            {
                if(row==1 && Abs(j)==2 && Pick(0,1)<.54f)continue;
                int k=vertices.Count;
                Box(lot.At(entry+j*.83f,-lot.half.y-.49f-row*.84f),lot.right,.83f,.84f,.037f,0,C(0xFFFFFF));
                uv[k]=Vector3.zero;uv[k+1]=Pt(1.23456f,0,0);
                uv[k+2]=Pt(1.23456f,1,0);uv[k+3]=Pt(0,1,0);
            }
            for(int s=-1;s<=1;s+=2)
            {
                var corner=lot.At(s*(lot.half.x-.32f),-lot.half.y-.47f);
                for(int j=0;j<8;j++)
                    GardenPlant(corner+lot.right*Pick(-.74f,.74f)+lot.Back*Pick(-.25f,.27f),6,Pick(.49f,1.06f));
                if(Pick(0,1)<.61f)
                {
                    var m=Shapes(corner);
                    for(int j=-1;j<=1;j++)
                    {
                        var bush=V(lot.right*(j*.36f),j==0?.45f:.26f);
                        leafCenter=m.origin+bush;
                        m.Crown(bush,Pt(.46f,.47f,.4f),j==0?0xABB633:0x789631,j,true);
                    }
                }
            }
        }
        GardenShapes Shapes(Vector2 point)
        {
            if(gardenShapes==null)gardenShapes=new GardenShapes((a,b,c,d,color,tag)=>{
                int k=vertices.Count;
                Quad(a,b,c,d,color);
                for(int i=k;i<k+4;i++)
                {
                    var n=tag==7?(vertices[i]-leafCenter).normalized:Vector3.zero;
                    uv[i]=new Vector3(n.x,n.z,tag);
                    if(tag==7)offset[i]=new Vector2(n.y,0);
                }
            });
            gardenShapes.origin=V(point,0);
            gardenShapes.rotation=Quaternion.identity;
            return gardenShapes;
        }
        void GardenPlant(Vector2 p,int id,float size)
        {
            var m=Shapes(p);
            float r=size*.5f;
            if(id>=6 && id!=8)
            {
                // Little clumps of grass, daisies and sunlit blades at the curb.
                int leaves=gardenRandom.Next(5,9);
                for(int j=0;j<leaves;j++)
                {
                    float a=Pick(0,6.28f);
                    var dir=Pt(Cos(a),0,Sin(a));
                    var side=Pt(-dir.z,0,dir.x)*r*.25f;
                    var basePos=dir*.18f*r+Vector3.up*.105f;
                    var tip=basePos+(dir*Pick(.25f,.7f)+Vector3.up*Pick(.44f,1.24f))*r;
                    var knee=Vector3.Lerp(basePos,tip,.43f)+Vector3.up*r*.15f;
                    var fold=knee+Vector3.up*r*.112f;
                    m.Face(basePos,knee-side,tip,fold,j%2==0?0x8FAE32:0xCFD446);
                    m.Face(basePos,fold,tip,knee+side,j%2==0?0x678427:0xB0B532);
                }
                if(gardenRandom.Next(4)==0)
                {
                    for(int flower=0;flower<3;flower++)
                    {
                        var center=Pt((flower-1)*.63f*r,.14f+r*(1-.13f*flower),flower==1?.36f*r:-.18f*r);
                        for(int k=0;k<5;k++)
                        {
                            var a=k*1.2566f;
                            var d=Pt(Cos(a),0,Sin(a))*r*.39f;
                            var n=Pt(-d.z,.03f,d.x)*.42f;
                            m.Face(center,center+d*.6f+n,center+d,center+d*.6f-n,0xFFF5CE);
                        }
                        m.Face(center+Pt(-.052f,.02f,0),center+Pt(0,.02f,.052f),center+Pt(.052f,.02f,0),center+Pt(0,.02f,-.052f),0xFFAB1A);
                    }
                }
                return;
            }
            Shadow(p,Vector2.right,r*1.35f,r*1.13f);
            if(id>=3 && id!=8)
            {
                m.Crown(Pt(.05f,.23f*r,0),Pt(.89f,.68f,.73f)*r,id==4?0x9D8272:0x8B8585,Pick(0,4));
                m.Crown(Pt(-.57f,.13f,-.44f)*r,Pt(.38f,.45f,.34f)*r,0xB3A490,Pick(0,4));
                return;
            }
            m.Rod(Pt(0,0,0),Pt(.04f,r*.91f,0),r*.24f,r*.106f,0x895539);
            if(id==8)return;
            for(int k=0;k<4;k++)
                m.Rod(Vector3.up*r*.39f,Pt(Cos(k*1.57f)*.41f,.02f,Sin(k*1.57f)*.41f)*r,r*.16f,r*.054f,0x784831,5);
            float twist=Pick(0,6.28f);
            for(int j=0;j<6;j++)
            {
                float a=j*1.2566f+twist+Pick(-.18f,.18f);
                var d=Pt(Cos(a),0,Sin(a));
                var pos=(d*(j==5?.13f:Pick(.42f,.68f))+Vector3.up*(j==5?1.85f:Pick(1.15f,1.53f)))*r;
                if(j<5)m.Rod(Vector3.up*.52f*r,pos,r*.107f,r*.06f,0x724334,4);
                int tint=id==1?(j==5?0xC7CB42:0x91AA34):id==0?(j==5?0x9EB941:0x58803B):(j==5?0xADC95C:0x729643);
                leafCenter=m.origin+pos;
                float radius=r*Pick(.82f,1.14f);
                m.Crown(pos,Pt(.58f,.56f,.54f)*radius,tint,a,true);
                for(int k=0;k<5;k++)
                {
                    float az=a+k*1.257f;
                    var spray=pos+Pt(Cos(az)*.39f,Pick(.24f,.44f),Sin(az)*.39f)*radius;
                    for(int l=-1;l<=1;l++)
                    {
                        float turn=az+l*.86f;
                        var reach=Pt(Cos(turn),Pick(.06f,.76f),Sin(turn))*radius*Pick(.15f,.26f);
                        var mid=spray+reach*.52f+Vector3.up*radius*.069f;
                        var side=Pt(-reach.z,0,reach.x)*.44f;
                        m.Face(spray,mid-side,spray+reach,mid+side,k%2==0?tint:j==5?0xC8CD4B:0x8DA736);
                    }
                }
                if(j<5)
                {
                    var tuft=pos+(d*.31f+Vector3.up*Pick(.16f,.51f))*r;
                    leafCenter=m.origin+tuft;
                    m.Crown(tuft,Pt(.38f,.34f,.35f)*r*Pick(.71f,1.25f),tint,a+.53f,true);
                }
            }
        }
        void GardenLamp(Vector2 p,Vector2 outward)
        {
            var m=Shapes(p);
            Shadow(p,Vector2.right,.94f,.78f);
            var end=V(-outward*.67f,2.95f);
            m.Rod(Vector3.zero,Pt(0,.49f,0),.23f,.16f,0x62433A);
            m.Rod(Pt(0,.45f,0),Pt(0,2.98f,0),.095f,.074f,0x654338);
            m.Rod(Pt(0,2.95f,0),end,.075f,.07f,0x573A36);
            m.Rod(end-Vector3.up*.32f,end,.19f,.24f,0xFFE282,8,9);
            m.Rod(end,end+Vector3.up*.12f,.31f,.12f,0xAA6941);
        }
        static readonly int[] Paints={0xBD5342,0x57A79D,0xDA943C,0x7B99A7,0xDDBE8F};
        void GardenCar(CityPlan.Lot lot,int style)
        {
            var m=Shapes(lot.center);
            m.rotation=Quaternion.LookRotation(V(lot.Back,0));
            var body=Paints[gardenRandom.Next(Paints.Length)];
            Shadow(lot.center,lot.right,4.96f,2.66f);
            m.Block(Pt(0,.47f,0),Pt(3.94f,.43f,1.8f),0x4F3935,.21f);
            m.Rounded(Pt(0,.77f,0),Pt(4.08f,.72f,1.93f),body,.48f,.23f,.975f,10);
            float cabin=style==0?-.18f:style==1?0:-.51f;
            float length=style==1?1.75f:style==0?2.42f:2.91f;
            float height=style==2?.91f:.67f;
            m.Rounded(Pt(cabin,1.10f+height/2,0),Pt(length,height,1.72f),0x385161,.27f,.035f,.77f);
            m.Rounded(Pt(cabin,1.117f+height,0),Pt(length*.79f,.19f,1.42f),body,.39f,.085f,.94f,10);
            float nose=cabin+length*.5f;
            bool stripped=Pick(0,1)<.37f;
            if(stripped)
            {
                float motor=(nose+1.84f)*.5f;
                m.Block(Pt(motor,1.13f,0),Pt(1.86f-nose,.045f,1.31f),0x322D2E);
                for(int j=-2;j<=2;j++)
                    m.Block(Pt(motor,1.19f,j*.19f),Pt(.41f,.08f,.132f),j==2?0x92432B:0x77685B);
                m.Rod(Pt(motor-.22f,1.23f,-.49f),Pt(motor-.22f,1.27f,.5f),.071f,.06f,0x443B36);
            }
            else m.Rounded(Pt((nose+1.84f)*.5f,1.118f,0),Pt(1.86f-nose,.116f,1.38f),body,.26f,.05f,.93f,10);
            for(int s=-1;s<=1;s+=2)
            {
                m.Rounded(Pt(1.96f*s,.44f,0),Pt(.31f,.19f,1.7f),0xA69A83,.15f,.058f);
                m.Rod(Pt(nose-.17f,1.12f,.827f*s),Pt(cabin+length*.37f-.08f,1.11f+height,.62f*s),.061f,.051f,body);
                m.Rod(Pt(nose+.08f,1.176f,.54f*s),Pt(1.68f,1.176f,.5f*s),.018f,.009f,0xEAC295,4);
                m.Rod(Pt(cabin,1.11f,.86f*s),Pt(cabin,1.11f+height,.665f*s),.075f,.06f,body);
                m.Block(Pt(cabin+.38f*length,1.19f,1.01f*s),Pt(.21f,.135f,.24f),body);
                m.Block(Pt(cabin-.18f,.87f,.96f*s),Pt(.26f,.05f,.04f),0xE3BE89);
                for(int j=-1;j<=1;j+=2)
                {
                    float x=1.27f*j;
                    m.Rod(Pt(x,.43f,s*.69f),Pt(x,.43f,s*1.01f),.39f,.39f,0x403637,10);
                    m.Rod(Pt(x,.43f,s*1.02f),Pt(x,.43f,s*1.05f),.216f,.216f,0xA08B78,8);
                    m.Rod(Pt(j*1.89f,.81f,s*.55f),Pt(j*2.025f,.81f,s*.55f),.176f,.142f,0x735140,9);
                    m.Rod(Pt(j*2.025f,.81f,s*.55f),Pt(j*2.052f,.81f,s*.55f),.129f,.122f,j==1?0xFFE2A1:0x9D3836,9);
                }
            }
            if(style==1)
            {
                m.Block(Pt(-1.4f,1.127f,0),Pt(.98f,.051f,1.55f),0x6E4940);
                for(int j=-2;j<=2;j++)m.Block(Pt(-1.4f,1.16f,j*.29f),Pt(.94f,.03f,.21f),0x9B7057);
                for(int s=-1;s<=1;s+=2)
                    m.Block(Pt(-1.39f,1.198f,s*.749f),Pt(1.051f,.21f,.11f),body);
                m.Block(Pt(-1.869f,1.198f,0),Pt(.105f,.21f,1.46f),body);
            }
            if(style==2)m.Block(Pt(-1.35f,1.46f,0),Pt(1.12f,.85f,1.69f),body);
            m.Block(Pt(2.028f,.72f,0),Pt(.06f,.26f,.7f),0x413B39);
            // Painted reflections and broken shards on the angled windshield.
            Vector3 Screen(float u,float v)=>Pt(cabin+length*(.5f-.12f*v)+.013f,1.10f+height*v,u);
            m.Face(Screen(-.57f,.1f),Screen(-.36f,.1f),Screen(-.08f,.93f),Screen(-.34f,.93f),0x81A1A2);
            m.Face(Screen(.07f,.91f),Screen(.16f,.51f),Screen(.36f,.31f),Screen(.57f,.91f),0x262D3A);
            m.Face(Screen(.17f,.52f),Screen(.04f,.22f),Screen(-.18f,.08f),Screen(.07f,.19f),0xC4CDC1);
            if(style!=2)
            {
                Vector3 Rear(float u,float v)=>Pt(cabin-length*(.5f-.12f*v)-.018f,1.10f+height*v,u);
                var hit=Rear(-.11f,.52f);
                for(int k=0;k<9;k++)
                {
                    Vector3 Crack(int i,float size)
                    {
                        float az=i*2*PI/9;
                        return Rear(-.11f+size*.39f*Cos(az),.52f+size*.449f*Sin(az));
                    }
                    var a=Crack(k,k%2==0?.89f:.43f);
                    var b=Crack((k+1)%9,((k+1)%9)%2==0?.89f:.43f);
                    m.Face(hit,a,b,b,0x191D25);
                    m.Face(a,b,b+(b-hit)*.084f,a+(a-hit)*.084f,0xACC2BF);
                    if(k%2==1)m.Face(a,Crack(k,1.13f),a+Pt(0,.026f,0),a,0xCAD9C9);
                }
            }
            float roof=1.219f+height;
            if(style==0)
            {
                m.Block(Pt(cabin,roof,0),Pt(1.04f,.033f,.87f),0x4F3934);
                m.Block(Pt(cabin,roof+.02f,0),Pt(.93f,.028f,.78f),0x435B63);
                var hole=Pt(cabin-.064f,roof+.04f,.05f);
                Vector3 Shard(int i)=>hole+Pt(Cos(i*.523599f),0,Sin(i*.523599f))*(i%2==0?.359f:.176f);
                for(int k=0;k<12;k++)
                {
                    var a=Shard(k);var b=Shard(k+1);
                    m.Face(hole,a,b,b,0x26222A);
                    m.Face(a,b,b+(b-hole)*.098f,a+(a-hole)*.098f,0xB2CDD1);
                }
            }
            if(style==2 || Pick(0,1)<.41f)
            {
                for(int k=0;k<11;k++)
                {
                    var stem=Pt(cabin-length*.32f+k*.094f,roof+.029f+.026f*Sin(k),.38f+.087f*Cos(k));
                    for(int j=-1;j<=1;j+=2)
                    {
                        var tip=stem+Pt(Pick(-.21f,.1f),.045f,j*Pick(.17f,.34f));
                        var mid=(stem+tip)*.5f+Vector3.up*.09f;
                        m.Face(stem,mid-Vector3.right*.104f,tip,mid+Vector3.right*.104f,k%3==0?0xC7C837:0x81992B);
                    }
                }
            }
        }
    }
}
