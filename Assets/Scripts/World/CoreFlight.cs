using System.Collections.Generic;
using UnityEngine;

namespace Sanctuary.World
{
    sealed partial class ExpeditionLoot
    {
        sealed class Crystal
        {
            public Transform art;
            public Vector3 source,ground;
            public Fighter target;
            public float age,fall,flight;
        }

        readonly System.Random scatter;
        readonly List<Crystal> crystals=new List<Crystal>();
        readonly Stack<Crystal> pool=new Stack<Crystal>();
        float PickupRadius=>trip.MagnetTime>0?12f:1.45f;

        void ScatterCores(Vector3 origin,int count)
        {
            float angle=(float)scatter.NextDouble()*2*Mathf.PI;
            var field=trip.CityField;
            for(int i=0;i<count;i++,angle+=2.399963f)
            {
                var c=pool.Count>0?pool.Pop():new Crystal{art=Spawn(core,origin,trip.IsArena?LootRules.ArenaCoreSize:LootRules.CoreSize).transform};
                float radius=.4f+.7f*Mathf.Sqrt((i+(float)scatter.NextDouble())/count);
                var delta=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*radius;
                if(field)
                {
                    while(delta.sqrMagnitude>.01f && !field.Clear(origin,origin+delta))delta*=.65f;
                    if(delta.sqrMagnitude<=.01f)delta=Vector3.zero;
                }
                c.source=origin;
                c.ground=trip.IsArena?trip.ClampDrop(origin+delta):origin+delta;
                c.age=0;
                c.fall=.32f+.16f*(float)scatter.NextDouble();
                c.art.position=origin+Vector3.up*.52f;
                c.art.gameObject.SetActive(true);
                crystals.Add(c);
            }
        }

        Fighter Attractor(Vector3 point)
        {
            float best=PickupRadius*PickupRadius;
            Fighter nearest=null;
            foreach(var hero in trip.Combat.party)
            {
                if(!hero.Alive)continue;
                var delta=hero.Pos-point;
                delta.y=0;
                float distance=delta.sqrMagnitude;
                if(distance>best || (trip.CityField && !trip.CityField.Clear(point,hero.Pos)))continue;
                best=distance;
                nearest=hero;
            }
            return nearest;
        }

        bool AdvanceCrystal(Crystal c,float dt)
        {
            // Leave room for the lower edge of the larger camera-facing arena sprite.
            float height=trip.IsArena?.38f:.24f;
            if(c.age<c.fall)
            {
                c.age+=dt;
                float t=Mathf.Clamp01(c.age/c.fall);
                c.art.position=Vector3.Lerp(c.source,c.ground,t)+Vector3.up*(Mathf.Lerp(.52f,height,t)+2.4f*t*(1-t));
                if(t<1)return false;
                dt=c.age-c.fall;
            }
            if(c.target!=null && (!c.target.Alive ||
                (trip.CityField && !trip.CityField.Clear(c.ground,c.target.Pos))))
            {
                c.target=null;
                c.art.position=c.ground+Vector3.up*height;
            }
            if(c.target==null)
            {
                c.target=Attractor(c.ground);
                if(c.target==null)return false;
                c.age=c.fall;
                c.flight=.19f+.032f*Vector3.Distance(c.ground,c.target.Pos);
            }
            // Interpolate the remaining distance so the path tracks a moving hero.
            float previous=(c.age-c.fall)/c.flight;
            c.age+=dt;
            float progress=(c.age-c.fall)/c.flight;
            if(progress>=1)return true;
            float fraction=(progress*progress-previous*previous)/(1-previous*previous);
            c.ground=Vector3.Lerp(c.ground,c.target.Pos,fraction);
            c.art.position=c.ground+Vector3.up*(Mathf.Lerp(height,.66f,progress)+.26f*Mathf.Sin(Mathf.PI*progress));
            if(trip.MagnetTime>0)trip.Art.Skills.CoreTrail(c.art.position,c.target.Pos);
            return false;
        }

        void StepCores(float dt)
        {
            int collected=0;
            for(int i=crystals.Count-1;i>=0;i--)
            {
                var c=crystals[i];
                if(!AdvanceCrystal(c,dt))continue;
                c.target=null;
                c.art.gameObject.SetActive(false);
                pool.Push(c);
                int last=crystals.Count-1;
                crystals[i]=crystals[last];
                crystals.RemoveAt(last);
                collected++;
            }
            if(collected==0)return;
            Bag.coreCount+=collected;
            ui.PickedCore(core,Bag.coreCount);
        }
    }
}
