using UnityEngine;
using UnityEngine.UI;

namespace Sanctuary.Home
{
    public sealed class RadioBuddy : MonoBehaviour
    {
        const string Key="Shelter.Radio.Enabled";
        const float Beat=60f/80;
        AudioSource music;
        Material face;
        Graphic indicator;
        bool listening;
        float age, energy;
        int resumeAt;
        public bool Listening=>listening;

        public void Initialize(RawImage portrait, Graphic light, Camera camera)
        {
            indicator=light;
            face=new Material(Resources.Load<Shader>("Home/RadioBuddy")){hideFlags=HideFlags.HideAndDontSave};
            portrait.material=face;
            music=gameObject.AddComponent<AudioSource>();
            music.playOnAwake=false;
            music.spatialBlend=0;
            music.loop=true;
            music.volume=.23f;
            music.clip=Resources.Load<AudioClip>("Home/WorkshopRadio");
            if(Application.isPlaying && !camera.GetComponent<AudioListener>() && !FindObjectOfType<AudioListener>())
                camera.gameObject.AddComponent<AudioListener>();
            listening=PlayerPrefs.GetInt(Key,1)!=0;
            Resume();
            Pose(0,0,0);
        }

        public void Toggle()
        {
            listening=!listening;
            if(Application.isPlaying)
            {
                PlayerPrefs.SetInt(Key,listening?1:0);
                PlayerPrefs.Save();
            }
            if(!listening)Pause();
            Resume();
        }

        void Resume()
        {
            indicator.color=listening ? new Color(1,.86f,.29f) : new Color(.23f,.13f,.08f);
            if(!Application.isPlaying || !listening || !music.clip || music.isPlaying)return;
            music.timeSamples=resumeAt;
            music.Play();
        }

        void Pause()
        {
            if(!music || !Application.isPlaying || !music.isPlaying)return;
            resumeAt=music.timeSamples;
            music.Stop();
        }

        void OnEnable(){if(music)Resume();}
        void OnDisable()=>Pause();
        void OnDestroy()
        {
            if(!face)return;
            if(Application.isPlaying)Destroy(face);
            else DestroyImmediate(face);
        }

        void Update()
        {
            age+=Time.unscaledDeltaTime;
            energy=Mathf.MoveTowards(energy,music.isPlaying?1:0,Time.unscaledDeltaTime*4);
            float clock=music.clip ? (float)music.timeSamples/music.clip.frequency : 0;
            Pose(age,clock,energy);
        }

        static float Ease(float x)=>Mathf.SmoothStep(0,1,x);
        static float Blink(float t)=>Ease(t/.065f)*(1-Ease((t-.088f)/.108f));
        static float Look(float t,float hold)=>Ease(t/.52f)*(1-Ease((t-hold)/.64f));

        // The eyes lead each turn. The idle clock runs independently of the radio.
        public void Pose(float seconds,float songTime,float amplitude)
        {
            float t=Mathf.Repeat(seconds,21.7f);
            float blink=Blink(t-1.64f)+Blink(t-5.38f)+Blink(t-8.94f)+Blink(t-9.21f)
                +Blink(t-13.32f)+Blink(t-17.88f)+Blink(t-20.41f);
            float Gaze(float s)=>-.73f*Look(s-2.25f,1.88f)+.36f*Look(s-6.2f,1.72f)
                -.56f*Look(s-11.8f,1.24f)+.42f*Look(s-14.85f,1.85f)-.44f*Look(s-18.78f,.97f);
            float turn=Gaze(t);
            float yaw=.265f+turn+.028f*Mathf.Sin(seconds*1.64f);
            float phase=(songTime-.048f)*(2*Mathf.PI/Beat);
            float pulse=.5f+.5f*Mathf.Cos(phase);
            float nod=(pulse*pulse-.34f)*(.87f+.19f*Mathf.Cos(phase*.5f))*amplitude;
            nod+=.16f*Mathf.Sin(seconds*2.1f);
            face.SetVector("_Pose",new Vector4(yaw,nod,1-blink,Gaze(t+.11f)-turn));
            face.SetFloat("_Pulse",pulse*amplitude);
        }
    }
}
