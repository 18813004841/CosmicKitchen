using System;
using UnityEngine;
namespace CosmicKitchen
{
    public sealed partial class RestaurantMainScene
    {
        bool economyMode=false;
        AudioSource speaker;
        AudioSource music;
        AudioClip kitchenMusic, dayMusic;
        bool musicPaused;
        AudioClip[] sounds;
        static AudioClip Chime(string name,params int[] notes)
        {
            const int hz=22050;
            int length=notes.Length==1?1600:3200;
            var samples=new float[length*notes.Length];
            for(int n=0;n<notes.Length;n++)
                for(int i=0;i<length;i++){
                    double t=(double)i/length;
                    double wave=2*Math.PI*i*notes[n]/hz;
                    samples[n*length+i]=(float)(Math.Min(1,t*25)*(1-t)*(1-t)*(.18*Math.Sin(wave)+.045*Math.Sin(wave*2)));
                }
            var clip=AudioClip.Create(name,samples.Length,1,hz,false);
            clip.SetData(samples,0);
            return clip;
        }
        static AudioClip ShutterClip()
        {
            const int hz=22050;
            var samples=new float[3500];
            var noise=new System.Random(17);
            // Two short mechanical clicks, for closing and reopening the shutter.
            for(int i=0;i<samples.Length;i++)
            {
                bool second=i>=1450;
                double t=(i-(second?1450:0))/(double)hz;
                double click=.32*(noise.NextDouble()-.5)+.09*Math.Sin(2*Math.PI*(second?730:1250)*t);
                samples[i]=(float)(click*Math.Exp(-85*t));
            }
            var clip=AudioClip.Create("Shutter",samples.Length,1,hz,false);
            clip.SetData(samples,0);
            return clip;
        }
        AudioClip LoadMusic(string name)
        {
            var clip=Resources.Load<AudioClip>(name);
            if(!clip)Debug.LogWarning("Missing music resource: "+name,this);
            return clip;
        }
        void StartFeedback()
        {
            economyMode=PlayerPrefs.GetInt("ck.power",SystemInfo.systemMemorySize>0&&SystemInfo.systemMemorySize<=3072?1:0)==1;
            Application.targetFrameRate=economyMode?30:60;
            if(Application.isBatchMode)return;
            if(!FindObjectOfType<AudioListener>())gameObject.AddComponent<AudioListener>();
            speaker=gameObject.AddComponent<AudioSource>();
            speaker.playOnAwake=false;
            speaker.mute=PlayerPrefs.GetInt("ck.silent",0)==1;
            sounds=new[]{Chime("Tap",660),Chime("Cook",392,523),Chime("Coin",1046,1318),Chime("Recipe",523,659,784,1046),ShutterClip(),Chime("Patience",988,740,988),Chime("Soothe",659,988,1318),Chime("CoinDrop",2093,2637,3136)};
            kitchenMusic=LoadMusic("PicnicOrbit");
            dayMusic=LoadMusic("BounceBean-Full-Loop");
            music=gameObject.AddComponent<AudioSource>();
            music.playOnAwake=false;
            music.loop=true;
            music.volume=0f;
            music.mute=speaker.mute;
        }
        void UpdateMusic()
        {
            if(!music)return;
            bool pauseMusic=service!=null && (servicePaused || service.Ended);
            if(musicPaused!=pauseMusic){
                musicPaused=pauseMusic;
                if(musicPaused)music.Pause();
                else music.UnPause();
            }
            if(musicPaused)return;
            var target=service!=null && dayMusic ? dayMusic : kitchenMusic;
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
        void StopFeedback()
        {
            if(music)music.Stop();
            if(sounds!=null)foreach(var clip in sounds)if(clip)Destroy(clip);
        }
        void Sound(int index)
        {
            if(speaker && !speaker.mute)speaker.PlayOneShot(sounds[index]);
        }
    }
}
