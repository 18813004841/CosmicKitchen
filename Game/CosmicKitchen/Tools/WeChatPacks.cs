// Compiled only in the disposable WeChat build, alongside RestaurantMainScene.
using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace CosmicKitchen
{
    public sealed partial class RestaurantMainScene
    {
        static TextAsset DeferredArt(string name)
        {
            bool star=name.StartsWith("Stars/",StringComparison.Ordinal);
            bool menu=name=="MenuBoard" || name.StartsWith("Restaurant/",StringComparison.Ordinal);
            string file=System.IO.Path.GetFileName(name)+".png";
#if UNITY_EDITOR
            return UnityEditor.AssetDatabase.LoadAssetAtPath<TextAsset>(
                "Assets/CKDeferred/"+(star?"crew":menu?"menu":"lobby")+"/"+file+".bytes");
#else
            return (star?crewPack:menu?menuPack:lobbyPack).Asset<TextAsset>(file.ToLowerInvariant());
#endif
        }

#if !UNITY_EDITOR
        [DllImport("__Internal")] static extern int CKPackPoll(string group);
        [DllImport("__Internal")] static extern int CKPackRead(string group, IntPtr buffer, int length);

        sealed class Pack
        {
            readonly string group;
            AssetBundleCreateRequest opening;
            AssetBundle bundle;
            int attempts;
            float next;
            public bool Failed => attempts>=3;
            public Pack(string group) { this.group=group; }
            public T Asset<T>(string key) where T:UnityEngine.Object => bundle ? bundle.LoadAsset<T>(key) : null;
            public AudioClip Music(string regular,string seasonal)
            {
                string key=seasonal.ToLowerInvariant();
                return Asset<AudioClip>(SpringFestival && bundle.Contains(key) ? key : regular);
            }
            public void Retry() { attempts=0; next=0; }
            public bool Ready()
            {
                if(bundle) return true;
                if(Failed || Time.realtimeSinceStartup<next) return false;
                try
                {
                    if(opening!=null)
                    {
                        if(!opening.isDone)return false;
                        bundle=opening.assetBundle;
                        opening=null;
                        if(bundle)return true;
                        throw new InvalidOperationException("Invalid bundle");
                    }
                    int size=CKPackPoll(group);
                    if(size==0)return false;
                    if(size<0 || size>16*1024*1024)throw new InvalidOperationException("Package unavailable");
                    var bytes=new byte[size];
                    // Avoid the additional multi-MiB buffer IL2CPP marshals for [Out] byte[].
                    var pin=GCHandle.Alloc(bytes,GCHandleType.Pinned);
                    try
                    {
                        if(CKPackRead(group,pin.AddrOfPinnedObject(),size)!=1)
                            throw new InvalidOperationException("Read failed");
                    }
                    finally { pin.Free(); }
                    opening=AssetBundle.LoadFromMemoryAsync(bytes);
                    if(opening==null)throw new InvalidOperationException("Cannot open bundle");
                }
                catch(Exception e)
                {
                    Debug.LogWarning(group+": "+e.Message);
                    next=Time.realtimeSinceStartup+(1<<attempts++);
                }
                return false;
            }
        }

        // One instance per package for the lifetime of this single-scene player.
        static readonly Pack lobbyPack=new Pack("lobby"), crewPack=new Pack("crew"),
            dayPack=new Pack("daybgm"), homePack=new Pack("homebgm"), menuPack=new Pack("menu");
        Pack waitingFor;
        bool NeedCards => service==null && (nightPage==NightPage.Crew || nightPage==NightPage.Swap ||
            nightPage==NightPage.Recruit || nightPage==NightPage.Pool || nightPage==NightPage.Result ||
            nightPage==NightPage.Place);

        bool PreparingView()
        {
            waitingFor=null;
            // A fresh save opens directly into service. Do not stall that first frame.
            bool needsLobby=service==null || service.Ended || Tutorial.Crew;
            // WXGameKit preloads the lobby. Only read and decode it on entry.
            if(!lobbyObjects && needsLobby)
            {
                if(lobbyPack.Ready()) InitLobbyProps();
                else waitingFor=lobbyPack;
            }
            if(waitingFor==null && (NeedCards || (Tutorial.Crew && Time.timeSinceLevelLoad>3f)))
            {
                if(!crewPack.Ready() && NeedCards)waitingFor=crewPack;
            }
            // The shop is the only way to buy later recipes. On restored saves
            // ensure their icons are ready before the first timed order.
            bool needsMenu=service==null ? nightPage==NightPage.Shop : !Tutorial.Guided;
            if(waitingFor==null && (needsMenu || (Tutorial.Menu && Time.timeSinceLevelLoad>2f)))
            {
                if(!menuPack.Ready() && needsMenu)waitingFor=menuPack;
            }
            return waitingFor!=null;
        }

        void DrawPackWait()
        {
            DrawScrim(Tint(.04f,.09f,.17f,.86f));
            float y=height/2-80;
            bool failed=waitingFor.Failed;
            Text(20,y,680,66,failed?"资源加载失败，请检查网络":
                waitingFor==crewPack?"正在加载伙伴卡面…":waitingFor==menuPack?"正在加载菜单…":"正在准备餐厅…",32,Cream);
            if(failed)
            {
                Box(210,y+86,300,76,forest,25);
                Text(210,y+86,300,76,"重新加载",30,Cream);
                ui.Hit(210,y+86,300,76,waitingFor.Retry);
                if(waitingFor==crewPack || (waitingFor==menuPack && service==null))
                {
                    Text(210,y+190,300,76,"返回餐厅",28,Cream);
                    ui.Hit(210,y+190,300,76,()=>nightPage=NightPage.Lobby);
                }
            }
        }
#endif
    }
}
