using UnityEngine;

namespace CosmicKitchen
{
    public sealed class ElevatorManager : MonoBehaviour
    {
        [SerializeField] int floor,next;
        [SerializeField,Range(0,1)] float progress;
        [SerializeField] string route;
        public void Sync(Lift lift,RestaurantFloor[] levels,bool detail)
        {
            floor=lift.floor;
            next=lift.next;
            progress=lift.progress;
            route=lift.trip;
            foreach(var level in levels)
                if(level)level.doorOpen.enabled=!detail && levels[floor-1]==level && next==0 && lift.stop>0;
        }
    }
}
