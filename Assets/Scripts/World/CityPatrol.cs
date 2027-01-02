using System.Collections.Generic;
using Sanctuary.City;
using UnityEngine;

namespace Sanctuary.World
{
    sealed class CityPatrol
    {
        internal sealed class Horde
        {
            public CityPlan.Road road;
            public int index,sign;
            public Vector3 center;
            public void Advance(float dt,CityBattlefield field)
            {
                float left=dt*.83f;
                var points=road.points;
                for(int j=0;left>0 && j<12;j++)
                {
                    int next=index+sign;
                    if(next<0 || next>=points.Count){sign=-sign;continue;}
                    var p=points[next];
                    var dest=new Vector3(p.x,.2f,p.y);
                    if(!field.Free(dest) || field.Indoors(dest)){sign=-sign;continue;}
                    float d=Vector3.Distance(center,dest);
                    center=Vector3.MoveTowards(center,dest,left);
                    if(d>left)break;
                    left-=d;
                    index=next;
                }
            }
        }

        internal sealed class Agent
        {
            public Vector3 home,goal,offset,last;
            public Horde group;
            public bool indoor,local;
            public float pace,wait,walk,search,approach;
            public void Reset(){search=approach=walk=wait=0;}
        }

        readonly CityBattlefield field;
        readonly Battle battle;
        readonly System.Random rng;
        readonly List<Horde> groups=new List<Horde>();
        readonly int min,max;
        int budget,remaining;
        Horde current;
        float Range(float lo,float hi)=>Mathf.Lerp(lo,hi,(float)rng.NextDouble());
        public CityPatrol(Expedition trip,int seed)
        {
            field=trip.CityField;
            battle=trip.Combat;
            rng=new System.Random(seed^0x76512);
            int tier=Mathf.Clamp((trip.Level-1)/3,0,4);
            min=new[]{3,5,8,10,15}[tier];
            max=new[]{5,8,12,15,25}[tier];
            int outside=0;
            foreach(var s in field.Encounters)if(s.lotIndex<0)outside++;
            budget=Mathf.Min(outside,Mathf.Max(min,Mathf.RoundToInt(outside*.2f)));
        }

        // Road encounters are generated in path order. Reuse those residents,
        // keeping their safe spawn positions and the original level rolls.
        public Agent Assign(int index)
        {
            var all=field.Encounters;
            var s=all[index];
            var a=new Agent{home=s.position,indoor=s.lotIndex>=0,local=rng.Next(7)<4,
                pace=Range(.72f,1.19f),wait=Range(0,1.6f)};
            if(a.indoor || s.street==null)return a;
            if(remaining==0 && budget>=min && (groups.Count==0 || rng.Next(5)==0))
            {
                int n=0;
                int desired=rng.Next(min,Mathf.Min(max,budget)+1);
                while(n<desired && index+n<all.Count && all[index+n].street==s.street)n++;
                if(n>=min)
                {
                    int k=all[index+n/2].waypoint;
                    var p=s.street.points[k];
                    current=new Horde{road=s.street,index=k,sign=rng.Next(2)*2-1,center=new Vector3(p.x,.2f,p.y)};
                    groups.Add(current);
                    budget-=n;
                    remaining=n;
                }
            }
            if(remaining>0)
            {
                float angle=remaining*2.39996f;
                a.group=current;
                a.offset=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*Mathf.Sqrt(remaining--)*.81f;
            }
            return a;
        }

        public void Advance(float dt)
        {
            foreach(var g in groups)g.Advance(dt,field);
        }

        Vector3 RandomPoint(Vector3 center,float radius)
        {
            float angle=Range(0,Mathf.PI*2);
            return center+new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*Range(.4f*radius,radius);
        }

        public Vector3 Walk(Agent a,Vector3 p,float dt)
        {
            if(dt<=0)return p;
            a.wait-=dt;
            if(a.wait>0)return p;
            if(a.walk<=0)
            {
                if(a.group==null)
                {
                    var center=(a.local || a.indoor) && field.Clear(p,a.home)?a.home:p;
                    a.goal=RandomPoint(center,a.indoor?3:a.local?5:10);
                    if(!field.Clear(p,a.goal) || field.Indoors(a.goal)!=field.Indoors(p))
                    {
                        a.wait=.35f;
                        return p;
                    }
                }
                a.walk=Range(1.8f,5);
            }
            var goal=a.group==null?a.goal:a.group.center+a.offset;
            a.walk-=dt;
            float speed=a.group==null?a.pace:Mathf.Min(2.1f,a.pace+.13f*Vector3.Distance(p,goal));
            var next=field.Move(p,Vector3.ClampMagnitude(goal-p,speed*dt));
            if(field.Indoors(next)!=field.Indoors(p))next=p;
            if(a.walk<=0 || (next-goal).sqrMagnitude<.06f || next==p)
            {
                a.wait=a.group==null?Range(.7f,3.2f):Range(.1f,.65f);
                a.walk=0;
            }
            return next;
        }

        void Investigate(Fighter f,Vector3 point)
        {
            var a=f.patrol;
            a.last=point;
            a.approach=4;
            a.search=Range(3,5);
            a.walk=0;
        }
        void AlertNearby(Fighter f)
        {
            int left=3;
            foreach(var other in battle.enemies)
            {
                if(other==f || !other.Alive || other.alert || other.patrol==null ||
                    other.patrol.group!=f.patrol.group || (other.Pos-f.Pos).sqrMagnitude>16 ||
                    !field.Clear(other.Pos,f.Pos))continue;
                Investigate(other,f.Pos);
                if(--left==0)break;
            }
        }

        public void Step(float dt,float radius)
        {
            var list=battle.enemies;
            var positions=battle.enemyPositions;
            positions.Clear();
            for(int i=0;i<list.Count;i++)
            {
                var f=list[i];
                var p=f.Pos;
                positions.Add(p);
                if(!f.Alive || f.patrol==null)continue;
                var a=f.patrol;
                var target=battle.Nearest(f,radius+(f.alert?5:0));
                bool chasing=f.alert;
                f.alert=target!=null;
                if(f.alert)
                {
                    if(!chasing && a.group!=null)AlertNearby(f);
                    a.last=target.Pos;
                    a.Reset();
                }
                else if(chasing)Investigate(f,a.last);
                if(dt<=0 || f.stun>0 || f.root>0 || f.AttackHold>0)continue;
                Vector3 step;
                float speed=f.Speed;
                if(f.alert)
                {
                    if(battle.StopsToAttack(f,dt))continue;
                    var delta=target.Pos-p;
                    float distance=delta.magnitude;
                    float stop=Mathf.Max(1.05f,f.data.range*.78f);
                    step=delta.normalized*Mathf.Max(0,distance-stop);
                }
                else if(a.search>0)
                {
                    if(a.approach>0 && (p-a.last).sqrMagnitude>.36f)
                    {
                        a.approach-=dt;
                        step=a.last-p;
                    }
                    else
                    {
                        a.approach=0;
                        a.search-=dt;
                        if((a.walk-=dt)<=0){a.goal=RandomPoint(a.last,2.6f);a.walk=Range(.7f,1.4f);}
                        step=a.goal-p;
                        speed=a.pace;
                        if(a.search<=0)a.Reset();
                    }
                }
                else
                {
                    step=Walk(a,p,dt)-p;
                    speed=2.1f;
                }
                if(step.sqrMagnitude<.000001f)continue;
                step=Vector3.ClampMagnitude(step,speed*dt);
                step=battle.AvoidEarlierEnemies(i,p,step);
                var next=field.Move(p,Vector3.ClampMagnitude(step,speed*dt));
                if(!f.alert && !field.Indoors(p) && field.Indoors(next))continue;
                if(next!=p)
                {
                    positions[i]=next;
                    f.body.SetPositionAndRotation(next,Quaternion.LookRotation(next-p));
                }
            }
        }
    }
}
