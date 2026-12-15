using System;
using System.Linq;
using System.Collections.Generic;

namespace CosmicKitchen
{
    public partial class StarRun
    {
        bool Has(int slot)=>cards.levels[slot]>0;
        bool Evolved(int slot)=>cards.levels[slot]>=5;
        int Pot(int slot,double factor)=>Math.Max(1,(int)Math.Round(hero.attack*factor*cards.Power(slot)));
        bool Roll(int chance)=>random.Next(100)<chance;
        void Heal(int amount){if(hero.hp>0)hero.hp=Math.Min(maxLife,hero.hp+amount);}
        void Shield(int amount){cards.shield=Math.Min(maxLife/2,cards.shield+amount);}
        int Receive(Fighter attacker,int amount)
        {
            if(cards.steam>0&&amount>0){
                amount=Math.Max(0,amount-cards.steam);
                cards.steam=0;
            }
            if(attacker.weak>0){amount=Math.Max(1,amount*2/3);attacker.weak--;}
            int block=Math.Min(cards.shield,amount);
            cards.shield-=block;amount-=block;
            bool broken=block>0&&cards.shield==0;
            switch(owner.id){
                case "Bobo":
                    if(Has(2)){Hurt(attacker,Pot(2,.12));if(broken||Evolved(2))attacker.weak=1;}
                    if(broken&&Evolved(1)&&cards.guard==0){Shield(Pot(1,.12));cards.guard=1;}
                    break;
                case "Yan":if(broken&&Evolved(2))attacker.burn=2;break;
            }
            hero.hp=Math.Max(0,hero.hp-amount);
            return amount;
        }
        void Hurt(Fighter e,int amount)
        {
            if(e==null||e.hp<=0||amount<=0)return;
            if(e.boss)amount=Protect(e,amount);
            if(e.barrier>0){int absorbed=Math.Min(e.barrier,amount);amount-=absorbed;e.barrier-=absorbed;}
            e.hp=Math.Max(0,e.hp-amount);
        }
        static int Distance(Fighter a,Fighter b)=>Math.Abs(a.row-b.row)+Math.Abs(a.column-b.column);
        void Attack(Turn t,List<Fighter> group)
        {
            Fighter p=t.target;
            string id=owner.id;
            bool a=Has(1),b=Has(2),x=Evolved(0),y=Evolved(1),z=Evolved(2);
            bool main=Has(0)&&Roll(cards.Chance);
            t.cast=main?Arts[0].name:null;
            int before=p.hp;
            bool fire=p.burn>0,marked=p.mark>0,weakened=p.weak>0;
            var others=group.Where(e=>e!=p).OrderBy(e=>Distance(e,p)).ToList();
            Fighter near=others.FirstOrDefault();
            var adjacent=others.Where(e=>Distance(e,p)<=2).ToList();
            cards.actions++;
            if(cards.cooldown>0)cards.cooldown--;
            cards.guard=0;
            switch(id){
                case "Rongqiu":
                    if(a)Shield(Pot(1,y&&cards.actions%3==0?.44:.22));
                    break;
                case "Yan":if(b)Shield(Pot(2,fire?.32:.15));break;
                case "Bobo":if(a)Shield(Pot(1,.23));break;
                case "AuntGu":
                    if(z&&cards.shield>0&&cards.actions%3==0){Heal(cards.shield/2);cards.shield=0;}
                    if(b&&cards.actions%3==0)Shield(Pot(2,.5));
                    if(a&&Roll(32)){
                        int heal=Pot(1,.25);
                        if(y&&hero.hp<maxLife/3&&cards.cooldown==0){heal*=2;cards.cooldown=4;}
                        if(b&&heal+hero.hp>maxLife)Shield(heal+hero.hp-maxLife);
                        Heal(heal);
                    }
                    break;
            }
            if(hero.unit.role==0&&p.kind!=1){
                int impact=p.Damage(hero);
                t.collision=Receive(p,impact);
            }
            int baseHit=hero.Damage(p);
            int damage=main?Math.Max(baseHit,Pot(0,1.55)-p.armor):baseHit;
            if(p.kind==1)damage=p.hp;
            Hurt(p,damage);
            if(main){
                int splash=Pot(0,.73);
                switch(id){
                    case "Motuan":
                        p.weak=Math.Max(1,p.weak);
                        foreach(var e in others.Where(e=>e.row==p.row)){
                            Hurt(e,splash);
                            if(x)e.weak=Math.Max(1,e.weak);
                        }
                        break;
                    case "Rongqiu":
                        Hurt(near,splash);
                        if(x)Hurt(p,splash);
                        break;
                    case "Taoyu":
                        bool single=true;
                        foreach(var e in others.Where(e=>e.column==p.column)){
                            Hurt(e,splash);single=false;
                        }
                        if(x&&single)Hurt(p,splash);
                        break;
                    case "Yan":
                        foreach(var e in group){
                            if(e!=p)Hurt(e,splash);
                            if(e.burn>0){Hurt(e,splash);e.burn=0;}
                            if(x)e.burn=1;
                        }
                        break;
                    case "Bobo":
                        foreach(var e in others.Where(e=>e.row==p.row||cards.shield>0&&Distance(p,e)<=2))Hurt(e,splash);
                        if(x)Hurt(others.Find(e=>Math.Abs(e.row-p.row)==1)??p,splash);
                        break;
                    case "AuntGu":
                        if(x||p.hp==0)cards.steam=Pot(0,x?.25:.16);
                        foreach(var e in group.Where(e=>e.row==p.row)){
                            if(e!=p)Hurt(e,splash);
                            e.weak=x?2:1;
                        }
                        break;
                    case "Jinjin":
                        foreach(var e in others)Hurt(e,splash);
                        if(near==null)Hurt(p,splash);
                        if(x)Hurt(p.hp>0?p:near,splash);
                        break;
                    case "Luma":
                        foreach(var e in group.Where(e=>e==p||Distance(e,p)<=(cards.levels[0]>=3?3:2))){
                            if(e!=p)Hurt(e,splash);
                            if(x&&fire)Hurt(e,splash);
                        }
                        p.burn=cards.levels[0]>=4?4:2;
                        break;
                }
            }
            // One on-hit pass per selected target. Secondary hits never re-enter Attack.
            switch(id){
                case "Motuan":
                    if(a&&cards.actions%3==0){Heal(Pot(1,y&&hero.hp*2<maxLife?.64:.32));t.passive=Arts[1].name;}
                    if(b&&weakened){Hurt(p,Pot(2,.42));if(z)Shield(Pot(2,.2));t.passive=Arts[2].name;}
                    break;
                case "Rongqiu":
                    if(b&&cards.actions%2==0){Hurt(p,Pot(2,.56));if(z)p.weak=1;t.passive=Arts[2].name;}
                    break;
                case "Taoyu":
                    if(a&&(y||p.row-position>=2)){Hurt(p,Pot(1,.25));t.passive=Arts[1].name;}
                    if(b&&cards.actions%3==0){Shield(Pot(2,.42));if(z)Heal(Pot(2,.2));t.passive=Arts[2].name;}
                    break;
                case "Yan":
                    if(a){p.burn=3;if(y&&p.hp==0&&near!=null)near.burn=2;}
                    break;
                case "Jinjin":
                    if(a&&Roll(30)){
                        t.passive=Arts[1].name;
                        Hurt(near??p,Pot(1,near==null?.38:.7));
                        if(y)Hurt(others.Skip(1).FirstOrDefault()??p,Pot(1,.3));
                    }
                    if(b){
                        if(marked)Hurt(p,Pot(2,.53));
                        else if(main){
                            var markedEnemy=others.Find(e=>e.mark>0&&e.hp>0);
                            if(markedEnemy!=null){Hurt(markedEnemy,Pot(2,.53));markedEnemy.mark=0;}
                        }
                        p.mark=!marked?3:z&&p.mark==3?2:0;
                    }
                    break;
                case "Luma":
                    if(a){
                        if(marked){p.burn=3;Hurt(p,Pot(1,.29));if(y&&near!=null)near.mark=1;}
                        p.mark=1;
                    }
                    if(b){
                        foreach(var e in adjacent){Hurt(e,Pot(2,.2));if(fire)e.burn=2;}
                        if(z&&adjacent.Count==0)Hurt(p,Pot(2,.27));
                    }
                    break;
            }
            foreach(var e in group){
                if(e.burn>0){
                    Hurt(e,Pot(id=="Yan"&&a?1:id=="Luma"&&!main?(a?1:2):0,.17));
                    e.burn--;
                }
            }
            t.hit=before-p.hp;
        }
    }
}
