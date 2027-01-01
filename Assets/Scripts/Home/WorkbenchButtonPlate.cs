using UnityEngine;
using UnityEngine.UI;

namespace Sanctuary
{
    // Nine-slice the red and steel atlas regions without losing RawImage's UV switching.
    public sealed class WorkbenchButtonPlate : RawImage
    {
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r=GetPixelAdjustedRect();
            var uv=uvRect;
            // Both regions are 242 px tall. Keep bevels and rivets at the same scale
            // as the height, allowing only the area between the end caps to widen.
            const float border=88;
            float edge=Mathf.Min(border*r.height/242f,r.width*.5f);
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
