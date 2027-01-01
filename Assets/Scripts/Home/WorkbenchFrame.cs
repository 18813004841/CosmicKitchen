using UnityEngine;
using UnityEngine.UI;

namespace Sanctuary.Home
{
    // Reference atlas coordinates use the top left as origin. Only the frame
    // and empty metal sockets are drawn here. Buildings stay on the live board.
    public sealed class WorkbenchFrame : RawImage
    {
        public const float Scale=1080f/941;
        const int Width=ShelterBoard.Width;
        static readonly float[] Rows={576,723,874,1030,1190};
        static float Left(float y)=>Mathf.Lerp(147,118,(y-576)/614);
        public static Vector2 Cell(int i)
        {
            int row=i/Width;
            float y=(Rows[row]+Rows[row+1])*.5f;
            return new Vector2((i%Width-(Width-1)*.5f)*(941-2*Left(y))/Width,836-y)*Scale;
        }
        public static Vector3 CellScale(int i)
        {
            int row=i/Width;
            float width=(941-2*Left((Rows[row]+Rows[row+1])*.5f))/Width;
            return new Vector3(width*Scale/196,(Rows[row+1]-Rows[row])*Scale/196,1);
        }

        float extension,topEdge,bottomEdge,side;
        public void Fit(Rect safe,float units,float extra)
        {
            extension=extra/Scale;
            topEdge=836-(Screen.height-safe.center.y)*units/Scale-1;
            bottomEdge=836+safe.center.y*units/Scale+1;
            side=Mathf.Max(safe.center.x,Screen.width-safe.center.x)*units/Scale-470.5f+1;
            SetVerticesDirty();
        }

        static void Quad(VertexHelper vh,float left,float right,float top,float bottom,
            float lowerLeft,float lowerRight,Rect? atlas=null,float tint=1)
        {
            int n=vh.currentVertCount;
            void Vertex(float x,float y,float u,float v)
            {
                vh.AddVert(new Vector3(x-470.5f,836-y)*Scale,new Color(tint,tint,tint,1),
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
            // Keep sockets fixed and extend only the clear timber above and below.
            float e=extension;
            if(side>1.01f)
                Quad(vh,-side,941+side,topEdge,bottomEdge,-side,941+side,new Rect(0,114,941,1376),.28f);
            if(bottomEdge>1672+e)
                Quad(vh,0,941,1672+e,bottomEdge,0,941,new Rect(0,1273,941,40),.55f);
            Quad(vh,0,941,114-e,450-e,0,941,new Rect(0,114,941,336));
            Quad(vh,0,941,450-e,550,0,941,new Rect(0,450,941,100));
            Quad(vh,0,941,550,576,0,941);
            Quad(vh,0,147,576,1190,0,118);
            Quad(vh,794,941,576,1190,823,941);
            Quad(vh,0,941,1190,1260,0,941);
            Quad(vh,0,941,1260,1314+e,0,941,new Rect(0,1260,941,54));
            Quad(vh,0,941,1460+e,1490+e,0,941,new Rect(0,1460,941,30));
            Quad(vh,0,54,1314+e,1460+e,0,54,new Rect(0,1314,54,146));
            Quad(vh,887,941,1314+e,1460+e,887,941,new Rect(887,1314,54,146));
            // Timber behind the seven elemental slots.
            Quad(vh,54,887,1314+e,1460+e,54,887,new Rect(54,1273,833,40));
            Rect[] sockets={new Rect(278,576,128,120),new Rect(536,576,128,120),
                new Rect(274,937,128,117),new Rect(536,576,128,120)};
            for(int row=0;row<Width;row++)
            {
                float top=Rows[row],bottom=Rows[row+1];
                float Edge(int col,float y)=>Mathf.Lerp(Left(y),941-Left(y),(float)col/Width);
                for(int col=0;col<Width;col++)
                    Quad(vh,Edge(col,top),Edge(col+1,top),top,bottom,Edge(col,bottom),
                        Edge(col+1,bottom),sockets[(row*3+col)%sockets.Length]);
            }
        }
    }
}
