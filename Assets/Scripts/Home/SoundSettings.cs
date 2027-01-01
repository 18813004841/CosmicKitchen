using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static Sanctuary.Home.HomeScene;

namespace Sanctuary.Home
{
    // UI effects have their own source. Muting them does not change the radio or listener.
    internal sealed class InterfaceSounds
    {
        const string Key="Shelter.Effects.Enabled";
        internal static bool EffectsEnabled=>PlayerPrefs.GetInt(Key,1)!=0;
        readonly AudioSource source;
        readonly AudioClip merge;
        public bool Enabled=>!source.mute;

        public InterfaceSounds(Camera camera)
        {
            source=camera.gameObject.AddComponent<AudioSource>();
            source.playOnAwake=false;
            source.spatialBlend=0;
            source.volume=.36f;
            source.clip=Resources.Load<AudioClip>("Home/Switch");
            merge=Resources.Load<AudioClip>("Home/Merge");
            source.mute=!EffectsEnabled;
        }

        public void Toggle()
        {
            source.mute=!source.mute;
            if(!Application.isPlaying)return;
            if(source.mute)source.Stop();
            PlayerPrefs.SetInt(Key,Enabled?1:0);
            PlayerPrefs.Save();
        }

        public void Play()
        {
            if(Application.isPlaying && Enabled && source.isActiveAndEnabled && source.clip)source.Play();
        }

        public void PlayMerge()
        {
            if(Application.isPlaying && Enabled && source.isActiveAndEnabled && merge)
                source.PlayOneShot(merge,.7f);
        }
    }

    internal sealed partial class WarehouseUI
    {
        readonly InterfaceSounds sounds;
        internal void PlayMerge()=>sounds.PlayMerge();
        RectTransform settings;
        System.Action refreshSound;
        bool previousRaycasts;

        void OpenSettings(RadioBuddy radio)
        {
            if(home.Board.Moving || home.Confirmation.IsOpen || (settings && settings.gameObject.activeSelf))return;
            if(!settings)BuildSettings(radio);
            var input=home.sceneCamera.GetComponent<Physics2DRaycaster>();
            previousRaycasts=input.enabled;
            input.enabled=false;
            settings.SetAsLastSibling();
            settings.gameObject.SetActive(true);
            refreshSound();
        }

        void CloseSettings()
        {
            settings.gameObject.SetActive(false);
            home.sceneCamera.GetComponent<Physics2DRaycaster>().enabled=previousRaycasts;
        }

        void BuildSettings(RadioBuddy radio)
        {
            var shade=Box(home.hud.transform,"Settings",0,0,0,6000,6000);
            shade.sprite=null;
            shade.color=new Color(.035f,.023f,.015f,.68f);
            settings=shade.rectTransform;
            Click(shade,CloseSettings);
            var card=WorkbenchArt.Plate(settings,"Panel",WorkbenchArt.Panel,0,0,912,704);
            card.raycastTarget=true;
            // Capture taps on the panel so only the outside scrim closes it.
            card.gameObject.AddComponent<EventTrigger>();
            var root=card.transform;
            WorkbenchArt.Engrave(Label(root,"声音设置",0,224,51,Cream));
            Box(root,"Rule",0x8C6C43,0,156,668,2);
            Box(root,"Divider",0x5C4A36,0,14,668,2);

            System.Action Row(string name,string title,float y,System.Func<bool> enabled,UnityEngine.Events.UnityAction toggle)
            {
                var row=Box(root,name,0,0,y,690,124);
                row.color=Color.clear;
                WorkbenchArt.Engrave(Label(row.transform,title,-222,0,40,White));
                var rim=Box(row.transform,"Rim",0xAD8757,208,0,222,88);
                var track=Box(rim.transform,"Track",0,0,0,214,80);
                var grip=WorkbenchArt.Plate(track.transform,"Grip",WorkbenchArt.Steel,0,0,106,77);
                var state=Label(track.transform,"",0,0,31,Cream);
                state.rectTransform.sizeDelta=new Vector2(105,60);
                WorkbenchArt.Engrave(state);
                void Paint()
                {
                    bool on=enabled();
                    track.color=ColorOf(on?0x23584B:0x241F1B);
                    state.text=on?"开启":"关闭";
                    state.color=on?ColorOf(0xAAFFE0):Parchment;
                    state.rectTransform.anchoredPosition=new Vector2(on?-48:48,0);
                    grip.rectTransform.anchoredPosition=new Vector2(on?54:-54,0);
                }
                Click(row,()=>{toggle();Paint();});
                return Paint;
            }
            refreshSound=Row("Effects","音效",85,()=>sounds.Enabled,sounds.Toggle);
            refreshSound+=Row("Music","背景音乐",-57,()=>radio.Listening,radio.Toggle);
            MetalButton(root,"Done","完成",0,-210,358,134,CloseSettings,true,size:40);
        }
    }
}
