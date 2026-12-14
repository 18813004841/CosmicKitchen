using UnityEngine;

namespace CosmicKitchen
{
    public sealed class RestaurantTable : MonoBehaviour
    {
        public SpriteRenderer chair,desk;
        public Transform seat,servicePoint;
        // Preserve an artist's prefab/scene displacement when switching layouts.
        Vector3 layout,serviceLayout;
        bool placed;
        public Vector3 Offset=>transform.localPosition-layout;
        public Vector3 ServiceOffset=>Offset+servicePoint.localPosition-serviceLayout;
        public void RememberOverview(Vector3 anchor)
        {
            layout=anchor;serviceLayout=new Vector3(.576f,-.868f);placed=true;
        }
        SpriteRenderer shadow;
        public void SetShadow(Sprite sprite)
        {
            if(!shadow)
            {
                shadow=new GameObject("ContactShadow").AddComponent<SpriteRenderer>();
                shadow.transform.SetParent(transform,false);
                shadow.sortingOrder=-920;
            }
            shadow.sprite=sprite;
        }
        internal void PlaceStool(BarLayout room,int index)
        {
            var offset=placed?Offset:Vector3.zero;
            layout=new Vector3(room.X(index),-room.Hip,0)*.01f;
            transform.localPosition=layout+offset;
            placed=true;
            chair.enabled=true;
            RestaurantFloor.Fit(chair,0,-110*room.scale,220*room.horizontal,330*room.scale);
        }
        public void Place(float x,float y,float s,float h,bool detail,bool kitchen)
        {
            var offset=placed?Offset:Vector3.zero;
            var serviceDelta=placed?servicePoint.localPosition-serviceLayout:Vector3.zero;
            layout=new Vector3(x,-y,0)*.01f;
            transform.localPosition=layout+offset;
            placed=true;
            if(kitchen)
            {
                RestaurantFloor.Fit(chair,0,detail?0:h*(MiniRoom.Seats-.82f),detail?240:MiniRoom.SeatWidth,detail?h:h*(1-MiniRoom.Seats));
                return;
            }
            if(shadow)
            {
                shadow.enabled=detail;
                if(detail)RestaurantFloor.Fit(shadow,0,78*s,320*s,48*s);
            }
            if(!detail)s=MiniRoom.TableScale;
            float horizontal=detail?s:s/MiniRoom.HullScale;
            RestaurantFloor.Fit(chair,0,-156*s,DiningLayout.ChairWidth*horizontal,248*s);
            RestaurantFloor.Fit(desk,0,DiningLayout.DeskTop*s,256*horizontal,DiningLayout.DeskHeight*s);
            serviceLayout=new Vector3(detail?1.32f:.576f,detail?-1.35f*s:-h*.0028f);
            servicePoint.localPosition=serviceLayout+serviceDelta;
        }
    }
}
