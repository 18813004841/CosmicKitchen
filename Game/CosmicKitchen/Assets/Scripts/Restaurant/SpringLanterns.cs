using UnityEngine;
using UnityEngine.UI;

namespace CosmicKitchen
{
    // Source positions are measured on the original lobby and sky paintings.
    // Each pair is a cross section (height from the top, half-width).
    public sealed class SpringLanterns : RawImage
    {
        static readonly Vector2[] MainLamp = Profile(54,17, 62,17, 66,26, 74,35, 86,41, 99,43,
            112,40, 124,33, 132,22, 136,16, 150,16, 153,5, 158,3);
        static readonly Vector2[] SideLamp = Profile(97,12, 103,12, 108,21, 116,28, 129,32,
            140,31, 150,25, 158,15, 161,13, 172,13, 176,4);
        static readonly Vector2[] SkyLamp = Profile(151,34, 169,34, 179,55, 197,74, 216,85,
            240,91, 262,89, 280,81, 300,65, 317,37, 320,33, 344,33, 348,9, 358,6);
        static readonly Vector2[] MainFringe = Profile(158,5, 165,7, 205,8);
        static readonly Vector2[] SideFringe = Profile(176,5, 181,6, 208,7);
        static readonly Vector2[] SkyFringe = Profile(358,6, 363,11, 374,13, 456,18);
        static Vector2[] Profile(params float[] points)
        {
            var profile=new Vector2[points.Length/2];
            for (int i=0;i<profile.Length;i++) profile[i]=new Vector2(points[i*2],points[i*2+1]);
            return profile;
        }

        bool lobby;
        Vector2 scale, source;
        float time;

        public void Pose(bool room,float clock)
        {
            lobby=room;
            time=clock;
            SetVerticesDirty();
        }

        // A gentle periodic draft. The fringe has its own delayed response.
        public static float Swing(float clock,float phase)
            => .059f*Mathf.Sin(clock*(4*Mathf.PI/5.2f)+phase);
        public static float LightLevel(float clock,float phase)
            => .5f+.5f*Mathf.Sin(clock*(2*Mathf.PI/5.2f)+phase);

        void Vertex(VertexHelper mesh,Vector2 p,Vector2 sample,Color tint)
        {
            mesh.AddVert(Vector2.Scale(p,scale),tint,new Vector2(sample.x/source.x,1-sample.y/source.y));
        }

        static void Join(VertexHelper mesh)
        {
            int i=mesh.currentVertCount-4;
            mesh.AddTriangle(i,i+2,i+1);
            mesh.AddTriangle(i+1,i+2,i+3);
        }

        // Continue the adjacent wall or sky behind the pendulum. The original
        // image remains intact, including the stationary ceiling and lamp hooks.
        void Backing(VertexHelper mesh,float x,float top,float width,float bottom,float sampleX,float sampleWidth)
        {
            float soft=Mathf.Min(width*.33f,lobby ? 7 : 16);
            for(int row=0;row<4;row++)
            {
                float y=row==0 ? top-soft : row==1 ? top : row==2 ? bottom : bottom+soft;
                for(int col=0;col<4;col++)
                {
                    float u=col==0 ? -soft : col==1 ? 0 : col==2 ? width : width+soft;
                    float position=Mathf.Clamp(x+u,0,source.x);
                    float sample=sampleX+Mathf.Clamp01(u/width)*sampleWidth;
                    bool edge=row==0 || row==3 || ((col==0 || col==3) && position>0 && position<source.x);
                    Vertex(mesh,new Vector2(position,y),new Vector2(sample,y),edge ? new Color(1,1,1,0) : Color.white);
                    if (row==0 || col==0) continue;
                    int k=mesh.currentVertCount-1;
                    mesh.AddTriangle(k-5,k-1,k-4);
                    mesh.AddTriangle(k-4,k-1,k);
                }
            }
        }

        void Part(VertexHelper mesh,Vector2[] shape,float x,Vector2 pivot,Vector2 axis,Color tint)
        {
            Vector2 across=new Vector2(axis.y,-axis.x);
            for (int i=0;i<shape.Length;i++)
            {
                float y=shape[i].x, r=shape[i].y;
                Vector2 middle=pivot+axis*(y-shape[0].x);
                Vertex(mesh,middle-across*r,new Vector2(x-r,y),tint);
                Vertex(mesh,middle+across*r,new Vector2(x+r,y),tint);
                if (i>0) Join(mesh);
            }
        }

        void Halo(VertexHelper mesh,Vector2 center,float radius,float brightness)
        {
            Vector2 white=lobby ? new Vector2(302,119) : new Vector2(90,295);
            Color glow=new Color(1,.76f,.27f,brightness);
            int start=mesh.currentVertCount;
            Vertex(mesh,center,white,glow);
            glow.a=0;
            for (int i=0;i<20;i++)
            {
                float a=i*Mathf.PI/10;
                Vertex(mesh,center+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*radius,white,glow);
                mesh.AddTriangle(start,start+1+i,start+1+(i+1)%20);
            }
        }

        static Vector2 Axis(float angle) => new Vector2(Mathf.Sin(angle),Mathf.Cos(angle));

        void Lamp(VertexHelper mesh,float x,float hook,float centerY,float phase,Vector2[] body,Vector2[] fringe)
        {
            float light=LightLevel(time,phase);
            var tint=Color.Lerp(new Color(.83f,.69f,.62f),Color.white,light);
            Vector2 axis=Axis(Swing(time,phase));
            Vector2 anchor=new Vector2(x,hook);
            Vector2 cap=anchor+axis*(body[0].x-hook);
            Vector2 joint=anchor+axis*(fringe[0].x-hook);
            Vector2 center=anchor+axis*(centerY-hook);
            float half=lobby ? 1.7f : 4;
            for (int i=0;i<2;i++)
            {
                var point=i==0 ? anchor : cap;
                float y=i==0 ? hook : body[0].x;
                Vertex(mesh,point-Vector2.right*half,new Vector2(x-half,y),Color.white);
                Vertex(mesh,point+Vector2.right*half,new Vector2(x+half,y),Color.white);
            }
            Join(mesh);
            Part(mesh,body,x,cap,axis,tint);
            Part(mesh,fringe,x,joint,Axis(Swing(time-.19f,phase)*1.65f),tint);
            float radius=lobby ? (body==MainLamp ? 44 : 32) : 91;
            Halo(mesh,center,radius*(1.38f+.36f*light),.26f*light);
            Halo(mesh,center,radius*.88f,.47f*light);
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            source=lobby ? new Vector2(941,1672) : new Vector2(2172,724);
            scale=new Vector2(rectTransform.rect.width/source.x,-rectTransform.rect.height/source.y);
            if (lobby)
            {
                for(int i=0;i<2;i++)
                {
                    float x=i==0 ? 302 : 643, left=i==0 ? 249 : 592, right=i==0 ? 352 : 694;
                    float phase=i*1.55f;
                    Backing(mesh,x-20,54,40,72,237,7);
                    Backing(mesh,x-43,72,86,98,237,7);
                    Backing(mesh,left-3,63,6,98,239,5);
                    Backing(mesh,right-3,63,6,98,239,5);
                    Backing(mesh,left-33,97,right-left+66,177,413,100);
                    Backing(mesh,left-10,175,20,210,225,12);
                    Backing(mesh,x-10,176,20,209,277,10);
                    Backing(mesh,right-10,175,20,210,367,15);
                    Lamp(mesh,left,59,134,phase-.33f,SideLamp,SideFringe);
                    Lamp(mesh,right,59,134,phase+.35f,SideLamp,SideFringe);
                    Lamp(mesh,x,36,104,phase,MainLamp,MainFringe);
                }
            }
            else
            {
                Backing(mesh,55,153,72,205,209,16);
                Backing(mesh,0,201,186,315,200,19);
                Backing(mesh,54,314,74,462,134,14);
                Backing(mesh,2045,153,72,205,1947,16);
                Backing(mesh,1986,201,186,315,1953,19);
                Backing(mesh,2043,314,74,462,2018,14);
                Lamp(mesh,91,125,248,.25f,SkyLamp,SkyFringe);
                Lamp(mesh,2081,125,248,1.9f,SkyLamp,SkyFringe);
            }
        }
    }
}
