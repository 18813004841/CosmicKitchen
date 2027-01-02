using System.Collections.Generic;
using UnityEngine;

namespace Sanctuary.World
{
    public sealed class Battle
    {
        public readonly List<Fighter> party=new List<Fighter>(), enemies=new List<Fighter>();
        public readonly List<Fighter> escorts=new List<Fighter>();
        // Movement is sequential. Later enemies see the final positions of earlier ones.
        internal readonly List<Vector3> enemyPositions=new List<Vector3>();
        internal Vector3 AvoidEarlierEnemies(int index,Vector3 position,Vector3 move)
        {
            for(int j=0;j<index;j++)
            {
                var gap=position+move-enemyPositions[j];
                if(gap.sqrMagnitude<.81f)move+=gap.normalized*(.9f-gap.magnitude);
            }
            return move;
        }
        internal void Escort(Fighter f)
        {
            escorts.Add(f);
            view.Register(f);
        }
        readonly BattleView view;
        public Battle(BattleView view){this.view=view;}
        public System.Func<Vector3,Vector3,bool> ClearPath;
        internal System.Action<Fighter> RecycleEnemy;
        public event System.Action<Fighter> EnemyKilled;
        public event System.Action<Fighter> HeroKilled;
        internal void ReleaseEnemy(int index)
        {
            var f=enemies[index];
            view.Unregister(f,false);
            enemies.RemoveAt(index);
            RecycleEnemy(f);
        }
        bool Visible(Vector3 a,Vector3 b)=>ClearPath==null || ClearPath(a,b);
        class Shot
        {
            public Fighter source,target;
            public Vector3 position;
            public Vector3 start,dir;
            public float distance,length;
            public HashSet<Fighter> hit=new HashSet<Fighter>();
        }
        readonly List<Shot> shots=new List<Shot>();
        readonly List<(Fighter source,Fighter target,MonoBehaviour effect,float remaining)> charging=new();
        readonly Stack<Shot> idleShots=new Stack<Shot>();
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
                if(!t.Alive || t.cloakTime>0)continue;
                float d=Vector3.Distance(from.Pos,t.Pos);
                if(d<=range && (float.IsInfinity(rangeLimit) || Visible(from.Pos,t.Pos))){range=d;best=t;}
            }
            // Civilians are vulnerable, but never draw attention away from a visible hero.
            if(!from.Hero && best==null)
                foreach(var t in escorts)
                {
                    if(!t.Alive)continue;
                    float d=Vector3.Distance(from.Pos,t.Pos);
                    if(d<=range && Visible(from.Pos,t.Pos)){range=d;best=t;}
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

        // Movement runs before Tick and Cast. Stop on the release frame as well as during recovery.
        internal bool StopsToAttack(Fighter f,float dt)
        {
            if(f.AttackHold>0)return true;
            return f.Unlocked && f.stun<=dt && f.cooldown<=dt*f.Recovery && Nearest(f,f.data.range)!=null;
        }

        static void PlaySkill(Fighter f)
        {
            if(f.body.TryGetComponent<RoundedHero>(out var hero))hero.Cast();
            else if(f.body.TryGetComponent<StickmanEquipment>(out var equipment))equipment.Cast();
            else if(f.data.id==1001 && f.body.TryGetComponent<StickmanLocomotion>(out var punch))
                punch.PlayPunch();
        }

        void Cast(Fighter f)
        {
            if(!f.Alive || !f.Unlocked || f.cooldown>0 || f.stun>0 || f.cloakTime>0)return;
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
                if(heal)
                    foreach(var friend in escorts)
                        if(friend.Alive && friend.Ratio<(target?.Ratio??1) &&
                            Vector3.Distance(f.Pos,friend.Pos)<=d.range && Visible(f.Pos,friend.Pos))target=friend;
                if(target==null)return;
                if(target!=f && (target.Pos-f.Pos).sqrMagnitude>.0001f)
                    f.body.rotation=Quaternion.LookRotation(target.Pos-f.Pos);
                PlaySkill(f);
                if(heal)f.Treat(target,party,enemies);
                else target.Bless(d);
                view.Skills.Support(f,target,heal);
                view.Sounds?.Support(heal);
                f.cooldown=d.cd*(heal && d.element=="水"?1-d.b:1);
                return;
            }
            var t=Nearest(f,d.range);
            if(t==null)return;
            Vector3 delta=f.Hero && d.job!="Archer"?Aim(f,t):t.Pos-f.Pos;
            var dir=delta.sqrMagnitude<.00001f?Vector3.forward:delta.normalized;
            f.body.rotation=Quaternion.LookRotation(dir);
            if(f.Hero)
            {
                PlaySkill(f);
                view.Sounds?.Launch(d);
            }
            else
            {
                f.AttackHold=Mathf.Min(.45f,d.cd);
                if(f.body.TryGetComponent<StickmanLocomotion>(out var motion))motion.PlayScratch();
                else if(f.body.TryGetComponent<MonsterSkin>(out var monster))monster.PlayAttack(d.model);
                else if(f.body.TryGetComponent<SolarBeam>(out var beam))
                {
                    f.AttackHold=SolarBeam.Duration;
                    f.cooldown=Mathf.Max(d.cd,SolarBeam.Duration);
                    beam.PlayAttack(t.Pos+Vector3.up*BattleView.ProjectileHeight,t.body);
                    charging.Add((f,t,beam,SolarBeam.Duration-SolarBeam.HitTime));
                    return;
                }
                else if(f.body.TryGetComponent<GildedSlash>(out var slash))
                {
                    f.AttackHold=GildedSlash.Duration;
                    f.cooldown=Mathf.Max(d.cd,GildedSlash.Duration);
                    slash.PlayAttack(delta.magnitude);
                    charging.Add((f,t,slash,GildedSlash.Duration-GildedSlash.HitTime));
                    return;
                }
                else if(BossRoster.IsBoss(d) && f.body.TryGetComponent<BossImpact>(out var boss))
                {
                    if(f.body.TryGetComponent<TorrentFX>(out var torrent))torrent.PlayAttack(delta.magnitude);
                    else boss.actor.SetTrigger("Attack");
                    f.AttackHold=d.duration;
                    f.cooldown=d.cd;
                    charging.Add((f,t,boss,d.duration-BossRoster.Contact(d)));
                    return;
                }
            }
            f.cooldown=d.cd;
            if(d.velocity>0)
            {
                var shot=idleShots.Count>0?idleShots.Pop():new Shot();
                shot.source=f;
                shot.target=f.Hero?null:t;
                shot.start=shot.position=f.Pos;
                shot.dir=dir;
                shot.distance=0;
                shot.length=!f.Hero || d.radius>0?delta.magnitude:d.range;
                shots.Add(shot);
            }
            else
            {
                if(d.radius>0)Explode(f,d.id==2005?f.Pos:t.Pos);
                else EnemyHit(f,t,f.Pos);
            }
        }

        void EnemyHit(Fighter attacker,Fighter target,Vector3 origin)
        {
            float lost=attacker.Strike(target,attacker.data.power);
            view.Skills.EnemyHit(attacker,target,origin,lost);
            if(attacker.data.radius<=0)view.Sounds?.EnemyContact(attacker.data,lost);
        }

        void Explode(Fighter f,Vector3 point)
        {
            foreach(var t in f.Hero?enemies:party)
            {
                if(!t.Alive || Vector3.Distance(t.Pos,point)>f.data.radius || !Visible(point,t.Pos))continue;
                if(f.Hero)f.Strike(t,f.data.power);
                else EnemyHit(f,t,point);
            }
            if(!f.Hero)
                foreach(var t in escorts)
                    if(t.Alive && Vector3.Distance(t.Pos,point)<=f.data.radius && Visible(point,t.Pos))EnemyHit(f,t,point);
            if(f.Hero)view.Skills.Impact(f.data,point);
            else view.Skills.EnemyArea(f,point);
            view.Sounds?.Area(f.data);
        }

        // Enemy range is checked at launch. Keep the original flight time even if the target retreats.
        bool FlyEnemy(Shot s,float dt)
        {
            var target=s.target;
            if(!target.Alive || !target.body)return true;
            var d=s.source.data;
            float remaining=s.length-s.distance;
            float step=d.velocity*dt;
            bool arrived=step>=remaining;
            var next=arrived?target.Pos:Vector3.Lerp(s.position,target.Pos,step/remaining);
            if(!Visible(s.position,next))return true;
            var travel=next-s.position;
            if(travel.sqrMagnitude>.000001f)s.dir=travel.normalized;
            s.position=next;
            s.distance+=step;
            if(!arrived)
            {
                view.Skills.EnemyFlight(d.id,s.start,next,s.dir,s.distance/s.length);
                return false;
            }
            if(d.radius>0)Explode(s.source,next);
            else EnemyHit(s.source,target,s.start);
            return true;
        }

        // Resolve once on the impact frame, before starting another cast.
        void ResolveChargedAttacks()
        {
            for(int i=charging.Count-1;i>=0;i--)
            {
                var (source,target,effect,remaining)=charging[i];
                if(!effect || !source.body || source.body!=effect.transform || !effect.isActiveAndEnabled)
                {
                    charging.RemoveAt(i);
                    continue;
                }
                if(!source.Alive || !target.Alive || !target.body || source.stun>0 ||
                   target.cloakTime>0 || !Visible(source.Pos,target.Pos))
                {
                    if(effect is SolarBeam beam)beam.Cancel();
                    if(effect is GildedSlash slash)slash.Cancel();
                }
                else
                {
                    if(source.AttackHold>remaining)continue;
                    if(!(effect is SolarBeam) && Vector3.Distance(source.Pos,target.Pos)>source.data.range)
                    {
                        charging.RemoveAt(i);
                        continue;
                    }
                    if(source.data.radius>0)Explode(source,target.Pos);
                    else EnemyHit(source,target,source.Pos);
                }
                charging.RemoveAt(i);
            }
        }

        bool Fly(Shot s,float dt)
        {
            if(s.target!=null)return FlyEnemy(s,dt);
            var d=s.source.data;
            float before=s.distance;
            s.distance=Mathf.Min(s.length,before+d.velocity*dt);
            Vector3 pos=s.start+s.dir*s.distance;
            if(!Visible(s.start+s.dir*before,pos))return true;
            if(d.radius>0)
            {
                if(s.distance<s.length)
                {
                    view.Skills.Flight(d,s.start,s.dir,s.distance,s.length);
                    return false;
                }
                Explode(s.source,pos);
                return true;
            }
            Fighter first=null;
            float closest=float.PositiveInfinity;
            foreach(var t in enemies)
            {
                if(!t.Alive || s.hit.Contains(t))continue;
                Vector3 offset=t.Pos-s.start;
                float along=Vector3.Dot(offset,s.dir);
                if(along<before-.05f || along>s.distance || offset.magnitude>d.range ||
                    Mathf.Abs(Vector3.Cross(offset,s.dir).y)>Mathf.Max(.32f,d.width*.5f)+.001f)continue;
                if(d.job=="Archer")
                {
                    if(along<closest){closest=along;first=t;}
                }
                else
                {
                    s.hit.Add(t);
                    s.source.Strike(t,d.power);
                    view.Skills.Impact(d,t.Pos);
                }
            }
            if(first!=null)
            {
                s.source.Strike(first,d.power);
                view.Skills.Impact(d,first.Pos,s.start);
                return true;
            }
            if(s.distance<s.length)
                view.Skills.Flight(d,s.start,s.dir,s.distance,s.length);
            return s.distance>=s.length;
        }

        public void Step(float dt)
        {
            foreach(var f in party)f.Tick(dt);
            foreach(var f in escorts)f.Tick(dt);
            foreach(var f in enemies)f.Tick(dt);
            foreach(var f in party)Cast(f);
            ResolveChargedAttacks();
            foreach(var f in enemies)if(f.alert)Cast(f);
            for(int i=shots.Count-1;i>=0;i--)
            {
                var shot=shots[i];
                if(!Fly(shot,dt))continue;
                shots.RemoveAt(i);
                shot.source=shot.target=null;
                shot.hit.Clear();
                idleShots.Push(shot);
            }
            Clean(party,dt);
            Clean(escorts,dt);
            Clean(enemies,dt);
            view.UpdateEffects(dt);
        }

        void Clean(List<Fighter> group,float dt)
        {
            for(int i=group.Count-1;i>=0;i--)
            {
                var f=group[i];
                if(f.Alive){view.Health(f,dt);continue;}
                if(f.Hero){if(group==party)HeroKilled?.Invoke(f);}
                else
                {
                    Kills++;
                    view.Sounds?.Death();
                    EnemyKilled?.Invoke(f);
                }
                if(!f.Hero && RecycleEnemy!=null)
                {
                    ReleaseEnemy(i);
                    continue;
                }
                view.Unregister(f);
                group.RemoveAt(i);
            }
        }
    }
}
