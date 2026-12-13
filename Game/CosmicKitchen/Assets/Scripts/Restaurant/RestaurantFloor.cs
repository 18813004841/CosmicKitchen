using UnityEngine;

namespace CosmicKitchen
{
    public sealed class RestaurantFloor : MonoBehaviour
    {
        public bool kitchen;
        public Transform customers,servers,chefs,deck;
        public SpriteRenderer overview,door,detailWall,counter,lip,rim,doorOpen;
        public RestaurantTable[] tables;
        public Sprite[] closeStools;
        public Sprite stool;
        [System.NonSerialized] public float top;
        // Older prefabs were authored with the dining anchors at 68% of a 310-unit floor.
        [SerializeField] float diningAnchor=.68f;
        float lastHeight,lastInset;
        bool lastMode;
        public Vector3 SeatOffset(int i)=>tables[i].Offset+tables[i].seat.localPosition;
        SpriteRenderer[] pieces;
        void FitThumbnail(float h)
        {
            var parts=kitchen?MiniRoom.Kitchen:MiniRoom.Dining;
            int count=parts.Length+(kitchen?MiniRoom.Wood.Length:0);
            if(pieces==null)
            {
                pieces=new SpriteRenderer[count];
                var texture=detailWall.sprite.texture;
                for(int i=0;i<count;i++)
                {
                    var slice=i<parts.Length?parts[i]:MiniRoom.Wood[i-parts.Length];
                    var sr=i==0?overview:new GameObject("WallPart_"+i).AddComponent<SpriteRenderer>();
                    if(i>0)sr.transform.SetParent(overview.transform.parent,false);
                    sr.sortingOrder=i<parts.Length?overview.sortingOrder+i:34;
                    var rect=new Rect(slice.u*texture.width,(1-slice.v-slice.sh)*texture.height,
                        slice.sw*texture.width,slice.sh*texture.height);
                    rect.y=Mathf.Max(0,rect.y);
                    sr.sprite=Sprite.Create(texture,rect,Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
                    pieces[i]=sr;
                }
            }
            for(int i=0;i<count;i++)
            {
                var part=i<parts.Length?parts[i]:MiniRoom.Wood[i-parts.Length];
                pieces[i].enabled=true;
                Fit(pieces[i],part.x+part.w/2,part.y*h,part.w,h*part.h+(i<4?1:0));
            }
        }
        int styleId;
        Sprite[] original;
        Sprite paintedRoom,paintedBar;
        void OnDestroy()
        {
            if(pieces!=null)foreach(var part in pieces)if(part)Destroy(part.sprite);
        }
        public void SetStyle(int id,RestaurantMainScene scene)
        {
            if(styleId==id)return;
            if(original==null)original=kitchen?
                new[]{detailWall.sprite,lip.sprite,rim.sprite,closeStools[0],closeStools[1],closeStools[2]}:
                new[]{detailWall.sprite,tables[0].chair.sprite,tables[0].desk.sprite};
            if(pieces!=null)
            {
                foreach(var part in pieces)
                {
                    part.enabled=false;
                    Destroy(part.sprite);
                    if(part!=overview)Destroy(part.gameObject);
                }
                pieces=null;
            }
            lastHeight=0;
            styleId=id;
            var art=id==0?original:scene.RoomSprites(id,kitchen);
            detailWall.sprite=art[0];
            paintedRoom=id==0?null:art[kitchen?6:3];
            paintedBar=id==0||!kitchen?null:art[7];
            if(kitchen)
            {
                lip.sprite=art[1];
                rim.sprite=art[2];
                for(int i=0;i<3;i++)closeStools[i]=art[i+3];
            }
            else foreach(var table in tables)
            {
                table.chair.sprite=art[1];
                table.desk.sprite=art[2];
            }
        }
        void Awake()
        {
            for(int i=0;i<tables.Length;i++)
                tables[i].RememberOverview(new Vector3(kitchen?123+180*i:86+144*i,-310*(kitchen?.82f:diningAnchor),0)*.01f);
        }

        public static void Fit(SpriteRenderer sr,float x,float y,float w,float h)
        {
            var size=sr.sprite.bounds.size;
            sr.transform.localPosition=new Vector3(x,-y-h*.5f,0)*.01f;
            sr.transform.localScale=new Vector3(w*.01f/size.x,h*.01f/size.y,1);
        }
        public void Layout(float y,float h,bool detail,float topInset=0)
        {
            top=y;
            transform.localPosition=new Vector3(0,-y*.01f,0);
            if(Application.isPlaying && h==lastHeight && lastMode==detail && lastInset==topInset)return;
            lastInset=topInset;
            lastMode=detail;
            lastHeight=h;
            bool themed=!detail && paintedRoom!=null;
            overview.enabled=!detail;
            door.enabled=!detail && !themed;
            detailWall.enabled=detail;
            if(themed)
            {
                overview.sprite=paintedRoom;
                Fit(overview,360,0,720,h);
            }
            else if(!detail && Application.isPlaying)FitThumbnail(h);
            else
            {
                if(pieces!=null)foreach(var part in pieces)part.enabled=false;
                Fit(overview,300,0,600.5f,h);
            }
            Fit(door,660,0,120.5f,h);
            Fit(doorOpen,651,h*.40f,36,h*.35f);
            float s=Mathf.Clamp(h/1280,.81f,1.14f);
            if(kitchen)
            {
                counter.enabled=themed;
                if(themed)
                {
                    counter.sprite=paintedBar;
                    Fit(counter,300,h*MiniRoom.Bar,600,h*(1-MiniRoom.Bar));
                }
                rim.enabled=lip.enabled=!themed;
                float depth=Mathf.Min((h-112)*.43f,515);
                float bar=h-112-depth;
                Fit(detailWall,360,-topInset,720,bar+1+topInset);
                Fit(lip,360,bar,720,depth*.235f+1);
                Fit(rim,360,bar+depth*.235f,720,depth*.031f+1);
                if(!detail)
                {
                    Fit(lip,300,h*MiniRoom.Bar,600,h*(.59f-MiniRoom.Bar)+1);
                    Fit(rim,300,h*.59f,600,h*(MiniRoom.Seats-.59f)+1);
                }
                for(int i=0;i<3;i++)
                {
                    tables[i].chair.enabled=!themed;
                    tables[i].chair.sprite=closeStools[i];
                    tables[i].Place(detail?120+i*240:123+i*180,detail?bar+depth*.266f:h*.82f,
                        1,detail?depth*.734f+1:h,detail,true);
                }
            }
            else
            {
                if(!detail && !Application.isPlaying)diningAnchor=MiniRoom.TableY;
                Fit(detailWall,360,-topInset,720,h+topInset);
                for(int i=0;i<4;i++)
                    tables[i].Place(detail?174+i%2*324:86+i*144,detail?h*(i<2?.455f:.763f):h*MiniRoom.TableY,s,h,detail,false);
            }
        }
    }
}
