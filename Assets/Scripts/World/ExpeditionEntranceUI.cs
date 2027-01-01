using UnityEngine;
using UnityEngine.UI;
using static Sanctuary.Home.HomeScene;

namespace Sanctuary.World
{
    public sealed partial class ExpeditionUI
    {
        Button exitButton;
        CanvasGroup exitGroup;
        Canvas exitCanvas;
        Text exitLabel,distanceLabel,seconds;
        RectTransform marker,guidePanel,arrow;
        Image countdown;
        Vector3 entranceDelta;
        bool nearEntrance;
        int lastMeters=-1,lastTenths=-1;

        internal void ShowExplorationComplete()
        {
            var panel=Plate(safe,"Exploration complete",navy,0,470,580,88);
            panel.raycastTarget=false;
            Caption(panel.transform,"探索完毕，可以返回",38,Green,0,0,550).raycastTarget=false;
            if(Application.isPlaying)Destroy(panel.gameObject,4f);
        }

        void PositionExit()
        {
            if(!exitButton || !exitButton.gameObject.activeSelf)return;
            var camera=exitCanvas.renderMode==RenderMode.ScreenSpaceOverlay?null:exitCanvas.worldCamera;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(safe,trip.ExitScreenPoint,camera,out var at);
            var edge=safe.rect.size*.5f;
            var rect=(RectTransform)exitButton.transform;
            float margin=rect.sizeDelta.x*.5f+12;
            at.x=Mathf.Clamp(at.x,margin-edge.x,edge.x-margin);
            at.y=Mathf.Clamp(at.y,74-edge.y,edge.y-255);
            rect.anchoredPosition=at;
        }

        void UpdateExit()
        {
            if(!exitButton || !exitButton.gameObject.activeSelf)return;
            PositionExit();
            exitGroup.alpha=Mathf.MoveTowards(exitGroup.alpha,nearEntrance?1:0,Time.deltaTime*7);
            if(!nearEntrance && exitGroup.alpha<=0)exitButton.gameObject.SetActive(false);
        }

        void CreateEntranceMarker()
        {
            exitButton=SteelButton(safe,"撤离",0,0,270,94,40,trip.ReturnHome);
            exitCanvas=safe.GetComponentInParent<Canvas>();
            exitGroup=exitButton.gameObject.AddComponent<CanvasGroup>();
            exitGroup.alpha=Application.isPlaying?0:1;
            exitButton.targetGraphic.color=ColorOf(0xABFFE0);
            exitLabel=exitButton.GetComponentInChildren<Text>();
            exitLabel.color=Green;
            var icon=home.shelters[trip.Level-1];
            marker=Disc(radar,"Shelter marker",Green,0,0,44).rectTransform;
            Disc(marker,"Inset",navy,0,0,38);
            var image=Box(marker,"Home",White,0,0,35,35);
            image.sprite=icon;
            image.preserveAspect=true;
            player.SetAsLastSibling();

            var ring=Disc(exitButton.transform,"Countdown",Ink,-89,1,82);
            countdown=Disc(ring.transform,"Remaining",Green,0,0,78);
            countdown.type=Image.Type.Filled;
            countdown.fillMethod=Image.FillMethod.Radial360;
            countdown.fillOrigin=(int)Image.Origin360.Top;
            Disc(ring.transform,"Inset",navy,0,0,66);
            seconds=Label(ring.transform,"",29,White,0,0,66);

            guidePanel=Plate(safe,"Entrance direction",new Color(.04f,.10f,.12f,.91f),0,0,188,76).rectTransform;
            var house=Box(guidePanel,"Home",White,-56,0,62,62);
            house.sprite=icon;
            house.preserveAspect=true;
            distanceLabel=Caption(guidePanel,"",32,Green,32,0,112);
            arrow=Node(guidePanel,"Bearing",0,0,0,0);
            for(int sign=-1;sign<=1;sign+=2)
            {
                var wing=Box(arrow,"Chevron",Green,sign*10,0,9,35);
                wing.rectTransform.localRotation=Quaternion.Euler(0,0,sign*42);
            }
        }

        internal void ShowEntrance(Vector3 delta,bool nearby)
        {
            entranceDelta=delta;
            nearEntrance=nearby;
            exitGroup.blocksRaycasts=exitGroup.interactable=nearby && !expanded;
            if(expanded || !Application.isPlaying || nearby)exitButton.gameObject.SetActive(nearby && !expanded);
            guidePanel.gameObject.SetActive(!nearby && !expanded);
            var point=new Vector2(trip.ExitCenter.x,trip.ExitCenter.z);
            var at=plan?(point-origin)*units:point*2.1f;
            marker.gameObject.SetActive(!expanded || (Mathf.Abs(at.x)<=plan.rectTransform.sizeDelta.x/2 &&
                Mathf.Abs(at.y)<=plan.rectTransform.sizeDelta.y/2));
            var limit=(plan?plan.rectTransform:radar).sizeDelta*.5f-Vector2.one*23;
            // Keep the entrance on the radar edge even when the streets scroll away.
            at/=Mathf.Max(1,Mathf.Max(Mathf.Abs(at.x)/limit.x,Mathf.Abs(at.y)/limit.y));
            float separation=expanded?56:40;
            if(player.gameObject.activeSelf && (at-player.anchoredPosition).sqrMagnitude<separation*separation)
                at.y=player.anchoredPosition.y+(player.anchoredPosition.y>0?-separation:separation);
            marker.anchoredPosition=at;
            if(expanded)return;
            if(nearby)
            {
                bool active=trip.Extracting;
                ((RectTransform)exitButton.transform).sizeDelta=new Vector2(active?324:270,94);
                if(!Application.isPlaying)PositionExit();
                countdown.transform.parent.gameObject.SetActive(active);
                exitLabel.text=active?"取消撤离":"撤离";
                exitLabel.rectTransform.anchoredPosition=new Vector2(active?42:0,2);
                exitLabel.fontSize=active?36:40;
                countdown.fillAmount=1-trip.ExitProgress;
                int tenths=Mathf.CeilToInt(countdown.fillAmount*Expedition.ExitSeconds*10);
                if(tenths!=lastTenths)
                {
                    lastTenths=tenths;
                    seconds.text=(tenths*.1f).ToString("0.0");
                }
                return;
            }
            int meters=Mathf.CeilToInt(delta.magnitude);
            if(meters!=lastMeters)
            {
                distanceLabel.text=meters+"m";
                lastMeters=meters;
            }
            // Match the orthographic camera pitch and reserve space for the field pack.
            var dir=new Vector2(delta.x,delta.z*Mathf.Sin(55*Mathf.Deg2Rad)).normalized;
            var edge=safe.rect.size*.5f-new Vector2(154,dir.y>0?565:148);
            float scale=Mathf.Max(Mathf.Abs(dir.x)/edge.x,Mathf.Abs(dir.y)/edge.y);
            guidePanel.anchoredPosition=dir/Mathf.Max(scale,.0001f);
            arrow.localRotation=Quaternion.Euler(0,0,-Mathf.Atan2(dir.x,dir.y)*Mathf.Rad2Deg);
            arrow.anchoredPosition=dir/Mathf.Max(Mathf.Abs(dir.x)/121,Mathf.Abs(dir.y)/65);
        }
    }
}
