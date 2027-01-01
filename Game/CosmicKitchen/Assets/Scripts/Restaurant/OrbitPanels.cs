using UnityEngine;

namespace CosmicKitchen
{
    public sealed partial class RestaurantMainScene
    {
        static readonly Color Slate=Hex(0x465372), Sea=Hex(0x096758);
        int crewPage;
        RecruitResult[] draws;
        int drawIndex, batchFocus;
        Employee lastDraw=>draws[drawIndex].hero;
        void IllustratedCard(UnitSpec unit,float x,float top,float w,float h,Employee employee,int? drawGrade=null){
            var art=CardPortrait(unit,out var uv);
            ui.Picture(Texture(art),uv,x,top,w,h);
            int grade=drawGrade??(employee==null?0:game.DayGrade(employee));
            DayCardCaption(unit,grade,x,top,w,h);
        }
        // Both sheets use the lobby staff order. Inset the edges to avoid mip bleed.
        const string SpringCardsA="Stars/RecruitSpringA", SpringCardsB="Stars/RecruitSpringB";
        static string CardPortrait(UnitSpec unit,out Rect uv,bool reveal=false)
        {
            if(!SpringFestival)
            {
                uv=reveal ? new Rect(.155f,.205f,.69f,.69f) : new Rect(0,0,1,1);
                return unit.card;
            }
            int slot=unit.id switch {
                "Luma"=>0, "Yan"=>1, "Jinjin"=>2, "Bobo"=>3,
                "AuntGu"=>4, "Motuan"=>5, "Rongqiu"=>6, "Taoyu"=>7,
                _=>throw new System.ArgumentException("Missing festival card: "+unit.id)
            };
            uv=new Rect((slot%2)*.5f+.007f,(1-(slot/2)%2)*.5f+.005f,.486f,.49f);
            return slot<4 ? SpringCardsA : SpringCardsB;
        }

        void SpringCardBust(UnitSpec unit,float x,float y,float w,float h)
        {
            var art=CardPortrait(unit,out var uv);
            float crop=uv.width*(5f/7f)*h/w;
            uv.y=uv.yMax-crop;
            uv.height=crop;
            ui.Picture(Texture(art),uv,x,y,w,h);
        }

        float drawTime;
        const float DrawReady=.77f, TurnEdge=DrawReady*.57f;
        const string RecruitArt="Stars/Recruit";
        public static string RecruitCardBack => SpringFestival ? RecruitArt+"SpringBack" : RecruitArt+"Back";
        static readonly Color[] RecruitColors={Hex(0xc5e6ff),Hex(0x69ffdf),Hex(0xe1beff),Hex(0xffdb73),Hex(0xffc3f5)};
        bool DrawSummary=>drawIndex==draws.Length;
        void ShowRecruit(int index)
        {
            drawTime=0;
            drawIndex=index;
            batchFocus=-1;
            if(draws.Length>1)
                while(!DrawSummary && draws[drawIndex].points>0)drawIndex++;
        }
        int DrawGrade=>draws[drawIndex].grade;
        void AdvanceRecruit(float dt)
        {
            float previous=drawTime;
            drawTime+=dt;
            if(DrawSummary)return;
            if(previous<TurnEdge && drawTime>=TurnEdge)PlayCue(DrawGrade>=2?Cue.Recipe:Cue.Coin);
            if(draws.Length>1 && drawTime>=3f)ShowRecruit(drawIndex+1);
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
        RenderTexture recruitRoom;
        bool refreshRecruitRoom;
        void DrawRecruitRoom()
        {
            // Capture the world camera only. The screen-space UI must stay sharp.
            float full=height+topInset+BottomInset;
            int rows=Mathf.RoundToInt(full/8);
            if(recruitRoom && recruitRoom.height!=rows) { Destroy(recruitRoom); recruitRoom=null; }
            if(!recruitRoom)
                recruitRoom=new RenderTexture(90,rows,16){filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            if(refreshRecruitRoom || !recruitRoom.IsCreated())
            {
                var previous=mainCamera.targetTexture;
                var active=RenderTexture.active;
                try
                {
                    mainCamera.targetTexture=recruitRoom;
                    mainCamera.Render();
                    refreshRecruitRoom=false;
                }
                finally
                {
                    mainCamera.targetTexture=previous;
                    RenderTexture.active=active;
                }
            }
            ui.Backdrop(recruitRoom,new Rect(0,-topInset,720,full),Color.white);
            ui.cardOpacity=QualitySettings.activeColorSpace==ColorSpace.Linear?.86f:.69f;
            DrawScrim(Hex(0x08232e));
            ui.cardOpacity=1;
        }

        void RevealArt(string status=null,string progress=null)
        {
            DrawRecruitRoom();
            SpringHeader(42);
            var result=draws[drawIndex];
            float t=drawTime/DrawReady, mid=height*.5f;
            float lift=RevealEase(t/.22f), settle=RevealEase((t-.22f)/.12f);
            float kick=RevealEase((t-.43f)/.34f)-RevealEase((t-.77f)/.23f);
            float cy=mid-89+180*(1-lift)-12*(1-settle);
            float w=Mathf.Min(384,height*.37f)*(.56f+.43f*lift-.025f*settle+.09f*kick+.035f*RevealEase((t-.77f)/.23f));
            float h=w/.71f, tilt=9-11*lift+2*settle;
            bool front=drawTime>=TurnEdge;
            float turn=Mathf.Clamp01((t-.43f)/.14f), open=Mathf.Clamp01((t-.57f)/.22f);
            float yaw=front ? -90+94*(1-(1-open)*(1-open))-4*RevealEase((t-.79f)/.21f) : 90*turn*turn;
            var uv=new Rect(0,0,1,1);
            var whiteTex=Texture2D.whiteTexture;
            ui.CardLayer(whiteTex,uv,360,cy+10,w,h,yaw,tilt,Tint(0,0,0,.29f));
            if(Mathf.Abs(yaw)>86) Box(357,cy-h/2,6,h,Gold,3);
            var unit=result.hero.spec;
            if(!front)
                ui.CardLayer(Texture(RecruitCardBack),uv,360,cy,w,h,yaw,tilt,Color.white);
            else
            {
                ui.CardLayer(whiteTex,uv,360,cy,w,h,yaw,0,Hex(0xffedac));
                ui.CardLayer(whiteTex,uv,360,cy,w-5,h-5,yaw,0,Hex(0xf7b341));
                var art=CardPortrait(unit,out var frontUV,true);
                ui.CardLayer(Texture(art),frontUV,
                    360,cy,w-22,h-22,yaw,0,Color.white);
                if(t>.67f && t<1.12f)
                    ui.CardLayer(whiteTex,uv,360,cy,w-22,h-22,yaw,0,Tint(1,1,1,.38f),(t-.67f)*3);
                float title=RevealEase((t-.57f)/.24f);
                float y=mid-480+14*(1-title);
                string caption=result.points>0?"英雄碎片 +"+result.points:"新伙伴加入！";
                int size=Mathf.RoundToInt(55+5*title);
                RecruitOpacity(title);
                for(int i=0;i<8;i++)
                {
                    float a=i*Mathf.PI/4;
                    Text(5*Mathf.Cos(a),y+4+5*Mathf.Sin(a),720,79,caption,size,Hex(0x673212));
                }
                Text(0,y,720,79,caption,size,Hex(0xffedac));
                if(progress!=null)
                {
                    Box(561,y+17,110,46,deepSea,23);
                    Text(561,y+17,110,46,progress,24,Cream);
                }
                RecruitOpacity(RevealEase((t-.70f)/.11f));
                float badgeY=cy+h/2-85;
                Box(229,badgeY+5,262,72,coffee,36);
                Box(229,badgeY,262,72,Gold,36);
                Box(234,badgeY+5,252,62,Hex(0x18553e),31);
                Text(230,badgeY,260,70,unit.name,40,Cream);
                var skill=game.SkillFor(result.hero);
                float row=mid+204;
                Box(48,row+4,624,111,coffee,28);
                Box(48,row,624,111,Hex(0xf3c270),28);
                Box(51,row+3,618,105,Hex(0x123b42),25);
                Text(70,row+7,580,47,skill.name,30,Gold);
                Text(64,row+53,592,46,skill.detail,25,Cream);
                if(status!=null) Text(0,mid+319,720,46,status,24,Cream);
                RecruitOpacity(1);
                for(int i=0;i<3;i++)
                {
                    float p=Mathf.Clamp01((drawTime-.49f-.03f*i)/.38f);
                    Glint(360+(i==1?1:-1)*(w/2+34),cy+h*(i==2?.32f:i==1?-.34f:-.47f)-20*p,
                        (i==2?39:62)*Mathf.Sin(p*Mathf.PI));
                }
            }
        }
        void HeroCard(UnitSpec unit,float x,float top,float w,Employee employee)
        {
            IllustratedCard(unit,x,top,w,w*600/420,employee);
        }
        readonly System.Collections.Generic.List<Employee> dormResidents=new System.Collections.Generic.List<Employee>();
        System.Collections.Generic.List<Employee> Residents()
        {
            // Keep the catalogue order, but only recruited employees occupy a slot.
            dormResidents.Clear();
            foreach(var unit in game.rules.units){
                foreach(var hero in game.roster)
                    if(hero?.spec!=null && hero.id==unit.id) { dormResidents.Add(hero); break; }
            }
            return dormResidents;
        }
        void RecruitBalance(float mid)
        {
            bool shortfall=game.coins<(long)game.DrawPrice*draws.Length;
            Text(0,mid+461,720,42,"余额  "+game.coins.ToString("N0")+" 金币"+(shortfall?"   ·   金币不足":""),22,Gold);
        }
    }
}
