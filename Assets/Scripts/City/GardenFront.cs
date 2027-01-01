using UnityEngine;

namespace Sanctuary.City
{
    sealed partial class BuildingModel
    {
        void GardenFront()
        {
            overhead=true;
            var m=new GardenShapes(Panel);
            float w=half.x,d=half.y,x=CityPlan.Entry(type);
            bool clinic=type==3 || type==26 || (Tier>=3 && Style==2);
            int trim=clinic?0x58A9A1:Style%3==0?0xE8A438:Style%3==1?0xDF7146:0x679E92;
            // Follow the original roof strips, including their missing sections.
            int roofEnd=points.Count;
            for(int i=0;i<roofEnd;i+=4)
            {
                float t=uv[i].z;
                if(t==0 && i>=4 && (uv[i-4].z==2 || uv[i-4].z==6) && points[i].y>2.65f)
                {
                    var spanTop=points[i+2]-points[i];
                    if(Mathf.Min(spanTop.x,spanTop.z)>.23f && Mathf.Min(spanTop.x,spanTop.z)<.25f)
                    {
                        var top=(points[i]+points[i+2])*.5f+Vector3.up*.035f;
                        m.Rounded(top,spanTop+V(.16f,.2f,.16f),0xEFD6AD,.16f,.07f);
                        var axis=spanTop.x>spanTop.z?Vector3.right:Vector3.forward;
                        int stones=Mathf.CeilToInt(Vector3.Dot(spanTop,axis)/1.05f);
                        var step=Vector3.Scale(axis,spanTop)/stones;
                        for(int k=0;k<stones;k++)
                            m.Block(top+step*(k-(stones-1)*.5f)+Vector3.up*.078f,
                                spanTop-step*(stones-1)+V(.143f,.082f,.143f)-axis*.164f,
                                k%3==1?0xEAC59D:0xF5DAB3,.062f);
                    }
                }
                if(t<13 || t>15 || points[i].y<2.6f)continue;
                var a=points[i];var b=points[i+1];var c=points[i+2];var e=points[i+3];
                if(Mathf.Abs(e.z-a.z)<.68f || Mathf.Abs(a.x-b.x)<.3f)continue;
                Beam(a,b,.11f,0x8F5136);
                if(t<15 && Tier<=2)
                {
                    // Roll each pair of pantiles over the existing broken roof edge.
                    for(int j=0;j<2;j++)
                    {
                        float overhang=Range(.055f,.19f);
                        Vector3 Tile(float k,bool top)
                        {
                            float u=(k+j)*.5f;
                            var foot=Vector3.Lerp(a,b,u);
                            var peak=Vector3.Lerp(e,c,u);
                            return (top?peak:foot+(foot-peak).normalized*overhang)
                                +Vector3.up*(.023f+.094f*Mathf.Sin(k*Mathf.PI));
                        }
                        for(int l=0;l<5;l++)
                        {
                            float f=l*.2f,g=f+.2f;
                            Panel(Tile(f,false),Tile(g,false),Tile(g,true),Tile(f,true),Paint(0xFFFFFF),9);
                        }
                    }
                }
                if(Range(0,1)>.53f)continue;
                var p=Vector3.Lerp(a,b,.47f);
                var dir=(Vector3.Lerp(c,e,.47f)-p).normalized;
                Vine(p+Vector3.up*.17f,dir,Vector3.right,random.Next(4,9));
                Vine(p+Vector3.up*.18f+Vector3.right*.28f,dir,Vector3.right,random.Next(2,6));
            }
            // Cap the walls and grow vines down all four elevations.
            for(int side=0;side<4;side++)
            {
                var outDir=side==0?Vector3.back:side==1?Vector3.right:side==2?Vector3.forward:Vector3.left;
                var across=Vector3.Cross(outDir,Vector3.up);
                float span=side%2==0?w:d;
                var edge=outDir*(side%2==0?d:w);
                int groups=Mathf.CeilToInt(span*.65f);
                for(int j=0;j<groups;j++)
                {
                    float pos=Mathf.Lerp(-span+.38f,span-.38f,(j+Range(.15f,.86f))/groups);
                    if((side==0 || side==2) && Mathf.Abs(pos-x)<1.14f)continue;
                    var p=edge+outDir*.18f+across*pos+Vector3.up*2.83f;
                    Vine(p,Vector3.down,across,random.Next(4,10));
                    Vine(p+across*.24f,Vector3.down,across,random.Next(3,6));
                    Vine(p,-outDir,across,4);
                }
            }
            // Slatted canvas canopy, with a rolled hem and alternating fabric panels.
            for(int j=-4;j<=4;j++)
            {
                float u=x+j*.293f;
                int stripe=(j&1)==0?trim:0xFFE1A1;
                Vector3 Cloth(float s,float v)=>V(u+(s-.5f)*.293f,
                    2.72f-.49f*v*v-.04f*Mathf.Sin(s*Mathf.PI),-d-.06f-1.1f*v);
                Vector3 Hem(float s)=>Cloth(s,1)+V(0,-.1f-.12f*Mathf.Sin(s*Mathf.PI),-.04f);
                for(int k=0;k<5;k++)
                {
                    float f=k*.2f,g=f+.2f;
                    for(int l=0;l<3;l++)
                    {
                        float s=l/3f,h=(l+1)/3f;
                        m.Face(Cloth(s,f),Cloth(h,f),Cloth(h,g),Cloth(s,g),stripe);
                    }
                    m.Face(Cloth(f,1),Cloth(g,1),Hem(g),Hem(f),stripe);
                }
            }
            if(clinic || type==0 || type==4 || type==11)
            {
                m.origin=V(x+1.93f,2.68f,-d-.72f);
                var sign=Vector3.zero;
                m.rotation=Quaternion.Euler(-66,0,0);
                m.Rounded(sign,V(1.17f,.29f,1.17f),0xFFDA99,.23f,.08f);
                m.Rounded(V(0,.14f,.02f),V(1.05f,.12f,1.06f),clinic?0x30776E:0x763F2E,.18f,.04f);
                m.rotation=Quaternion.Euler(24,0,0);
                m.Rod(V(0,0,.06f),V(0,.34f,.85f),.08f,.08f,0x684432);
                if(clinic)
                {
                    m.Block(sign+V(0,0,-.22f),V(.28f,.81f,.09f),0xFFF7B4);
                    m.Block(sign+V(0,0,-.22f),V(.81f,.28f,.09f),0xFFF7B4);
                }
                else
                {
                    m.Block(sign+V(-.06f,0,-.22f),V(.55f,.37f,.08f),0xFFE1AD);
                    m.Block(sign+V(.26f,.03f,-.22f),V(.18f,.19f,.05f),0xFFE1AD);
                    m.Block(sign+V(0,-.25f,-.22f),V(.78f,.054f,.09f),0xFFE1AD);
                }
                m.origin=Vector3.zero;
                m.rotation=Quaternion.identity;
            }
            if(type==3)
            {
                var emblem=V(0,2.9f,d*.5f);
                m.Rounded(emblem,V(3.05f,.18f,2.96f),0x409785,.51f,.08f);
                m.Block(emblem+Vector3.up*.085f,V(2.24f,.09f,.71f),0xFFF4C6);
                m.Block(emblem+Vector3.up*.085f,V(.71f,.09f,2.24f),0xFFF4C6);
                var tank=V(w-1.35f,2.84f,d-1.25f);
                for(int s=-1;s<=1;s+=2)for(int j=-1;j<=1;j+=2)
                {
                    m.Block(tank+V(s*.48f,.45f,j*.48f),V(.13f,.94f,.13f),0x804933);
                    m.Rod(tank+V(s*.48f,.07f,j*.48f),tank+V(-s*.48f,.76f,j*.48f),.056f,.056f,0x975932,5);
                }
                m.Rod(tank+Vector3.up*.8f,tank+Vector3.up*2.04f,.8f,.8f,0x67A9A0,14);
                m.Rod(tank+Vector3.up*2.04f,tank+Vector3.up*2.34f,.87f,.15f,0xCE7D49,14);
                foreach(float h in new[]{.81f,1.83f})m.Rod(tank+Vector3.up*h,tank+Vector3.up*(h+.09f),.82f,.82f,0x754737,14);
            }
        }
        void Vine(Vector3 p,Vector3 dir,Vector3 across,int length)
        {
            Vector3 lift=dir==Vector3.down?Vector3.Cross(Vector3.up,across):Vector3.up;
            var middle=p;
            for(int i=0;i<length;i++)
            {
                float size=Range(.21f,.36f)*(1-.38f*i/length);
                var next=middle+dir*size+across*Range(-.085f,.085f);
                Panel(middle-across*.022f,middle+across*.022f,next+across*.022f,next-across*.022f,Paint(0x64752B),8);
                for(int j=-1;j<=1;j+=2)
                {
                    var tip=middle+(dir*Range(.72f,1.43f)+across*j*Range(.69f,1.45f))*size;
                    var spine=Vector3.Lerp(middle,tip,.5f)+lift*size*.31f;
                    var edge=(across*j-dir)*size*.42f;
                    var c=Paint(i==0?0xBCD643:random.Next(3)==0?0x438238:0x85B633);
                    var baseLeaf=Vector3.Lerp(middle,tip,.24f)+lift*.054f;
                    Panel(middle,baseLeaf+edge,spine+edge,spine,c,8);
                    Panel(middle,spine,spine-edge,baseLeaf-edge,(Color)c*.83f,8);
                    Panel(spine+edge,tip,tip,spine,c,8);
                    Panel(spine,tip,tip,spine-edge,(Color)c*.83f,8);
                }
                middle=next;
            }
        }
    }
}
