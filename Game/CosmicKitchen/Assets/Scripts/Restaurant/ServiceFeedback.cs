using System;
using UnityEngine;
namespace CosmicKitchen
{
    public sealed partial class RestaurantMainScene
    {
        bool economyMode=false;
        const string EffectsKey="ck.effects", MusicKey="ck.music";
        bool effectsEnabled, musicEnabled;

        void SaveAudioSetting(string key, bool enabled)
        {
            if(daySmoke)return;
            PlayerPrefs.SetInt(key,enabled?1:0);
            PlayerPrefs.Save();
        }

        void ToggleEffects()
        {
            effectsEnabled=!effectsEnabled;
            if(speaker)
            {
                speaker.mute=!effectsEnabled;
                if(!effectsEnabled)
                {
                    speaker.Stop();
                    patienceAlert.Stop();
                    pourAudio.Stop();
                    bagAudio.Stop();
                }
            }
            SaveAudioSetting(EffectsKey,effectsEnabled);
        }

        void ToggleMusic()
        {
            musicEnabled=!musicEnabled;
#if CK_WX_PACKS && !UNITY_EDITOR
            if(musicEnabled) { dayPack.Retry(); homePack.Retry(); }
#endif
            if(music)music.mute=!musicEnabled;
            SaveAudioSetting(MusicKey,musicEnabled);
        }
        AudioSource speaker;
        AudioSource patienceAlert;
        enum Cue { ButtonTap, DishRight, DishWrong, PotatoChop, FryerSizzle, FriesLift,
                   DrinkPour, BagFold, BagSeal, ServeOrder, ShiftReport,
                   PotatoChop2, PotatoChop3, PotatoChop4, PatienceAlert,
                   Tap, Cook, Coin, Recipe, Shutter, Patience, Soothe, CoinDrop }
        static readonly Cue[] knifeHits = { Cue.PotatoChop, Cue.PotatoChop2, Cue.PotatoChop3, Cue.PotatoChop4 };
        static readonly float[] knifeLevels = { 1f, .96f, .98f, .99f, .96f, 1f };
        // Playback gains from the approved mix. Frequent taps and knife hits are softer.
        static float CueGain(Cue cue)
        {
            switch(cue)
            {
                case Cue.ButtonTap: return .90f;
                case Cue.DishRight: return .41f;
                case Cue.DishWrong: return .43f;
                case Cue.FryerSizzle: return .22f;
                case Cue.FriesLift: return .34f;
                case Cue.DrinkPour: return .51f;
                case Cue.BagFold: return .43f;
                case Cue.BagSeal: return .85f;
                case Cue.ServeOrder: return .42f;
                case Cue.ShiftReport: return .33f;
                case Cue.Coin:
                case Cue.Soothe: return .84f;
                case Cue.Recipe: return .91f;
                case Cue.Patience:
                case Cue.PatienceAlert: return .92f;
                case Cue.CoinDrop: return .65f;
                default: return 1f;
            }
        }
        int lastServeFrame=-1;
        AudioClip[] cues;
        AudioSource pourAudio, bagAudio;
        bool wasPacking;
        int soundSequence;

        void PlayCue(Cue cue, float volume=1f)
        {
            if(!speaker || speaker.mute || !cues[(int)cue])return;
            soundSequence++;
            // Auto-service can deliver both fries and a drink in one frame.
            if(cue==Cue.ServeOrder)
            {
                if(lastServeFrame==Time.frameCount)return;
                lastServeFrame=Time.frameCount;
            }
            speaker.PlayOneShot(cues[(int)cue],CueGain(cue)*volume);
        }

        AudioSource CueSource(Cue cue, bool loop)
        {
            var source=gameObject.AddComponent<AudioSource>();
            source.playOnAwake=false;
            source.loop=loop;
            source.clip=cues[(int)cue];
            source.volume=CueGain(cue);
            return source;
        }

        void UpdateStationAudio()
        {
            if(!speaker)return;
            bool active=!speaker.mute && !paused && !servicePaused && service!=null && !service.Ended;
            bool pouring=active && service.Pouring;
            if(pouring && !pourAudio.isPlaying && pourAudio.clip)pourAudio.Play();
            else if(!pouring && pourAudio.isPlaying)pourAudio.Stop();
            bool packing=active && service.Packing;
            if(packing && !wasPacking && bagAudio.clip)bagAudio.Play();
            else if(!packing && bagAudio.isPlaying)bagAudio.Stop();
            wasPacking=packing;
        }
        AudioSource music;
        AudioClip kitchenMusic, dayMusic;
        const string SpringHome="SpringClementine", SpringDay="SpringFolkChinese";
        bool musicPaused;
        AudioClip LoadMusic(string regular,string seasonal)
        {
            var clip=SpringFestival ? Resources.Load<AudioClip>(seasonal) : null;
            if(!clip) clip=Resources.Load<AudioClip>(regular);
            if(!clip) Debug.LogWarning("Missing music resource: "+regular,this);
            return clip;
        }
        AudioClip HomeTrack() => LoadMusic("PicnicOrbit",SpringHome);
        AudioClip ServiceTrack() => LoadMusic("BounceBean-Full-Loop",SpringDay);
        void StartFeedback()
        {
            int defaultOn=PlayerPrefs.GetInt("ck.silent",0)==1?0:1;
            effectsEnabled=PlayerPrefs.GetInt(EffectsKey,defaultOn)==1;
            musicEnabled=PlayerPrefs.GetInt(MusicKey,defaultOn)==1;
            economyMode=PlayerPrefs.GetInt("ck.power",SystemInfo.systemMemorySize>0&&SystemInfo.systemMemorySize<=3072?1:0)==1;
            Application.targetFrameRate=economyMode?30:60;
            if(Application.isBatchMode)return;
            if(!FindObjectOfType<AudioListener>())gameObject.AddComponent<AudioListener>();
            speaker=gameObject.AddComponent<AudioSource>();
            speaker.playOnAwake=false;
            speaker.mute=!effectsEnabled;
            var names=Enum.GetNames(typeof(Cue));
            cues=new AudioClip[names.Length];
            for(int i=0;i<names.Length;i++)
            {
                cues[i]=Resources.Load<AudioClip>(names[i]);
                if(!cues[i])Debug.LogWarning("Missing sound: "+names[i],this);
            }
            pourAudio=CueSource(Cue.DrinkPour,true);
            bagAudio=CueSource(Cue.BagFold,false);
            patienceAlert=CueSource(Cue.PatienceAlert,false);
#if !CK_WX_PACKS || UNITY_EDITOR
            kitchenMusic=HomeTrack();
            dayMusic=ServiceTrack();
#endif
            music=gameObject.AddComponent<AudioSource>();
            music.playOnAwake=false;
            music.loop=true;
            music.volume=0f;
            music.mute=!musicEnabled;
        }
        void UpdateMusic()
        {
            if(!music)return;
            bool pauseMusic=service!=null && (servicePaused || service.Ended);
            if(musicPaused!=pauseMusic){
                musicPaused=pauseMusic;
                if(musicPaused && patienceAlert)patienceAlert.Stop();
                if(musicPaused)music.Pause();
                else music.UnPause();
            }
            if(musicPaused)return;
#if CK_WX_PACKS && !UNITY_EDITOR
            if(!musicEnabled)return;
            if(service!=null && !dayMusic && dayPack.Ready())
                dayMusic=dayPack.Music("bouncebean-full-loop",SpringDay);
            if(service==null && !kitchenMusic && homePack.Ready())
                kitchenMusic=homePack.Music("picnicorbit",SpringHome);
            var target=service!=null ? dayMusic : kitchenMusic;
#else
            var target=service!=null && dayMusic ? dayMusic : kitchenMusic;
#endif
            float step=Time.unscaledDeltaTime*1.2f;
            if(music.clip!=target){
                music.volume=Mathf.MoveTowards(music.volume,0f,step);
                if(music.volume>0f)return;
                music.Stop();
                music.clip=target;
                if(target)music.Play();
            }
            float volume=.32f;
            if(target && music.volume!=volume)
                music.volume=Mathf.MoveTowards(music.volume,volume,step);
        }
        void PlayPatienceAlert()
        {
            if(!speaker || speaker.mute)return;
            if(!patienceAlert.clip || patienceAlert.clip.loadState==AudioDataLoadState.Failed)
            {
                patienceAlert.clip=cues[(int)Cue.Patience];
                patienceAlert.volume=CueGain(Cue.Patience);
                if(!patienceAlert.clip || patienceAlert.clip.loadState==AudioDataLoadState.Failed)return;
            }
            // Nearby warnings from different guests should not restart the same bell.
            if(!patienceAlert.isPlaying)patienceAlert.Play();
        }
        void StopFeedback()
        {
            if(pourAudio)pourAudio.Stop();
            if(bagAudio)bagAudio.Stop();
            if(patienceAlert)patienceAlert.Stop();
            if(music)music.Stop();
        }
    }
}
