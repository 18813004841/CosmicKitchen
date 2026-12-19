using UnityEngine;

namespace CosmicKitchen
{
    public sealed partial class RestaurantMainScene
    {
        static readonly Color CardFace=Hex(0xfffdf5), Slate=Hex(0x465372),
            Sea=Hex(0x096758), Berry=Hex(0xb03951), Line=Hex(0xe7d2ae);
        int crewPage;
        RecruitResult[] draws;
        int drawIndex;
        Employee lastDraw=>draws[drawIndex].hero;
        void IllustratedCard(UnitSpec unit,float x,float top,float w,float h,Employee employee,int? drawGrade=null){
            Region(unit.card,x,top,w,h,0,0,1,1);
            int grade=drawGrade??(employee==null?0:game.DayGrade(employee));
            DayCardCaption(unit,grade,x,top,w,h);
        }
        float drawTime;
        const float TurnEdge=.26f, DrawReady=.62f;
        const string RecruitArt="Stars/Recruit";
        static readonly Color[] RecruitColors={Hex(0xc5e6ff),Hex(0x69ffdf),Hex(0xe1beff),Hex(0xffdb73),Hex(0xffc3f5)};
        bool DrawSummary=>drawIndex==draws.Length;
        void ShowRecruit(int index)
        {
            drawTime=0;
            drawIndex=index;
            if(draws.Length>1)
                while(!DrawSummary && !draws[drawIndex].Spotlight)drawIndex++;
        }
        int DrawGrade=>draws[drawIndex].grade;
        void AdvanceRecruit(float dt)
        {
            float previous=drawTime;
            drawTime+=dt;
            if(DrawSummary)return;
            if(previous<TurnEdge && drawTime>=TurnEdge)Sound(DrawGrade>=2?3:2);
            if(draws.Length>1 && drawTime>=1.55f)ShowRecruit(drawIndex+1);
        }
        static float RevealEase(float p)
        {
            p=Mathf.Clamp(p,0,1);
            return p*p*(3-2*p);
        }
        void RecruitOpacity(float alpha)
        {
            ui.cardOpacity=alpha;
        }
        void Glint(float x,float y,float size)
        {
            if(size>2)Image(RecruitArt+"Spark",x,y,size,size);
        }
        void RecruitBurst(int quality,float cy,float age)
        {
            if(age<0)return;
            float p=Mathf.Min(1,age/.65f),travel=p*(2-p);
            float pulse=(float)System.Math.Sin(age*2.6);
            float halo=780+quality*78+30*pulse+250*(1-p);
            RecruitOpacity(quality==4?.34f:.21f+quality*.08f+.44f*(1-p));
            Image(RecruitArt+"Halo",360,cy-halo/2,halo,halo);
            if(quality==4){
                float ring=744+15*pulse;
                RecruitOpacity(.82f);
                Image(RecruitArt+"Prism",360,cy-ring/2,ring,ring);
                if(p<1 && !economyMode){
                    float shock=270+1230*travel;
                    RecruitOpacity(1-p);
                    Image(RecruitArt+"Prism",360,cy-shock/2,shock,shock);
                }
            }
            RecruitOpacity(1);
            int count=(economyMode?6:12)+quality*(economyMode?2:5);
            for(int i=0;i<count;i++)
            {
                double angle=i*2.39996+age*.09;
                float radius=110+travel*(154+i*47%143);
                float x=360+radius*(float)System.Math.Cos(angle);
                float y=cy+radius*1.23f*(float)System.Math.Sin(angle);
                float blink=.5f+.5f*(float)System.Math.Sin(i*4+age*4);
                Glint(x,y,(1-p)*(42+quality*9)+(10+i%4*7)*blink);
            }
        }
        void RecruitFace(float cy,float scale,float turn,float age)
        {
            var unit=lastDraw.spec;
            int q=DrawGrade;
            Color accent=RecruitColors[q];
            float top=cy-300*scale,w=420*scale*turn;
            if(!string.IsNullOrEmpty(unit.card)){
                IllustratedCard(unit,360-w/2,top,w,600*scale,lastDraw,q);
            }else{
                Region(RecruitArt+q,360-w/2,top,w,600*scale,0,0,1,1);
                // Square portraits share the frame's horizontal foreshortening.
                float size=(unit.skin<5?357:310)*scale;
                float bob=q<2?0:4*(float)System.Math.Sin(age*3);
                Region(Portrait(unit),360-size*turn/2,cy-42*scale-size/2+bob,size*turn,size,0,0,1,1);
                float alpha=RevealEase((age-.11f)/.14f);
                if(alpha>0)
                {
                    RecruitOpacity(alpha);
                    Text(200,top+11*scale,320,54,game.rules.qualityNames[q],32,accent);
                    Text(180,top+456*scale,360,62,unit.name,39,Cream);
                    Text(180,top+528*scale,360,42,game.rules.jobs[unit.role].name,23,accent);
                    RecruitOpacity(1);
                }
            }
            if(q<2)return;
            // Two light points chase each other around the foil trim.
            float phase=(age*650)%2040;
            for(int i=0;i<2;i++)
            {
                float d=(phase+i*1020)%2040;
                float x=d<420?d:d<1020?420:d<1440?1440-d:0;
                float y=d<420?0:d<1020?d-420:d<1440?600:2040-d;
                Glint(360+(x-210)*scale*turn,top+y*scale,46+q*9);
            }
        }
        void RevealArt(string status=null)
        {
            int points=draws[drawIndex].points;
            float t=drawTime,mid=height*.5f,age=t-TurnEdge;
            int q=DrawGrade;
            float rise=RevealEase(t/.24f);
            float turn=Mathf.Max(.012f,(float)System.Math.Abs(System.Math.Sin(Mathf.Clamp(age/.20f,-1,1)*System.Math.PI*.5)));
            float kick=RevealEase(age/.18f)*(1-RevealEase((age-.18f)/.18f));
            float scale=.32f+.68f*rise+.055f*kick;
            float cy=mid-46-103*(1-rise)-10*kick;
            Region(RecruitArt+"Sky",0,0,720,height,0,0,1,1);
            RecruitBurst(q,cy,age);
            if(age<0)Region(RecruitArt+"Back",360-210*scale*turn,cy-300*scale,420*scale*turn,600*scale,0,0,1,1);
            else RecruitFace(cy,scale,turn,age);

            float flash=1-Mathf.Min(1,System.Math.Abs(age-.035f)/.16f);
            if(flash>0)
            {
                RecruitOpacity(flash*flash);
                Region(RecruitArt+"Spark",0,cy-410,720,820,0,0,1,1);
                RecruitOpacity(1);
            }
            float title=RevealEase((age-.12f)/.20f);
            if(title>0)
            {
                RecruitOpacity(title);
                Text(0,mid-458+20*(1-title),720,80,points>0?"英雄碎片 +"+points:"新英雄加入！",42,RecruitColors[q]);
                Glint(163,mid-418,45);Glint(557,mid-418,45);
                Text(0,mid+269,720,52,status??(points>0?"已转为该英雄专属碎片":"已加入英雄库"),24,Cream);
                RecruitOpacity(1);
            }
        }
        void HeroCard(UnitSpec unit,float x,float top,float w,Employee employee)
        {
            float height=w*600/420;
            if(!string.IsNullOrEmpty(unit.card)){
                IllustratedCard(unit,x,top,w,height,employee);
                return;
            }
            int q=unit.quality;
            Region(RecruitArt+q,x,top,w,height,0,0,1,1);
            float size=w*(unit.skin<5?.85f:.74f);
            Region(Portrait(unit),x+(w-size)/2,top+height*.43f-size/2,size,size,0,0,1,1);
            int font=(int)(w*.095f);
            Text(x,top+height*.018f,w,height*.09f,game.rules.qualityNames[q],font,RecruitColors[q]);
            Text(x,top+height*.755f,w,height*.11f,unit.name,font+3,Cream);
            Text(x,top+height*.874f,w,height*.075f,game.rules.jobs[unit.role].name,font-1,RecruitColors[q]);
        }
        readonly System.Collections.Generic.List<Employee> dormResidents=new System.Collections.Generic.List<Employee>();
        System.Collections.Generic.List<Employee> Residents()
        {
            // Keep the catalogue order, but only recruited employees occupy a slot.
            dormResidents.Clear();
            foreach(var unit in game.rules.units){
                if(unit.monster)continue;
                foreach(var hero in game.roster)
                    if(hero?.spec!=null && hero.id==unit.id) { dormResidents.Add(hero); break; }
            }
            return dormResidents;
        }
        void RecruitBalance(float mid)
        {
            bool shortfall=game.coins<(long)game.DrawPrice*draws.Length;
            Text(0,mid+318,720,44,"剩余 "+game.coins+" 金币"+(shortfall?"   ·   金币不足":""),21,Gold);
        }
    }
}
