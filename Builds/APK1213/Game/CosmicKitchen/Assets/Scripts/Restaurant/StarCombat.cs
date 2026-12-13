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
        bool immune;
        int Receive(Fighter attacker,int amount)
        {
            if(immune)return 0;
            if(cards.steam>0&&amount>0){
                amount=Math.Max(0,amount-cards.steam);
                cards.steam=0;
            }
            if(attacker.weak>0){amount=Math.Max(1,amount*2/3-(owner.id=="Aurora"?Pot(1,.05):0));attacker.weak--;}
            bool frost=owner.id=="Aurora"&&Has(2)&&cards.guard>0&&(attacker.unit.role!=0||Evolved(2));
            if(frost){
                cards.guard=0;amount=Math.Max(1,amount-Pot(2,.15));
                if(attacker.mark>0)Hurt(attacker,Pot(2,.25));
            }
            int block=Math.Min(cards.shield,amount);
            cards.shield-=block;amount-=block;
            bool broken=block>0&&cards.shield==0;
            switch(owner.id){
                case "Bobo":
                    if(Has(2)){Hurt(attacker,Pot(2,.12));if(broken||Evolved(2))attacker.weak=1;}
                    if(broken&&Evolved(1)&&cards.guard==0){Shield(Pot(1,.12));cards.guard=1;}
                    break;
                case "Yan":if(broken&&Evolved(2))attacker.burn=2;break;
                case "Crystal":
                    if(Has(2))cards.energy=Math.Min(4,cards.energy+1);
                    if(block>0&&Evolved(1)&&cards.guard==0){Hurt(attacker,Pot(1,.2));cards.guard=1;}
                    break;
                case "Core":
                    if(Evolved(2)&&block>0)Shield(block/3);
                    break;
                case "Tide":
                    if(broken&&Evolved(2))attacker.weak=1;
                    break;
                case "Meteor":
                    if(cards.guard>0){amount=Math.Max(0,amount-Pot(2,.2));cards.guard--;}
                    break;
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
            bool fire=p.burn>0,toxic=p.poison>0,marked=p.mark>0;
            var others=group.Where(e=>e!=p).OrderBy(e=>Distance(e,p)).ToList();
            Fighter near=others.FirstOrDefault();
            if(id=="Core"&&cards.streak==1){Hurt(p,Pot(1,.5));cards.streak=0;}
            var adjacent=others.Where(e=>Distance(e,p)<=2).ToList();
            int fracture=p.fracture;p.fracture=0;
            foreach(var e in group)if(e.aftershock>0){Hurt(e,e.aftershock);e.aftershock=0;}
            cards.actions++;
            immune=false;
            if(cards.cooldown>0)cards.cooldown--;
            if(id!="Meteor")cards.guard=0;
            switch(id){
                case "Yan":if(b)Shield(Pot(2,fire?.32:.15));break;
                case "Bobo":if(a)Shield(Pot(1,.23));break;
                case "Meteor":
                    if(b&&cards.cooldown==0&&Roll(Math.Min(32,18+2*cards.levels[2]))){immune=true;cards.cooldown=4;if(z)cards.guard=2;}
                    break;
                case "Crystal":
                    if(a)Shield(Pot(1,.18));
                    if(b&&cards.energy>0)Shield(Pot(2,.05*cards.energy));
                    break;
                case "Core":if(b)Shield(Pot(2,.15+.05*cards.energy));break;
                case "Aurora":if(b)cards.guard=1;break;
                case "Tide":if(b)Shield(Pot(2,marked?.3:.14));break;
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
                if(id=="Meteor"&&a&&!cards.blocked){cards.blocked=true;if(y)Shield(impact);impact=0;}
                t.collision=Receive(p,impact);
            }
            t.immune=immune;
            int baseHit=hero.Damage(p);
            int damage=main?Math.Max(baseHit,Pot(0,1.55)-p.armor):baseHit;
            bool crit=false;
            if(id=="Galaxy"&&a){
                crit=Roll(Math.Min(75,22+cards.streak*8));
                if(crit){damage+=Pot(1,.55+.14*(p.row-position));cards.streak=0;}
                else if(y)cards.streak++;
            }
            if(id=="Orbit"&&a){
                cards.streak=marked?Math.Min(5,cards.streak+1):0;
                crit=Roll(12+cards.streak*9);
                if(crit)damage+=Pot(1,.8);
            }
            if(id=="Meteor"&&main)damage+=hero.armor;
            if(id=="Core"&&a)damage+=Pot(1,.07*cards.energy);
            if(id=="Crystal"&&z&&cards.energy==4)Shield(Pot(2,.3));
            if(fracture>0)damage+=Math.Min(p.armor,Pot(1,.2));
            if(p.kind==1)damage=p.hp;
            Hurt(p,damage);
            if(main){
                int splash=Pot(0,.73);
                switch(id){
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
                    case "Meteor":
                        foreach(var e in adjacent)Hurt(e,splash);
                        if(x){p.aftershock=splash;foreach(var e in adjacent)e.aftershock=splash/2;}
                        break;
                    case "Lava":
                    case "AuntGu":
                        if(id=="AuntGu"&&(x||p.hp==0))cards.steam=Pot(0,x?.25:.16);
                        foreach(var e in group.Where(e=>e.row==p.row)){
                            if(e!=p)Hurt(e,splash);
                            if(id=="Lava")e.mark=x?4:2;else e.weak=x?2:1;
                        }
                        break;
                    case "Crystal":
                    case "Core":
                    case "Jinjin":
                        foreach(var e in others)Hurt(e,splash);
                        if(near==null&&id=="Jinjin")Hurt(p,splash);
                        if(id!="Jinjin"&&cards.energy>0){Hurt(p,Pot(0,.23*cards.energy));cards.energy=0;}
                        if(x)Hurt(id=="Core"?group.Where(e=>e.hp>0).OrderBy(e=>e.hp).FirstOrDefault():p.hp>0?p:near,splash);
                        break;
                    case "Orbit":Hurt(near??p,splash);if(x)Hurt(p,splash);break;
                    case "Aurora":
                    case "Galaxy":
                        foreach(var e in others.Where(e=>e.column==p.column||id=="Aurora"&&(marked&&Math.Abs(e.column-p.column)==1||x&&e.row==p.row))){
                            Hurt(e,splash);if(id=="Galaxy")splash=Math.Max(1,splash*4/5);
                        }
                        if(x&&id=="Galaxy")Hurt(p,splash);
                        break;
                    case "Luma":
                    case "Spore":
                    case "Void":
                        foreach(var e in group.Where(e=>e==p||Distance(e,p)<=(id=="Luma"&&cards.levels[0]>=3?3:2))){
                            if(e!=p)Hurt(e,splash);
                            if(id=="Luma"&&x&&fire)Hurt(e,splash);
                            if(id=="Spore"){if(x&&e.poison>0)Hurt(e,splash/2);e.poison=3;}
                            if(id=="Void"){e.link=3;if(near==null)Hurt(e,splash);}
                        }
                        if(id=="Luma")p.burn=cards.levels[0]>=4?4:2;
                        break;
                    case "Tide":
                        foreach(var e in group.Where(e=>Math.Abs(e.row-p.row)<=(marked?1:0))){
                            if(e!=p)Hurt(e,splash);
                            if(x)Hurt(e,splash/2);
                        }
                        break;
                }
            }
            // One on-hit pass per selected target. Secondary hits never re-enter Attack.
            switch(id){
                case "Yan":
                    if(a){p.burn=3;if(y&&p.hp==0&&near!=null)near.burn=2;}
                    break;
                case "Lava":
                    if(x&&marked){p.burn=3;Hurt(p,Pot(0,.21));}
                    if(a&&++cards.energy>=3){p.burn=3;Hurt(p,Pot(1,.12));cards.energy=0;if(y&&near!=null)near.burn=2;}
                    if(b&&(cards.actions%3==0||p.burn>0&&p.mark>0)){
                        Hurt(p,Pot(2,.35));p.burn=2;
                        if(p.mark>0){foreach(var e in adjacent)e.burn=2;p.mark=0;}
                        if(z)Hurt(p,Pot(2,.18));
                    }
                    break;
                case "Core":
                    if(a){
                        cards.energy=Math.Min(4,cards.energy+(p.hp==0?2:1));
                        if(y&&cards.energy==4)cards.streak=1;
                    }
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
                case "Orbit":
                    if(a){
                        foreach(var e in others)e.mark=0;
                        if(y&&p.hp==0&&near!=null)near.mark=1;
                        p.mark=1;
                    }
                    if(b&&(cards.actions%3==0||crit)){
                        Hurt(p,Pot(2,.55));if(z)Hurt(near??p,Pot(2,.3));
                    }
                    break;
                case "Aurora":if(a){p.weak=1;p.mark=2;if(y&&marked)p.fracture=1;}break;
                case "Galaxy":
                    if(b){
                        var last=others.Find(e=>e.link>0);
                        if(last!=null){
                            Hurt(last,Pot(2,crit?.85:.43));
                            if(z)Hurt(p,Pot(2,.22));
                        }else if(z&&near==null)Hurt(p,Pot(2,.23));
                        p.link=3;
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
                case "Spore":
                    if(a){p.poison=3;if(toxic||y&&group.Any(e=>e.poison>0))Heal(Pot(1,.13));}
                    if(b){
                        var dead=group.Find(e=>e.hp==0&&e.kind==0);
                        if(dead!=null||z&&toxic&&cards.actions%3==0)
                            foreach(var e in group.Where(e=>e.hp>0&&Distance(e,dead??p)<=2)){
                                e.poison=3;Hurt(e,Pot(2,(dead??p).poison>0?.37:.2));
                            }
                    }
                    break;
                case "Tide":
                    if(a){
                        if(marked){Hurt(p,Pot(1,.32));if(y)Hurt(near??p,Pot(1,.24));}
                        p.mark=1;
                    }
                    break;
                case "Void":
                    if(a&&Roll(35)){p.spread=false;p.burn=fire&&y?4:2;if(y&&fire)Hurt(p,Pot(1,.26));}
                    if(b&&cards.actions%3==0){p.spread=false;p.burn=z&&near==null?4:2;}
                    if(b&&group.Any(e=>e.link>0&&e.burn>0&&!e.spread)){
                        foreach(var e in group.Where(e=>e.link>0&&e.burn==0)){
                            t.passive=Arts[2].name;e.burn=2;e.spread=true;if(z)Hurt(e,Pot(2,.19));
                        }
                    }
                    break;
            }
            foreach(var e in group){
                if(e.burn>0){
                    Hurt(e,Pot(id=="Yan"&&a?1:id=="Void"?(b?2:1):id=="Luma"&&!main?(a?1:2):id=="Lava"?(a?1:2):0,.17));
                    if(--e.burn==0)e.spread=false;
                }
                if(e.poison>0){Hurt(e,Pot(a?1:0,.15));e.poison--;}
                if(e.link>0&&--e.link==0&&x&&id=="Void")Hurt(e,Pot(0,.42));
                if(id=="Lava"&&e.mark>0)e.mark--;
            }
            t.hit=before-p.hp;
        }
    }
}
