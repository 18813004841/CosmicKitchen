using System;
using UnityEngine;
#if CK_PACKED_ART && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace CosmicKitchen
{
    public sealed partial class RestaurantMainScene
    {
        bool friendsOpen;
#if CK_PACKED_ART && !UNITY_EDITOR
        [DllImport("__Internal")]
        static extern int CKFriendBoard(int action,double total,float x,float y,float width,float height,double today,int day,double stolen);
        const int SyncScore=0, ShowBoard=1, HideBoard=2;
        int friendOpenFrame;
        bool friendVisible;
        [DllImport("__Internal")]
        static extern void CKRankSave(string saveId);
        [DllImport("__Internal")]
        static extern int CKCopyFriendBoard(int texture);
        bool awardRankAttempted;
        Texture2D desktopRanks;
        float nextRankCopy;
        bool BeginRankView(int mode,bool shelf=false)
        {
            if(mode!=2) return mode==1;
            desktopRanks=new Texture2D(shelf?300:600,shelf?116:780,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
            desktopRanks.Apply(false,true);
            nextRankCopy=0;
            return true;
        }
        void EndRankView()
        {
            if(desktopRanks) Destroy(desktopRanks);
            desktopRanks=null;
            CKFriendBoard(HideBoard,0,0,0,0,0,0,0,0);
        }
        bool DrawRankView(float x,float y,float w,float h)
        {
            if(!desktopRanks) return true;
            if(Time.unscaledTime>=nextRankCopy)
            {
                nextRankCopy=Time.unscaledTime+(desktopRanks.width==300 ? .4f : .066f);
                if(CKCopyFriendBoard(desktopRanks.GetNativeTexturePtr().ToInt32())!=1)
                {
                    EndRankView();
                    return false;
                }
            }
            ui.Picture(desktopRanks,new Rect(0,1,1,-1),x,y,w,h);
            return true;
        }
        bool shelfVisible, shelfAttempted;
        Rect shelfScreen;
#endif
        Rect HonorShelfBounds()
        {
            var r=trophyCase.bounds;
            float w=r.width*.62f;
            return new Rect(r.center.x-w/2,r.y+r.height*.852f,w,w*116/300);
        }
#if CK_PACKED_ART && !UNITY_EDITOR
        void UpdateHonorShelf()
        {
            // The lobby, achievement page and friend board share one WeChat canvas.
            bool active=service==null && nightPage==NightPage.Lobby && !friendsOpen &&
                !Unlocking && Tutorial.Friends && !daySmoke && !loadError;
            var bounds=HonorShelfBounds();
            float x=bounds.x,y=bounds.y,w=bounds.width,h=bounds.height;
            var screen=new Rect((left+x*scale)/Screen.width,(topInset+y)*scale/Screen.height,
                w*scale/Screen.width,h*scale/Screen.height);
            try
            {
                if(!active || shelfScreen!=screen)
                {
                    shelfAttempted=false;
                    if(shelfVisible) { shelfVisible=false; EndRankView(); }
                    if(!active) return;
                }
                if(!shelfAttempted)
                {
                    shelfScreen=screen;
                    shelfAttempted=true;
                    shelfVisible=BeginRankView(CKFriendBoard(4,game.totalRevenue,screen.x,screen.y,
                        screen.width,screen.height,game.todayRevenue,game.revenueDay,game.todayStolen),true);
                }
                if(shelfVisible) shelfVisible=DrawRankView(x,y,w,h);
            }
            catch(Exception e) { Debug.LogWarning("Honor shelf: "+e.Message); }
        }
#endif
        bool awardRanksVisible=false;
        void ShowAwardRanks(float y,float step)
        {
#if CK_PACKED_ART && !UNITY_EDITOR
            if(!Tutorial.Friends || daySmoke || loadError || (awardRankAttempted && !awardRanksVisible)) return;
            awardRankAttempted=true;
            try
            {
                if(!awardRanksVisible) awardRanksVisible=BeginRankView(CKFriendBoard(3,game.totalRevenue,(left+52*scale)/Screen.width,
                    (topInset+y+step-63)*scale/Screen.height,616*scale/Screen.width,(step+40)*scale/Screen.height,
                    game.todayRevenue,game.revenueDay,game.todayStolen));
                if(awardRanksVisible) awardRanksVisible=DrawRankView(52,y+step-63,616,step+40);
            }
            catch(Exception e) { Debug.LogWarning(e.Message); }
#endif
        }
        void HideAwardRanks()
        {
#if CK_PACKED_ART && !UNITY_EDITOR
            awardRankAttempted=false;
            if(!awardRanksVisible) return;
            awardRanksVisible=false;
            try { EndRankView(); }
            catch(Exception e) { Debug.LogWarning(e.Message); }
#endif
        }
        void SyncFriends()
        {
#if CK_PACKED_ART && !UNITY_EDITOR
            if(daySmoke || loadError) return;
            try { CKFriendBoard(SyncScore,game.totalRevenue,0,0,0,0,game.todayRevenue,game.revenueDay,game.todayStolen); }
            catch(Exception e) { Debug.LogWarning("Friend score: "+e.Message); }
#endif
        }
        void FriendButton(float y,bool debut,float x=211,float w=298)
        {
            HitBox(x,y,w,66,OpenFriends);
            if(Holding(x,y,w,66)) y+=4;
            Box(x,y+5,w,66,coffee,33);
            Box(x,y,w,66,Gold,33);
            Box(x+4,y+4,w-8,58,Hex(0x162752),29);
            Region("DinerFriends",x+12,y+14,45,38,.34f,.30f,.32f,.26f);
            Text(x+49,y,w-65,66,debut?"好友榜已解锁":"好友榜",debut?23:29,Cream);
        }

        void OpenFriends()
        {
            if(friendsOpen) return;
            friendsOpen=true;
            pressed=dragged=false;
#if CK_PACKED_ART && !UNITY_EDITOR
            // Let Unity draw the dialog and register its close button before calling WeChat.
            friendOpenFrame=Time.frameCount;
#endif
        }

        void CloseFriends()
        {
            friendsOpen=false;
#if CK_PACKED_ART && !UNITY_EDITOR
            if(!friendVisible) return;
            friendVisible=false;
            try { EndRankView(); }
            catch(Exception e) { Debug.LogWarning("Hide friend board: "+e.Message); }
#endif
        }
        void DrawFriends()
        {
            float y=height/2-465;
            DrawScrim(Tint(.02f,.04f,.12f,.74f));
            Box(34,y+9,652,930,coffee,46);
            Box(34,y,652,930,Gold,46);
            Box(40,y+6,640,918,Hex(0x172759),41);
            if (SpringFestival) Region("SpringSky",74,y+13,572,111,0,.38f,1,.62f);
            else Region("DinerLobby",74,y+13,572,111,.30f,.12f,.42f,.12f);
            SpringHeader(y-20);
            Box(311,y-58,98,98,Gold,49);
            Box(316,y-53,88,88,Hex(0x172759),44);
            Region("DinerFriends",326,y-37,68,56,.34f,.30f,.32f,.26f);
            Glint(126,y+72,36);
            Glint(594,y+72,36);
            Text(142,y+32,436,72,"好友排行榜",46,Cream);
            Box(40,y+124,640,800,Hex(0xfff6de),40);
            Box(609,y-10,80,80,Gold,40);
            Box(614,y-5,70,70,Hex(0xa23725),35);
            Text(609,y-14,80,80,"×",48,Cream);
            ui.Hit(598,y-18,102,98,()=>{CloseFriends();PlayCue(Cue.ButtonTap);});
#if CK_PACKED_ART && !UNITY_EDITOR
            if(friendOpenFrame>=0 && Time.frameCount!=friendOpenFrame)
            {
                friendOpenFrame=-1;
                try
                {
                    friendVisible=!daySmoke && !loadError && BeginRankView(CKFriendBoard(ShowBoard,game.totalRevenue,
                        (left+60*scale)/Screen.width,(topInset+y+132)*scale/Screen.height,
                        600*scale/Screen.width,780*scale/Screen.height,game.todayRevenue,game.revenueDay,game.todayStolen));
                }
                catch(Exception e) { Debug.LogWarning("Friend board: "+e.Message); }
            }
            if(friendVisible && (friendVisible=DrawRankView(60,y+132,600,780))) return;
            string hint=friendOpenFrame>=0?"正在加载好友榜…":"暂时无法显示好友榜，请关闭后重试";
#else
            string hint="请在微信小游戏中查看好友排名";
#endif
            Image("DinerFriends",360,y+222,200,200);
            Text(60,y+440,600,68,"我的累计营业额  "+game.totalRevenue.ToString("N0"),32,coffee);
            long lostToday=game.revenueDay==Diner.BeijingDay(Now)?game.todayStolen:0;
            Text(60,y+510,600,60,"今日被偷金额  "+lostToday.ToString("N0"),27,coffee);
            Text(60,y+582,600,60,hint,25,coffee);
        }
    }
}
