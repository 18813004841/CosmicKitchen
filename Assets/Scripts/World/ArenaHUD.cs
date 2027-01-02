using UnityEngine;
using UnityEngine.UI;
using static Sanctuary.Home.HomeScene;

namespace Sanctuary.World
{
    public sealed partial class ExpeditionUI
    {
        Text waveLabel;
        Button portalReturn;
        Text portalHint;
        RectTransform waveFill;
        ConfirmDialog arenaPause;
        internal bool ArenaPaused=>arenaPause!=null && arenaPause.IsOpen;
        float arenaScale;
        int previousSecond=-1,previousWave;
        void BuildWaves(RectTransform top)
        {
            radar.gameObject.SetActive(false);
            var panel=Plate(top,"Wave",navy,60,40,410,129).rectTransform;
            waveLabel=Caption(panel,"",35,Cream,0,16,390);
            var track=Box(panel,"Clock",Bronze,0,-28,344,12).rectTransform;
            waveFill=Box(track,"Remaining",Green,0,0,344,12).rectTransform;
            waveFill.anchorMin=waveFill.anchorMax=waveFill.pivot=new Vector2(0,.5f);
            SteelButton(top,"暂停",405,40,217,114,38,PauseArena);
            if(trip.Practice)Caption(top,"练习模式 · 无奖励",32,Gold,50,-76,430);
            portalHint=Caption(top,"进入中央传送阵可补给或回基地",32,Cream,0,-178,690);
            portalReturn=SteelButton(safe,"传送回基地",0,0,266,100,34,trip.TakePortal);
            BuildPortalMeals();
            exitCanvas=safe.GetComponentInParent<Canvas>();
            portalReturn.gameObject.SetActive(false);
            portalHint.gameObject.SetActive(false);
            arenaPause=new ConfirmDialog(safe,Supplies.Font);
        }

        void PositionPortal()
        {
            if(!portalReturn || !portalReturn.gameObject.activeSelf)return;
            var cam=exitCanvas.renderMode==RenderMode.ScreenSpaceOverlay?null:exitCanvas.worldCamera;
            if(RectTransformUtility.ScreenPointToLocalPointInRectangle(safe,trip.PortalScreenPoint,cam,out var point))
                ((RectTransform)portalReturn.transform).anchoredPosition=point;
        }

        internal void PauseArena()
        {
            if(!trip.IsArena || !trip.Exploring || HoldingPack)return;
            if(ArenaPaused){arenaPause.Cancel();return;}
            arenaScale=Time.timeScale;
            Time.timeScale=0;
            stick.gameObject.SetActive(false);
            arenaPause.Show("战斗暂停",trip.Practice?"退出本次练习？":"退出将丢失本局奖励，挑战次数不返还。\n英雄卡片不会损失。",
                ()=>{Time.timeScale=arenaScale;trip.AbandonArena();},
                ()=>{Time.timeScale=arenaScale;stick.gameObject.SetActive(true);},
                "退出挑战","继续战斗",destructive:true);
        }

        internal void WaveStatus(ArenaWaves waves,int kills,int alive)
        {
            Score(kills,alive);
            int seconds=Mathf.CeilToInt(waves.Remaining);
            portalReturn.gameObject.SetActive(trip.InPortal);
            if(trip.InPortal)RefreshPortalMeals();
            portalHint.gameObject.SetActive(waves.PortalOpen && !trip.InPortal);
            waveFill.sizeDelta=new Vector2(344*waves.Remaining/(waves.PortalOpen?ArenaWaves.PortalSeconds:ArenaWaves.Seconds),12);
            if(seconds==previousSecond && previousWave==waves.Wave && previousPortal==waves.PortalOpen)return;
            previousPortal=waves.PortalOpen;
            previousSecond=seconds;
            previousWave=waves.Wave;
            waveLabel.text=waves.PortalOpen?$"第 {waves.Wave+1} 波倒计时   {seconds}s":
                seconds==0?$"{waves.Wave} / 10   清理剩余敌人":$"第 {waves.Wave} / 10 波    {seconds}s";
        }
        bool previousPortal;
    }
}
