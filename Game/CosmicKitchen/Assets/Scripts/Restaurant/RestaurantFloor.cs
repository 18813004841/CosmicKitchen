using UnityEngine;

namespace CosmicKitchen
{
    public sealed class RestaurantFloor : MonoBehaviour
    {
        public SpriteRenderer detailWall,lip,rim;
        public RestaurantTable[] tables;
        float lastHeight,lastWallStart;
        Sprite windowCrop, trim, counter, stool;
        void OnDestroy()
        {
            if(windowCrop)Destroy(windowCrop);
            if(trim)Destroy(trim);
            if(counter)Destroy(counter);
            if(stool)Destroy(stool);
        }
        Texture2D kitchen;
        public void Setup(Texture2D background,Texture2D seat)
        {
            kitchen=background;
            Sprite Slice(Texture2D tex,float top,float bottom)
            {
                var rect=new Rect(0,(1-bottom)*tex.height,tex.width,(bottom-top)*tex.height);
                return Sprite.Create(tex,rect,Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
            }
            lip.sprite=trim=Slice(kitchen,BarLayout.WallUV,BarLayout.TrimUV);
            rim.sprite=counter=Slice(kitchen,BarLayout.TrimUV,1);
            stool=Slice(seat,0,1);
            foreach(var table in tables)
            {
                table.chair.sprite=stool;
                table.chair.sortingOrder=33;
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
            var tex=kitchen;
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
