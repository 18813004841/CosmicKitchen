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
            if(!detail)s=MiniRoom.TableScale;
            RestaurantFloor.Fit(chair,0,-156*s,158*s,248*s);
            RestaurantFloor.Fit(desk,0,-14*s,256*s,122*s);
            serviceLayout=new Vector3(detail?1.32f:.576f,detail?-1.35f*s:-h*.0028f);
            servicePoint.localPosition=serviceLayout+serviceDelta;
        }
    }
}
