using UnityEngine;
using static UnityEngine.Mathf;

namespace Sanctuary.City
{
    // Emit into the existing city/house mesh; details never spawn colliders or GameObjects.
    sealed class GardenShapes
    {
        public delegate void Emit(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color32 color,int tag);
        readonly Emit emit;
        public Vector3 origin;
        public Quaternion rotation=Quaternion.identity;
        public GardenShapes(Emit target){emit=target;}
        Vector3 At(Vector3 v)=>origin+rotation*v;
        static Color32 Paint(int c)=>new Color32((byte)(c>>16),(byte)(c>>8),(byte)c,255);
        public void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int tint,int tag=8)=>
            emit(At(a),At(b),At(c),At(d),Paint(tint),tag);

        // Chamfered perimeter with optional narrower top, for vehicles and shop trim.
        public void Block(Vector3 p,Vector3 size,int color,float cut=.06f,float taper=1)
        {
            float x=size.x*.5f,z=size.z*.5f;
            cut=Min(cut,Min(x,z)*.8f);
            Vector3 Corner(int i,float k,float y)
            {
                int n=i%8;
                bool bevel=n==0||n==3||n==4||n==7;
                return p+new Vector3((n<2||n>5?-1:1)*(bevel?x:x-cut)*k,y,
                    (n<4?-1:1)*(bevel?z-cut:z)*k);
            }
            float h=size.y*.5f;
            for(int i=0;i<8;i++)
            {
                var a=Corner(i,taper,h);
                var b=Corner(i+1,taper,h);
                Face(Corner(i,1,-h),Corner(i+1,1,-h),b,a,color);
            }
            Vector3 T(int n)=>Corner(n,taper,h);
            Face(T(0),T(1),T(2),T(3),color);
            Face(T(0),T(3),T(4),T(7),color);
            Face(T(7),T(4),T(5),T(6),color);
        }
        public void Rod(Vector3 a,Vector3 b,float bottom,float top,int color,int sides=7,int tag=8)
        {
            var axis=(b-a).normalized;
            var u=Vector3.Cross(axis,Abs(axis.y)>.85f?Vector3.right:Vector3.up).normalized;
            var v=Vector3.Cross(axis,u);
            Vector3 prev=u;
            for(int j=1;j<=sides;j++)
            {
                float angle=j*(2*PI/sides);
                var next=Cos(angle)*u+Sin(angle)*v;
                Face(a+prev*bottom,a+next*bottom,b+next*top,b+prev*top,color,tag);
                if(top>0)Face(b+prev*top,b+next*top,b,b,color,tag);
                prev=next;
            }
        }
        // Rounded shoulder and a rolled lip. Used on painted bodywork and canvas signs.
        public void Rounded(Vector3 p,Vector3 size,int tint,float radius,float roll,float taper=1,int tag=8)
        {
            float x=size.x*.5f,z=size.z*.5f,h=size.y*.5f;
            radius=Min(radius,Min(x,z)*.96f);
            roll=Min(roll,Min(h*.9f,radius*.93f));
            Vector3 AtRing(int j,float inset,float y,float scale)
            {
                int quarter=(j%16)/4;
                float a=(quarter+j%4/3f)*PI*.5f;
                float cx=(quarter==0||quarter==3?1:-1)*(x-radius);
                float cz=(quarter<2?1:-1)*(z-radius);
                return p+new Vector3((cx+(radius-inset)*Cos(a))*scale,y,(cz+(radius-inset)*Sin(a))*scale);
            }
            Vector3 Lo(int j)=>AtRing(j,0,-h,1);
            Vector3 Mid(int j)=>AtRing(j,0,h-roll,taper);
            Vector3 Rim(int j)=>AtRing(j,roll*.32f,h-roll*.27f,taper);
            Vector3 Top(int j)=>AtRing(j,roll,h,taper);
            for(int j=0;j<16;j++)
            {
                int k=j+1;
                Face(Lo(j),Lo(k),Mid(k),Mid(j),tint,tag);
                Face(Mid(j),Mid(k),Rim(k),Rim(j),tint,tag);
                Face(Rim(j),Rim(k),Top(k),Top(j),tint,tag);
                Face(Top(j),Top(k),p+Vector3.up*h,p+Vector3.up*h,tint,tag);
            }
        }

        public void Crown(Vector3 p,Vector3 r,int color,float twist,bool foliage=false)
        {
            int sides=foliage?9:6;
            int tag=foliage?7:8;
            Vector3 Ring(int i,float scale,float y,float phase)
            {
                float angle=i*2*PI/sides+twist+phase;
                if(foliage)scale*=1+.085f*Sin(4*angle+twist);
                return p+Vector3.Scale(r,new Vector3(Cos(angle)*scale,y,Sin(angle)*scale));
            }
            for(int j=0;j<sides;j++)
            {
                var a=Ring(j,1,.02f,0);var b=Ring(j+1,1,.02f,0);
                var c=Ring(j,.73f,.68f,.28f);var d=Ring(j+1,.73f,.68f,.28f);
                Face(a,b,p-Vector3.up*r.y*.94f,p-Vector3.up*r.y*.94f,color,tag);
                Face(a,b,c,c,color,tag);
                Face(c,b,d,d,color,tag);
                Face(c,d,p+Vector3.up*r.y*.97f,p+Vector3.up*r.y*.97f,color,tag);
            }
        }
    }
}
