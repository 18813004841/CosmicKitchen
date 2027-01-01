using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace Sanctuary.Home
{
    // Both paintings use the same 941 x 1672 top-left coordinates. The same
    // ownership grid clips the restored layer and resolves taps on irregular lots.
    public sealed class TownMap : RawImage, IPointerClickHandler
    {
        public const int Width=941,Top=114,Height=1376;
        const int Columns=157,Rows=230,Stride=Columns+1;
        readonly byte[] owners=new byte[Stride*(Rows+1)];
        int repairs;
        public System.Action<int> select;
        public static Rect Region(float x,float y,float w,float h) =>
            new Rect(x/Width,1-(y+h)/1672f,w/Width,h/1672f);
        public static readonly Vector2[] Centers={
            new Vector2(475,376),new Vector2(151,443),new Vector2(814,458),
            new Vector2(156,592),new Vector2(271,714),new Vector2(104,703),
            new Vector2(228,804),new Vector2(682,713),new Vector2(855,745),
            new Vector2(824,630),new Vector2(477,805),new Vector2(169,955),
            new Vector2(351,979),new Vector2(154,1118),new Vector2(650,997),
            new Vector2(688,1150),new Vector2(858,1092),new Vector2(854,905),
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
            Lot(19, 0,114,941,114,941,566,903,527,864,385,735,347,610,333,326,340,211,381,65,457,0,539);
            Lot(19, 0,1080,170,1188,342,1223,324,1355,0,1500);
            Lot(19, 941,1079,785,1180,598,1220,626,1354,941,1500);
            Lot(1, 243,393,333,299,454,261,473,191,627,193,607,281,728,394,705,468,556,508,389,507,252,464);
            Lot(2, 0,526,48,420,105,391,109,303,215,277,232,323,199,365,243,443,291,489,198,539,87,552);
            Lot(3, 686,525,730,422,748,296,797,302,813,366,907,372,940,505,858,556,790,552);
            Lot(4, 0,548,99,518,226,537,305,510,424,573,435,646,385,710,269,638,163,656,0,639);
            Lot(5, 0,632,205,638,234,611,288,650,328,675,378,712,321,774,144,804,0,755);
            Lot(6, 24,689,62,633,128,635,191,679,186,737,140,774,36,745);
            Lot(7, 174,769,243,747,295,782,277,847,181,845);
            Lot(8, 508,595,605,533,690,533,768,646,799,714,731,784,574,761,521,694);
            Lot(9, 697,581,744,536,812,556,827,604,759,644,703,628);
            Lot(9, 744,757,787,696,863,651,941,679,941,811,839,823,756,792);
            Lot(10, 766,630,818,578,924,543,941,657,860,667,788,708);
            Lot(10, 537,709,588,664,635,714,644,776,573,764);
            Lot(11, 312,850,310,792,373,729,452,708,551,722,638,779,646,848,553,922,399,919);
            Lot(12, 0,950,59,884,214,840,290,878,298,968,340,1031,248,1096,72,1043,0,1043);
            Lot(13, 290,937,308,871,362,881,412,927,401,1003,324,1016,295,978);
            Lot(14, 0,1039,99,1004,233,1062,316,1039,388,1000,427,1090,396,1189,317,1199,167,1187,0,1101);
            Lot(18, 766,883,881,831,941,857,941,982,873,1000,795,974);
            Lot(15, 499,1029,537,944,662,874,793,941,798,1025,755,1093,639,1111,541,1084);
            Lot(16, 519,1137,546,1094,646,1052,761,1096,832,1169,711,1214,564,1202);
            Lot(17, 750,1103,774,1010,846,945,941,986,941,1107,832,1171);
            // Streetlights are supplied by the generator, independently of paving.
            foreach(var p in new[]{new Vector2(330,505),new Vector2(610,496),new Vector2(444,571),
                new Vector2(512,579),new Vector2(436,660),new Vector2(517,656),new Vector2(421,993),
                new Vector2(521,1008),new Vector2(421,1130),new Vector2(519,1125)})
                Lot(2,p.x-24,p.y-38,p.x+24,p.y-38,p.x+24,p.y+37,p.x-24,p.y+37);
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
