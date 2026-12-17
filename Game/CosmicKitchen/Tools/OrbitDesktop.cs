// Standalone Windows preview. Shares the simulation, page layout and button actions with Unity.
using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Web.Script.Serialization;

namespace CosmicKitchen
{
    static class Mathf
    {
        public static float Min(float a,float b) => Math.Min(a,b);
        public static float Max(float a,float b) => Math.Max(a,b);
        public static float Clamp(float a,float low,float high) => Max(low,Min(a,high));
        public static int CeilToInt(float a) => (int)Math.Ceiling(a);
    }

    public sealed partial class RestaurantMainScene
    {
        float height=1280;
        float bottom => height-168;

        readonly JavaScriptSerializer json=new JavaScriptSerializer();
        string path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"CosmicKitchen","preview-v2.json");
        readonly Dictionary<string,Bitmap> images=new Dictionary<string,Bitmap>();
        readonly List<KeyValuePair<RectangleF,Action>> buttons=new List<KeyValuePair<RectangleF,Action>>();
        Diner game;
        Graphics canvas;

        long Now => replayClock>0?replayClock:DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        static Stream Resource(string name)
        {
            var a=Assembly.GetExecutingAssembly();
            return a.GetManifestResourceStream(a.GetManifestResourceNames().First(x=>string.Equals(name,x,StringComparison.OrdinalIgnoreCase)));
        }
        T Read<T>(string name)
        {
            using(var reader=new StreamReader(Resource(name))) return json.Deserialize<T>(reader.ReadToEnd());
        }
        void Bind() { game.Bind(Read<RecipeBook>("Menu.json").rows,Read<Pantry>("Ingredients.json").rows); game.Configure(Read<Expedition>("Expedition.json")); }
        readonly DataContractJsonSerializer serializer=new DataContractJsonSerializer(typeof(Diner));
        string Serialize()
        {
            using(var stream=new MemoryStream())
            {
                serializer.WriteObject(stream,game);
                return Encoding.UTF8.GetString(stream.ToArray());
            }
        }
        Diner Restore(string data)
        {
            using(var stream=new MemoryStream(Encoding.UTF8.GetBytes(data))) return (Diner)serializer.ReadObject(stream);
        }
        bool saveError;
        void Save()
        {
            try { WriteSave(); saveError=false; }
            catch(IOException) { saveError=true; }
            catch(UnauthorizedAccessException) { saveError=true; }
        }
        void WriteSave()
        {

            Directory.CreateDirectory(Path.GetDirectoryName(path));
            CheckpointRun();
            game.Payroll(Now);
            game.savedAt=Math.Max(game.savedAt,Now);
            ProgressFile.Write(path,Serialize());
        }
        static Color Hex(uint rgb) => Color.FromArgb(unchecked((int)(0xff000000|rgb)));
        static Color Tint(float r,float g,float b,float a) => Color.FromArgb((int)(a*255),(int)(r*255),(int)(g*255),(int)(b*255));
        float cardOpacity=1;
        void FadingImage(Bitmap image,RectangleF bounds,float x,float y,float w,float h)
        {
            using(var attrs=new System.Drawing.Imaging.ImageAttributes()){
                attrs.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix{Matrix33=cardOpacity});
                canvas.DrawImage(image,Rectangle.Round(bounds),x,y,w,h,GraphicsUnit.Pixel,attrs);
            }
        }
        void Box(float x,float y,float w,float h,Color c,float radius=0)
        {
            if(w<=0||h<=0) return;
            using(var brush=new SolidBrush(Color.FromArgb((int)(c.A*cardOpacity),c)))
            using(var shape=new GraphicsPath())
            {
                float d=Math.Min(radius*2,Math.Min(w,h));
                if(d<2) { canvas.FillRectangle(brush,x,y,w,h); return; }
                shape.AddArc(x,y,d,d,180,90);
                shape.AddArc(x+w-d,y,d,d,270,90);
                shape.AddArc(x+w-d,y+h-d,d,d,0,90);
                shape.AddArc(x,y+h-d,d,d,90,90);
                shape.CloseFigure();
                canvas.FillPath(brush,shape);
            }
        }
        void Text(float x,float y,float w,float h,string value,int size,Color color,bool start=false)
        {
            using(var font=new Font("Microsoft YaHei",size,FontStyle.Bold,GraphicsUnit.Pixel))
            using(var brush=new SolidBrush(Color.FromArgb((int)(color.A*cardOpacity),color)))
            using(var fmt=new StringFormat {Alignment=start?StringAlignment.Near:StringAlignment.Center,LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap})
                canvas.DrawString(value,font,brush,new RectangleF(x,y,w,h),fmt);
        }
        PointF? press;
        bool Holding(float x,float y,float w,float h) =>
            press.HasValue && new RectangleF(x,y,w,h).Contains(press.Value);
        void HitBox(float x,float y,float w,float h,Action action) =>
            buttons.Add(new KeyValuePair<RectangleF,Action>(new RectangleF(x,y,w,h),action));
        Bitmap Picture(string name)
        {
            if(!images.TryGetValue(name,out var bitmap))
            {
                using(var stream=Resource(name+(name.StartsWith("TourAlbum/")?".jpg":".png")))
                using(var source=new Bitmap(stream)) bitmap=images[name]=new Bitmap(source);
            }
            return bitmap;
        }
        void Image(string name,float x,float y,float w,float h,bool shadow=false)
        {
            var tex=Picture(name);
            float s=Math.Min(w/tex.Width,h/tex.Height);
            if(shadow)
            {
                using(var attrs=new System.Drawing.Imaging.ImageAttributes())
                {
                    var matrix=new System.Drawing.Imaging.ColorMatrix{Matrix00=0,Matrix11=0,Matrix22=0};
                    attrs.SetColorMatrix(matrix);
                    var rect=Rectangle.Round(new RectangleF(x-tex.Width*s/2,y+(h-tex.Height*s)/2,tex.Width*s,tex.Height*s));
                    canvas.DrawImage(tex,rect,0,0,tex.Width,tex.Height,GraphicsUnit.Pixel,attrs);
                }
                return;
            }
            if(cardOpacity<1){FadingImage(tex,new RectangleF(x-tex.Width*s/2,y+(h-tex.Height*s)/2,tex.Width*s,tex.Height*s),0,0,tex.Width,tex.Height);return;}
            canvas.DrawImage(tex,x-tex.Width*s/2,y+(h-tex.Height*s)/2,tex.Width*s,tex.Height*s);
        }
        void Region(string name,float x,float y,float w,float h,float u,float v,float sw,float sh)
        {
            var t=Picture(name);
            if(sw<0)
            {
                var state=canvas.Save();
                canvas.TranslateTransform(x+w,y);
                canvas.ScaleTransform(-1,1);
                canvas.DrawImage(t,new RectangleF(0,0,w,h),new RectangleF(t.Width*(u+sw),t.Height*v,-t.Width*sw,t.Height*sh),GraphicsUnit.Pixel);
                canvas.Restore(state);
                return;
            }
            if(cardOpacity<1){FadingImage(t,new RectangleF(x,y,w,h),t.Width*u,t.Height*v,t.Width*sw,t.Height*sh);return;}
            canvas.DrawImage(t,new RectangleF(x,y,w,h),new RectangleF(t.Width*u,t.Height*v,t.Width*sw,t.Height*sh),GraphicsUnit.Pixel);
        }
        void Draw(Graphics g,float scale)
        {
            canvas=g;
            buttons.Clear();
            g.ScaleTransform(scale,scale);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.InterpolationMode=InterpolationMode.HighQualityBilinear;
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            if(RevealingHero){RevealCard();return;}
            DrawRestaurant();
            if(page!=0){buttons.Clear();Panel();}
        }

        void Capture(string file)
        {
            using(var b=new Bitmap(720,(int)height))
            using(var g=Graphics.FromImage(b))
            {
                Draw(g,1);
                b.Save(file,System.Drawing.Imaging.ImageFormat.Png);
            }
        }
        // Compare against the preceding normal capture at the same safe height.
        void VerifyNotch(string file)
        {
            var targets=buttons.Select(b=>b.Key).ToArray();
            const int inset=92;
            using(var b=new Bitmap(720,(int)height+inset))
            using(var g=Graphics.FromImage(b))
            {
                g.TranslateTransform(0,inset);
                topInset=inset;
                try { Draw(g,1); }
                finally { topInset=0; }
                if(!targets.SequenceEqual(buttons.Select(hit=>hit.Key)))
                    throw new Exception("Safe area moved controls: "+file);
                for(int y=1;y<inset;y+=5)
                    for(int x=2;x<719;x+=13)
                        if(b.GetPixel(x,y).A<250)throw new Exception("Uncovered top: "+file);
                b.Save(file,System.Drawing.Imaging.ImageFormat.Png);
            }
        }
        void Click(float x,float y)
        {
            for(int i=buttons.Count-1;i>=0;i--)
                if(buttons[i].Key.Contains(x,y)){buttons[i].Value();break;}
        }
        void CaptureDirections(string dir)
        {
            using(var b=new Bitmap(1120,990))
            using(var g=Graphics.FromImage(b))
            {
                canvas=g;
                g.Clear(Color.FromArgb(192,233,232));
                g.InterpolationMode=InterpolationMode.HighQualityBilinear;
                for(int r=0;r<6;r++)
                {
                    int dirX=r%2==0?-1:1;
                    int feet=r*165+159;
                    if(dirX>0)Box(0,feet-159,1120,165,Paper);
                    Text(6,feet-110,60,60,dirX>0?"→":"←",32,Ink);
                    for(int i=0;i<5;i++)
                    {
                        float x=170+i*207;
                        if(r<2)GuestTravel(new Customer{skin=i,facing=dirX,stride=.16f},x,feet,172);
                        else ServerMotion(new Server{skin=i,facing=dirX,stride=.16f,carrying=r>=4},
                            new Customer{dish=0},x,feet,172);
                    }
                }
                b.Save(Path.Combine(dir,"Directions.png"),System.Drawing.Imaging.ImageFormat.Png);
            }
        }
        void VerifyDiningRoutes(string dir)
        {
            game.guests.Clear();
            game.staff.Clear();
            game.staff.Add(new Server{floor=1});
            foreach(int h in new[]{1040,1280,1560}){
                height=h;
                for(int seat=0;seat<4;seat++){
                    var guest=new Customer{floor=2,level=2,seat=seat,skin=seat,facing=-1};
                    DiningGuestPosition(guest,0,out float aisle,out float door);
                    DiningGuestPosition(guest,1,out float end,out float lane);
                    if(aisle<=SeatX(1)+128*Zoom || Math.Abs(end-SeatX(seat))>.01f ||
                       lane<=SeatY(seat)+108*Zoom || lane>=height-112)
                        throw new Exception("Dining route clearance: "+seat);
                    for(int step=0;step<=100;step++){
                        DiningGuestPosition(guest,step/100f,out float x,out float y);
                        if(Math.Abs(x-aisle)>.01f && Math.Abs(y-lane)>.01f ||
                           x<end-.01f || x>aisle || y<door || y>lane+.01f)
                            throw new Exception("Dining route crossed a table: "+seat);
                    }
                    guest.x=Diner.Door-(Diner.Door-guest.Table)*(seat%2==0?.87f:seat==1?.25f:.63f);
                    game.guests.Add(guest);
                }
                Capture(dir+"/DiningRoutes"+h+".png");
                game.guests.Clear();
            }
            height=1280;
        }
        void VerifyCardZoom(string dir)
        {
            Directory.CreateDirectory(dir);
            OpenCrew(1);
            height=1080;
            var unit=game.rules.Unit("Luma");
            var hero=new Employee{id=unit.id,spec=unit,rules=game.rules,level=4,experience=2119};
            game.roster.Add(hero);
            game.coins=4099;
            chosen=hero;
            Capture(dir+"/Start.png");
            Click(175,300);
            if(zoomHero!=hero)throw new Exception("Card tap");
            for(int frame=0;frame<=12;frame++){
                if(frame>0)AdvanceDraw(1f/30);
                Capture(dir+"/Open"+frame+".png");
            }
            if(zoomTime!=CardOpenTime)throw new Exception("Zoom settling");
            Click(360,625); // overlaps the active training button
            if(!zoomClosing||hero.level!=4||game.coins!=4099)throw new Exception("Zoom hit blocking");
            for(int frame=1;frame<=8;frame++){
                AdvanceDraw(1f/30);
                Capture(dir+"/Close"+frame+".png");
            }
            if(zoomHero!=null||chosen!=hero)throw new Exception("Zoom return");
            Click(175,300);
            AdvanceDraw(.14f);
            Capture(dir+"/Interrupt.png");
            ClosePage();
            AdvanceDraw(.25f);
            if(zoomHero!=null||chosen!=hero)throw new Exception("Interrupted zoom");
            ClosePage();
            if(chosen!=null)throw new Exception("Back from details");
            height=1560;
            chosen=new Employee{id="Bobo",spec=game.rules.Unit("Bobo"),rules=game.rules};
            Capture(dir+"/Unowned.png");
            Click(165,500);
            AdvanceDraw(.5f);
            Capture(dir+"/Tall.png");
            if(zoomHero!=chosen)throw new Exception("Unowned zoom");
            Click(12,20);
            AdvanceDraw(.3f);
            if(zoomHero!=null||chosen==null||game.roster.Count!=1)throw new Exception("Backdrop close");
        }
        void VerifyRecruit(string dir)
        {
            Directory.CreateDirectory(dir);
            OpenCrew(1);
            var tiers=game.rules.units.Where(u=>!u.monster).Select(u=>u.quality).Distinct().OrderBy(q=>q).ToArray();
            foreach(int q in tiers)
            {
                var unit=game.rules.units.First(u=>u.quality==q&&!u.monster);
                draws=new[]{new RecruitResult(new Employee{id=unit.id,spec=unit,chef=unit.cook>=unit.serve},0)};
                game.roster.Add(lastDraw);
                drawTime=0;
                if(q==tiers.Last())
                {
                    for(int i=0;i<45;i++){
                        Capture(dir+"/Frame"+i+".png");
                        if(buttons.Count!=(drawTime<DrawReady?0:3))throw new Exception("Recruit controls");
                        AdvanceDraw(1f/30);
                    }
                }
                AdvanceDraw(1);
                Capture(dir+"/Tier"+q+".png");
            }
            height=1040;
            draws[0]=new RecruitResult(lastDraw,game.rules.points[lastDraw.spec.quality]);
            Capture(dir+"/Duplicate.png");
            Click(120,height/2+408);
            if(draws!=null)throw new Exception("Recruit return");
            height=1280;
            recruiting=false;
            game.roster.Clear();
            foreach(var unit in game.rules.units.Where(u=>!string.IsNullOrEmpty(u.card))){
                var hero=new Employee{id=unit.id,skin=unit.skin,spec=unit,rules=game.rules,chef=unit.cook>=unit.serve};
                game.roster.Add(hero);
                draws=new[]{new RecruitResult(hero,0)};
                drawIndex=0;drawTime=1;
                Capture(dir+"/"+unit.id+".png");
                draws=null;
            }
            Capture(dir+"/Collection.png");
            Click(603,979);
            if(crewPage!=1)throw new Exception("Second dormitory page");
            Capture(dir+"/NewServers.png");
            Click(463,640);
            if(chosen!=game.roster[7])throw new Exception("Second page resident");
            Capture(dir+"/Resident.png");
            Click(110,215);
            if(chosen!=null || crewPage!=1)throw new Exception("Return to the same dormitory page");
            foreach(var h in game.roster.Where(h=>!string.IsNullOrEmpty(h.spec.card))){
                chosen=h;
                Capture(dir+"/Details-"+h.id+".png");
                h.chef=!h.chef;
                Capture(dir+"/Reassigned-"+h.id+".png");
                h.chef=!h.chef;
                chosen=null;
            }
            VerifyMultiRecruit(dir);
        }
        void VerifyMultiRecruit(string dir)
        {
            path=Path.Combine(dir,"recruit-test.json");
            game=new Diner{viewFloor=1};Bind();OpenCrew(1);
            int price=game.rules.drawPrice;
            game.coins=10*price-1;
            if(game.Recruit(10)!=null || game.coins!=10*price-1 || game.roster.Count!=0)
                throw new Exception("Unaffordable batch");
            game.coins=22*price;
            Capture(dir+"/RecruitShop.png");
            Click(210,640);AdvanceDraw(1);Capture(dir+"/Single.png");
            Click(360,1050);Click(360,1050);
            if(game.roster.Count!=2 || game.coins!=20*price)throw new Exception("Repeat single");
            AdvanceDraw(1);Capture(dir+"/Second.png");Click(120,1050);
            Capture(dir+"/RecruitShop.png");Click(500,640);Click(500,640);
            if(draws.Length!=10 || game.coins!=10*price || saveError || Restore(File.ReadAllText(path)).coins!=10*price)
                throw new Exception("Ten draw charge or save");
            for(int i=0;i<10;i++){
                var card=draws[i];
                if(card.points!=0 && card.hero.spec.quality<2)continue;
                if(i!=drawIndex)throw new Exception("Spotlight order");
                AdvanceDraw(.8f);
                Capture(dir+"/Spotlight"+i+".png");
                if(i%2==0)Click(360,1050);else AdvanceDraw(.8f);
            }
            if(!DrawSummary)throw new Exception("Summary");
            AdvanceDraw(.5f);Capture(dir+"/Ten.png");
            Click(500,1050);
            if(game.coins!=0 || draws.Length!=10)throw new Exception("Repeat ten");
            for(int i=0;i<10;i++)AdvanceDraw(1.6f);
            height=1040;AdvanceDraw(.5f);Capture(dir+"/TenShort.png");
            if(!DrawSummary || buttons.Count!=1)throw new Exception("Insufficient balance controls");
            Click(165,930);
            if(draws!=null)throw new Exception("Leave summary");
            game=new Diner{coins=10*price};Bind();
            draws=game.Recruit(10,new Random(17));
            var seen=new HashSet<string>();
            foreach(var result in draws){
                bool first=seen.Add(result.hero.id);
                if(result.points!=(first?0:game.rules.points[result.hero.spec.quality]))
                    throw new Exception("Per-card duplicate reward");
            }
            if(game.roster.Count!=seen.Count || game.roster.Sum(h=>h.points)!=draws.Sum(r=>r.points))
                throw new Exception("Batch rewards");
            var low=game.rules.units.First(u=>u.quality==0 && !u.monster);
            draws=Enumerable.Repeat(new RecruitResult(new Employee{spec=low},game.rules.points[0]),10).ToArray();
            ShowRecruit(0);
            if(!DrawSummary)throw new Exception("Low duplicates should skip");
            Capture(dir+"/NoSpotlight.png");
        }
        void VerifyBoarding(string dir)
        {
            height=1187;
            foreach(int skin in new[]{-1,3,0,24,4})
            {
                game=new Diner{level=10,spawn=999,chefs=3};
                Bind();focus=0;
                for(int i=0;i<3;i++)game.floorStyles[i]=3;
                var server=new Server{skin=Math.Max(0,skin),floor=skin<0?1:2,x=skin<0?80:Diner.Door};
                game.staff.Add(server);
                Person p=server;
                if(skin<0)
                {
                    var guest=new Customer{id=1,level=2,floor=2,skin=0,phase=Phase.Leaving};
                    game.guests.Add(guest);p=guest;
                }
                p.ride=Ride.Waiting;p.target=1;
                var riders=new List<Person>{p};
                if(skin==4)
                {
                    var companion=new Customer{id=2,level=2,floor=2,target=1,skin=2,phase=Phase.Leaving,ride=Ride.Waiting};
                    game.guests.Add(companion);riders.Add(companion);
                }
                var lift=game.lift=new Lift{floor=2,direction=-1};
                string stem=dir+"/Board"+(skin<0?"Guest":"Staff"+skin)+"_";
                if(skin==3)
                {
                    p.ride=Ride.Walking;p.x=Diner.Door-12*2.1f;
                    for(int i=12;i>0;i--){
                        p.Walk(1,78,.05f);
                        game.motionTime+=.05f;
                        Capture(stem+"Approach"+i+".png");
                    }
                    p.Walk(1,78,.05f);
                    if(p.ride!=Ride.Waiting)throw new Exception("No hall call");
                }
                Capture(stem+"0.png");
                for(int i=1;i<=82;i++)
                {
                    if(p.floor==1 && p.ride==Ride.Walking)p.Walk(1,60,.05f);
                    lift.Tick(.05f,riders);
                    game.motionTime+=.05f;
                    if(i==4 || i==8 || i==14 || i==21 || i==26 || skin==3)
                        Capture(stem+i+".png");
                    if(i==6 && p.ride!=Ride.Waiting)throw new Exception("Boarded through moving doors");
                    if(i==60 && (p.floor!=1||p.ride!=Ride.Walking||!lift.IsOpen(1)))
                        throw new Exception("Lift transfer "+skin);
                }
                if(lift.IsOpen(1))throw new Exception("Lift did not close");
            }
            foreach(float row in new[]{276f,310f,350f,400f})
            for(int id=0;id<29;id++)
            {
                Person actor=id<5?(Person)new Customer{skin=id}:new Server{skin=id-5};
                var gate=new LiftFrame(row,false);
                var kitchen=new LiftFrame(MiniRoom.StoolDeck(row),true);
                float normal=DeckSize(actor,gate),inside=gate.CabinSize(actor,normal);
                if(Math.Abs(normal-DeckSize(actor,kitchen))>.001f || Math.Abs(inside-kitchen.CabinSize(actor,normal))>.001f)
                    throw new Exception("Lift size changed across decks "+id);
                for(int i=0;i<=16;i++)
                {
                    actor.ride=i==16?Ride.Waiting:Ride.Walking;
                    float x=Diner.Door*7.2f-160+10*i;
                    gate.Place(actor,row*.96f,normal,0,ref x,out float size,out float feet);
                    if(actor.ride==Ride.Waiting && (feet!=gate.Threshold || x!=gate.OutsideX(actor,normal,LiftFrame.Center)))
                        throw new Exception("Waiting pose off sill "+id);
                    if(size!=normal)throw new Exception("Size change outside lift "+id);
                }
                actor.ride=Ride.Walking;
                actor.exitLeft=Lift.ExitTime;
                float last=inside;
                for(int step=0;step<=4;step++)
                {
                    float x=Diner.Door*7.2f-step*15;
                    gate.Place(actor,row*.96f,normal,step*.05f,ref x,out float size,out _);
                    if(size<last-.001f || size>normal+.001f || (step==0 && Math.Abs(size-inside)>.001f))
                        throw new Exception("Exit transition "+id);
                    last=size;
                }
                if(last!=normal)throw new Exception("Exit scale not restored "+id);
            }
        }
        void Verify(string dir)
        {
            new RestaurantMainScene().VerifyBoarding(dir);
            // Check every packaged texture, including late unlocks and rear views.
            foreach(var scene in new[]{"Kitchen","Dining","Orbital","Furnishing"}) Picture(scene);
            LoadCast();
            foreach(var rig in cast.rigs) {
                var image=Picture(rig.texture);
                if(image.Width!=1024 || image.Height!=1024)throw new Exception(rig.id);
            }
            foreach(var dish in game.dishes) Picture(dish.icon);
            foreach(var food in game.foods) Picture(food.icon);
            foreach(string id in new[]{"Luma","Yan","Jinjin","Bobo","AuntGu"}){
                Picture("Restaurant/Guests/Guest_"+id+"/South");
                Picture("Restaurant/Guests/Guest_"+id+"/North");
                Picture("Restaurant/Staff/Chef_"+id+"/North");
                Picture("Restaurant/Staff/Waiter_"+id+"/North");
            }
            var portraits=new HashSet<string>();
            foreach(var unit in game.rules.units.Where(u=>!u.monster)){
                string portrait=Portrait(unit);
                Picture(portrait);
                if(!portraits.Add(portrait))throw new Exception("Duplicate portrait: "+unit.id);
                if(!heroArt.TryGetValue(unit.skin,out var art))continue;
                foreach(int rig in new[]{art.cookRig,art.serverRig})
                    if(rig>=0 && portrait!="KitchenRigs/"+cast.rigs[rig].id+"Idle")
                        throw new Exception("Wrong staff rig: "+unit.id);
            }

            foreach(string name in new[]{"preview-v2.json","preview-v2.json.bak"}){
                string fixture=Path.Combine(dir,"RegressionFixtures",name);
                if(!File.Exists(fixture))continue;
                var restored=Restore(File.ReadAllText(fixture));
                if(restored.level!=5 || restored.coins!=37 || restored.victories.Count!=1 || restored.guests.Count!=1 ||
                    restored.guests[0].manualWork!=0 || restored.trialPending || restored.upstairsSales!=0)
                    throw new Exception("Pre-update save "+name);
            }
            path=Path.Combine(dir,"preview-test.json");
            Save();
            Save();
            File.WriteAllText(path,"{");
            game=ProgressFile.Load(path,Restore,null);
            if(game==null || game.coins!=100 || !File.Exists(path+".bak"))throw new Exception("preview recovery");
            Bind();
            Save();
            for(int i=0;i<80;i++) game.Step(.05f);
            Capture(dir+"/Start.png");
            if(focus!=1 || game.chefs!=0)throw new Exception("new game");
            CaptureDirections(dir);
            var live=game;
            game=new Diner { viewFloor=1 };
            Bind();
            Capture(dir+"/Counter.png");
            for(int i=0;i<3;i++)
                game.guests.Add(new Customer { level=1, seat=i, skin=i, dish=i, phase=Phase.Eating });
            Capture(dir+"/CounterFull.png");
            VerifyNotch(dir+"/NotchKitchen.png");
            float firstChef=StaffSize(0);
            game.chefs=3;
            if(StaffSize(0)!=firstChef) throw new Exception("Hiring resized the first chef");
            Capture(dir+"/CounterTeam.png");
            Click(616,42);
            if(!night||page!=0)throw new Exception("Kitchen light shortcut");
            Capture(dir+"/ShortcutNight.png");
            Click(616,42);
            if(night)throw new Exception("Kitchen light restore");
            Capture(dir+"/ShortcutDay.png");
            Click(670,44);
            Capture(dir+"/LightSettings.png");
            Click(360,(height-540)/2+290);
            if(!night)throw new Exception("Night switch");
            Capture(dir+"/NightSettings.png");
            Click(10,10);
            Capture(dir+"/CounterNight.png");
            night=false;
            foreach(var diner in game.guests)diner.seatedFor=1;
            focus=0;Capture(dir+"/MealOverview.png");
            VerifyNotch(dir+"/NotchOverview.png");focus=1;
            for(int i=0;i<3;i++)game.guests.Add(new Customer{level=2,floor=2,seat=i,chef=i,dish=i,phase=Phase.Cooking,time=.32f});
            game.motionTime+=.4f;
            Capture(dir+"/MealPass.png");
            game.guests.RemoveRange(3,3);
            game.chefs=1;
            foreach(var guest in game.guests)
            {
                guest.phase=Phase.Arriving;
                guest.x=guest.Table;
            }
            Capture(dir+"/CounterArriving.png");
            game.chefs=3;
            for(int i=0;i<3;i++)
            {
                var guest=game.guests[i];
                guest.skin=i+2;
                guest.phase=Phase.Cooking;
                guest.chef=i;
                guest.patience=Diner.MealTime;
                guest.time=4;
            }
            height=1040;
            Capture(dir+"/CounterShort.png");
            foreach(var guest in game.guests) guest.phase=Phase.Arriving;
            Capture(dir+"/CounterShortArriving.png");
            foreach(var guest in game.guests) guest.phase=Phase.Cooking;
            height=1560;
            Capture(dir+"/CounterTall.png");
            height=1280;
            game=new Diner { viewFloor=2, level=5 };
            Bind();
            for(int i=0;i<2;i++)
            {
                var guest=new Customer { id=i+1, floor=2, level=2, seat=i, skin=i, dish=i, phase=Phase.Serving, patience=Diner.MealTime };
                game.guests.Add(guest);
                game.staff.Add(new Server { floor=2, skin=i*2, job=guest.id, x=guest.Table+8, carrying=true, aisle=1-i,row=1 });
            }
            Capture(dir+"/TableService.png");
            VerifyNotch(dir+"/NotchDining.png");
            game.staff.Clear();
            game.staff.Add(new Server{floor=1});
            for(int i=2;i<4;i++)
                game.guests.Add(new Customer { id=i+1, floor=2, level=2, seat=i, skin=i, dish=i });
            for(int i=0;i<4;i++){
                var diner=game.guests[i];
                diner.seatedFor=2;
                diner.phase=i%2==0?Phase.Eating:Phase.Queue;
                diner.time=6;
                diner.patience=Diner.MealTime;
            }
            Capture(dir+"/DiningSeated.png");
            focus=0;Capture(dir+"/DiningSeatedDeck.png");focus=2;
            game.guests[1].skin=4;
            height=1040;Capture(dir+"/DiningSeatedShort.png");
            height=1560;Capture(dir+"/DiningSeatedTall.png");
            VerifyDiningRoutes(dir);
            game=live;
            Capture(dir+"/FirstKitchen.png");
            Click(90,1220);
            Capture(dir+"/Start.png");
            flightSeconds=6;Capture(dir+"/Cruise.png");flightSeconds=0;
            Click(284,1230);
            if(page!=1) throw new Exception("staff panel");
            Capture(dir+"/CrewLocked.png");
            Click(510,310);Capture(dir+"/HeroPool.png");
            Click(153,470);Click(603,979);
            if(chosen!=null || crewPage!=0 || game.roster.Count!=0)throw new Exception("Empty dormitory");
            Click(360,1050);
            Capture(dir+"/Draw.png");
            Click(215,645);
            if(game.roster.Count!=1 || game.chefs!=0)throw new Exception("draw");
            Directory.CreateDirectory(dir+"/DrawFrames");
            for(int i=0;i<35;i++)
            {
                AdvanceDraw(.05f);
                Capture(dir+"/DrawFrames/"+i+".png");
            }
            Capture(dir+"/DrawResult.png");
            Click(590,1040);Capture(dir+"/HeroDetails.png");Click(110,215);Capture(dir+"/PoolOwned.png");
            Click(153,640);Click(603,979);
            if(chosen!=null || crewPage!=0)throw new Exception("Hidden staff must not be selectable");
            Click(360,640);
            if(chosen!=game.roster[0])throw new Exception("One employee in the center");
            Capture(dir+"/Resident.png");Click(110,215);Capture(dir+"/HeroPoolReturn.png");Click(130,306);
            game.level=10;
            Capture(dir+"/Crew.png");
            Click(573,492);
            if(game.roster[0].slot!=0 || game.staff.Count+game.chefs!=1)throw new Exception("deploy");
            game.coins=90000;
            page=0;
            while(game.chefs<2 || game.staff.Count<3)
            {
                var member=new Employee{chef=game.chefs<2};
                game.roster.Add(member);
                game.Toggle(member,Now);
            }
            for(int i=0;i<15;i++)game.DiscoverIngredient(game.foods[i].id);
            OnIngredientDiscovered(game.foods[15].id);
            game.RefreshSources();
            for(int i=0;i<9;i++) game.Unlock(i);
            for(int i=0;i<9;i++) game.Arrive();
            for(int i=0;i<360;i++) game.Step(.05f);
            Save();
            string data=File.ReadAllText(path);
            game=Restore(data);
            Bind();
            if(Serialize()!=data) {
                var after=Serialize();
                int mismatch=0;
                while(data[mismatch]==after[mismatch]) mismatch++;
                throw new Exception("resume "+data.Substring(mismatch,80)+" VS "+after.Substring(mismatch,80));
            }
            Capture(dir+"/Floors.png");
            var savedLift=game.lift;
            game.lift=new Lift{floor=1};
            Capture(dir+"/Lift1.png");
            game.lift=new Lift{floor=1,next=2,progress=.5f};
            Capture(dir+"/LiftMoving.png");
            game.lift=new Lift{floor=2,stop=.5f};
            height=1040;Capture(dir+"/LiftShort.png");
            height=1560;Capture(dir+"/LiftTall.png");
            height=1280;Capture(dir+"/Lift2.png");
            game.lift=savedLift;
            Click(322,580);
            if(focus!=2) throw new Exception("floor");
            Capture(dir+"/Detail.png");
            height=1040;
            Capture(dir+"/Short.png");
            height=1560;
            Capture(dir+"/Tall.png");
            height=1280;
            Click(194,52);
            if(focus!=1) throw new Exception("previous floor");
            Capture(dir+"/Kitchen.png");
            Click(395,52);
            if(focus!=2) throw new Exception("next floor");
            Click(113,1220);
            if(focus!=0) throw new Exception("overview");
            Capture(dir+"/Floors.png");
            Click(322,580);
            if(focus!=2)throw new Exception("return to second floor");
            Capture(dir+"/Detail.png");
            Click(440,1220);
            Capture(dir+"/Menu.png");
            Click(560,310);
            Capture(dir+"/MenuLocked.png");
            if(filter!=2 || listPage!=0) throw new Exception("menu filter");
            Click(563,1070);
            if(listPage!=1) throw new Exception("next menu page");
            Capture(dir+"/MenuNext.png");
            Click(140,1070);
            Capture(dir+"/MenuLocked.png");
            int first=visibleItems[0], before=game.coins;
            Click(550,400);
            if(!game.menu[first] || game.coins!=before-game.dishes[first].unlockPrice)
                throw new Exception("unlock filtered dish");
            Capture(dir+"/MenuUnlocked.png");
            Click(634,201);
            if(page!=0) throw new Exception("menu close");
            Capture(dir+"/Detail.png");
            Click(620,1220);
            if(page!=3 || filter!=0 || listPage!=0) throw new Exception("open pantry");
            Capture(dir+"/Pantry.png");
            int inventory=game.stock[0], wallet=game.coins;
            Click(205,306);Capture(dir+"/ShopTen.png");
            Click(157,510);
            if(game.stock[0]!=inventory+10||game.coins!=wallet-game.foods[0].salePrice*10)throw new Exception("buy");
            Capture(dir+"/ShopStock.png");
            Click(458,310);
            if(!game.autoSupply)throw new Exception("supply");
            Capture(dir+"/ShopSupply.png");
            listPage=(game.stock.Length-1)/PantryCells;
            Capture(dir+"/PantryLast.png");
            Click(565,310);
            height=1040;
            Capture(dir+"/PantryShort.png");
            Click(10,10);
            if(page!=0) throw new Exception("dismiss pantry");
            height=1280;
            listPage=0;
            page=0;
            game.savedAt=Now-36000;
            string checkpoint=Serialize();
            game=Restore(checkpoint);
            Bind();
            game.Offline(Now);
            page=4;
            Capture(dir+"/Offline.png");
            int money=game.coins, reward=game.pendingCoins;
            Click(350,800);
            if(page!=0 || game.coins!=money+reward || reward<=0 || focus!=2) throw new Exception("claim or focus");
            int claimed=game.coins;
            game=Restore(File.ReadAllText(path));
            Bind();
            if(game.pendingCoins!=0 || game.coins!=claimed || game.viewFloor!=2) throw new Exception("saved claim");
            game.level=45;
            focus=10;
            Capture(dir+"/Penthouse.png");
            page=0; focus=0; scroll=9999;
            Capture(dir+"/Tower.png");
            for(int i=0;i<6;i++) game.Step(.05f);
            game.level=10;game.coins=300000;scroll=0;focus=1;
            OpenList(3);
            Capture(dir+"/RoomStore.png");
            Click(286,205);Capture(dir+"/RoomTab.png");
            Click(491,510);Capture(dir+"/RoomPreview.png");
            Click(356,997);Capture(dir+"/RoomOwned.png");
            if(game.floorStyles[0]!=1 || game.coins!=292000)throw new Exception("skin purchase");
            Click(616,310);Capture(dir+"/RoomOther.png");
            Click(491,510);Capture(dir+"/RoomFree.png");
            Click(356,997);
            if(game.floorStyles[1]!=1 || game.coins!=292000)throw new Exception("skin reuse");
            page=0;
            for(int i=0;i<Diner.Styles.Length;i++)
            {
                game.EquipStyle(1,i);game.EquipStyle(2,i);game.EquipStyle(3,i);
                if(game.floorStyles.Take(3).Any(s=>s!=i))throw new Exception("Style setup "+i);
                focus=0;Capture(dir+"/DeckDay"+i+".png");
                focus=1; Capture(dir+"/StyleKitchen"+i+".png");
                focus=2; Capture(dir+"/StyleDining"+i+".png");
                Click(616,42);
                if(!night||focus!=2||page!=0)throw new Exception("Dining light shortcut");
                Capture(dir+"/DiningNight"+i+".png");
                focus=1;Capture(dir+"/KitchenNight"+i+".png");
                focus=0;Capture(dir+"/DeckNight"+i+".png");
                night=false;
            }
            game.EquipStyle(1,1);game.EquipStyle(2,2);game.EquipStyle(3,3);
            focus=0;
            Capture(dir+"/RoomMix.png");
            Click(616,42);
            if(!night||focus!=0||page!=0)throw new Exception("Deck light shortcut");
            Capture(dir+"/RoomMixNight.png");
            Click(616,42);
            if(night)throw new Exception("Deck light restore");
            // Check both lintels with another dining room above the ice suite.
            savedLift=game.lift;
            game.EquipStyle(2,3);game.EquipStyle(3,2);
            game.lift=new Lift{floor=2,stop=.5f};
            Capture(dir+"/IceMiddle.png");
            night=true;Capture(dir+"/IceMiddleNight.png");night=false;
            game.lift=savedLift;
            game.EquipStyle(2,2);game.EquipStyle(3,3);
            new RestaurantMainScene().ReferenceRooms(dir);
            new RestaurantMainScene().VerifyWindows(dir);
            new RestaurantMainScene().VerifyBarSeats(dir);
            VerifyStars(dir);
            new RestaurantMainScene().VerifyKitchen(dir);
            new RestaurantMainScene().VerifyTour(dir);
            File.WriteAllText(dir+"/PreviewCheck.txt","PASS");
        }
        void ReferenceRooms(string dir)
        {
            game=new Diner{level=10,spawn=999,coins=37959,chefs=3,tourCleared=0};
            Bind();
            game.staff.Add(new Server{floor=2,x=81,skin=3});
            for(int id=0;id<Diner.Styles.Length;id++)
            {
                for(int j=0;j<3;j++)game.floorStyles[j]=id;
                string suffix=(id==0?"":id.ToString())+".png";
                height=1419;focus=1;
                game.guests.Add(new Customer{id=1,level=4,seat=0,floor=4,dish=1,phase=Phase.Queue,patience=30});
                Capture(dir+"/ReferenceKitchen"+suffix);
                game.guests.Clear();
                height=1434;focus=0;
                Capture(dir+"/ReferenceShip"+suffix);
                // Match the reported 478 x 788 viewport and show the sill
                // against tiles on both the dining and longer kitchen deck.
                var savedLift=game.lift;
                height=1187;
                game.lift=new Lift{floor=2,stop=.5f};
                Capture(dir+"/Landing"+suffix);
                game.lift=savedLift;
                game.tourCleared=30;
                height=1254;focus=2;
                Capture(dir+"/ReferencePhotos"+suffix);
                focus=0;
                Capture(dir+"/ReferenceDeckPhotos"+suffix);
                game.tourCleared=0;
            }
            height=1280;
        }
        void VerifyWindows(string dir)
        {
            game=new Diner{level=10,spawn=999};
            Bind();
            game.staff.Add(new Server{floor=2});
            for(int i=0;i<Diner.Styles.Length;i++)
            {
                for(int j=0;j<3;j++)game.floorStyles[j]=i;
                foreach(int h in new[]{1040,1280,1560})
                foreach(int view in new[]{0,1,2})
                {
                    height=h;focus=view;
                    var frame=new RoomFrame(view==1,view!=0,view==0?DeckHeight(h-318):h,view==0?0:WallStart);
                    float sx=frame.width*(view==0?MiniRoom.HullScale:1)/(720*frame.sw);
                    float sy=frame.wall/((view==0?RoomFrame.MiniHeight:view==1?BarLayout.SheetHeight:1080)*frame.sh);
                    if(Math.Abs(sx-sy)>.001f || frame.u<0 || frame.v<0)
                        throw new Exception("Window scale "+h+" / "+view);
                    flightSeconds=0;
                    string file=dir+"/Glass"+i+"_"+h+"_"+view;
                    Capture(file+".png");
                    if(h==1280)
                    {
                        flightSeconds=8;
                        Capture(file+"Moving.png");
                        // Sample clear glass between the lamps and chair backs at 720 x 1280.
                        int y=view==0?570:view==2?433:(int)DetailGlassY(frame,true);
                        VerifySkyDrift(file,y,view==1);
                    }
                }
            }
        }
        static void VerifySkyDrift(string file,int top,bool kitchen)
        {
            int Error(Color a,Color b)=>Math.Abs(a.R-b.R)+Math.Abs(a.G-b.G)+Math.Abs(a.B-b.B);
            int matching=0,samples=0;
            using(var start=new Bitmap(file+".png"))
            using(var end=new Bitmap(file+"Moving.png"))
            {
                for(int y=top;y<top+36;y+=2)
                // On 1F sample across the pane so a drifting petal cannot fill the probe.
                for(int x=kitchen?236:285;x<(kitchen?396:316);x+=2)
                {
                    var pixel=end.GetPixel(x,y);
                    int still=Error(pixel,start.GetPixel(x,y)),moving=Error(pixel,start.GetPixel(x+80,y));
                    // Score pixels independently: a few bright sparks should not
                    // outweigh an entire moving star field, or fake one by themselves.
                    if(moving*2<still)matching++;
                    samples++;
                }
            }
            if(matching<samples*.85f)throw new Exception("Window sky is not scrolling: "+file);
        }
        void VerifyBarSeats(string dir)
        {
            foreach(int row in new[]{266,310,360,410,446})
            {
                var gate=new LiftFrame(row,true);
                var upstairs=new LiftFrame(row/MiniRoom.KitchenRatio,false);
                if(Math.Abs(gate.h*144-gate.w*344)>.02f || gate.x<600 || gate.x+gate.w>720 ||
                    gate.y<0 || Math.Abs(gate.y-upstairs.y)>.01f ||
                    gate.y+gate.h<row*.778f || gate.y+gate.h>row*.82f)
                    throw new Exception("Lift landing "+row);
                var layout=new BarLayout(row,true);
                if(Math.Abs(layout.horizontal*MiniRoom.HullScale-layout.scale)>.001f ||
                    layout.Hip+162*layout.scale>row-5 || new RoomFrame(true,false,row,0).sh>1/3f)
                    throw new Exception("Kitchen overview proportions "+row);
            }
            game=new Diner{level=10,viewFloor=1};
            Bind();
            game.staff.Add(new Server{floor=2});
            for(int i=0;i<3;i++)
                game.guests.Add(new Customer{id=i+1,level=1,floor=1,seat=i,dish=i,phase=Phase.Eating,seatedFor=1,time=6});
            for(int style=0;style<Diner.Styles.Length;style++)
            {
                game.floorStyles[0]=style;
                foreach(bool dark in new[]{false,true})
                {
                    night=dark;
                    foreach(var guest in game.guests)guest.skin=(guest.seat+(night?2:0))%5;
                    string name=dir+"/Seats"+style+(night?"Night":"Day");
                    if(style==0)
                    {
                        // Compare each seated character to the same guest standing at that stool.
                        foreach(var guest in game.guests){guest.phase=Phase.Arriving;guest.x=guest.Table;}
                        focus=1;Capture(name+"Standing.png");
                        focus=0;Capture(name+"StandingDeck.png");
                        foreach(var guest in game.guests)guest.phase=Phase.Eating;
                    }
                    focus=1;Capture(name+".png");
                    focus=0;Capture(name+"Deck.png");
                    if(style==0 && !dark)
                    {
                        int cooksBefore=game.chefs;
                        game.chefs=3;
                        focus=1;Capture(name+"Busy.png");
                        focus=0;Capture(name+"BusyDeck.png");
                        game.chefs=cooksBefore;
                    }
                    if(style==4 && !dark)
                    {
                        height=1040;Capture(name+"DeckShort.png");
                        height=1560;Capture(name+"DeckTall.png");
                        height=1280;
                    }
                }
            }
        }

        void VerifyKitchen(string dir)
        {
            path=Path.Combine(dir,"kitchen-test.json");
            game=new Diner{viewFloor=1,spawn=999};
            Bind();game.Arrive();
            for(int n=0;n<80;n++)StepKitchen();
            Capture(dir+"/Order.png");
            Click(646,255);
            if(page!=CookingPage)throw new Exception("order entry");
            Capture(dir+"/Ingredients.png");
            foreach(int x in new[]{162,360,558})Click(x,CookTop+450);
            CookPointer(320,HoldTop+33,true);
            for(int n=0;n<34;n++)StepKitchen();
            CookPointer(30,HoldTop+33,false);
            float remaining=game.PlayerOrder().time;
            StepKitchen();
            if(holdingCook||remaining!=game.PlayerOrder().time)throw new Exception("drag off");
            Save();
            game=ProgressFile.Load(path,Restore,null);Bind();ResumeKitchen();
            Capture(dir+"/HalfMade.png");
            if(game.PlayerOrder().time!=remaining || game.stock.Sum()!=0)throw new Exception("prepaid after restart");
            Click(630,CookTop+50);
            if(page!=0 || game.PlayerOrder()!=null)throw new Exception("return to queue");
            game.Assign(game.Draw(new Random(2)),true,Now);
            for(int t=0;t<420 && game.completed==0;t++)StepKitchen();
            if(game.coins!=38 || game.completed!=1 || game.roster[0].experience!=1)throw new Exception("handoff tip");
            Capture(dir+"/Tip.png");
            game.Toggle(game.roster[0],Now);
            game.Arrive();
            for(int t=0;t<80;t++)StepKitchen();
            Capture(dir+"/Shortage.png");
            Click(647,255);
            Capture(dir+"/Missing.png");
            Click(165,CookTop+450);
            Click(360,HoldTop+40);
            if(page!=3)throw new Exception("shop from cooking");
            Capture(dir+"/OrderShop.png");
            Click(635,(height-980)/2+52);
            if(page!=CookingPage || game.selectedIngredients!=1)throw new Exception("shop selection lost");
        }
        void VerifyStars(string dir)
        {
            game=new Diner{viewFloor=1};Bind();
            game.Draw(new Random(2));
            Capture(dir+"/StarEntry.png");
            Click(90,128);Capture(dir+"/Routes.png");Click(360,570);Capture(dir+"/StarSelect.png");
            Click(279,476);Capture(dir+"/StarHero.png");
            Click(360,1030);
            if(run==null||run.Supply||run.owner.id!=game.roster[0].id)throw new Exception("Enter battle");
            game.Assign(game.roster[0],true,Now);
            for(int i=0;i<1200;i++)StepKitchen();
            if(run.round!=1 || game.completed<1 || game.chefs!=1)throw new Exception("restaurant paused during selection");
            AdvanceDraw(.14f);Capture(dir+"/StarEntrance.png");
            AdvanceDraw(.4f);Capture(dir+"/StarField.png");
            VerifyNotch(dir+"/NotchBattle.png");
            for(int i=0;i<run.Gate+24 && !run.waiting&&!run.ended;i++){
                if(Playing){AdvanceDraw(Duration-timeInTurn+.01f);Capture(dir+"/StarReady.png");}
                if(run.RiftNearby&&run.NearbyBook==null){
                    Capture(dir+"/RiftRoad.png");Click(605,height-60);AdvanceDraw(.6f);
                    if(!run.InRift)throw new Exception("Rift input");
                    Capture(dir+"/RiftFight.png");
                }
                if(run.NearbyBook!=null&&!run.Choosing){
                    Capture(dir+"/Book.png");Click(BookX(run.NearbyBook),BookY(run.NearbyBook));
                    if(!run.Choosing)throw new Exception("Book input");
                }
                if(run.Choosing){
                    if(run.cards.total==0){
                        var options=run.cards.options;
                        game=Restore(File.ReadAllText(path));Bind();
                        turn=null;run=null;ResumeChallenge();
                        if(!resumePrompt||!run.cards.options.SequenceEqual(options))throw new Exception("restore draft");
                        Capture(dir+"/Resume.png");Click(354,height/2+76);
                    }
                    Capture(dir+(run.cards.total==0?"/Draft.png":"/DraftLater.png"));
                    int pick=Array.FindIndex(run.cards.options,id=>run.Price(id)<=run.cards.coins);
                    if(pick<0){
                        Click(360,(height-820)/2+770);
                        if(run.Choosing)throw new Exception("Skip book input");
                        // Refresh hit targets after closing the modal, just as on purchase.
                        Capture(dir+"/DraftSkipped.png");
                        continue;
                    }
                    int total=run.cards.total;
                    Click(360,(height-820)/2+226+198*pick);
                    if(run.cards.total!=total+1)throw new Exception("Draft input");
                    var savedCard=Restore(File.ReadAllText(path)).challenge;
                    if(savedCard==null||savedCard.cards.total!=total+1||!savedCard.cards.levels.SequenceEqual(run.cards.levels))
                        throw new Exception("committed draft recovery");
                    Capture(dir+"/DraftApplied.png");continue;
                }
                var target=run.enemies.Find(run.Visible);
                if(i==6)Capture(dir+"/StarMarch.png");
                if(run.Blocked)Capture(dir+"/StarBoss.png");
                if(target!=null)Click(X(target),Y(target)+(target.boss?Pitch*.38f:0));
                else Click(606,height-60);
                int expected=run.round;
                if(target!=null)Strike(target);
                if(run.round!=expected)throw new Exception("double tap");
                AdvanceDraw(.19f);
                if(i==0){Capture(dir+"/StarClash.png");AdvanceDraw(Duration-.37f);Capture(dir+"/StarIncoming.png");}
                AdvanceDraw(8);
                Capture(dir+"/StarRound.png");
            }
            if(!run.waiting||game.victories.Count!=1)throw new Exception("Boss gate");
            File.WriteAllText(dir+"/StarCombat.txt","STAR CHECK "+run.owner.id+" "+run.owner.experience+" "+run.hero.hp);
            showTime=.55f;
            int xpAtVictory=run.owner.experience;
            game=Restore(File.ReadAllText(path));Bind();
            turn=null;run=null;ResumeChallenge();
            if(!resumePrompt||run==null||!run.waiting||run.owner.experience!=xpAtVictory||!turn.victory)
                throw new Exception("paid victory lost");
            Capture(dir+"/ResumeVictory.png");Click(354,height/2+76);
            Capture(dir+"/StarRewards.png");
            Click(360,929);
            if(run.stage!=2)throw new Exception("Continue");
            AdvanceDraw(.55f);
            for(int i=0;i<6;i++){
                run.biome=i;
                height=i==2?1040:i==4?1560:1280;
                Capture(dir+"/Planet"+i+".png");
            }
            height=1280;
            LeaveStars();
            Capture(dir+"/StarExit.png");
            Click(356,height/2+160);
            game=Restore(File.ReadAllText(path));Bind();
            if(game.victories.Count!=1 || game.roster[0].experience==0)throw new Exception("Star persistence");
            if(game.challenge!=null)throw new Exception("exit cleared");
            page=0;focus=1;
            OpenStars();Capture(dir+"/RoutesSupply.png");
            Click(360,984);Capture(dir+"/SupplySelect.png");
            Click(279,476);Capture(dir+"/SupplyHero.png");
            Click(360,1030);
            if(run==null||!run.Supply)throw new Exception("Supply entry");
            run.hero.attack=500;run.hero.armor=500;
            int history=game.bestStage;
            var supplyDish=game.dishes.First(d=>d.id==run.supply);
            int[] beforeSupply=(int[])game.stock.Clone();
            while(!run.ended){
                if(run.waiting)run.Continue();else run.SimulateAction();
            }
            Save();
            var credited=Restore(File.ReadAllText(path));
            if(credited.challenge!=null)throw new Exception("completed supply still active");
            foreach(var portion in supplyDish.ingredients)
                if(credited.stock[portion.index]-beforeSupply[portion.index]!=run.portions*portion.quantity)
                    throw new Exception("supply amount");
            ReturnToKitchen();
            if(!Restore(File.ReadAllText(path)).stock.SequenceEqual(credited.stock))
                throw new Exception("duplicate supply");
            if(game.bestStage!=history||game.victories.Count!=1||Restore(File.ReadAllText(path)).challenge!=null)
                throw new Exception("Supply completion");
            string realPath=path;
            // An existing file cannot serve as a save directory.
            path=Path.Combine(realPath,"failed.json");Save();
            if(!saveError)throw new Exception("save failure not detected");
            path=realPath;
            int xpBefore=game.roster[0].experience;
            Save();
            if(saveError||Restore(File.ReadAllText(path)).roster[0].experience!=xpBefore)throw new Exception("retry");
            page=0;game.level=5;
            game.Toggle(game.roster[0],Now);
            game.roster.Clear();
            foreach(var u in game.rules.units.Where(x=>!x.monster)){
                var h=new Employee{id=u.id};game.roster.Add(h);game.Configure(game.rules);
                game.Assign(h,true,Now);focus=1;
                game.guests.Clear();
                game.guests.Add(new Customer{level=1,floor=1,phase=Phase.Cooking,dish=0,chef=0,time=3,patience=90});
                Capture(dir+"/Cook"+u.id+".png");
                game.guests[0].time=.32f;
                Capture(dir+(u.skin==3?"/MealLeaf.png":"/Tray"+u.id+".png"));
                game.Assign(h,false,Now);
                // A stale service sprite in a save must follow the assigned hero after load.
                game.staff[0].skin=(u.skin+1)%game.rules.units.Length;
                game.Configure(game.rules);
                if(game.staff[0].skin!=u.skin || Portrait(h.spec)!=Portrait(u))
                    throw new Exception("Wrong server after rebinding: "+u.id);
                game.staff[0].x=53;game.staff[0].job=1;game.staff[0].carrying=true;
                game.guests[0].id=1;game.guests[0].phase=Phase.Serving;
                Capture(dir+"/Service"+u.id+".png");game.Toggle(h,Now);
                OpenStars();
                for(int seed=1;seed<=64;seed++){
                    run=new StarRun(game,h,new Random(seed));
                    run.cards.levels[0]=run.cards.levels[1]=run.cards.levels[2]=1;
                    run.cards.total=3;
                    run.position=2;
                    turn=run.Act(run.enemies.Find(run.Visible));
                    if(turn!=null&&turn.cast!=null)break;
                }
                if(turn==null||turn.cast==null)throw new Exception("Missing cast: "+h.id);
                arrival=0;
                timeInTurn=AttackTime*.61f;
                Capture(dir+"/Skill-"+u.id+".png");
                if(Environment.GetEnvironmentVariable("ORBIT_RECORD_SKILLS")=="1"){
                    for(int f=0;f<18;f++){
                        timeInTurn=AttackTime*f/18;
                        using(var b=new Bitmap(360,(int)height/2))
                        using(var g=Graphics.FromImage(b)){
                            Draw(g,.5f);
                            b.Save(Path.Combine(dir,"Cast-"+u.id+"-"+f+".png"),System.Drawing.Imaging.ImageFormat.Png);
                        }
                    }
                }
                page=0;run=null;turn=null;
                if(u.skin<3){
                    OpenStars();
                    run=new StarRun(game,h,new Random(1));
                    turn=null;run.position=run.enemies[2].row-StarRun.Horizon;
                    Strike(run.enemies[2]);
                    if(turn==null)throw new Exception("Attack preview outside board");
                    for(int frame=0;frame<14;frame++){
                        AdvanceDraw(.04f);
                        Capture(dir+"/Attack"+u.role+"-"+frame.ToString("D2")+".png");
                    }
                    if(u.skin==0){
                        run=new StarRun(game,h,new Random(1));
                        var melee=run.enemies.First(e=>e.unit.role==0&&!e.boss);
                        melee.row=StarRun.Horizon;melee.column=2;melee.hp=500;
                        turn=run.Act(melee);
                        int step=turn.attacks.IndexOf(melee);
                        if(step<0)throw new Exception("Missing distant melee attack");
                        timeInTurn=AttackTime+(step+.5f)*.38f;
                        Capture(dir+"/MeleeContact.png");
                        timeInTurn=Duration;
                        Capture(dir+"/MeleeReturn.png");
                        run.position=melee.row;
                        Capture(dir+"/SharedLane.png");
                        if(X(run.hero)-X(melee)<CardWidth)throw new Exception("Overlapping cards");
                        melee.hp=1;
                        turn=run.Act(melee);
                        timeInTurn=AttackTime*.5f+.18f;
                        Capture(dir+"/Fading.png");
                        run=new StarRun(game,h,new Random(1));
                        run.cards.rift=run.position=4;
                        run.hero.attack=999;
                        turn=null;
                        Capture(dir+"/RiftBefore.png");
                        turn=run.Act(run.enemies.First(run.Visible));
                        timeInTurn=AttackTime*.5f;
                        Capture(dir+"/RiftDuring.png");
                        timeInTurn=Duration;
                        if(!run.EnterRift())throw new Exception("Missing rift after attack");
                        var elite=run.enemies.Single(run.Visible);
                        turn=run.Act(elite);
                        if(turn.coinDrops.Single().amount!=StarRun.EliteCoins)throw new Exception("Missing elite coins");
                        timeInTurn=DeathTime(elite)+CoinFall;
                        Capture(dir+"/CoinDrop.png");
                        timeInTurn+=CoinFlight*.7f;
                        Capture(dir+"/CoinFlight.png");
                        timeInTurn=Duration-.04f;
                        Capture(dir+"/CoinArrival.png");
                    }
                    page=0;run=null;turn=null;
                }
            }
        }
        // A deterministic animation reel uses real simulation ticks and never touches a player's save.
        // Render the three guest paths at close range for seam and aliasing checks.
        void GuestMotionDemo(string dir)
        {
            Directory.CreateDirectory(dir);
            for(int frame=0;frame<32;frame++)
            using(var b=new Bitmap(1500,966))
            using(var g=Graphics.FromImage(b))
            {
                canvas=g;
                g.InterpolationMode=InterpolationMode.HighQualityBilinear;
                g.SmoothingMode=SmoothingMode.AntiAlias;
                g.Clear(Hex(0x102643));
                float t=frame/32f;
                for(int i=0;i<guestFits.Length;i++)
                {
                    int x=150+i*300;
                    Box(x-146,6,292,320,Hex(0xffefd6),20);
                    Box(x-146,332,292,304,Hex(0xc3efe7),20);
                    Box(x-146,642,292,318,Hex(0xbedaef),20);
                    PlayRig(i,"Walk",1-t,x,309,1.62f);
                    PlayRig(i+13,"Eat",t,x,610,320*guestFits[i].SeatRatio*2.172f*.94f);
                    GuestLiftStep(i,t,x,800,320,-10);
                }
                b.Save(Path.Combine(dir,frame+".png"),System.Drawing.Imaging.ImageFormat.Png);
            }
        }

        void RigDemo(string dir)
        {
            Directory.CreateDirectory(dir);
            for(int frame=0;frame<100;frame++)
            using(var b=new Bitmap(660,440))
            using(var g=Graphics.FromImage(b))
            {
                canvas=g;
                g.InterpolationMode=InterpolationMode.HighQualityBilinear;
                g.SmoothingMode=SmoothingMode.AntiAlias;
                g.Clear(Color.FromArgb(19,39,64));
                float t=frame*.01f;
                for(int i=0;i<6;i++){
                    int left=i%3*220,top=i/3*220;
                    Box(left+5,top+5,210,210,i%2==0?Hex(0xb6eee7):Hex(0xffe7bc),22);
                    Box(left+54,top+188,112,12,Tint(.12f,.11f,.23f,.16f),6);
                }
                PlayRig(10,"Toss",t*4%1,110,195,1);
                PlayRig(11,"Stir",t*5%1,330,195,1);
                PlayRig(12,"Chop",t*9%1,550,195,1);
                PlayRig(8,"Carry",t*9%1,131,415,1,false,game.dishes[0].icon);
                PlayRig(0,"Eat",t*3%1,330,415,1);
                PlayRig(15,"Call",t*4%1,550,415,.61f);
                b.Save(Path.Combine(dir,frame+".png"),System.Drawing.Imaging.ImageFormat.Png);
            }
        }

        void IdleDemo(string dir)
        {
            Directory.CreateDirectory(dir);
            for(int frame=0;frame<120;frame++)
            using(var b=new Bitmap(720,432))
            using(var g=Graphics.FromImage(b))
            {
                canvas=g;
                g.InterpolationMode=InterpolationMode.HighQualityBilinear;
                g.SmoothingMode=SmoothingMode.AntiAlias;
                g.Clear(Color.FromArgb(24,39,58));
                for(int i=0;i<6;i++){
                    int left=i%3*240,top=i/3*216;
                    Box(left+4,top+4,232,208,i%2==0?Hex(0xb6eee7):Hex(0xffe7bc),22);
                    Box(left+62,top+184,116,12,Tint(.12f,.11f,.23f,.16f),6);
                    int rig=new[]{10,11,12,0,8,14}[i];
                    PlayRig(rig,i==4?"Hold":"Idle",(frame/120f+i*.381966f)%1,
                        left+(i==4?151:120),top+191,i==5?.61f:1,false,i==4?game.dishes[0].icon:null);
                }
                b.Save(Path.Combine(dir,frame+".png"),System.Drawing.Imaging.ImageFormat.Png);
            }
        }
        void IdleCast(string dir)
        {
            Directory.CreateDirectory(dir);
            using(var b=new Bitmap(1000,1000))
            using(var g=Graphics.FromImage(b)){
                canvas=g;
                g.InterpolationMode=InterpolationMode.HighQualityBilinear;
                g.SmoothingMode=SmoothingMode.AntiAlias;
                g.Clear(Color.FromArgb(24,39,58));
                for(int row=0;row<5;row++)for(int i=0;i<5;i++){
                    int x=i*200+100,y=row*200+186;
                    Box(x-97,y-183,194,194,(row+i)%2==0?Hex(0xb6eee7):Hex(0xffe7bc),18);
                    float t=(i*.382f+row*.19f)%1;
                    if(row==0 && i>=3)StarStaff(i,true,x,y,186,"Idle",t,null,false);
                    else {
                        int rig=row==0?10+i:row==1||row==2?5+i:row==3?i:13+i;
                        PlayRig(rig,row==2?"Hold":"Idle",t,x+(row==2?20:0),y,row==4?.55f:.93f,
                            false,row==2?game.dishes[0].icon:null);
                    }
                }
                b.Save(Path.Combine(dir,"IdleCast.png"),System.Drawing.Imaging.ImageFormat.Png);
            }
        }
        void InspectCast(string dir)
        {
            LoadCast();
            foreach(int start in new[]{0,5,10,13})
            using(var b=new Bitmap(start==10?1200:1000,start==10?600:150*cast.rigs[start].clips.Length))
            using(var g=Graphics.FromImage(b))
            {
                g.Clear(Color.FromArgb(109,166,184));
                canvas=g;
                g.InterpolationMode=InterpolationMode.HighQualityBilinear;
                for(int i=0;i<(start==10?3:5);i++)
                {
                    var rig=cast.rigs[start+i];
                    for(int j=0;j<rig.clips.Length;j++)
                    {
                        int col=start==10?j:i,row=start==10?i:j;
                        
                        float unit=start==13?.61f:1;
                        if(start!=10)unit*=.78f;
                        PlayRig(start+i,rig.clips[j].name,.48f,100+200*col,(row+1)*(start==10?200:150)-5,unit);
                    }
                }
                b.Save(Path.Combine(dir,"Rig"+start+".png"),System.Drawing.Imaging.ImageFormat.Png);
            }
        }

        void ChefExpressions(string dir)
        {
            Directory.CreateDirectory(dir);
            for(int frame=0;frame<64;frame++){
                using(var b=new Bitmap(720,420))
                using(var g=Graphics.FromImage(b)){
                    canvas=g;
                    g.InterpolationMode=InterpolationMode.HighQualityBilinear;
                    g.SmoothingMode=SmoothingMode.AntiAlias;
                    g.Clear(Color.FromArgb(23,38,61));
                    for(int i=0;i<6;i++){
                        int x=i%3*240+120,y=i/3*210+193;
                        Box(x-116,y-189,232,202,i%2==0?Hex(0xb6eee7):Hex(0xffe7bc),22);
                        string clip=frame<32?"Stir":frame<48?"Plate":"Present";
                        float phase=frame<32?frame/32f:(frame%16)/16f;
                        string dish=frame<32?null:game.dishes[0].icon;
                        if(i<3)PlayRig(10+i,clip,phase,x,y,1,false,dish);
                        else StarStaff(i,true,x,y,182,clip,phase,dish,false);
                    }
                    b.Save(Path.Combine(dir,frame+".png"),System.Drawing.Imaging.ImageFormat.Png);
                }
            }
        }
        void RecordMotion(string dir,bool kitchenOnly=false)
        {
            Directory.CreateDirectory(dir);
            for(int frame=0;frame<120;frame++)
            {
                if(frame==0)
                {
                    game=new Diner { level=10, chefs=3, viewFloor=1, spawn=90 };
                    Bind();
                    for(int i=0;i<3;i++)
                    {
                        game.guests.Add(new Customer {id=i+1,seat=i,level=1,skin=i+2,dish=i,time=6.8f,seatedFor=.8f,phase=Phase.Eating});
                        game.guests.Add(new Customer {id=i+4,seat=i,floor=2,level=2,skin=i,dish=i,time=game.dishes[i].cookSeconds*Diner.CookScale-i*4.6f,chef=i,phase=Phase.Cooking,patience=85});
                    }
                    game.staff.Add(new Server{floor=2});
                }
                if(!kitchenOnly && frame==60)
                {
                    game=new Diner {level=10,viewFloor=2,spawn=90};
                    Bind();
                    game.guests.Add(new Customer {id=1,seat=0,level=2,floor=2,x=12,skin=0,dish=0,phase=Phase.Serving,patience=50});
                    game.guests.Add(new Customer {id=2,seat=1,level=2,floor=2,x=32,skin=1,dish=1,phase=Phase.Calling,patience=22});
                    game.guests.Add(new Customer {id=3,seat=2,level=2,floor=2,x=52,skin=3,dish=2,phase=Phase.Eating,time=4});
                    game.guests.Add(new Customer {id=4,seat=3,level=2,floor=2,x=91,skin=2,dish=3,phase=Phase.Arriving});
                    game.staff.Add(new Server {skin=0,floor=2,job=1,x=91,carrying=true});
                    game.staff.Add(new Server {skin=2,floor=2,job=2,x=80});
                }
                game.Step(.05f);
                if(!kitchenOnly)game.Step(.05f);
                using(var b=new Bitmap(360,640))
                using(var g=Graphics.FromImage(b))
                {
                    Draw(g,.5f);
                    b.Save(Path.Combine(dir,frame.ToString("D3")+".png"),System.Drawing.Imaging.ImageFormat.Png);
                }
            }
        }

        sealed class Window : Form
        {
            public Window(){
                DoubleBuffered=true;
                Icon=System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
        }
        void Run(string[] args)
        {
            game=new Diner{viewFloor=1};
            if(args.Length==2 && args[0]=="--journey"){RecordOpening(args[1]);return;}
            if(args.Length==2 && (args[0]=="--flight"||args[0]=="--jets"))
            {
                game=new Diner{level=3,chefs=1,spawn=99,coins=879,sequence=1};
                Bind();
                game.guests.Add(new Customer{id=1,skin=2,level=1,seat=1,x=42,phase=Phase.Eating,time=7,seatedFor=.8f});
                Directory.CreateDirectory(args[1]);
                for(int i=0;i<80;i++)
                {
                    Capture(Path.Combine(args[1],i+".png"));
                    if(args[0]=="--jets"){Fly(.04f);game.Step(.04f);}
                    else{Fly(.1f);game.Step(.05f);game.Step(.05f);}
                }
                return;
            }
            if(args.Length==2 && args[0]=="--guest-motion"){Bind();GuestMotionDemo(args[1]);return;}
            if(args.Length==2 && args[0]=="--rig-demo") {Bind();RigDemo(args[1]);return;}
            if(args.Length==2 && args[0]=="--idle-cast") {Bind();IdleCast(args[1]);return;}
            if(args.Length==2 && args[0]=="--idle") {Bind();IdleDemo(args[1]);return;}
            if(args.Length==2 && args[0]=="--cast") {InspectCast(args[1]);return;}
            if(args.Length==2 && args[0]=="--chef-faces") {Bind();ChefExpressions(args[1]);return;}
            if(args.Length==2 && args[0]=="--cooking") {RecordMotion(args[1],true);return;}
            if(args.Length==2 && args[0]=="--motion") {RecordMotion(args[1]);return;}
            if(args.Length==2 && args[0]=="--card-zoom"){Bind();VerifyCardZoom(args[1]);return;}
            if(args.Length==2 && args[0]=="--recruit") {Bind();VerifyRecruit(args[1]);return;}
            if(args.Length==2 && args[0]=="--rooms"){ReferenceRooms(args[1]);VerifyBarSeats(args[1]);return;}
            if(args.Length==2 && args[0]=="--verify") {Bind();Verify(args[1]);return;}
            game=ProgressFile.Load(path,Restore,null)??new Diner{viewFloor=1};
            Bind();
            game.Offline(Now);
            ResumeKitchen();
            if(game.pendingCoins+game.pendingXp>0) page=4;
            ResumeChallenge();
            Save();
            float scale=Math.Min(1,(Screen.PrimaryScreen.WorkingArea.Height-70)/height);
            var form=new Window { Text="宇宙厨房   ·   Cosmic Kitchen",ClientSize=new Size((int)(720*scale),(int)(height*scale)),FormBorderStyle=FormBorderStyle.FixedSingle,MaximizeBox=false,StartPosition=FormStartPosition.CenterScreen };
            form.Paint+=(s,e)=>Draw(e.Graphics,scale);
            float down=0;
            bool drag=false;
            form.MouseDown+=(s,e)=>{down=e.Y;drag=false;press=new PointF(e.X/scale,e.Y/scale);CookPointer(e.X/scale,e.Y/scale,true);drag=TourPointer(e.X/scale,e.Y/scale,true);form.Invalidate();};
            form.MouseMove+=(s,e)=>{
                if(holdingCook)CookPointer(e.X/scale,e.Y/scale,false);
                if(e.Button==MouseButtons.Left&&TourPointer(e.X/scale,e.Y/scale,false)){drag=true;form.Invalidate();return;}
                if(e.Button!=MouseButtons.Left || Math.Abs(e.Y-down)<4) return;
                drag=true;
                press=null;
                if(page==0 && focus==0) scroll+=(e.Y-down)/scale;
                down=e.Y;
            };
            form.MouseUp+=(s,e)=>{
                holdingCook=false;
                TourPointer(e.X/scale,e.Y/scale,false);
                tourTouch=false;
                if(!drag && press.HasValue && Math.Abs(e.X/scale-press.Value.X)<8) Click(e.X/scale,e.Y/scale);
                press=null;
                form.Invalidate();
            };
            form.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Escape && page!=4){if(page!=0) ClosePage();else focus=0;}};
            form.MouseWheel+=(s,e)=>{if(page==0 && focus==0) scroll+=e.Delta;};
            form.Deactivate+=(s,e)=>{holdingCook=false;press=null;SuspendTour();};
            form.FormClosing+=(s,e)=>Save();
            var clock=System.Diagnostics.Stopwatch.StartNew();
            var timer=new Timer { Interval=33 };
            double elapsed=0, save=0;
            timer.Tick+=(s,e)=>{
                double dt=clock.Elapsed.TotalSeconds;
                clock.Restart();
                AdvanceTour((float)dt);
                Fly((float)dt);
                if(page!=4)
                {
                    AdvanceDraw((float)dt);
                    elapsed+=Math.Min(.5,dt);
                    while(elapsed>=.05){StepKitchen();elapsed-=.05;}
                    tick=(float)elapsed;
                    save+=dt;
                    if(save>10){Save();save=0;}
                }
                form.Invalidate();
            };
            timer.Start();
            Application.Run(form);
        }
        [STAThread] static int Main(string[] args)
        {
            try { new RestaurantMainScene().Run(args); return 0; }
            catch(Exception e)
            {
                if(args.Length==2) File.WriteAllText(args[1]+"/PreviewCheck.txt",e.ToString());
                else MessageBox.Show(e.Message,"宇宙厨房");
                return 1;
            }
        }
    }
}
