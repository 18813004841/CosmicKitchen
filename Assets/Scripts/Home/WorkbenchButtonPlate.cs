using UnityEngine;
using UnityEngine.UI;

namespace Sanctuary
{
    // Nine-slice atlas regions without losing RawImage's UV switching.
    public sealed class WorkbenchButtonPlate : RawImage
    {
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r=GetPixelAdjustedRect();
            var uv=uvRect;
            // The panel's brass ends extend 184 px into the 1024 x 692 source.
            // Cut through straight steel and scale both axes of each corner equally.
            bool panel=uv==WorkbenchArt.Panel;
            float border=panel?192:88;
            float edge=panel
                ?border*Mathf.Min(r.width/1024f,r.height/692f)
                :Mathf.Min(border*r.height/242f,r.width*.5f);
            var xs=new Vector4(r.xMin,r.xMin+edge,r.xMax-edge,r.xMax);
            var ys=new Vector4(r.yMin,r.yMin+edge,r.yMax-edge,r.yMax);
            var us=new Vector4(uv.xMin,uv.xMin+border/1024,uv.xMax-border/1024,uv.xMax);
            var vs=new Vector4(uv.yMin,uv.yMin+border/1536,uv.yMax-border/1536,uv.yMax);
            for(int y=0;y<4;y++)
            for(int x=0;x<4;x++)
            {
                vh.AddVert(new Vector3(xs[x],ys[y]),color,new Vector2(us[x],vs[y]));
                if(x==0 || y==0)continue;
                int i=y*4+x;
                vh.AddTriangle(i-5,i-1,i);
                vh.AddTriangle(i,i-4,i-5);
            }
        }
    }
}
