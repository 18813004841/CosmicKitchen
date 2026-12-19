using UnityEngine;

namespace CosmicKitchen
{
    public sealed class RestaurantFloor : MonoBehaviour
    {
        public SpriteRenderer detailWall,lip,rim;
        public RestaurantTable[] tables;
        float lastHeight,lastWallStart;
        int styleId=-1;
        Sprite paintedWall,windowCrop;
        void OnDestroy()
        {
            if(windowCrop)Destroy(windowCrop);
        }
        public void SetStyle(int id,RestaurantMainScene scene)
        {
            if(styleId==id)return;
            lastHeight=0;
            styleId=id;
            var art=scene.RoomSprites(id);
            paintedWall=detailWall.sprite=art[0];
            lip.sprite=art[1];
            rim.sprite=art[2];
            int order=scene.HasBackrest(id)?50:33;
            foreach(var table in tables)
            {
                table.chair.sprite=art[3];
                table.chair.sortingOrder=order;
            }
        }
        public static void Fit(SpriteRenderer sr,float x,float y,float w,float h)
        {
            var size=sr.sprite.bounds.size;
            sr.transform.localPosition=new Vector3(x,-y-h*.5f,0)*.01f;
            sr.transform.localScale=new Vector3(w*.01f/size.x,h*.01f/size.y,1);
        }
        public void Layout(float h,float wallStart)
        {
            transform.localPosition=Vector3.zero;
            if(h==lastHeight && wallStart==lastWallStart)return;
            lastHeight=h; lastWallStart=wallStart;
            var frame=new RoomFrame(h,wallStart);
            var tex=paintedWall.texture;
            var r=new Rect(frame.u*tex.width,(1-frame.v-frame.sh)*tex.height,frame.sw*tex.width,frame.sh*tex.height);
            if(windowCrop)Destroy(windowCrop);
            windowCrop=Sprite.Create(tex,r,Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
            detailWall.enabled=true;
            detailWall.sprite=windowCrop;
            Fit(detailWall,frame.width*.5f,wallStart,frame.width,frame.wall);
            var room=new BarLayout(h);
            lip.enabled=rim.enabled=true;
            Fit(lip,room.width*.5f,room.bar,room.width,room.Edge+1);
            Fit(rim,room.width*.5f,room.bar+room.Edge,room.width,room.depth-room.Edge+1);
            for(int i=0;i<tables.Length;i++)tables[i].PlaceStool(room,i);
        }
    }
}
