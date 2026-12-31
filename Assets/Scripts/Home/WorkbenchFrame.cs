using UnityEngine;
using UnityEngine.UI;

namespace Sanctuary.Home
{
    // Reference atlas coordinates use the top left as origin. Only the frame
    // and empty metal sockets are drawn here. Buildings stay on the live board.
    public sealed class WorkbenchFrame : RawImage
    {
        public const float Scale=1080f/941;
        static readonly float[] Rows={576,696,815,935,1056,1190};
        static float Left(float y)=>Mathf.Lerp(147,118,(y-576)/614);
        public static Vector2 Cell(int i)
        {
            int row=i/5;
            float y=(Rows[row]+Rows[row+1])*.5f;
            return new Vector2((i%5-2)*(941-2*Left(y))/5,836-y)*Scale;
        }
        public static Vector3 CellScale(int i)
        {
            int row=i/5;
            float width=(941-2*Left((Rows[row]+Rows[row+1])*.5f))/5;
            return new Vector3(width*Scale/196,(Rows[row+1]-Rows[row])*Scale/196,1);
        }

        static void Quad(VertexHelper vh,float left,float right,float top,float bottom,
            float lowerLeft,float lowerRight,Rect? atlas=null)
        {
            int n=vh.currentVertCount;
            void Vertex(float x,float y,float u,float v)
            {
                vh.AddVert(new Vector3(x-470.5f,836-y)*Scale,Color.white,
                    atlas.HasValue?new Vector2((atlas.Value.x+u*atlas.Value.width)/941,1-(atlas.Value.y+v*atlas.Value.height)/1672):
                    new Vector2(x/941,1-y/1672));
            }
            Vertex(left,top,0,0);
            Vertex(right,top,1,0);
            Vertex(lowerRight,bottom,1,1);
            Vertex(lowerLeft,bottom,0,1);
            vh.AddTriangle(n,n+1,n+2);
            vh.AddTriangle(n,n+2,n+3);
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Quad(vh,0,941,114,576,0,941);
            Quad(vh,0,147,576,1190,0,118);
            Quad(vh,794,941,576,1190,823,941);
            Quad(vh,0,941,1190,1314,0,941);
            Quad(vh,0,941,1460,1490,0,941);
            Quad(vh,0,54,1314,1460,0,54);
            Quad(vh,887,941,1314,1460,887,941);
            // Timber behind the seven elemental slots.
            Quad(vh,54,887,1314,1460,54,887,new Rect(54,1273,833,40));
            Rect[] sockets={new Rect(278,576,128,120),new Rect(536,576,128,120),
                new Rect(274,937,128,117),new Rect(536,576,128,120)};
            for(int row=0;row<5;row++)
            {
                float top=Rows[row],bottom=Rows[row+1];
                float Edge(int col,float y)=>Mathf.Lerp(Left(y),941-Left(y),col/5f);
                for(int col=0;col<5;col++)
                    Quad(vh,Edge(col,top),Edge(col+1,top),top,bottom,Edge(col,bottom),
                        Edge(col+1,bottom),sockets[(row*3+col)%sockets.Length]);
            }
        }
    }
}
