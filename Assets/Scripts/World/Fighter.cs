using System.Collections.Generic;
using UnityEngine;

namespace Sanctuary.World
{
    public sealed class Fighter
    {
        internal enum Change { Damage, Healing, ShieldGain, Absorbed }
        internal event System.Action<Fighter,Change,float> Changed;
        public readonly UnitData data;
        public Transform body {get;internal set;}
        public bool alert {get;internal set;}=true;
        internal CityPatrol.Agent patrol;
        internal bool HasEffects=>effects.Count!=0;
        public readonly int level;
        public int SpawnWave {get;internal set;}
        public Vector3 Pos => body.position;
        public float hp, cooldown, shield;
        public float AttackHold { get; internal set; }
        public float bootsTime,swordTime,guardTime,rageTime,cloakTime;
        public void Protect()
        {
            float extra=Mathf.Max(0,.3f*Max-shield);
            shield+=extra;
            shieldTime=Mathf.Max(shieldTime,10);
            if(extra>0)Changed?.Invoke(this,Change.ShieldGain,extra);
        }
        public float root,stun,slow,weaken,ward,fury,shieldTime,regen,regenTick,regenAmount;
        public float Frozen {get;internal set;}
        public float slowRate,weakRate,armorRate,reduction,attackRate,haste;
        public float blessTime;
        public UnitData blessing;
        public bool Alive => hp>0;
        public bool Hero => data.kind=="Hero";
        public bool Unlocked => level>=data.unlock;
        public float Ratio => hp/Max;
        internal float staminaScale=1;
        public float Speed => staminaScale*(data.speed+data.speedGain*(level-1))*(slow>0?1-slowRate:1);
        float Bonus => blessing?.power??0;
        public UnitData Element(string e)
        {
            bool own=Unlocked && Hero && data.job!="Warlock" && data.job!="Healer" && data.element==e;
            if(blessing!=null && blessing.element==e && (!own || blessing.a>data.a)) return blessing;
            return own?data:null;
        }
        float Rate(string e)=>Element(e)?.a??0;
        // Scale both sides equally so a level gap still matters late in the campaign.
        // Keep armor linear: scaling it again would slow down equal-level fights.
        readonly float levelScale;
        public float Max => Mathf.Round((data.hp+(level-1)*data.hpGain)*levelScale*(1+Rate("木")+Bonus));
        public float Attack => staminaScale*(BossRoster.IsBoss(data)?2:1)*Mathf.Floor((data.attack+(level-1)*data.attackGain)*levelScale*
            (1+Rate("金")+Bonus+(fury>0?attackRate:0)-(weaken>0?weakRate:0))*(swordTime>0?1.3f:1)+.5001f);
        public float Armor => Mathf.Round((data.armor+(level-1)*data.armorGain)*
            (1+Rate("土")+Bonus+(ward>0?armorRate:0))*(guardTime>0?1.3f:1));
        public float Recovery => (1+Rate("水")+Bonus)*(fury>0 && data.job!="Healer" && data.job!="Warlock"?1+haste:1);
        public Fighter(UnitData d,Transform t,int lv)
        {
            data=d;body=t;level=lv;
            levelScale=Mathf.Pow(1.35f,Mathf.Clamp(lv,1,Home.ShelterBoard.MaxLevel)-1);
            hp=Max;
        }
        public void Bless(UnitData d)
        {
            float ratio=Ratio;
            blessing=d;
            blessTime=d?.duration??0;
            hp=Max*ratio;
        }
        public float Heal(float value)
        {
            if(!Alive)return 0;
            float amount=Mathf.Min(Max-hp,value);
            hp+=amount;
            if(amount>0)Changed?.Invoke(this,Change.Healing,amount);
            return amount;
        }
        public float Hurt(float raw,float pierce=0)
        {
            float hit=raw*100/(100+Armor*(1-pierce))*(ward>0?1-reduction:1);
            float blocked=Mathf.Min(hit,shield);
            shield-=blocked;
            float lost=Mathf.Min(hp,hit-blocked);
            hp-=lost;
            if(blocked>0)Changed?.Invoke(this,Change.Absorbed,blocked);
            if(lost>0)Changed?.Invoke(this,Change.Damage,lost);
            return lost;
        }

        class Effect { public float dot,next,end,expires; public int stacks; }
        readonly Dictionary<Fighter,Effect> effects=new Dictionary<Fighter,Effect>();
        readonly List<Fighter> expired=new List<Fighter>();
        float clock;
        public float Strike(Fighter target,float power)
        {
            var d=data;
            float raw=Attack*power;
            if(rageTime>0 && Random.value<.3f)raw*=2;
            var fire=Element("火");
            var dark=Element("暗");
            Effect effect=null;
            bool dot=dark!=null || d.id==2004 || d.id==3005;
            if((dot || fire!=null) && !target.effects.TryGetValue(this,out effect))
                target.effects[this]=effect=new Effect();
            if(fire!=null)
            {
                if(effect.expires<=target.clock)effect.stacks=0;
                raw*=1+effect.stacks*fire.a;
                effect.stacks=Mathf.Min((int)fire.b,effect.stacks+1);
                effect.expires=target.clock+fire.effectTime;
            }
            float lost=target.Hurt(raw,d.id==3003?d.a:0);
            Heal(lost*Rate("光"));
            if(dot)
            {
                if(effect.end<=target.clock)effect.next=target.clock+1;
                effect.dot=Attack*(dark?.a??d.a);
                effect.end=target.clock+(dark?.effectTime??d.duration);
            }
            switch(d.id)
            {
                case 2001: target.slowRate=d.a;target.slow=d.duration;break;
                case 2002: Heal(lost*d.a);break;
                case 2003: case 3002: target.weakRate=d.a;target.weaken=d.duration;break;
                case 3006: target.root=d.duration;break;
                case 2005: target.stun=d.duration;break;
                case 3004: Heal(Max*d.a);break;
            }
            return lost;
        }

        public void Tick(float dt)
        {
            clock+=dt;
            AttackHold=Mathf.Max(0,AttackHold-dt);
            bootsTime-=dt;swordTime-=dt;guardTime-=dt;rageTime-=dt;cloakTime-=dt;
            cooldown-=dt*Recovery;
            if(blessing!=null && (blessTime-=dt)<=0)Bless(null);
            if((shieldTime-=dt)<=0)shield=0;
            root-=dt;stun-=dt;slow-=dt;weaken-=dt;ward-=dt;fury-=dt;
            if(Frozen>0)Frozen=Mathf.Max(0,Frozen-dt);
            if(regen>0)
            {
                regenTick-=Mathf.Min(dt,regen);
                regen-=dt;
                while(regenTick<=.0001f){Heal(regenAmount);regenTick+=1;}
            }
            foreach(var pair in effects)
            {
                var e=pair.Value;
                while(e.next>0 && e.next<=e.end+.0001f && e.next<=clock+.0001f)
                {
                    Hurt(e.dot);
                    e.next+=1;
                }
                if(clock>=e.end && clock>=e.expires)expired.Add(pair.Key);
            }
            foreach(var key in expired)effects.Remove(key);
            expired.Clear();
        }

        public void Treat(Fighter t,List<Fighter> allies,List<Fighter> foes)
        {
            var d=data;
            float heal=Attack*d.power,ratio=t.Ratio;
            int count=0;
            switch(d.element)
            {
                case "光":heal*=1+d.a+(ratio<d.b?d.c:0);break;
                case "暗":
                    foreach(var f in foes)
                        if(f.Alive && Vector3.Distance(f.Pos,t.Pos)<=d.spread && count++<d.c)
                            heal+=Strike(f,d.a)*d.b;
                    break;
                case "金":
                    float actual=Mathf.Min(heal,t.Max-t.hp);
                    float previous=t.shield;
                    t.shield=Mathf.Max(previous,actual*d.a+(heal-actual)*d.b);
                    t.shieldTime=d.effectTime;
                    if(t.shield>previous)t.Changed?.Invoke(t,Change.ShieldGain,t.shield-previous);
                    break;
                case "木":
                    t.regen=d.effectTime;t.regenAmount=heal*d.a;t.regenTick=1;
                    foreach(var a in allies)
                        if(a!=t && a.Alive && a.Ratio<1 && Vector3.Distance(a.Pos,t.Pos)<=d.spread && count++<d.c)
                            a.Heal(heal*d.b);
                    break;
                case "水":if(t!=this)t.cooldown*=1-d.a;break;
                case "火":
                    t.fury=d.effectTime;
                    t.attackRate=d.a*(ratio<d.c?2:1);t.haste=d.b*(ratio<d.c?2:1);
                    break;
                case "土":t.ward=d.effectTime;t.armorRate=d.a;t.reduction=d.b;break;
            }
            t.Heal(heal);
        }
    }
}
