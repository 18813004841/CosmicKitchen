using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace Sanctuary.Home
{
    // Keep the original logical lot coordinates for both paintings and hit testing.
    public sealed class TownMap : RawImage, IPointerClickHandler
    {
        public const int Width=941,Top=114,Height=1376;
        const int Columns=157,Rows=230,Stride=Columns+1;
        readonly byte[] owners=new byte[Stride*(Rows+1)];
        int repairs;

        public System.Action<int> select;
        const float AtlasHeight=1602,MapTop=106,MapBottom=1444;
        public const float MapAspect=(MapBottom-MapTop)/982f;
        public static Rect Region(float x,float y,float w,float h)
        {
            float scale=(MapBottom-MapTop)/Height;
            return new Rect(x/Width,1-(MapTop+(y-Top+h)*scale)/AtlasHeight,w/Width,h*scale/AtlasHeight);
        }
        public static readonly Vector2[] Centers={
            new Vector2(475,376),new Vector2(151,443),new Vector2(814,458),
            new Vector2(125,583),new Vector2(281,735),new Vector2(111,701),
            new Vector2(224,801),new Vector2(688,697),new Vector2(878,708),
            new Vector2(870,625),new Vector2(477,805),new Vector2(169,955),
            new Vector2(351,961),new Vector2(154,1118),new Vector2(650,997),
            new Vector2(680,1140),new Vector2(846,1060),new Vector2(836,908),
            new Vector2(858,284),new Vector2(467,1291)
        };
        public static Rect Preview(int id)
        {
            var center=Centers[id-1];
            float w=id==1 || id==20?436: id==11?278:210;
            return Region(Mathf.Clamp(center.x-w/2,0,Width-w),
                Mathf.Clamp(center.y-w*.32f,194,1490-w*.64f),w,w*.64f);
        }

        public void Init()
        {
            // Unassigned paths, paving and gate are restored together.
            for(int i=0;i<owners.Length;i++)owners[i]=20;
            // Keep seams in the empty lawns between the buildings on both paintings.
            Lot(19, 0,114,941,114,941,453,723,362,600,348,326,348,70,438,0,476);
            Lot(19, 0,1090,196,1188,326,1224,311,1380,0,1490);
            Lot(19, 941,1090,813,1182,632,1241,641,1370,941,1490);
            Lot(1, 240,346,363,270,420,205,478,193,611,193,606,281,719,388,694,469,498,513,244,451);
            Lot(2, 0,523,40,404,85,398,100,282,242,273,235,390,281,489,190,552,93,523);
            Lot(3, 675,524,735,410,737,307,822,310,827,359,928,369,940,522,842,558,759,552);
            Lot(4, 13,535,100,523,205,548,310,510,435,569,436,687,322,672,242,612,171,643,35,636);
            Lot(5, 191,709,275,666,372,690,403,735,268,800,245,752,187,750);
            Lot(6, 9,688,45,630,144,628,204,676,204,753,134,782,11,744);
            Lot(7, 159,792,220,748,285,778,276,845,180,848);
            Lot(8, 522,585,616,517,716,565,716,638,791,688,778,752,681,786,530,704);
            Lot(8, 747,751,830,710,891,750,879,824,747,824);
            Lot(9, 714,556,824,552,837,646,779,676,714,646);
            Lot(9, 797,697,841,661,941,653,941,791,870,807,867,750,825,716,797,731);
            Lot(10, 828,567,941,552,941,653,831,661);
            Lot(11, 305,855,337,769,401,685,559,685,586,765,650,812,589,896,464,949,339,904);
            Lot(12, 0,933,137,848,250,850,295,883,281,955,334,1007,290,1061,165,1038,78,1057,0,1041);
            Lot(13, 299,879,407,879,409,1006,340,1028,295,980,284,953);
            Lot(14, 0,1060,101,1036,236,1054,305,1024,407,1023,412,1141,254,1183,98,1179,0,1125);
            Lot(18, 753,867,894,844,941,895,936,965,809,974,769,951);
            Lot(15, 525,1038,561,916,701,861,775,884,771,1017,669,1061,573,1081);
            Lot(16, 530,1130,550,1090,651,1059,754,1111,798,1175,717,1225,596,1191);
            Lot(17, 731,1095,759,1017,841,959,941,976,941,1129,811,1166);
        }

        void Lot(byte id,params float[] xy)
        {
            // Scan each polygon once, on first opening the town.
            for(int row=0;row<=Rows;row++)
            {
                float y=Top+Height*(float)row/Rows;
                for(int i=0,j=xy.Length-2;i<xy.Length;j=i,i+=2)
                {
                    if((xy[i+1]>y)==(xy[j+1]>y))continue;
                    float x=xy[i]+(xy[j]-xy[i])*(y-xy[i+1])/(xy[j+1]-xy[i+1]);
                    int end=Mathf.CeilToInt(x*Columns/Width);
                    for(int c=0;c<end;c++)inside[c]=!inside[c];
                }
                for(int c=0;c<Columns;c++)
                {
                    if(inside[c])owners[row*Stride+c]=id;
                    inside[c]=false;
                }
                owners[row*Stride+Columns]=owners[row*Stride+Columns-1];
            }
        }
        readonly bool[] inside=new bool[Columns];

        public void Show(int bits)
        {
            if(repairs==bits)return;
            repairs=bits;
            SetVerticesDirty();
        }

        public int SiteAt(Vector2 pixel)
        {
            int x=Mathf.Clamp(Mathf.RoundToInt(pixel.x*Columns/Width),0,Columns);
            int y=Mathf.Clamp(Mathf.RoundToInt((pixel.y-Top)*Rows/Height),0,Rows);
            return owners[y*Stride+x];
        }
        public void OnPointerClick(PointerEventData e)
        {
            if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform,e.position,e.pressEventCamera,out var point))return;
            Vector2 uv=Rect.PointToNormalized(rectTransform.rect,point);
            select?.Invoke(SiteAt(new Vector2(uv.x*Width,Top+(1-uv.y)*Height)));
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if(repairs==0)
            {
                // Keep a raycastable graphic even before the first repair.
                base.OnPopulateMesh(mesh);
                var vertex=UIVertex.simpleVert;
                for(int i=0;i<mesh.currentVertCount;i++)
                {
                    mesh.PopulateUIVertex(ref vertex,i);
                    vertex.color=Color.clear;
                    mesh.SetUIVertex(vertex,i);
                }
                return;
            }
            if(repairs==(1<<TownSite.All.Length)-1){base.OnPopulateMesh(mesh);return;}
            var rect=rectTransform.rect;
            // Feather the lot boundaries. Only rebuild after a repair or layout change.
            int Alpha(int index)=>(repairs & (1<<(owners[index]-1)))!=0?1:0;
            for(int y=0;y<=Rows;y++)
            for(int x=0;x<=Columns;x++)
            {
                int k=y*Stride+x;
                float u=(float)x/Columns,v=1-(float)y/Rows;
                int weight=4*Alpha(k)+Alpha(x==0?k:k-1)+Alpha(x==Columns?k:k+1)
                    +Alpha(y==0?k:k-Stride)+Alpha(y==Rows?k:k+Stride);
                mesh.AddVert(new Vector3(rect.xMin+u*rect.width,rect.yMin+v*rect.height),
                    new Color(1,1,1,weight/8f),new Vector2(u,uvRect.y+v*uvRect.height));
                if(x==0 || y==0)continue;
                mesh.AddTriangle(k-Stride-1,k-Stride,k);
                mesh.AddTriangle(k,k-1,k-Stride-1);
            }
        }
    }
}
