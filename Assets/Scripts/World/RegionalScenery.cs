using UnityEngine;

namespace Sanctuary.World
{
    public sealed partial class MeadowScenery
    {
        sealed partial class Builder
        {
            Vector3 RegionalCluster(Vector3 p,float type)
            {
                float s=Range(.78f,1.1f);
                float radius=.7f;
                if(level==2 && type<.55f)
                {
                    Shadow(p,s);
                    if(type<.37f)
                    {
                        var crown=Tint(rng.Next(2)==0 ? 0xD86123 : 0xE59D2C);
                        Beam(p,p+Vector3.up*1.94f*s,.2f*s,.115f*s,Tint(0x805036));
                        Facet(p+Vector3.up*1.48f*s,1.09f*s,1.9f*s,crown,.87f);
                        Facet(p+new Vector3(-.53f,1.3f,-.38f)*s,.64f*s,1.26f*s,crown*.88f,.9f);
                        Facet(p+new Vector3(.46f,1.67f,-.36f)*s,.64f*s,1.32f*s,crown*1.12f,.95f);
                        radius=.4f;
                    }
                    else
                    {
                        Beam(p,p+Vector3.up*.69f*s,.53f*s,.4f*s,Tint(0x824523));
                        Beam(p+Vector3.up*.68f*s,p+Vector3.up*.71f*s,.34f*s,.34f*s,Tint(0xE2AD6E));
                        for(int i=0;i<2;i++)
                        {
                            var a=p+new Vector3(-.49f,.17f,-.66f-i*.33f)*s;
                            Beam(a,a+new Vector3(1.22f,0,.26f)*s,.17f*s,.17f*s,Tint(0xAB6537));
                        }
                        p.z-=.36f*s;
                        radius=.97f;
                    }
                }
                else if(level==3 && type<.65f)
                {
                    if(type<.17f)
                    {
                        Car(p,s);
                        radius=1.62f;
                    }
                    else if(type<.48f)
                    {
                        Shadow(p,.58f*s);
                        Box(p,new Vector3(.77f,.1f,.77f)*s,Tint(0x393B42));
                        var orange=Tint(0xED672D);
                        Beam(p,p+Vector3.up*1.06f*s,.35f*s,.06f*s,orange);
                        Beam(p+Vector3.up*.48f*s,p+Vector3.up*.68f*s,.23f*s,.17f*s,Tint(0xFFF2D5));
                        radius=.47f;
                    }
                    else
                    {
                        Shadow(p,.98f*s);
                        Box(p,new Vector3(2.15f,.66f,.64f)*s,Tint(0xA29D91));
                        for(int i=-1;i<=1;i++)
                            Box(p+new Vector3(.62f*i,.18f,-.325f)*s,new Vector3(.3f,.34f,.024f)*s,Tint(0xE3AD46));
                        radius=1.12f;
                    }
                }
                else if(level==4 && type<.55f)
                {
                    Shadow(p,.96f*s);
                    if(type<.38f)
                    {
                        Beam(p,p+Vector3.up*1.52f*s,.19f*s,.13f*s,Tint(0x67483D));
                        for(int i=0;i<3;i++)
                        {
                            var basePoint=p+Vector3.up*(1.31f+i*.76f)*s;
                            float r=(.98f-.19f*i)*s;
                            Beam(basePoint,basePoint+Vector3.up*1.55f*s,r,.025f*s,Tint(0x396864));
                            Beam(basePoint+Vector3.up*.36f*s,basePoint+Vector3.up*1.61f*s,
                                r*.85f,.016f*s,Tint(0xE5F2FF));
                        }
                        radius=.44f;
                    }
                    else
                    {
                        Box(p,new Vector3(1.51f,.88f,1.16f)*s,Tint(0xB04D46));
                        Box(p+Vector3.up*.88f*s,new Vector3(1.56f,.1f,1.22f)*s,Tint(0xD06C57));
                        Box(p,new Vector3(.29f,1,1.25f)*s,Tint(0xE4EDFA));
                        radius=.99f;
                    }
                }
                else if(level==5 && type<.56f)
                {
                    Shadow(p,s);
                    if(type<.31f)
                    {
                        Facet(p,.85f*s,.84f*s,Tint(0x554858),.77f);
                        for(int i=-1;i<=1;i++)
                        {
                            var a=p+new Vector3(i*.32f,.35f,-.13f)*s;
                            var b=a+new Vector3(i*.26f,i==0?1.42f:.86f,0)*s;
                            Beam(a,b,.2f*s,.23f*s,Tint(0xFF572B));
                            Beam(b,b+new Vector3(i*.1f,.39f,0)*s,.23f*s,.008f*s,Tint(0xFFB253));
                        }
                        radius=.88f;
                    }
                    else
                    {
                        var bark=Tint(0x392F3B);
                        var fork=p+new Vector3(.12f,1.49f,0)*s;
                        Beam(p,fork,.35f*s,.16f*s,bark);
                        Beam(fork,fork+new Vector3(-.23f,1.49f,0)*s,.17f*s,.026f*s,bark);
                        for(int i=-1;i<=1;i+=2)
                        {
                            var tip=fork+new Vector3(.7f*i,Range(.48f,.88f),-.11f)*s;
                            Beam(fork,tip,.14f*s,.073f*s,bark);
                            Beam(tip,tip+new Vector3(.12f*i,.58f,0)*s,.077f*s,.012f*s,bark);
                        }
                        radius=.4f;
                    }
                }
                else
                {
                    var stone=Tint(level==5 ? 0x574E60 : level==4 ? 0x8194AF : level==2 ? 0x98826B : 0x727C85);
                    s*=Range(.58f,1.27f);
                    Shadow(p,s*.86f);
                    Facet(p,.77f*s,.93f*s,stone,.78f);
                    if(level==4) Facet(p+Vector3.up*.54f*s,.66f*s,.48f*s,Tint(0xEBF5FF),.75f);
                    if(rng.Next(2)==0)
                    {
                        var at=p+new Vector3(.68f,0,-.42f)*s;
                        Shadow(at,.36f*s);
                        Facet(at,.35f*s,.46f*s,stone,.75f);
                        p=(p*3+at)/4;
                        radius=1;
                    }
                    else radius=.79f;
                }
                return new Vector3(p.x,p.z,radius*s+.24f);
            }

            void Car(Vector3 p,float s)
            {
                var paint=Tint(rng.Next(2)==0 ? 0xA55843 : 0x657E86);
                Shadow(p,1.42f*s);
                Box(p+Vector3.up*.25f*s,new Vector3(2.94f,.65f,1.45f)*s,paint);
                var glass=Tint(0x344351);
                var a=p+new Vector3(-1.07f,.9f,-.67f)*s;
                var b=a+Vector3.right*2.34f*s;
                var c=a+new Vector3(.56f,.57f,.12f)*s;
                var d=b+new Vector3(-.25f,.57f,.12f)*s;
                var back=Vector3.forward*1.34f*s;
                var roof=Vector3.forward*1.1f*s;
                Face(a,c,b,glass);
                Face(c,d,b,glass);
                Face(a,a+back,c,glass);
                Face(c,a+back,c+roof,glass);
                Face(d,d+roof,b,glass);
                Face(b,d+roof,b+back,glass);
                Box(c+roof*.5f+Vector3.right*.765f*s,new Vector3(1.56f,.08f,1.12f)*s,paint);
                Box(p+new Vector3(-1.42f,.5f,-.4f)*s,new Vector3(.14f,.27f,.45f)*s,Tint(0xD7B47D));
                Box(p+new Vector3(1.4f,.52f,-.7f)*s,new Vector3(.17f,.21f,.1f)*s,Tint(0xAE3025));
                Box(p+new Vector3(.26f,.89f,-.68f)*s,new Vector3(.1f,.55f,.06f)*s,paint);
                for(int i=-1;i<=1;i+=2)
                {
                    var axle=p+new Vector3(.92f*i,.32f,-.65f)*s;
                    Beam(axle,axle+Vector3.back*.18f*s,.34f*s,.34f*s,Tint(0x282A31));
                    Beam(axle+Vector3.back*.18f*s,axle+Vector3.back*.2f*s,.16f*s,.16f*s,Tint(0x777478));
                }
            }

            // Closed tapered prisms share the same baked face shading as meadow rocks.
            void Beam(Vector3 a,Vector3 b,float r,float end,Color color)
            {
                var dir=(b-a).normalized;
                var u=Vector3.Cross(dir,Mathf.Abs(dir.y)>.9f?Vector3.forward:Vector3.up).normalized;
                var v=Vector3.Cross(dir,u);
                for(int i=0;i<7;i++)
                {
                    float angle=i*2*Mathf.PI/7;
                    var d=u*Mathf.Cos(angle)+v*Mathf.Sin(angle);
                    rim[i]=a+d*r;
                    shoulder[i]=b+d*end;
                }
                for(int i=0;i<7;i++)
                {
                    int j=(i+1)%7;
                    Face(rim[i],rim[j],shoulder[i],color);
                    Face(shoulder[i],rim[j],shoulder[j],color);
                    Face(b,shoulder[i],shoulder[j],color);
                    Face(a,rim[j],rim[i],color);
                }
            }

            // Only the top and front are visible to the fixed expedition camera.
            void Box(Vector3 p,Vector3 size,Color color)
            {
                var a=p-size.x*.5f*Vector3.right-size.z*.5f*Vector3.forward;
                var b=a+Vector3.right*size.x;
                var c=a+Vector3.up*size.y;
                var d=b+Vector3.up*size.y;
                var depth=Vector3.forward*size.z;
                Face(a,c,b,color);
                Face(c,d,b,color);
                Face(c,c+depth,d,color);
                Face(d,c+depth,d+depth,color);
            }
        }
    }
}
