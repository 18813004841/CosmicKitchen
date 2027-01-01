using UnityEngine;
using UnityEngine.UI;

namespace Sanctuary.Home
{
    // The warehouse camera is orthographic. Project each layer into the same
    // perspective plane, including the stencil that clips the scenery.
    public sealed class ShelterCardLayer : BaseMeshEffect
    {
        ShelterCardView view;
        float depth;
        public void Init(ShelterCardView owner,float z) { view=owner; depth=z; }
        public void Refresh() => graphic.SetVerticesDirty();

        // Orthographic UI interpolates UVs linearly. Subdivide the texture so
        // the long bevels still meet the separate lights at full rotation.
        static void Subdivide(VertexHelper mesh)
        {
            const int n=8;
            var v=new UIVertex();
            mesh.PopulateUIVertex(ref v,0);
            var start=v;
            mesh.PopulateUIVertex(ref v,2);
            var end=v;
            mesh.Clear();
            for(int row=0;row<=n;row++)
            for(int col=0;col<=n;col++)
            {
                float x=col/(float)n,y=row/(float)n;
                v.position.x=Mathf.Lerp(start.position.x,end.position.x,x);
                v.position.y=Mathf.Lerp(start.position.y,end.position.y,y);
                v.uv0.x=Mathf.Lerp(start.uv0.x,end.uv0.x,x);
                v.uv0.y=Mathf.Lerp(start.uv0.y,end.uv0.y,y);
                int i=mesh.currentVertCount;
                mesh.AddVert(v);
                if(row==0 || col==0) continue;
                mesh.AddTriangle(i-n-2,i-1,i);
                mesh.AddTriangle(i,i-n-1,i-n-2);
            }
        }

        public override void ModifyMesh(VertexHelper mesh)
        {
            if(!view || !IsActive() || view.Sin==0) return;
            if(graphic is RawImage && mesh.currentVertCount==4) Subdivide(mesh);
            var offset=graphic.rectTransform.anchoredPosition;
            var v=new UIVertex();
            for(int i=0;i<mesh.currentVertCount;i++)
            {
                mesh.PopulateUIVertex(ref v,i);
                Vector2 p=(Vector2)v.position+offset;
                float scale=2100/(2100+p.x*view.Sin);
                v.position=new Vector3((p.x*view.Cos+depth*view.Sin)*scale-offset.x,
                    p.y*scale-offset.y,v.position.z);
                mesh.SetUIVertex(v,i);
            }
        }
    }
}
