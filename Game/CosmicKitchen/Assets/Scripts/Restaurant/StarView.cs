using System;
using UnityEngine;
namespace CosmicKitchen
{
    public sealed partial class RestaurantMainScene
    {
        Employee chosen;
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
