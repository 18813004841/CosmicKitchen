// Scripted zero-staff run, captured by the same Windows renderer as the preview.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;

namespace CosmicKitchen
{
    public sealed partial class RestaurantMainScene
    {
        long replayClock;
        void RecordOpening(string directory)
        {
            Directory.CreateDirectory(directory);
            path=Path.Combine(directory,"journey-test.json");
            replayClock=1;
            game.seed=2*71237;
            Bind();
            var random=new Random(2);
            var frames=new StringBuilder();
            var events=new List<object>();
            int open=0,finish=0,recorded=0;
            int started=-1;
            int first=-1;
            int lastLevel=1;
            Phase? phase=null;
            for(int t=0;t<24000;t++)
            {
                replayClock=1+t/20;
                int tickIndex=t;
                void Mark(string title)=>events.Add(new {t=tickIndex, title=title});
                if(t==0)Mark("新店开门");
                if(started<0 && game.guests.Any(g=>g.phase==Phase.Queue))started=t;
                if(started>=0){
                    int elapsed=t-started;
                    if(elapsed==10){
                        Accept(game.guests.First(g=>g.phase==Phase.Queue));
                        Mark("接下首单");
                    }
                    if(elapsed>=20 && elapsed<=40 && elapsed%10==0)game.SelectIngredient((elapsed-20)/10);
                    if(elapsed==50){CookPointer(355,HoldTop+35,true);Mark("长按制作");}
                }
                if(game.completed==1 && first<0){first=t;Mark("首单结账");}
                if(first>=0 && t==first+40){
                    game.Assign(game.Draw(random),true,replayClock);
                    Mark("招募并派出厨师");
                }
                if(game.completed>=12 && game.roster.Count==1 && game.coins>=110){
                    game.Draw(random);Mark("预留第二名员工");
                }
                if(game.level!=lastLevel){lastLevel=game.level;Mark("餐厅达到 Lv."+lastLevel);}
                if(game.level>=5 && game.staff.Count==0 && game.roster.Count>=2){
                    game.Assign(game.roster[1],false,replayClock);
                    open=t;Mark("服务员到岗，二楼开业");
                }
                if(t%100==0)
                    for(int i=1;i<5;i++)
                        if(game.coins>=game.dishes[i].unlockPrice+30 && game.Unlock(i)){
                            Celebrate("新菜上架  ·  "+game.dishes[i].label);
                            Mark("上架"+game.dishes[i].label);
                        }
                StepKitchen();
                Fly(.05f);
                var upstairs=game.guests.Find(g=>g.level==2 && g.phase!=Phase.Leaving);
                if(upstairs!=null && phase!=upstairs.phase && game.upstairsSales==0){
                    phase=upstairs.phase;
                    string[] stages={"进店","等待点餐","厨房排队","制作中","待取餐","配送中","正在用餐"};
                    if((int)phase>=0 && (int)phase<stages.Length)Mark("二楼 · "+stages[(int)phase]);
                    focus=phase==Phase.Queue||phase==Phase.Cooking||phase==Phase.Ready?1:2;
                }
                if(game.upstairsSales>0 && finish==0){
                    finish=t;
                    focus=1;
                    Mark("二楼首桌收款");
                }
                int interval=t<400 || open>0?5:20;
                if(t%interval==0 || events.Count!=recorded){
                    recorded=events.Count;
                    using(var bitmap=new Bitmap(360,640))
                    using(var graphics=Graphics.FromImage(bitmap))
                    using(var jpg=new MemoryStream()){
                        Draw(graphics,.5f);
                        bitmap.Save(jpg,System.Drawing.Imaging.ImageFormat.Jpeg);
                        frames.Append("[").Append(t).Append(",'").Append(Convert.ToBase64String(jpg.ToArray())).Append("'],\n");
                    }
                }
                if(finish>0 && t>finish+40)break;
            }
            if(finish==0 || open==0 || !game.menu[1])throw new Exception("Opening run incomplete");
            string template;
            using(var reader=new StreamReader(Resource("Replay.html")))template=reader.ReadToEnd();
            File.WriteAllText(Path.Combine(directory,"Opening.html"),template.Replace("/*events*/",json.Serialize(events)).Replace("/*frames*/",frames.ToString()),Encoding.UTF8);
            File.WriteAllText(Path.Combine(directory,"journey.json"),json.Serialize(events));
        }
    }
}
