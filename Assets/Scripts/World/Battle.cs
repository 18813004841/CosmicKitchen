using System.Collections.Generic;
using UnityEngine;

namespace Sanctuary.World
{
    public sealed class Battle
    {
        public readonly List<Fighter> party=new List<Fighter>(), enemies=new List<Fighter>();
        readonly BattleView view;
        public Battle(BattleView view){this.view=view;}
        public System.Func<Vector3,Vector3,bool> ClearPath;
        bool Visible(Vector3 a,Vector3 b)=>ClearPath==null || ClearPath(a,b);
        class Shot
        {
            public Fighter source;
            public Vector3 start,dir;
            public float distance,length;
            public Transform art;
            public HashSet<Fighter> hit=new HashSet<Fighter>();
        }
        readonly List<Shot> shots=new List<Shot>();
        public int Kills {get;private set;}
        public void Add(Fighter f)
        {
            (f.Hero?party:enemies).Add(f);
            view.Register(f);
        }

        public Fighter Nearest(Fighter from,float range=float.PositiveInfinity)
        {
            Fighter best=null;
            float rangeLimit=range;
            foreach(var t in from.Hero?enemies:party)
            {
                if(!t.Alive)continue;
                float d=Vector3.Distance(from.Pos,t.Pos);
                if(d<=range && (float.IsInfinity(rangeLimit) || Visible(from.Pos,t.Pos))){range=d;best=t;}
            }
            return best;
        }

        // Test the edges of each target's angular interval as well as its center.
        Vector3 Aim(Fighter f,Fighter nearest)
        {
            var d=f.data;
            var best=nearest.Pos-f.Pos;
            int score=0;
            void Test(Vector3 v)
            {
                int hits=0;
                Vector3 dir=v.normalized;
                foreach(var t in enemies)
                {
                    if(!t.Alive)continue;
                    Vector3 offset=t.Pos-f.Pos;
                    if(d.radius>0)
                    {
                        if((offset-v).sqrMagnitude<=d.radius*d.radius)hits++;
                    }
                    else if(offset.magnitude<=d.range && Vector3.Dot(offset,dir)>=0 &&
                        Mathf.Abs(Vector3.Cross(offset,dir).y)<=d.width*.5f+.001f)hits++;
                }
                if(hits>score){score=hits;best=v;}
            }
            Test(best);
            foreach(var t in enemies)
            {
                if(!t.Alive)continue;
                Vector3 offset=t.Pos-f.Pos;
                float length=offset.magnitude;
                if(length>d.range || length<.001f || !Visible(f.Pos,t.Pos))continue;
                Test(offset);
                if(d.width<=0)continue;
                float angle=Mathf.Asin(Mathf.Min(1,d.width*.5f/length))*Mathf.Rad2Deg;
                Test(Quaternion.Euler(0,angle,0)*offset);
                Test(Quaternion.Euler(0,-angle,0)*offset);
            }
            return best;
        }

        void Cast(Fighter f)
        {
            if(!f.Alive || !f.Unlocked || f.cooldown>0 || f.stun>0)return;
            var d=f.data;
            bool heal=d.job=="Healer",buff=d.job=="Warlock";
            if(heal||buff)
            {
                Fighter target=null;
                foreach(var friend in party)
                {
                    if(!friend.Alive || Vector3.Distance(f.Pos,friend.Pos)>d.range)continue;
                    if(heal && friend.Ratio<(target?.Ratio??1))target=friend;
                    if(buff && friend.blessing==null && (target==null || target==f))target=friend;
                }
                if(target==null)return;
                if(f.body.TryGetComponent<RoundedHero>(out var support)) support.Cast();
                if(heal)f.Treat(target,party,enemies);
                else target.Bless(d);
                view.Flash(heal?"Heal":"Bless",target.Pos,1.55f,heal?Color.green:Color.yellow);
                f.cooldown=d.cd*(heal && d.element=="水"?1-d.b:1);
                return;
            }
            var t=Nearest(f,d.range);
            if(t==null)return;
            Vector3 delta=f.Hero && d.job!="Archer"?Aim(f,t):t.Pos-f.Pos;
            var dir=delta.sqrMagnitude<.00001f?Vector3.forward:delta.normalized;
            f.body.rotation=Quaternion.LookRotation(dir);
            if(f.body.TryGetComponent<RoundedHero>(out var hero)) hero.Cast();
            f.cooldown=d.cd;
            if(d.velocity>0)
            {
                string image=d.job=="Warrior"?"Sword":d.job=="Archer"?"Arrow":d.job=="Mage"?"Fireball":
                    f.Hero?"Fist":d.id==2002?"Claw":"Orb";
                shots.Add(new Shot{source=f,start=f.Pos,dir=dir,length=d.radius>0?delta.magnitude:d.range,
                    art=view.Projectile(image,f.Pos,dir,d.id==1001?2.25f:f.Hero?1.55f:1.05f,d)});
            }
            else
            {
                if(f.body.TryGetComponent<StickmanLocomotion>(out var motion))motion.PlayScratch();
                if(d.radius>0)Explode(f,d.id==2005?f.Pos:t.Pos);
                else
                {
                    f.Strike(t,d.power);
                    view.Flash("Claw",t.Pos,1.25f,new Color(1,.3f,.25f));
                }
            }
        }

        void Explode(Fighter f,Vector3 point)
        {
            foreach(var t in f.Hero?enemies:party)
                if(t.Alive && Vector3.Distance(t.Pos,point)<=f.data.radius && Visible(point,t.Pos))f.Strike(t,f.data.power);
            view.Flash("Blast",point,f.data.radius*1.4f,BattleView.Tint(f.data));
            view.Flash("Ring",point,f.data.radius*2,BattleView.Tint(f.data));
        }

        bool Fly(Shot s,float dt)
        {
            var d=s.source.data;
            float before=s.distance;
            s.distance=Mathf.Min(s.length,before+d.velocity*dt);
            Vector3 pos=s.start+s.dir*s.distance;
            if(!Visible(s.start+s.dir*before,pos))return true;
            s.art.position=pos+Vector3.up*BattleView.ProjectileHeight;
            if(d.radius>0)
            {
                if(s.distance<s.length)return false;
                Explode(s.source,pos);
                return true;
            }
            Fighter first=null;
            float closest=float.PositiveInfinity;
            foreach(var t in s.source.Hero?enemies:party)
            {
                if(!t.Alive || s.hit.Contains(t))continue;
                Vector3 offset=t.Pos-s.start;
                float along=Vector3.Dot(offset,s.dir);
                if(along<before-.05f || along>s.distance || offset.magnitude>d.range ||
                    Mathf.Abs(Vector3.Cross(offset,s.dir).y)>Mathf.Max(.32f,d.width*.5f)+.001f)continue;
                if(!s.source.Hero || d.job=="Archer")
                {
                    if(along<closest){closest=along;first=t;}
                }
                else
                {
                    s.hit.Add(t);
                    s.source.Strike(t,d.power);
                    view.Flash("Blast",t.Pos,.85f,Color.yellow);
                }
            }
            if(first!=null)
            {
                s.source.Strike(first,d.power);
                view.Flash("Blast",first.Pos,.9f,BattleView.Tint(d));
                return true;
            }
            return s.distance>=s.length;
        }

        public void Step(float dt)
        {
            foreach(var f in party)f.Tick(dt);
            foreach(var f in enemies)f.Tick(dt);
            foreach(var f in party)Cast(f);
            foreach(var f in enemies)Cast(f);
            for(int i=shots.Count-1;i>=0;i--)
            {
                var shot=shots[i];
                if(!Fly(shot,dt))continue;
                view.Remove(shot.art.gameObject);
                shots.RemoveAt(i);
            }
            Clean(party);
            Clean(enemies);
            view.UpdateEffects(dt);
        }

        void Clean(List<Fighter> group)
        {
            for(int i=group.Count-1;i>=0;i--)
            {
                var f=group[i];
                if(f.Alive){view.Health(f);continue;}
                if(!f.Hero)Kills++;
                view.Unregister(f);
                group.RemoveAt(i);
            }
        }
    }
}
