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
        float lastHeight,lastWallStart;
        bool lastMode,lastPhotoWall;
        public Vector3 SeatOffset(int i)=>tables[i].Offset+tables[i].seat.localPosition;
        int styleId=-1;
        Sprite paintedRoom,paintedWall,windowCrop,hallFloor,miniFloor;
        SpriteRenderer flooring;
        void OnDestroy()
        {
            if(windowCrop)Destroy(windowCrop);
        }
        public void SetStyle(int id,RestaurantMainScene scene)
        {
            if(styleId==id)return;
            lastHeight=0;
            styleId=id;
            var art=scene.RoomSprites(id,kitchen);
            paintedWall=detailWall.sprite=art[0];
            paintedRoom=art[kitchen?4:3];
            door.sprite=art[art.Length-3];
            doorOpen.sprite=art[art.Length-2];
            doorOpen.color=Color.white;
            door.sortingOrder=overview.sortingOrder+1;
            doorOpen.sortingOrder=door.sortingOrder+1;
            if(kitchen)
            {
                lip.sprite=art[1];
                rim.sprite=art[2];
                int order=scene.HasBackrest(id)?50:33;
                foreach(var table in tables)
                {
                    table.chair.sprite=art[3];
                    table.chair.sortingOrder=order;
                }
            }
            else
            {
                hallFloor=art[5];miniFloor=art[6];
                if(!flooring)
                {
                    flooring=new GameObject("DiningFloorTiles").AddComponent<SpriteRenderer>();
                    flooring.transform.SetParent(detailWall.transform.parent,false);
                    flooring.sortingOrder=detailWall.sortingOrder+1;
                }
                foreach(var table in tables)
                {
                    table.chair.sprite=art[1];
                    table.desk.sprite=art[2];
                    table.SetShadow(art[4]);
                }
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
        void LayoutWall(float h,bool detail,float wallStart,bool photoWall)
        {
            var frame=new RoomFrame(kitchen,detail,h,wallStart,photoWall);
            var tex=(detail?paintedWall:paintedRoom).texture;
            var r=new Rect(frame.u*tex.width,(1-frame.v-frame.sh)*tex.height,frame.sw*tex.width,frame.sh*tex.height);
            if(windowCrop)Destroy(windowCrop);
            windowCrop=Sprite.Create(tex,r,Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
            detailWall.enabled=true;
            detailWall.sprite=windowCrop;
            Fit(detailWall,frame.width*.5f,wallStart,frame.width,frame.wall);
            if(kitchen)return;
            flooring.sprite=detail?hallFloor:miniFloor;
            float y=wallStart+frame.wall;
            Fit(flooring,frame.width*.5f,y,frame.width,h-y);
        }
        void LayoutBar(float h,bool detail)
        {
            var room=new BarLayout(h,!detail);
            counter.enabled=false;
            lip.enabled=rim.enabled=true;
            Fit(lip,room.width*.5f,room.bar,room.width,room.Edge+1);
            Fit(rim,room.width*.5f,room.bar+room.Edge,room.width,room.depth-room.Edge+1);
            for(int i=0;i<tables.Length;i++)tables[i].PlaceStool(room,i);
        }
        public void Layout(float y,float h,bool detail,float wallStart=0,bool photoWall=false)
        {
            top=y;
            transform.localPosition=new Vector3(0,-y*.01f,0);
            if(Application.isPlaying && h==lastHeight && lastMode==detail && lastWallStart==wallStart && lastPhotoWall==photoWall)return;
            lastPhotoWall=photoWall;
            lastWallStart=wallStart;
            lastMode=detail;
            lastHeight=h;
            bool themed=!detail && paintedRoom!=null;
            overview.enabled=!detail;
            door.enabled=!detail;
            detailWall.enabled=detail;
            if(themed)
            {
                overview.sprite=paintedRoom;
                Fit(overview,660,0,120,h);
            }
            else
            {
                Fit(overview,300,0,600.5f,h);
            }
            if(themed)
            {
                float center=MiniRoom.LiftX+MiniRoom.LiftWidth*.5f;
                Fit(door,center,MiniRoom.LiftTop(h),MiniRoom.LiftWidth,MiniRoom.LiftHeight);
                Fit(doorOpen,center,MiniRoom.LiftTop(h),MiniRoom.LiftWidth,MiniRoom.LiftHeight);
            }
            else if(!detail)
            {
                Fit(door,660,0,120.5f,h);
                Fit(doorOpen,651,h*.40f,36,h*.35f);
            }
            float s=Mathf.Clamp(h/1280,.81f,1.14f);
            if(paintedRoom!=null)LayoutWall(h,detail,wallStart,photoWall);
            if(kitchen && paintedRoom!=null)LayoutBar(h,detail);
            else if(kitchen)
            {
                // The editor prefab still uses its original pre-sliced sprites.
                counter.enabled=false;
                rim.enabled=lip.enabled=true;
                float depth=Mathf.Min((h-112)*.43f,515);
                float bar=h-112-depth;
                Fit(detailWall,360,wallStart,720,bar+1-wallStart);
                Fit(lip,360,bar,720,depth*.235f+1);
                Fit(rim,360,bar+depth*.235f,720,depth*.031f+1);
                if(!detail)
                {
                    Fit(lip,300,h*MiniRoom.Bar,600,h*(.59f-MiniRoom.Bar)+1);
                    Fit(rim,300,h*.59f,600,h*(MiniRoom.Seats-.59f)+1);
                }
                for(int i=0;i<3;i++)
                {
                    tables[i].chair.enabled=true;
                    tables[i].chair.sprite=closeStools[i];
                    tables[i].Place(detail?120+i*240:123+i*180,detail?bar+depth*.266f:h*.82f,
                        1,detail?depth*.734f+1:h,detail,true);
                }
            }
            else
            {
                if(!detail && !Application.isPlaying)diningAnchor=MiniRoom.TableY;
                if(paintedRoom==null)Fit(detailWall,360,wallStart,720,h-wallStart);
                for(int i=0;i<4;i++)
                    tables[i].Place(detail?174+i%2*324:86+i*144,detail?h*(i<2?.455f:.763f):h*MiniRoom.TableY,s,h,detail,false);
            }
        }
    }
}
