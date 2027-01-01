using UnityEngine;
using UnityEngine.UI;

namespace Sanctuary.World
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class SurveyBearing : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Arc(vh,5,99,-23,46,118,0);
            Arc(vh,34,37,0,360,159,159);
            Arc(vh,47,49,0,360,87,87);
        }

        static void Arc(VertexHelper vh,float inner,float outer,float start,float span,byte near,byte far)
        {
            int n=Mathf.CeilToInt(span/6);
            for(int i=0;i<=n;i++)
            {
                float a=(start+span*i/n)*Mathf.Deg2Rad;
                var dir=new Vector3(Mathf.Sin(a),Mathf.Cos(a),0);
                int k=vh.currentVertCount;
                vh.AddVert(dir*inner,new Color32(93,255,178,near),Vector2.zero);
                vh.AddVert(dir*outer,new Color32(93,255,178,far),Vector2.zero);
                if(i==0)continue;
                vh.AddTriangle(k-2,k-1,k);
                vh.AddTriangle(k,k-1,k+1);
            }
        }
    }
}
