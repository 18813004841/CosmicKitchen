using UnityEngine;
namespace CosmicKitchen
{
    public sealed class RestaurantTable : MonoBehaviour
    {
        public SpriteRenderer chair;
        internal void PlaceStool(BarLayout room,int index)
        {
            transform.localPosition=new Vector3(room.X(index),-room.Hip,0)*.01f;
            chair.enabled=true;
            RestaurantFloor.Fit(chair,0,-110*room.scale,220*room.horizontal,330*room.scale);
        }
    }
}
