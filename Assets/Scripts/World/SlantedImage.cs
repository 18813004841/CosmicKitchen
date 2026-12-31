using UnityEngine;
using UnityEngine.UI;

namespace Sanctuary.World
{
    // The UVs stay upright even though the two side edges are diagonal.
    public sealed class SlantedImage : RawImage
    {
        public float left, right;
        public override bool Raycast(Vector2 point,Camera camera)
        {
            if(!base.Raycast(point,camera) || !RectTransformUtility.ScreenPointToLocalPointInRectangle(
                rectTransform,point,camera,out var local))return false;
            var rect=rectTransform.rect;
            float y=(local.y-rect.yMin)/rect.height;
            return local.x>=rect.xMin+left*y && local.x<=rect.xMax-right*(1-y);
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r=rectTransform.rect;
            void Vertex(float x,float y)
            {
                vh.AddVert(new Vector3(r.xMin+x,r.yMin+y,0),color,
                    new Vector2(uvRect.x+uvRect.width*x/r.width,uvRect.y+uvRect.height*y/r.height));
            }
            Vertex(0,0);
            Vertex(left,r.height);
            Vertex(r.width,r.height);
            Vertex(r.width-right,0);
            vh.AddTriangle(0,1,2);
            vh.AddTriangle(0,2,3);
        }
    }
}
