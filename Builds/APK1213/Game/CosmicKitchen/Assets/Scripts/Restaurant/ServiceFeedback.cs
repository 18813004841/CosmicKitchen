using System;
#if !ORBIT_DESKTOP
using UnityEngine;
#endif
namespace CosmicKitchen
{
    public sealed partial class RestaurantMainScene
    {
        float receiptTime, celebrationTime;
        int receiptCoins,receiptTips,receiptOrders;
        string celebration;
        bool economyMode=false;
#if !ORBIT_DESKTOP
        AudioSource speaker;
        AudioSource music;
        AudioClip kitchenMusic, battleMusic;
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
        void StartFeedback()
        {
            economyMode=PlayerPrefs.GetInt("ck.power",SystemInfo.systemMemorySize>0&&SystemInfo.systemMemorySize<=3072?1:0)==1;
            Application.targetFrameRate=economyMode?30:60;
            if(Application.isBatchMode)return;
            if(!FindObjectOfType<AudioListener>())gameObject.AddComponent<AudioListener>();
            speaker=gameObject.AddComponent<AudioSource>();
            speaker.playOnAwake=false;
            speaker.mute=PlayerPrefs.GetInt("ck.silent",0)==1;
            sounds=new[]{Chime("Tap",660),Chime("Cook",392,523),Chime("Coin",1046,1318),Chime("Recipe",523,659,784,1046)};
            kitchenMusic=Resources.Load<AudioClip>("PicnicOrbit");
            battleMusic=Resources.Load<AudioClip>("BlackSignal");
            if(!kitchenMusic || !battleMusic)
                Debug.LogWarning("Missing music resource: "+(!kitchenMusic?"PicnicOrbit":"BlackSignal"),this);
            music=gameObject.AddComponent<AudioSource>();
            music.playOnAwake=false;
            music.loop=true;
            music.volume=0f;
            music.mute=speaker.mute;
        }
        void UpdateMusic()
        {
            if(!music)return;
            // The run persists across turns, reward selection and the results screen.
            var target=run!=null && battleMusic ? battleMusic : kitchenMusic;
            float step=Time.unscaledDeltaTime*1.2f;
            if(music.clip!=target){
                music.volume=Mathf.MoveTowards(music.volume,0f,step);
                if(music.volume>0f)return;
                music.Stop();
                music.clip=target;
                if(target)music.Play();
            }
            float volume=target==battleMusic ? .25f : .32f;
            if(target && music.volume!=volume)
                music.volume=Mathf.MoveTowards(music.volume,volume,step);
        }
        void StopFeedback()
        {
            if(music)music.Stop();
            if(sounds!=null)foreach(var clip in sounds)if(clip)Destroy(clip);
        }
#endif
        void Sound(int index)
        {
#if !ORBIT_DESKTOP
            if(speaker && !speaker.mute)speaker.PlayOneShot(sounds[index]);
#endif
        }
        void Celebrate(string text)
        {
            celebration=text;
            celebrationTime=1.45f;
            Sound(3);
        }
        void CheckFeedback(int oldLevel,int oldCount,int oldOpen)
        {
            if(page==0){
                receiptTime=Math.Max(0,receiptTime-.05f);
                celebrationTime=Math.Max(0,celebrationTime-.05f);
            }
            if(game.completed!=oldCount && page!=1){
                if(receiptTime<.45f){receiptCoins=receiptTips=receiptOrders=0;Sound(2);}
                receiptTime=1.15f;
                receiptCoins+=game.frameSales;
                receiptTips+=game.frameTips;
                receiptOrders+=game.completed-oldCount;
            }
            if(game.level>oldLevel)Celebrate(game.level==2?"Lv.2   新菜可上架 · 汉堡":"餐厅升至 Lv."+game.level);
            if(game.upstairsSales>oldOpen && oldOpen==0)Celebrate("首笔楼上收入到账！");
        }

        void GoalRibbon()
        {
            if(page!=0)return;
            float y=height-189;
            if(receiptTime>0){
                float f=1-receiptTime/1.15f;
                float top=y-15*f;
                Badge(99,top,522,56,Ink);
                Icon(Symbol.Coin,144,top+28,40);
                string bonus=receiptTips>0?"   小费 +"+receiptTips:"";
                Text(172,top,425,56,(receiptOrders>1?receiptOrders+" 桌":"顾客结账")+"   +"+receiptCoins+bonus,23,Gold);
                return;
            }
            if(celebrationTime>0){
                Badge(85,y,550,57,Ink);
                Text(132,y,456,57,celebration,23,Gold);
                for(int i=0;i<2;i++)Icon(Symbol.Star,119+482*i,y+28,34+6*(float)Math.Sin(celebrationTime*10));
                HitBox(85,y,550,57,()=>celebrationTime=0);
                return;
            }
            if(messageTime>0){
                Badge(96,y,528,56,Ink);
                Text(96,y,528,56,kitchenMessage,kitchenMessage.Length>25?15:20,Cream);
                return;
            }
            string title;
            Action go;
            Symbol icon;
            if(game.NeedsAid){
                title="沙拉原料不足  ·  免费领取应急食材";go=()=>OpenList(3);icon=Symbol.Crate;
            }else if(game.completed==0 && game.chefs==0){
                title="首单  ·  接单后选齐食材，长按制作";icon=Symbol.Dish;
                go=()=>{var order=game.guests.Find(g=>g.phase==Phase.Queue);if(order!=null)Accept(order);};
            }else if(game.chefs==0){
                title=game.roster.Count==0?"招募第一位厨师  ·  "+game.rules.drawPrice+" 金币":"安排厨师  ·  自动接单和按需补料";
                go=()=>OpenCrew(game.roster.Count==0?1:0);icon=Symbol.Hat;
            }else if(game.Floors>game.Open){
                title="二楼已解锁  ·  安排一名服务员";go=()=>OpenCrew(0);icon=Symbol.Hat;
            }else if(game.level>=2&&!game.menu[1]){
                title="汉堡已开放  ·  前往菜谱上架";go=()=>OpenList(2);icon=Symbol.Book;
            }else if(game.Floors==1){
                title=game.level<2?"下一道菜  ·  Lv.2 汉堡":"Lv.5 开二楼  ·  "+(game.roster.Count<2?"准备第二名员工":"服务员待上岗");
                title+="   "+game.xp+"/"+game.Goal;
                go=game.level<2?(Action)(()=>OpenList(2)):()=>OpenCrew(game.roster.Count<2?1:0);
                icon=game.level<2?Symbol.Book:Symbol.Hat;
            }else if(game.upstairsSales==0){
                title="二楼营业中  ·  查看首桌配送";go=()=>focus=2;icon=Symbol.Dish;
            }else{
                int next=game.AvailableRecipe();
                if(next>=0){
                    title="可上架  ·  "+game.dishes[next].label+"   "+game.dishes[next].unlockPrice+" 金币";
                    icon=Symbol.Book;
                    go=()=>{OpenList(2);listPage=next/MenuRows;};
                }else if(game.Floors<10){
                    title="下一层  ·  Lv."+(game.Floors*5)+"    当前经验 "+game.xp+"/"+game.Goal;
                    icon=Symbol.Diner;go=()=>focus=0;
                }else return;
            }
            Badge(83,y,554,57,Ink);
            Icon(icon,120,y+28,37);
            Text(145,y,446,57,title,20,Cream);
            Text(581,y,45,57,"›",31,Gold);
            HitBox(83,y,554,57,go);
        }
    }
}
