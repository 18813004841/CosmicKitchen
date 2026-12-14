using System;
using System.Collections.Generic;
using System.Linq;

namespace CosmicKitchen
{
    [Serializable]
    public class GroundBook
    {
        public int row,column;
    }

    [Serializable]
    public class Draft
    {
        // 0..2 are hero arts, 3..6 are attack, armor, life and trigger chance.
        public int[] levels=new int[7], options=new int[0], windows=new int[0];
        public int coins,rift;
        public int books; // Legacy inventory, converted on restore.
        public List<GroundBook> drops=new List<GroundBook>();
        public bool inRift;
        public int kills, picks, total, baseAttack, baseLife;
        public int steam, shield, energy, cooldown, guard, actions, streak, rockArmor;
        public bool blocked,used;
        public int timer, sequence, move, heat, reserve, rest;
        public int Chance=>Math.Min(60,25+levels[6]*5);
        public double Power(int slot)
        {
            int l=levels[slot];
            if(l==0)return 0;
            double factor=1+.18*Math.Min(4,l-1);
            for(int i=1;i<=l-5;i++)factor+=.172/i;
            return factor;
        }
    }

    public partial class StarRun
    {
        public Draft cards=new Draft();
        public bool Choosing=>cards.options.Length==3;
        public Art[] Arts=>Art.Heroes[owner.id];
        public int BossSkills=>Math.Min(3,Cycle+(stage%10==0||stage%10>=8?3:stage%10>=4?2:1));
        int BossLife()
        {
            if(Cycle==0)return Level.life;
            int final=config.stages.Last().life;
            int start=(int)Math.Ceiling(.75*(final+final*(Cycle-1)*config.loopGrowth/100));
            return start+(int)Math.Round((Scale(final)-start)*((stage-1)%10)/9d);
        }
        void BeginDraft()
        {
            cards.drops.Clear();
            cards.kills=cards.picks=0;
            int n=Level.enemies.Length;
            var windows=new List<int>{random.Next(3,6),random.Next(n/3,n/2+1)};
            if(random.Next(2)==1)windows.Add(random.Next(n*3/5,n*4/5+1));
            cards.windows=windows.ToArray();
            cards.rift=random.Next(4,Gate-5);
        }
        public GroundBook NearbyBook=>InRift?null:cards.drops.Find(b=>b.row>=position&&b.row<=position+Horizon);
        void DropBook(Fighter victim,Turn turn)
        {
            cards.kills++;
            if(cards.picks>=cards.windows.Length||cards.kills<cards.windows[cards.picks])return;
            cards.picks++;
            cards.drops.Add(new GroundBook{row=victim.row,column=victim.column});
            turn.books++;
        }
        public int Price(int id)=>id>=3&&id<=5?8:28+3*cards.levels[id];
        public bool SkipBook()
        {
            if(!Choosing)return false;
            cards.options=new int[0];
            return true;
        }
        public bool OpenBook()=>OpenBook(NearbyBook);
        public bool OpenBook(GroundBook book)
        {
            if(ended||waiting||Choosing||InRift||book==null||book.row<position||book.row>position+Horizon||!cards.drops.Remove(book))return false;
            var offer=new List<int>();
            var pool=new List<int>{3,4,5};
            offer.Add(pool[random.Next(pool.Count)]);
            pool.Remove(offer[0]);
            if(cards.levels[0]==0)offer.Add(0);else pool.Add(0);
            for(int i=1;i<=Math.Min(2,owner.rank);i++)pool.Add(i);
            if(cards.levels[0]>0&&cards.Chance<60)pool.Add(6);
            while(offer.Count<3){
                int i=random.Next(pool.Count);
                offer.Add(pool[i]);pool.RemoveAt(i);
            }
            for(int i=2;i>0;i--){
                int j=random.Next(i+1),tmp=offer[i];
                offer[i]=offer[j];offer[j]=tmp;
            }
            cards.options=offer.ToArray();
            return true;
        }
        public bool PickCard(int index)
        {
            if(!Choosing||ended||waiting||index<0||index>2)return false;
            int id=cards.options[index],price=Price(id);
            if(cards.coins<price)return false;
            cards.coins-=price;
            int l=++cards.levels[id];
            if(id==3)hero.attack+=(cards.baseAttack*l+5)/10-(cards.baseAttack*(l-1)+5)/10;
            if(id==4)hero.armor++;
            if(id==1&&owner.id=="Meteor"){
                int bonus=Math.Max(1,(int)Math.Ceiling(cards.baseAttack*.06*cards.Power(1)));
                hero.armor+=bonus-cards.rockArmor;cards.rockArmor=bonus;
            }
            if(id==5){
                int limit=cards.baseLife+(cards.baseLife*12*l+50)/100;
                hero.hp+=limit-maxLife;maxLife=limit;
            }
            cards.total++;
            cards.options=new int[0];
            return true;
        }
        public string CardTitle(int id)
        {
            int level=cards.levels[id];
            if(id>=3)return new[]{"攻击强化","防御强化","生命强化","主攻触发率"}[id-3];
            return Arts[id].name+"  "+(level==0?"新技能":level==4?"进化  Lv.5":"Lv."+level+" → "+(level+1));
        }
        public string CardEffect(int id)
        {
            int l=cards.levels[id];
            switch(id){
                case 3:return "攻击  "+hero.attack+" → "+(hero.attack+(cards.baseAttack*(l+1)+5)/10-(cards.baseAttack*l+5)/10);
                case 4:return "防御  "+hero.armor+" → "+(hero.armor+1);
                case 5:return "生命上限  "+maxLife+" → "+(cards.baseLife+(cards.baseLife*12*(l+1)+50)/100)+"，回复相同增量";
                case 6:return Arts[0].name+"  "+cards.Chance+"% → "+(cards.Chance+5)+"%";
                default:return l>0&&l<4?"强化  ·  "+Arts[id].effect:l==4?Arts[id].evolution:l>=5?"进化后强化  ·  基础效果提升 "+(100d/(l-4)/10).ToString("0.#")+"%":Arts[id].effect;
            }
        }
        // Used by deterministic simulation and build validation only.
        public void SimulateAction()
        {
            if(round>stage*1000)throw new InvalidOperationException("Battle exceeded turn limit");
            if(OpenBook())return;
            if(Choosing){
                int primary=Array.IndexOf(cards.options,0);
                if(!PickCard(primary)&&!PickCard(Array.FindIndex(cards.options,i=>Price(i)<=cards.coins)))SkipBook();
            }else if(Act(enemies.Find(Visible))==null)throw new InvalidOperationException("No progress");
        }
    }
}
