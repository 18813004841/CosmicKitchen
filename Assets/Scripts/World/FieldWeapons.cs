using System.Collections.Generic;
using UnityEngine;

namespace Sanctuary.World
{
    public sealed partial class Expedition
    {
        internal const float BlastRadius=5f;
        const float ThrowRange=12f;
        internal const float FireSeconds=5f;
        const float BurnInterval=.5f;
        struct Grenade
        {
            public int item,ticks;
            public Vector3 start,end;
            public float age,duration,damage;
            public SpriteRenderer art;
            public Vector3 Position(float t)=>Vector3.Lerp(start,end,t)+Vector3.up*(8*t*(1-t));
        }
        readonly List<Grenade> grenades=new List<Grenade>();
        readonly Stack<SpriteRenderer> spareGrenades=new Stack<SpriteRenderer>();
        readonly Stack<SpriteRenderer> spareBottles=new Stack<SpriteRenderer>();
        Stack<SpriteRenderer> ProjectilePool(int item)=>item==Supplies.Fire?spareBottles:spareGrenades;
        readonly List<Vector3> targets=new List<Vector3>();

        float FieldPower()
        {
            float power=0;
            foreach(var hero in Combat.party)if(hero.Alive)power=Mathf.Max(power,hero.Attack);
            return power;
        }

        bool ClearThrow(Vector3 from,Vector3 to)=>Combat.ClearPath==null || Combat.ClearPath(from,to);
        bool InsideBlast(Vector3 center,Vector3 pos)
        {
            var delta=pos-center;
            return delta.x*delta.x+delta.z*delta.z<=BlastRadius*BlastRadius+.0001f && ClearThrow(center,pos);
        }

        bool AimThrow(Vector3 origin,out Vector3 aim)
        {
            targets.Clear();
            foreach(var enemy in Combat.enemies)
            {
                if(!enemy.Alive)continue;
                var p=enemy.Pos;
                p.y=origin.y;
                if((p-origin).sqrMagnitude<=ThrowRange*ThrowRange && ClearThrow(origin,p))targets.Add(p);
            }
            int best=0;
            float bestSpread=float.MaxValue;
            Vector3 chosen=origin,average=origin;
            void Consider(Vector3 p)
            {
                if((p-origin).sqrMagnitude>ThrowRange*ThrowRange || !ClearThrow(origin,p))return;
                int hits=0;
                float spread=0;
                Vector3 sum=Vector3.zero;
                for(int k=0;k<targets.Count;k++)
                {
                    if(hits+targets.Count-k<best)return;
                    var t=targets[k];
                    if(!InsideBlast(p,t))continue;
                    hits++;
                    spread+=(p-t).sqrMagnitude;
                    sum+=t;
                }
                if(hits==0 || hits<best)return;
                if(hits==best && (spread>bestSpread ||
                    spread==bestSpread && (p-origin).sqrMagnitude>=(chosen-origin).sqrMagnitude))return;
                best=hits;
                bestSpread=spread;
                chosen=p;
                average=sum/hits;
            }

            // A best covering circle can sit between enemies. Test the two circles
            // through each pair, then pull the winner toward the group if coverage holds.
            foreach(var p in targets)Consider(p);
            for(int i=0;i<targets.Count && best<targets.Count;i++)
                for(int j=0;j<i && best<targets.Count;j++)
                {
                    var half=(targets[j]-targets[i])*.5f;
                    float d2=half.sqrMagnitude;
                    if(d2<.00001f || d2>BlastRadius*BlastRadius)continue;
                    var mid=targets[i]+half;
                    Consider(mid);
                    var offset=new Vector3(-half.z,0,half.x)*Mathf.Sqrt((BlastRadius*BlastRadius-d2)/d2);
                    Consider(mid+offset);
                    Consider(mid-offset);
                }
            if(best>1)Consider(average);
            aim=chosen;
            return best>0;
        }

        bool ThrowItem(int item,Vector3 origin)
        {
            if(!AimThrow(origin,out var aim))return false;
            var start=origin+Vector3.up*BattleView.ProjectileHeight;
            var pool=ProjectilePool(item);
            var art=pool.Count>0?pool.Pop():loot.CreateGrenade(item,start);
            art.transform.SetPositionAndRotation(start,view.transform.rotation);
            art.sortingOrder=4;
            art.gameObject.SetActive(true);
            grenades.Add(new Grenade{item=item,start=start,end=aim,damage=FieldPower(),art=art,
                duration=.22f+.025f*Vector3.Distance(origin,aim)});
            return true;
        }

        void TickGrenades(float dt)
        {
            for(int i=grenades.Count-1;i>=0;i--)
            {
                var g=grenades[i];
                g.age+=dt;
                if(g.age<g.duration)
                {
                    float t=g.age/g.duration;
                    var pos=g.Position(t);
                    Art.Skills.ThrowTrail(g.item,g.Position(Mathf.Max(0,t-.18f)),pos,g.end);
                    g.art.transform.SetPositionAndRotation(pos,view.transform.rotation*Quaternion.Euler(0,0,-360*t));
                    grenades[i]=g;
                    continue;
                }
                if(g.art)
                {
                    g.art.gameObject.SetActive(false);
                    ProjectilePool(g.item).Push(g.art);
                    g.art=null;
                }
                if(g.item==Supplies.Fire)
                {
                    // Keep the impact point fixed and count only time since landing.
                    float elapsed=g.age-g.duration;
                    while(g.ticks*BurnInterval<FireSeconds && g.ticks*BurnInterval<=elapsed)
                    {
                        foreach(var enemy in Combat.enemies)
                            if(InBlast(enemy,g.end))enemy.Hurt(g.damage*BurnInterval);
                        g.ticks++;
                    }
                    if(elapsed>=FireSeconds)grenades.RemoveAt(i);
                    else
                    {
                        Art.Skills.FirePool(g.end,elapsed);
                        grenades[i]=g;
                    }
                    continue;
                }
                grenades.RemoveAt(i);
                Art.Skills.FieldWave(Supplies.Frost,g.end);
                foreach(var enemy in Combat.enemies)
                {
                    if(!InBlast(enemy,g.end))continue;
                    enemy.Hurt(g.damage);
                    // Combat.Step will subtract this frame's dt after the impact.
                    enemy.Frozen=Mathf.Max(enemy.Frozen,3f+dt-(g.age-g.duration));
                    enemy.stun=Mathf.Max(enemy.stun,enemy.Frozen);
                }
            }
        }

        bool Shockwave(Vector3 center)
        {
            float damage=FieldPower()*1.5f;
            bool hit=false;
            foreach(var enemy in Combat.enemies)
            {
                if(!InBlast(enemy,center))continue;
                enemy.Hurt(damage);
                enemy.stun=Mathf.Max(enemy.stun,2f);
                if(enemy.Alive)Art.Skills.SupplyEffect(Supplies.Pulse,enemy);
                hit=true;
            }
            if(hit)Art.Skills.FieldWave(Supplies.Pulse,center);
            return hit;
        }
    }
}
