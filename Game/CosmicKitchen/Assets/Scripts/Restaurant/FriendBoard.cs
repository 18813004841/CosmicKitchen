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
        static extern int CKFriendBoard(int action,double total,float x,float y,float width,float height,double today,int day);
        const int SyncScore=0, ShowBoard=1, HideBoard=2;
        int friendOpenFrame;
        bool friendVisible;
#endif
        void SyncFriends()
        {
#if CK_PACKED_ART && !UNITY_EDITOR
            if(daySmoke || loadError) return;
            try { CKFriendBoard(SyncScore,game.totalRevenue,0,0,0,0,game.todayRevenue,game.revenueDay); }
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
            try { CKFriendBoard(HideBoard,0,0,0,0,0,0,0); }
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
            Region("DinerLobby",74,y+13,572,111,.30f,.12f,.42f,.12f);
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
                    friendVisible=!daySmoke && !loadError && CKFriendBoard(ShowBoard,game.totalRevenue,
                        (left+60*scale)/Screen.width,(topInset+y+132)*scale/Screen.height,
                        600*scale/Screen.width,780*scale/Screen.height,game.todayRevenue,game.revenueDay)==1;
                }
                catch(Exception e) { Debug.LogWarning("Friend board: "+e.Message); }
            }
            if(friendVisible) return;
            string hint=friendOpenFrame>=0?"正在加载好友榜…":"暂时无法显示好友榜，请关闭后重试";
#else
            string hint="请在微信小游戏中查看好友排名";
#endif
            Image("DinerFriends",360,y+222,200,200);
            Text(60,y+440,600,68,"我的累计营业额  "+game.totalRevenue.ToString("N0"),32,coffee);
            Text(60,y+524,600,60,hint,25,coffee);
        }
    }
}
