using UnityEngine;
using UnityEngine.UI;

namespace Sanctuary.Home
{
    // A single UI mesh keeps every moving shard on the original hero's atlas region.
    public sealed class ShatteredCard : RawImage
    {
        const int Columns=4,Rows=5;
        readonly Vector2[] points=new Vector2[(Columns+1)*(Rows+1)];
        float progress;

        public void Fracture(float t)
        {
            if(t==progress)return;
            progress=t;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            if(progress<=0){base.OnPopulateMesh(mesh);return;}
            mesh.Clear();
            var size=rectTransform.rect.size;
            for(int y=0;y<=Rows;y++)
            for(int x=0;x<=Columns;x++)
            {
                int i=y*(Columns+1)+x;
                float dx=x==0 || x==Columns?0:.34f*Mathf.Sin(34.7f*i);
                float dy=y==0 || y==Rows?0:.34f*Mathf.Cos(57.3f*i);
                points[i]=new Vector2((x+dx)/Columns,(y+dy)/Rows);
            }
            for(int y=0;y<Rows;y++)
            for(int x=0;x<Columns;x++)
            {
                int a=y*(Columns+1)+x,b=a+1,c=a+Columns+1,d=c+1;
                if((x+y)%2==0){Shard(a,c,d);Shard(a,d,b);}
                else {Shard(a,c,b);Shard(b,c,d);}
            }

            void Shard(int a,int b,int c)
            {
                int start=mesh.currentVertCount;
                float seed=start*12.37f+uvRect.x*11;
                float spin=Mathf.Sin(seed);
                float t=progress;
                var center=(points[a]+points[b]+points[c])/3f;
                var origin=Vector2.Scale(center-Vector2.one*.5f,size);
                var offset=origin*(t*(.55f+.26f*Mathf.Cos(seed)))+
                    new Vector2(spin*.31f*t,t*(.28f+.22f*Mathf.Cos(seed*3)-1.3f*t))*size.x;
                float angle=spin*t*2.8f,scale=1-.46f*t;
                float cos=Mathf.Cos(angle)*scale,sin=Mathf.Sin(angle)*scale;
                Color tint=Color.Lerp(Color.white,new Color(1,.26f,.15f),Mathf.Clamp01(1-t*3+spin*.22f));
                void Vertex(Vector2 uv)
                {
                    var v=Vector2.Scale(uv-center,size);
                    var p=origin+offset+new Vector2(v.x*cos-v.y*sin,v.x*sin+v.y*cos);
                    mesh.AddVert(p,tint,uvRect.min+Vector2.Scale(uv,uvRect.size));
                }
                Vertex(points[a]);Vertex(points[b]);Vertex(points[c]);
                mesh.AddTriangle(start,start+1,start+2);
            }
        }
    }
}
