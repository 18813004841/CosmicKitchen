using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace CosmicKitchen
{
    public sealed partial class RestaurantMainScene
    {
        enum WalkView { Right, Front, Back }
        const int WalkColumns=8,WalkRows=3,WalkCount=WalkColumns*WalkRows;
        static readonly string[] walkNames={"Right","Front","Back"};
        static readonly string[] carryNames={"CarryRight","CarryFront","CarryBack"};
        [Serializable] public class TrayFrame { public float x,y,size; }
        [Serializable] public class TrayTrack { public string name; public TrayFrame[] keys; }
        [Serializable] public class TrayMotion { public TrayTrack[] clips; }
        TrayMotion trayMotion;
        sealed class CrewSheet
        {
            public string asset;
            public bool checkedAsset,available;
            public TrayFrame[] tray;
            public Sprite[] frames;
        }
        readonly Dictionary<UnitSpec,Dictionary<string,CrewSheet>> crewSheets=
            new Dictionary<UnitSpec,Dictionary<string,CrewSheet>>();
        CrewSheet FindWalk(UnitSpec unit,WalkView view)=>FindCrewSheet(unit,walkNames[(int)view]);
        CrewSheet FindCrewSheet(UnitSpec unit,string motion)
        {
            if(!crewSheets.TryGetValue(unit,out var sheets)){
                sheets=new Dictionary<string,CrewSheet>();
                crewSheets.Add(unit,sheets);
            }
            if(!sheets.TryGetValue(motion,out var sheet)){
                sheet=new CrewSheet{asset="CrewWalk/"+unit.id+"/"+motion};
                sheets.Add(motion,sheet);
            }
            if(!sheet.checkedAsset){
                sheet.checkedAsset=true;
                var tex=Texture(sheet.asset);
                sheet.available=tex && tex.width*WalkRows==tex.height*WalkColumns;
                if(sheet.available)sheet.frames=new Sprite[WalkCount];
            }
            return sheet.available?sheet:null;
        }
        CrewSheet FindService(UnitSpec unit,string motion)
        {
            var sheet=FindCrewSheet(unit,motion);
            if(sheet==null || sheet.tray!=null)return sheet;
            if(trayMotion==null){
                var data=Resources.Load<TextAsset>("CrewWalk/TrayMotion");
                if(!data)return null;
                trayMotion=JsonUtility.FromJson<TrayMotion>(data.text);
            }
            foreach(var track in trayMotion.clips)
                if(track.name==motion && track.keys.Length==WalkCount){
                    sheet.tray=track.keys;
                    return sheet;
                }
            return null;
        }
        // Positions come from the same poses as the baked hands. Only the dish
        // changes with the order. In the rear view it passes behind the actor.
        bool DrawService(UnitSpec unit,string motion,float phase,float x,float y,float size,bool flip,string dish,int layer=0)
        {
            var sheet=FindService(unit,motion);
            if(sheet==null)return false;
            int frame=Math.Min(WalkCount-1,Math.Max(0,(int)(phase*WalkCount)));
            var key=sheet.tray[frame];
            bool rear=motion=="CarryBack";
            void Food()
            {
                if(dish==null || key.size<=0)return;
                float scale=size/512;
                float dx=(key.x-256)*scale*(flip?-1:1);
                StarPart(dish,x+dx,y+(key.y-256)*scale,
                    key.size*scale,0,false,false,layer+(rear?-1:1));
            }
            if(rear)Food();
            StarPart(sheet.asset,x,y,size,0,flip,false,layer,frame,sheet);
            if(!rear)Food();
            return true;
        }
        bool DrawCrewWalk(UnitSpec unit,WalkView view,float phase,float x,float y,float size,bool flip,int layer=0)
        {
            var sheet=FindWalk(unit,view);
            if(sheet==null)return false;
            int frame=(int)(phase*WalkCount)%WalkCount;
            StarPart(sheet.asset,x,y,size,0,view==WalkView.Right&&flip,false,layer,frame,sheet);
            return true;
        }
        Sprite CrewFrame(CrewSheet sheet,int index)
        {
            if(!sheet.frames[index]){
                var tex=Texture(sheet.asset);
                float cell=tex.width/(float)WalkColumns;
                var rect=new Rect(index%WalkColumns*cell,tex.height-(1+index/WalkColumns)*cell,cell,cell);
                sheet.frames[index]=Sprite.Create(tex,rect,Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
            }
            return sheet.frames[index];
        }
        void ReleaseCrewFrames()
        {
            foreach(var sheets in crewSheets.Values)
                foreach(var sheet in sheets.Values)
                    if(sheet?.frames!=null)foreach(var sprite in sheet.frames)if(sprite)Destroy(sprite);
        }
        readonly System.Collections.Generic.List<SpriteRenderer> starSprites=new System.Collections.Generic.List<SpriteRenderer>();
        int activeSprites;
        void FinishStarStaff()
        {
            for(int i=activeSprites;i<starSprites.Count;i++)starSprites[i].enabled=false;
            activeSprites=0;
        }
        void StarPart(string asset,float x,float y,float size,float angle,bool flip,bool chef,int layer,int walkFrame=-1,CrewSheet sheet=null)
        {
            Sprite sprite=sheet!=null?CrewFrame(sheet,walkFrame):DishSprite(asset);
            PlaceStarSprite(sprite,x,y,size,angle,flip,chef,layer);
        }
        void PlaceStarSprite(Sprite sprite,float x,float y,float size,float angle,bool flip,bool chef,int layer)
        {
            if(activeSprites==starSprites.Count)starSprites.Add(new GameObject("StarCrew").AddComponent<SpriteRenderer>());
            var sr=starSprites[activeSprites++];
            sr.enabled=true;
            sr.transform.SetParent(restaurant,false);
            sr.sprite=sprite;
            sr.sortingOrder=(chef?20:80)+layer;
            sr.flipX=flip;
            float ratio=size*.01f/Math.Max(sr.sprite.bounds.size.x,sr.sprite.bounds.size.y);
            sr.transform.localPosition=new Vector3(x,-y,0)*.01f;
            sr.transform.localScale=new Vector3(ratio,ratio,1);
            sr.transform.localRotation=Quaternion.Euler(0,0,-angle);
        }
        void StarStaff(int skin,bool chef,float x,float feet,float size,string clip,float phase,string dish,bool mirror)
        {
            float wave=(float)Math.Sin(phase*2*Math.PI);
            bool idle=clip=="Idle"||clip=="Hold";
            bool toss=clip=="Toss",stir=clip=="Stir",chop=clip=="Chop";
            float Pulse(float center,float width){
                float u=(phase-center)/width;
                float v=Math.Max(0,1-u*u);
                return v*v;
            }
            float snap=toss?Pulse(.375f,.16f):0;
            float load=toss?Pulse(.2f,.19f)+Pulse(.75f,.16f):0;
            float strike=chop?Pulse(.56f,.19f):0;
            float drive=stir?.72f*Pulse(.18f,.085f)+Pulse(.665f,.10f):0;
            float raise=stir?.56f*Pulse(.09f,.09f)+Pulse(.54f,.13f)+.42f*Pulse(.805f,.115f):0;
            float lean=stir?2*drive-2.5f*raise:idle?0:chef?3*wave+3*load-5*snap:4*wave;
            float y=feet-size*(.5f+(idle?0:chef?.012f:.026f)*wave*wave+.03f*snap-.017f*(load+strike));
            if(stir){
                y+=size*(.049f*drive-.038f*raise);
                x+=size*(.012f*raise-.008f*drive);
            }
            // Respect both immediate drawing order and SpriteRenderer depth for tall eye stalks.
            bool hat=chef && skin>=5;
            bool behind=hat && heroArt.TryGetValue(skin,out var look) && look.hatBehindEyes;
            void Toque()=>StarPart("Stars/Toque",x+size*lean*.0068f,y-size*.39f,
                size*(behind?.37f:.47f),idle?.35f*wave:lean-2*wave,false,true,behind?-1:2);
            if(behind)Toque();
            StarPart(Portrait(skin),x,y,size,lean,mirror,chef,0);
            string expression=chef?CookFace(skin,clip):null;
            if(expression!=null)StarPart(expression,x,y,size,lean,mirror,true,1);
            if(hat && !behind)Toque();
            if(idle&&dish==null)return;
            float side=mirror?1:-1;
            if(chef&&dish==null){
                float panX=x+size*(-.095f+.02f*wave-.035f*snap);
                float panY=feet-size*(.315f+.04f*snap-.02f*load+.048f*raise-.021f*drive);
                float tilt=12*snap-6*load+2*wave+9*raise-6*drive;
                float u=(phase-.375f)/.375f;
                float flight=toss?Math.Max(0,4*u*(1-u)):0;
                StarPart(chop?"Stars/Tray":"Stars/Pan",panX,panY,size*.55f,chop?0:tilt,false,true,2);
                StarPart("Stars/Ingredients",panX+size*(-.04f-.07f*flight+(stir?.04f*wave:0)),
                    panY-size*(.055f+.15f*flight),size*.17f,tilt-24*flight,false,true,3);
                StarPart("Stars/Spatula",panX+size*(.05f+(stir?.04f*wave:0)),
                    panY-size*(.09f+.045f*flight+(chop?.065f*(1-strike):0)),size*.24f,
                    -22+wave*12+strike*18+20*drive-15*raise,true,true,4);
                return;
            }
            float hand=chef?x:x+side*size*.2f;
            float trayY=feet-size*(.305f+(clip=="Present"?.05f*Pulse(.58f,.42f):0));
            StarPart("Stars/Tray",hand,trayY,size*.55f,0,mirror,chef,2);
            if(dish!=null)StarPart(dish,hand,trayY-size*.1f,size*.26f,0,false,chef,3);
        }
        Employee chosen;
        static readonly Color[] tiers={Hex(0xe6f0ff),Hex(0x58f3ae),Hex(0x61cbff),Hex(0xc190ff),Hex(0xffb341)};
        // Keep the thumbnail in place behind the centred pop-up.
        const float DetailCardWidth=217, DetailCardX=67, DetailCardAspect=600f/420;
        const float CardOpenTime=.38f, CardCloseTime=.20f;
        Employee zoomHero;
        float zoomTime,zoomReturn;
        bool zoomClosing;

        void CloseCardZoom()
        {
            if(zoomHero==null||zoomClosing)return;
            zoomClosing=true;
            zoomReturn=0;
        }
        void AdvanceCardZoom(float dt,bool active)
        {
            if(zoomHero==null)return;
            if(!active||chosen!=zoomHero){zoomHero=null;return;}
            if(!zoomClosing)zoomTime=Math.Min(CardOpenTime,zoomTime+dt);
            else{
                zoomReturn+=dt;
                if(zoomReturn>=CardCloseTime)zoomHero=null;
            }
        }
        void DetailCard(Employee h,bool owned,float top,bool banner=false)
        {
            if(!banner) HeroCard(h.spec,DetailCardX,top,DetailCardWidth,owned?h:null);
            if(zoomHero!=h){
                HitBox(banner?50:DetailCardX,top,banner?620:DetailCardWidth,banner?340:DetailCardWidth*DetailCardAspect,()=>{
                    zoomHero=h;zoomTime=zoomReturn=0;zoomClosing=false;
                });
                return;
            }

            // Freeze the current pose on a mid-flight tap, then ease out of that pose.
            float remaining=1-RevealEase(zoomReturn/CardCloseTime);
            float shade=RevealEase(zoomTime/.16f)*remaining;
            float pop=.34f+.74f*RevealEase(zoomTime/.19f)
                -.105f*RevealEase((zoomTime-.19f)/.11f)
                +.025f*RevealEase((zoomTime-.30f)/.08f);
            float target=Math.Min(622,(height-146)/DetailCardAspect);
            float width=target*pop*(.52f+.48f*remaining);
            float cardHeight=width*DetailCardAspect;
            float x=360-width*.5f;
            float y=height*.5f-24-cardHeight*.5f;
            Box(0,0,720,height,Tint(.018f,.023f,.075f,.88f*shade));
            Box(x-5,y+12,width+10,cardHeight+6,Tint(0,0,.04f,.46f*shade),32);
            RecruitOpacity(RevealEase(zoomTime/.08f)*remaining);
            HeroCard(h.spec,x,y,width,owned?h:null);
            RecruitOpacity(1);
            float hint=RevealEase((zoomTime-.23f)/.15f)*remaining;
            if(hint>0)Text(0,height*.5f+target*DetailCardAspect*.5f-2,720,44,
                banner?"轻触卡面中央收起":"轻触任意位置收起",21,Tint(.91f,.94f,1,.86f*hint));
            HitBox(0,0,720,height,CloseCardZoom);
        }

    }
}
