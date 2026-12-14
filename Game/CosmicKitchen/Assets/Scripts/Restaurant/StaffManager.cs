using System.Collections.Generic;
using UnityEngine;

namespace CosmicKitchen
{
    public sealed class StaffManager : MonoBehaviour
    {
        public RestaurantActor[] prefabs;
        public RestaurantActor firstChef;
        sealed class Binding
        {
            public RestaurantActor actor;
            public int rig,frame;
        }
        readonly Dictionary<object,Binding> actors=new Dictionary<object,Binding>();
        readonly List<object> expired=new List<object>();
        public void Initialize(object chef)
        {
            actors.Add(chef,new Binding{actor=firstChef,rig=10});
        }
        public void Show(object key,int rig,RestaurantFloor floor,float x,float y,float size,bool flip,
                         string clip,float time,Sprite dish,Customer job,Sprite expression=null)
        {
            var guest=key as Customer;
            var server=key as Server;
            bool seated=guest!=null && guest.phase!=Phase.Arriving && guest.phase!=Phase.Leaving;
            Transform parent=guest!=null?floor.customers:server!=null?floor.servers:floor.chefs;
            if(!actors.TryGetValue(key,out var b))
                actors.Add(key,b=new Binding());
            if(!b.actor || b.rig!=rig)
            {
                if(b.actor){b.actor.gameObject.SetActive(false);Destroy(b.actor.gameObject);}
                b.rig=rig;
                b.actor=Instantiate(prefabs[rig],parent,false);
                b.actor.name=guest!=null?"Guest_"+guest.id+"_"+prefabs[rig].name:
                    server!=null?"Waiter_"+(parent.childCount).ToString("00")+"_"+prefabs[rig].name:
                    "Chef_"+(rig-9).ToString("00");
            }
            var tr=b.actor.transform;
            if(tr.parent!=parent)tr.SetParent(parent,false);
            if(!b.actor.gameObject.activeSelf)b.actor.gameObject.SetActive(true);
            b.frame=Time.frameCount;
            var pos=new Vector3(x,floor.top-y,0)*.01f;
            if(seated)pos+=floor.SeatOffset(guest.seat);
            if(server!=null && !floor.kitchen && job!=null && server.floor==job.level && server.interaction>0)
                pos+=floor.tables[job.seat].ServiceOffset;
            if(!b.actor.freezePose)
            {
                tr.localPosition=pos;
                float width=floor.overview.enabled?size/MiniRoom.HullScale:size;
                tr.localScale=new Vector3(flip?-width:width,size,1);
            }
            b.actor.Apply(clip,time,seated?40:guest!=null?70:server!=null?80:20,dish,expression);
        }
        public void Finish(Diner diner)
        {
            expired.Clear();
            foreach(var pair in actors)
            {
                var b=pair.Value;
                if(b.frame==Time.frameCount)continue;
                if(pair.Key is Customer guest&&!diner.guests.Contains(guest) || pair.Key is Server w&&!diner.staff.Contains(w))
                {
                    expired.Add(pair.Key);
                    Destroy(b.actor.gameObject);
                }
                else if(b.actor.gameObject.activeSelf)b.actor.gameObject.SetActive(false);
            }
            foreach(var key in expired)actors.Remove(key);
        }
    }
}
