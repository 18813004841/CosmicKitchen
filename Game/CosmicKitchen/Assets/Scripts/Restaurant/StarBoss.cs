using System;
using System.Linq;
using System.Collections.Generic;

namespace CosmicKitchen
{
    public partial class StarRun
    {
        public string Warning
        {
            get{
                var c=cards;
                if(c.timer<=0)return "";
                return Art.Bosses[Level.boss][c.move]+" · "+c.timer+" 次出手  "+Hint();
            }
        }
        string Hint()
        {
            switch(Level.boss){
                case "Gate2":return new[]{"阻止孵化","驱散毒雾","清除幼体"}[cards.move];
                case "Gate5":return new[]{"击破反冲","破蚌移盾","夺取治疗"}[cards.move];
                case "Gate8":return new[]{"防止灼烧","击破解火","阻止引爆"}[cards.move];
                case "Gate10":return new[]{"夺取护盾","阻止蓄能","每颗减半"}[cards.move];
                case "Gate9":return cards.move==1?"击破任意星标":"打断射击";
                default:return "击破亮标";
            }
        }
        static readonly Dictionary<string,string[]> FocusNames=new Dictionary<string,string[]>{
            {"Gate1",new[]{"落石","石卫","甲片"}},{"Gate2",new[]{"孢子囊","毒蕈","幼体"}},
            {"Gate3",new[]{"信标","星环","僚机"}},{"Gate4",new[]{"油锅","火精","排气阀"}},
            {"Gate5",new[]{"潮珠","护潮蚌","泉眼"}},{"Gate6",new[]{"光镜","冰隼","冰镜"}},
            {"Gate7",new[]{"晶柱","镜晶","碎晶"}},{"Gate8",new[]{"火种","影偶","引信"}},
            {"Gate9",new[]{"瞄准器","星标","弩机"}},{"Gate10",new[]{"星核","引力井","核心"}}
        };
        int Protect(Fighter boss,int damage)
        {
            if(boss.age>0)damage+=damage/3;
            foreach(var e in enemies){
                if(e.kind==0||e.hp<=0)continue;
                switch(e.label){
                    case "石卫":case "晶柱":case "冰镜":case "冰隼":damage=Math.Max(1,damage*2/3);break;
                    case "镜晶":cards.reserve=Math.Min(boss.attack,cards.reserve+damage/3);break;
                }
            }
            return damage;
        }
        void Spawn(Fighter boss,string title,int col,bool fighter)
        {
            enemies.Add(new Fighter{
                unit=boss.unit,kind=fighter?2:1,label=title,column=col,row=position+3,
                hp=Math.Max(2,BossLife()/(fighter?6:10)),attack=fighter?Math.Max(1,boss.attack/2):0
            });
        }
        void Telegraph(Fighter boss)
        {
            var c=cards;
            if(c.timer>0||c.rest>0||boss.hp==0||!Visible(boss))return;
            int move=(BossSkills-1+c.sequence++)%BossSkills;
            if(Level.boss=="Gate2"&&BossSkills==3&&enemies.Any(e=>e.label=="幼体"&&e.hp>0))move=2;
            string title=FocusNames[Level.boss][move];
            if(title=="幼体"&&!enemies.Any(e=>e.hp>0&&e.label=="幼体")){move=0;title="孢子囊";}
            if(title=="泉眼"&&c.used){move=0;title="潮珠";}
            if(title=="核心"&&(boss.hp>BossLife()/2||c.used)){move=0;title="星核";}
            bool dual=title=="核心"||title=="碎晶"||title=="星标"||title=="冰镜"||title=="弩机";
            var cols=new[]{0,4}.Where(k=>!enemies.Any(e=>e.hp>0&&e.row==position+3&&e.column==k)).ToList();
            if(title!="幼体"&&cols.Count<(dual?2:1)){c.sequence--;return;}
            c.move=move;c.reserve=0;
            c.timer=dual||title=="潮珠"||title=="星环"?2:1;
            if(title=="幼体")return;
            bool fighter=title=="石卫"||title=="僚机"||title=="火精"||title=="冰隼"||title=="影偶"||title=="弩机";
            Spawn(boss,title,cols[0],fighter);
            if(dual)Spawn(boss,title=="冰镜"?"光镜":title,cols[1],fighter);
            if(title=="护潮蚌")boss.barrier=boss.hp/4;
        }
        // Show the direct damage before shields. Status, minion and collision damage are separate.
        int CastDamage(string title,int raw,int count,int burn)
        {
            if(count==0)return 0;
            switch(title){
                case "油锅":return raw*(1+cards.heat);
                case "排气阀":return raw*(2+cards.heat);
                case "镜晶":return raw+cards.reserve;
                case "引信":return raw*(1+burn);
                case "核心":return raw*count*(1+cards.heat);
                case "冰镜":return enemies.Any(e=>e.hp>0&&e.label=="光镜")?raw*2:raw/2;
                case "碎晶":case "弩机":return raw*count;
                case "僚机":return raw;
                case "落石":case "甲片":case "信标":case "星环":case "潮珠":
                case "光镜":case "瞄准器":case "星标":return raw*2;
                default:return 0;
            }
        }
        public int IncomingSkill
        {
            get{
                if(cards.timer<=0)return 0;
                var boss=enemies.Find(e=>e.boss);
                int count=enemies.Count(e=>e.kind>0&&e.hp>0);
                return CastDamage(FocusNames[Level.boss][cards.move],boss.Damage(hero),count,
                    Math.Max(0,hero.burn-cards.timer));
            }
        }
        void EnemyPhase(Turn t,Fighter boss)
        {
            var c=cards;
            foreach(var e in enemies.Where(Threat).ToArray()){
                if(hero.hp<=0||boss.hp<=0)break;
                if(e.boss&&c.timer>0||e.label=="弩机")continue;
                if(e.boss&&c.rest>0)c.rest--;
                t.attacks.Add(e);
                t.incoming.Add(Receive(e,e.Damage(hero)));
            }
            if(hero.hp<=0||!Visible(boss))return;
            if(boss.age>0)boss.age--;
            if(hero.burn>0){hero.burn--;Receive(boss,Math.Max(1,boss.attack/5));}
            if(hero.poison>0){hero.poison--;Receive(boss,Math.Max(1,boss.attack/6));}
            if(c.timer<=0||hero.hp<=0)return;
            int count=enemies.Count(e=>e.kind!=0&&e.hp>0);
            string title=FocusNames[Level.boss][c.move];
            int raw=boss.Damage(hero);
            if(title=="影偶"&&t.target.label==title)Hurt(boss,t.hit/2);
            bool bothBroken=count==0;
            if(title=="星标"&&count==1)count=0;
            if(--c.timer>0&&count>0)return;
            int hit=CastDamage(title,raw,count,hero.burn);
            if(count==0){
                switch(title){
                    case "甲片":case "引力井":boss.age=1;c.heat=0;break;
                    case "潮珠":Hurt(boss,raw*(1+c.timer));break;
                    case "星标":if(bothBroken)Hurt(boss,raw);break;
                    case "星环":case "光镜":case "油锅":Hurt(boss,raw);break;
                    case "镜晶":Hurt(boss,c.reserve);break;
                    case "星核":Shield(raw);break;
                    case "影偶":hero.burn=0;break;
                    case "排气阀":c.heat=0;break;
                    case "泉眼":Heal(raw);c.used=true;break;
                }
            }else{
                switch(title){
                    case "孢子囊":
                        var egg=enemies.First(e=>e.label==title&&e.hp>0);
                        egg.kind=2;egg.label="幼体";egg.attack=Math.Max(1,boss.attack/2);
                        c.timer=0;c.rest=1;return;
                    case "毒蕈":hero.poison=2;break;
                    case "幼体":boss.hp=Math.Min(BossLife(),boss.hp+raw);break;
                    case "火精":c.heat=Math.Min(3,c.heat+1);break;
                    case "油锅":hero.burn=2;break;
                    case "排气阀":c.heat=0;break;
                    case "泉眼":boss.hp=Math.Min(BossLife(),boss.hp+2*raw);c.used=true;break;
                    case "火种":hero.burn=4;break;
                    case "引信":hero.burn=0;break;
                    case "星核":boss.barrier=raw;break;
                    case "引力井":c.heat=1;break;
                }
            }
            if(title=="核心")c.used=true;
            if(title=="护潮蚌")boss.barrier=0;
            if(hit>0&&boss.hp>0){t.attacks.Add(boss);t.incoming.Add(Receive(boss,hit));}
            foreach(var e in enemies)if(e.kind!=0)e.hp=0;
            c.rest=1;c.timer=0;
        }
    }
}
