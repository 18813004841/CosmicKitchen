using UnityEngine;

namespace Sanctuary.City
{
    sealed partial class BuildingModel
    {
        int Style=>CityPlan.Slot(type);
        int Tier=>CityPlan.Size(type);
        void DistrictInterior()
        {
            float w=half.x,d=half.y;
            if(Tier==0)
            {
                switch(Style)
                {
                    case 3: Shelf(-2,1.95f);Shelf(1.9f,.34f);break;
                    case 4: Shelf(-2,-1);Shelf(-2,1);break;
                    case 5: Box(V(1.8f,.64f,1),V(2,.96f,1),0x606A51);break;
                    case 6: for(int i=-1;i<=1;i+=2)Box(V(i*2,1,0),V(1,1.6f,3),0x58726D,3);break;
                    case 7: Bed(2.3f,1.32f);Shelf(-2,2);break;
                    case 8: Shelf(1.85f,2);Shelf(-1.85f,2);break;
                }
                return;
            }
            // Only XL and XXL have side rooms. Smaller buildings keep an open floor.
            int rows=Tier<3?2:Tier==3?4:6;
            float span=2*d/rows;
            for(int s=-1;s<=1;s+=2)
            {
                float aisle=Tier<3?1.38f:3.25f;
                for(int j=0;j<rows;j++)
                {
                    float z=-d+span*(j+.5f);
                    float x=s*(w+aisle)*.5f;
                    if(Tier>=3 && j>0 && (Style==2 || Style==6 || Style==9 || (Style==4 && s<0)))
                        Wall(s*aisle,z-span/2,s*(w-.12f),z-span/2);
                    if(Tier>=3 && (Style==6 || Style==7 || Style==2))
                    {
                        Wall(s*aisle,z-span*.46f,s*aisle,z-.99f);
                        Wall(s*aisle,z+.99f,s*aisle,z+span*.46f);
                    }
                    switch(Style)
                    {
                        case 1: case 4 when Tier>=3:
                            float length=Style==1?4.2f:6;
                            for(int k=0;k<2;k++)
                            {
                                float cx=x+s*(k-.5f)*(w-aisle)*.46f;
                                float width=Mathf.Min(length,(w-aisle)*.39f);
                                Box(V(cx,1.04f,z),V(width,1.76f,2.35f),k==0?0x924F37:0x45696C,3);
                                walls.Add(new Rect(cx-width/2,z-1.17f,width,2.34f));
                            }
                            break;
                        case 2: case 4: case 6: case 9:
                            Bed(s*(w-1),z,Style==4);
                            if(Tier>=3)for(int k=0;k<3;k++)Bed(s*(5+2.3f*k),z,Style==6);
                            break;
                        case 3 when Tier<3: case 7: Shelf(x,z);break;
                        default:
                            Box(V(x,.79f,z),V(1.8f,1.26f,1.9f),0x626963,3);
                            for(int k=-2;k<=2;k++)Box(V(x+k*.32f,1.55f,z),V(.15f,.25f,1.64f),0x443B32);
                            break;
                    }
                    if(Tier>=3 && Style!=4 && Style!=1)Shelf(s*(w-2),z-1.92f);
                }
            }
        }

        void Mast(float x,float y,float z)
        {
            Beam(V(x,y,z),V(x,y+3.9f,z),.16f,0x423A35);
            for(int i=0;i<4;i++)Beam(V(x-1,y+2+i*.52f,z),V(x+1,y+2+i*.52f,z),.1f,0x9A5C3E);
            Box(V(x,y+4,z),Vector3.one*.27f,0xF88A42);
        }
        void DistrictRoof()
        {
            float w=half.x,d=half.y;
            if(CityPlan.Tower(type))
            {
                if(Style==9)Skyline();
                else ClosedTower();
                return;
            }
            switch(Style)
            {
                case 1: case 7:
                    Slope(-w,w,-d,0,2.75f,1.35f,4,0x788986);
                    Slope(-w,w,d,0,2.75f,1.35f,4,0xA08A74);
                    if(Style==7)Box(V(-2,3.86f,1),V(.64f,2.4f,.74f),0xAE7656,6);
                    break;
                case 2:
                    for(int s=-1;s<=1;s+=2)
                    {
                        float left=s<0?-w:3.1f,right=s<0?-3.1f:w;
                        for(int j=0;j<Tier;j++)
                        {
                            float a=-d+j*2*d/Tier;
                            Slope(left,right,a,a+2*d/Tier,2.76f,.5f,5,0xB4C2B1);
                            Box(V((left+right)/2,3.48f,a+3),V(2,.74f,1.5f),0x526C71,3);
                        }
                    }
                    break;
                case 3:
                    if(Tier<3)
                    {
                        Slope(-w,w,-d,d,2.76f,.7f,3,0xAD6945);
                        for(int k=-4;k<=4;k++)Box(V(k*.43f,2.37f,-d-.42f),V(.43f,.13f,1.16f),k%2==0?0xBB503A:0xD1B277);
                    }
                    else Sawtooth(3);
                    break;
                case 4:
                    if(Tier<3)Slope(-w,w,d,-d,2.78f,1.4f,4,0x6F838A);
                    else for(int i=-1;i<=1;i+=2)
                    {
                        Box(V(i*(w-2),3,0),V(.5f,5.9f,.5f),0xB88436);
                        Beam(V(i*(w-2),5.84f,0),V(0,5.84f,0),.48f,0xC78935);
                    }
                    break;
                case 5:
                    if(Tier>=3)Sawtooth(5);
                    else for(int s=-1;s<=1;s+=2)
                    {
                        Beam(V(s*w,2.7f,-d),V(s*w,3.9f,0),.21f,0x604632);
                        Beam(V(s*w,3.9f,0),V(s*w,2.7f,d),.21f,0x604632);
                        Beam(V(s*w,3.9f,0),V(s*w*.44f,3.62f,0),.21f,0x604632);
                    }
                    break;
                case 6:
                    Slope(-w,w,-d,d,2.73f,.15f,5,0x938E78);
                    for(int i=-1;i<=1;i+=2)Box(V(i*2,3.41f,1.8f),V(.74f,1.32f,.74f),0x775138,3);
                    break;
                case 8: Loft(-w+.16f,w-.16f,.42f);Mast(-2,2.86f,2);break;
                case 9:
                    for(int i=0;i<12;i++)Beam(V(-w+i*.54f,2.61f,d),V(-w+i*.54f,Range(.4f,2.5f),d-Range(.4f,3.5f)),.17f,0x564237);
                    break;
            }
        }
        void Sawtooth(int bays)
        {
            float w=half.x,d=half.y;
            for(int i=0;i<bays;i++)
            {
                float a=-d+2*d*i/bays,b=a+2*d/bays;
                for(int s=-1;s<=1;s+=2)
                {
                    float mid=Style==5?0:3;
                    if(i!=1 || s<0)Slope(s<0?-w:mid,s<0?-mid:w,a,b,2.77f,2.08f,3,s<0?0x96684A:0x738B88);
                    Beam(V(s*w,2.64f,b),V(0,2.64f,b),.3f,0x663D2B);
                    Box(V(s*(w-.7f),3.58f,b-.28f),V(.48f,2.12f,.48f),0x63412C);
                }
            }
        }

        // Only the playable ground floor needs an interior. Upper stories share a closed shell.
        void ClosedTower()
        {
            float w=half.x,d=half.y;
            int floors=Tier+Style-4;
            bool apartment=Style==6,office=Style==7;
            int trim=apartment?0x90523C:office?0x475B61:0x777362;
            int wall=apartment?0xC4997B:office?0x9BAEB1:0xB7AE92;
            const float baseY=2.69f,pitch=2.7f;
            float top=baseY+floors*pitch;
            for(int side=0;side<4;side++)
            {
                bool front=side%2==0;
                float span=front?w:d,depth=front?d:w;
                int sign=side<2?1:-1;
                Vector3 At(float x,float y,float offset)=>front?V(x,y,sign*(depth+offset)):V(sign*(depth+offset),y,x);
                Vector3 Size(float x,float y,float z)=>front?V(x,y,z):V(z,y,x);
                void Face(float a,float b,float low,float high,float offset,int tint,int tex=0)
                {
                    Panel(At(a,low,offset),At(b,low,offset),At(b,high,offset),At(a,high,offset),Paint(tint),tex);
                }
                int count=Mathf.Max(3,Mathf.RoundToInt(2*span/(office?2.42f:3.25f)));
                float width=2*span/count;
                for(int j=0;j<floors;j++)
                {
                    float y=baseY+j*pitch;
                    Box(At(0,y+.12f,.04f),Size(2*span+.2f,.24f,.22f),trim);
                    for(int k=0;k<count;k++)
                    {
                        float x=-span+(k+.5f)*width;
                        Face(x-width/2,x+width/2,y,y+pitch,0,wall,apartment?6:5);
                        float r=width*(office?.47f:apartment?.32f:.38f);
                        float sill=y+(office?.37f:.87f);
                        Face(x-r,x+r,sill,y+2.41f,.022f,0x242827);
                        int glass=random.Next(5)==0?0x263336:office?0x59777D:0x405050;
                        Face(x-r+.09f,x+r-.09f,sill+.08f,y+2.32f,.04f,glass);
                        Face(x-.046f,x+.046f,sill,y+2.4f,.055f,0x887F6D);
                        if(apartment && front && (k+1)%3==0)
                        {
                            Box(At(x,y+.19f,.39f),Size(width-.1f,.16f,.84f),0x85735F);
                            Box(At(x,y+.61f,.77f),Size(width-.1f,.75f,.13f),0x9A6849,6);
                        }
                        else if(!office && random.Next(8)==0)
                            Box(At(x,y+.6f,.19f),Size(.82f,.48f,.38f),0x847C68,3);
                    }
                }
                Box(At(0,top+.18f,-.06f),Size(span*2+.24f,.51f,.26f),trim);
            }
            Panel(V(-w,top,-d),V(w,top,-d),V(w,top,d),V(-w,top,d),Paint(0xA6A39A),7);
            Box(V(-w*.43f,top+.93f,d*.49f),V(w*.67f,1.86f,d*.6f),wall,6);
            Box(V(-w*.43f,top+1.91f,d*.49f),V(w*.67f+.22f,.16f,d*.6f+.2f),trim);
            if(Style==8)Mast(-w*.43f,top+2,d*.49f);
            int vents=Tier+1;
            for(int i=0;i<vents;i++)
            {
                float z=(i-(vents-1)*.5f)*2.3f;
                Box(V(w*.49f,top+.44f,z),V(2.21f,.88f,1.72f),0x777973,3);
                for(int k=-3;k<=3;k++)
                    Box(V(w*.49f+k*.25f,top+.91f,z),V(.16f,.07f,1.36f),0x383F3D);
            }
            Beam(V(w*.49f,top+.16f,0),V(-w*.43f,top+.16f,0),.27f,0x78634F);
            Beam(V(-w*.43f,top+.16f,0),V(-w*.43f,top+.16f,d*.45f),.27f,0x78634F);
        }

        // Stepped floor plates break away bay by bay. All upper geometry lifts off on entry.
        void Skyline()
        {
            int floors=Tier+Style-4;
            float w=half.x,d=half.y;
            int modules=Tier<3?2:Tier==3?3:4;
            int tint=0x675A53;
            for(int side=-1;side<=1;side+=2)
            {
                float inner=Tier<3?.84f:2.96f;
                float width=(w-inner)/modules;
                int high=side<0?floors:floors-1;
                for(int col=0;col<modules;col++)
                {
                    float x=side*(inner+width*(col+.5f));
                    int levels=Mathf.Max(1,high-(modules-col-1));
                    float start=side>0?-d*.32f:-d;
                    if(Tier>=3)start+=d*Range(.03f,.59f);
                    for(int level=0;level<levels;level++)
                    {
                        float y=2.73f+level*2.68f;
                        float edge=Mathf.Min(d-1.8f,start+level*((d-start)*.57f/levels)+Range(0,.72f));
                        float end=d-.14f;
                        float z=(edge+end)/2;
                        Box(V(x,y,z),V(width-.02f,.25f,end-edge),0x968574,5);
                        Panel(V(x-width/2,y+.14f,edge),V(x+width/2,y+.14f,edge),
                              V(x+width/2,y+.14f,end),V(x-width/2,y+.14f,end),Paint(0xAAA191),7);
                        float h=level==levels-1?Range(.5f,2.5f):2.68f;
                        Box(V(x,y+.46f,end),V(width,.78f,.23f),tint,6);
                        for(int k=-1;k<=1;k+=2)
                        {
                            float a=x+k*(width/2-.12f);
                            Box(V(a,y+h/2,end),V(.22f,h,.33f),tint,5);
                            if(k==side)
                            {
                                Box(V(a,y+h/2,edge+.24f),V(.25f,h,.25f),0x736B5C);
                                Beam(V(a,y+h,edge+.2f),V(a,y+h,end),.19f,0x645546);
                            }
                        }
                        if(h>2.5f && random.Next(4)!=0)
                            Box(V(x,y+1.65f,end),V(width-.36f,1.51f,.12f),0x343534);
                        if(col==modules-1)
                        {
                            for(float a=edge+.5f;a<end-.3f;a+=2.7f)
                            {
                                float length=Mathf.Min(end-a,2.72f);
                                Box(V(side*(w-.14f),y+.47f,a+length/2),V(.23f,.84f,length),tint,6);
                                if(random.Next(3)!=0)Box(V(side*(w-.14f),y+h/2,a),V(.32f,h,.25f),0x867865);
                            }
                        }
                        if(Tier>=3 && level==levels-1)
                        {
                            Box(V(x,y+.68f,end-1.54f),V(1.66f,1.1f,1.55f),0x70685D,3);
                            for(int k=-2;k<=2;k++)
                                Box(V(x+k*.27f,y+1.26f,end-1.54f),V(.12f,.12f,1.24f),0x403E38);
                            Beam(V(x-width*.33f,y,edge),V(x+width*.28f,y-.95f,edge-.75f),.23f,0x5B4433);
                        }
                        for(int k=0;k<3;k++)
                        {
                            float a=x+Range(-width*.39f,width*.39f);
                            Beam(V(a,y,edge),V(a+.12f,y+Range(-.55f,.68f),edge-Range(.13f,.68f)),.065f,0x643F2A);
                            Box(V(a,y+.24f,edge+Range(.28f,1.2f)),V(.38f,.22f,.29f),0x845C44,0,Range(-20,20));
                        }

                    }
                }
            }
        }
    }
}


