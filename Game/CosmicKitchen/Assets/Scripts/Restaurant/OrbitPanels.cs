using UnityEngine;

namespace CosmicKitchen
{
    public sealed partial class RestaurantMainScene
    {
        static readonly Color Slate=Hex(0x465372), Sea=Hex(0x096758);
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
        const float DrawReady=.77f, TurnEdge=DrawReady*.57f;
        const string RecruitArt="Stars/Recruit";
        static readonly Color[] RecruitColors={Hex(0xc5e6ff),Hex(0x69ffdf),Hex(0xe1beff),Hex(0xffdb73),Hex(0xffc3f5)};
        bool DrawSummary=>drawIndex==draws.Length;
        void ShowRecruit(int index)
        {
            drawTime=0;
            drawIndex=index;
            if(draws.Length>1)
                while(!DrawSummary && draws[drawIndex].points>0)drawIndex++;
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
            var fullUV=new Rect(0,0,1,1);
            ui.Picture(recruitRoom,fullUV,0,-topInset,720,full,clipToSafeArea:false);
            ui.cardOpacity=QualitySettings.activeColorSpace==ColorSpace.Linear?.86f:.69f;
            ui.Picture(Texture2D.whiteTexture,fullUV,-left/scale,-topInset,Screen.width/scale,full,
                clipToSafeArea:false,tint:Hex(0x08232e));
            ui.cardOpacity=1;
        }

        void RevealArt(string status=null,string progress=null)
        {
            DrawRecruitRoom();
            var result=draws[drawIndex];
            float t=drawTime/DrawReady, mid=height*.5f;
            float lift=RevealEase(t/.22f), settle=RevealEase((t-.22f)/.12f);
            float kick=RevealEase((t-.43f)/.34f)-RevealEase((t-.77f)/.23f);
            float cy=mid-40+180*(1-lift)-12*(1-settle);
            float w=Mathf.Min(446,height*.43f)*(.56f+.43f*lift-.025f*settle+.09f*kick+.035f*RevealEase((t-.77f)/.23f));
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
                ui.CardLayer(Texture(RecruitArt+"Back"),uv,360,cy,w,h,yaw,tilt,Color.white);
            else
            {
                ui.CardLayer(whiteTex,uv,360,cy,w,h,yaw,0,Hex(0xffedac));
                ui.CardLayer(whiteTex,uv,360,cy,w-5,h-5,yaw,0,Hex(0xf7b341));
                ui.CardLayer(Texture(unit.card),new Rect(.155f,.205f,.69f,.69f),
                    360,cy,w-22,h-22,yaw,0,Color.white);
                if(t>.67f && t<1.12f)
                    ui.CardLayer(whiteTex,uv,360,cy,w-22,h-22,yaw,0,Tint(1,1,1,.38f),(t-.67f)*3);
                float title=RevealEase((t-.57f)/.24f);
                float y=mid-Mathf.Min(progress==null?478:506,height*.47f)+14*(1-title);
                string caption=result.points>0?"英雄碎片 +"+result.points:"新伙伴加入！";
                int size=Mathf.RoundToInt(55+5*title);
                RecruitOpacity(title);
                for(int i=0;i<8;i++)
                {
                    float a=i*Mathf.PI/4;
                    Text(5*Mathf.Cos(a),y+4+5*Mathf.Sin(a),720,79,caption,size,Hex(0x673212));
                }
                Text(0,y,720,79,caption,size,Hex(0xffedac));
                if(progress!=null) Text(0,y+78,720,36,progress,29,Hex(0xffe491));
                RecruitOpacity(RevealEase((t-.70f)/.11f));
                float badgeY=cy+h/2-85;
                Box(229,badgeY+5,262,72,coffee,36);
                Box(229,badgeY,262,72,Gold,36);
                Box(234,badgeY+5,252,62,Hex(0x18553e),31);
                Text(230,badgeY,260,70,unit.name,40,Cream);
                if(status!=null) Text(0,mid+278,720,40,status,24,Cream);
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
            Text(0,mid+318,720,44,"剩余 "+game.coins+" 金币"+(shortfall?"   ·   金币不足":""),21,Gold);
        }
    }
}
