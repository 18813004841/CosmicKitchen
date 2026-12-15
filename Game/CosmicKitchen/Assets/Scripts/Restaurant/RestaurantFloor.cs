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
        // Authoring anchors match the nested table instances in both floor prefabs.
        [SerializeField] float authoredHeight=MiniRoom.DesignRow;
        public static float PrefabHeight(bool kitchen)=>kitchen?MiniRoom.StoolDeck(MiniRoom.DesignRow):MiniRoom.DesignRow;
        float lastHeight,lastWallStart;
        bool lastMode,lastPhotoWall;
        public Vector3 SeatOffset(int i)=>tables[i].Offset+tables[i].seat.localPosition;
        int styleId=-1;
        Sprite paintedRoom,paintedWall,windowCrop,hallFloor,miniFloor,deckBar,barEdge;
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
                barEdge=lip.sprite=art[1];
                deckBar=art[5];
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
            var bar=new BarLayout(MiniRoom.StoolDeck(authoredHeight),true);
            for(int i=0;i<tables.Length;i++)
                tables[i].RememberOverview(new Vector3(kitchen?bar.X(i):MiniRoom.TableX(i),
                    kitchen?-bar.Hip:-MiniRoom.Anchor(authoredHeight),0)*.01f,authoredHeight);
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
            lip.enabled=true;
            rim.enabled=detail;
            lip.sprite=detail?barEdge:deckBar;
            Fit(lip,room.width*.5f,room.bar,room.width,detail?room.Edge+1:room.depth);
            if(detail)Fit(rim,room.width*.5f,room.bar+room.Edge,room.width,room.depth-room.Edge+1);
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
            if(!detail)
            {
                if(themed)overview.sprite=paintedRoom;
                Fit(overview,themed?660:360,0,themed?120:720,h);
                door.sortingOrder=overview.sortingOrder+1;
                var gate=new LiftFrame(h,kitchen);
                Fit(door,LiftFrame.Center,gate.y,gate.w,gate.h);
                Fit(doorOpen,LiftFrame.Center,gate.y,gate.w,gate.h);
            }
            float s=Mathf.Clamp(h/1280,.81f,1.14f);
            if(paintedRoom!=null)LayoutWall(h,detail,wallStart,photoWall);
            if(kitchen && paintedRoom!=null)LayoutBar(h,detail);
            else if(kitchen)
            {
                rim.enabled=lip.enabled=false;
                counter.enabled=true;
                var bar=new BarLayout(h,true);
                Fit(counter,300,bar.bar,600,bar.depth);
                for(int i=0;i<tables.Length;i++)tables[i].PlaceStool(bar,i);
            }
            else
            {
                if(paintedRoom==null && detail)Fit(detailWall,360,wallStart,720,h-wallStart);
                for(int i=0;i<4;i++)
                    tables[i].Place(detail?174+i%2*324:MiniRoom.TableX(i),detail?h*(i<2?.455f:.763f):MiniRoom.Anchor(h),s,h,detail,false);
            }
        }
    }
}
