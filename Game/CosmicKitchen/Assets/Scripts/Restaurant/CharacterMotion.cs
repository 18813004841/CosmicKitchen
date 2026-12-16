using System;
#if !ORBIT_DESKTOP
using UnityEngine;
#endif

namespace CosmicKitchen
{
    public sealed partial class RestaurantMainScene
    {
        // Kitchen Rig's indexed, uniform-scale subset. All local transforms are Y-up.
        [Serializable] public class Cast { public Rig[] rigs; }
        [Serializable] public class Rig
        {
            public string id;
            public Joint[] bones;
            public Slot[] parts;
            public ActionClip[] clips;
            [NonSerialized] public string texture;
        }
        [Serializable] public class Joint { public int parent; public float x,y; }
        [Serializable] public class Slot
        {
            public int joint;
            public float x,y,w,h,u,v,sw,sh;
            public bool tray;
        }
        [Serializable] public class ActionClip { public string name; public Track[] tracks; }
        [Serializable] public class Track
        {
            public int joint,axis;
            public float[] times,values;
            public float Sample(float phase)
            {
                int last=times.Length-1;
                if(last==0)return values[0];
                float time=phase*times[last];
                int i=Math.Min(last-1,(int)(phase*last));
                while(i>0 && times[i]>time)i--;
                while(i<last-1 && times[i+1]<time)i++;
                float t=(time-times[i])/(times[i+1]-times[i]);
                return values[i]+(values[i+1]-values[i])*t;
            }
        }
        // Guest clothing and limbs share a narrow painted overlap. Keep the
        // walking rhythm and foot lift, but limit lateral motion at the seams.
        internal const float GuestSwing=.26f,GuestSway=.45f,GuestFootInset=1.5f;
#if ORBIT_DESKTOP
        struct Transform2
        {
            public float x,y,angle,scale,c,s;
            public float X(float u,float v) => x+u*c-v*s;
            public float Y(float u,float v) => y+u*s+v*c;
        }
        Cast cast;
        Transform2[] pose;
        void LoadCast()
        {
            if(cast!=null)return;
            cast=Read<Cast>("Cast.json");
            int max=0;
            foreach(var rig in cast.rigs){
                rig.texture="KitchenRigs/"+rig.id;
                max=Math.Max(max,rig.bones.Length);
            }
            pose=new Transform2[max];
        }
        // Keep transitions per actor, never per skin. A departed guest releases its pose.
        sealed class Transition
        {
            public Rig rig;
            public ActionClip clip;
            public Transform2[] previous,current;
            public float start,last;
        }
        readonly System.Runtime.CompilerServices.ConditionalWeakTable<object,Transition> history=
            new System.Runtime.CompilerServices.ConditionalWeakTable<object,Transition>();

        float tick;
        float MotionClock => game.motionTime+tick;
        void BlendPose(object actor,Rig rig,ActionClip clip)
        {
            var state=history.GetOrCreateValue(actor);
            int count=rig.bones.Length;
            float now=MotionClock;
            if(state.rig!=rig || (now-state.last+60)%60>.3f)
            {
                state.rig=rig;
                state.clip=clip;
                if(state.current==null || state.current.Length<count){
                    state.current=new Transform2[pose.Length];
                    state.previous=new Transform2[pose.Length];
                }
                state.start=now-1;
            }
            if(state.clip!=clip){
                Array.Copy(state.current,state.previous,count);
                state.start=now;
                state.clip=clip;
            }
            state.last=now;
            float mix=Mathf.Clamp((now-state.start+60)%60/.14f,0,1);
            mix=mix*mix*(3-2*mix);
            if(mix<1)for(int i=0;i<count;i++){
                var p=state.previous[i];
                var q=pose[i];
                if(p.scale==0||q.scale==0)continue;
                float diff=(q.angle-p.angle)%360;
                if(diff>180)diff-=360;
                if(diff< -180)diff+=360;
                q.angle=p.angle+diff*mix;
                q.x=p.x+(q.x-p.x)*mix;
                q.y=p.y+(q.y-p.y)*mix;
                q.scale=p.scale+(q.scale-p.scale)*mix;
                pose[i]=q;
            }
            Array.Copy(pose,state.current,count);
        }
        void PlayRig(int index,string action,float phase,float x,float feet,float scale,bool mirror=false,string dish=null,object actor=null)
        {
            LoadCast();
            var rig=cast.rigs[index];
            ActionClip clip=null;
            foreach(var c in rig.clips)if(c.name==action){clip=c;break;}
            if(clip==null)throw new InvalidOperationException(rig.id+"/"+action);
            phase=Mathf.Clamp(phase,0,1);
            for(int i=0;i<rig.bones.Length;i++)
                pose[i]=new Transform2{x=rig.bones[i].x,y=rig.bones[i].y,scale=1};
            foreach(var tr in clip.tracks)
            {
                float value=tr.Sample(phase);
                switch(tr.axis){
                    case 0:pose[tr.joint].x=value;break;
                    case 1:pose[tr.joint].y=value;break;
                    case 2:pose[tr.joint].angle=value;break;
                    case 3:pose[tr.joint].scale=value;break;
                }
            }
            bool faceTray=FacesTray(action);
            if(action=="Walk" && index<guestFits.Length)
            {
                // Front guest rigs start with root, body, head and both feet.
                for(int i=1;i<rig.bones.Length;i++)
                {
                    if(i==2)continue;
                    pose[i].angle*=i==1?GuestSway:GuestSwing;
                    pose[i].x=rig.bones[i].x+(pose[i].x-rig.bones[i].x)*GuestSwing;
                    if(i==1)pose[i].y=rig.bones[i].y+(pose[i].y-rig.bones[i].y)*GuestSway;
                    if(i==3 || i==4)pose[i].y+=GuestFootInset;
                }
            }
            else if(action=="Walk")pose[1].angle-=4;
            if(faceTray)pose[2].x-=4;
            if(actor!=null)BlendPose(actor,rig,clip);
            var hull=framingShip?canvas.Save():null;
            if(framingShip)
            {
                canvas.TranslateTransform(x,0);
                canvas.ScaleTransform(1/HullScale,1);
                canvas.TranslateTransform(-x,0);
            }
            for(int i=0;i<rig.bones.Length;i++)
            {
                var q=pose[i];
                int parent=rig.bones[i].parent;
                if(parent>=0)
                {
                    var p=pose[parent];
                    float u=q.x,v=q.y;
                    q.x=p.X(u,v);q.y=p.Y(u,v);q.angle+=p.angle;q.scale*=p.scale;
                }
                q.c=(float)Math.Cos(q.angle*Math.PI/180)*q.scale;
                q.s=(float)Math.Sin(q.angle*Math.PI/180)*q.scale;
                pose[i]=q;
            }
            float sign=mirror?-1:1;
            foreach(var region in rig.parts)
            {
                var q=pose[region.joint];
                if(q.scale<.001f)continue;
                bool turn=faceTray && region.joint==2;
                float cx=x+sign*scale*q.X(turn?-region.x:region.x,region.y),cy=feet-scale*q.Y(region.x,region.y);
                if(region.tray && (action=="Plate"||action=="Present"))cx=x;
                float w=scale*q.scale*region.w,h=scale*q.scale*region.h;
                float u=(region.u+((mirror^turn)?region.sw:0))/1024f;
                var saved=canvas.Save();
                canvas.TranslateTransform(cx,cy);
                canvas.RotateTransform(region.tray?0:-sign*q.angle);
                Region(rig.texture,-w/2,-h/2,w,h,u,region.v/1024f,(turn?-sign:sign)*region.sw/1024f,region.sh/1024f);
                if(region.joint==2 && index>=10 && index<=12){
                    string expression=CookFace(index-10,action);
                    if(expression!=null)Region(expression,-w/2,-h/2,w,h,0,0,1,1);
                }
                canvas.Restore(saved);
                if(region.tray && dish!=null)Image(dish,cx,cy-40*scale,60*scale,44*scale);
            }
            if(hull!=null)canvas.Restore(hull);
        }

#else
        float MotionClock => game.motionTime+tick;
        void PlayRig(int index,string action,float phase,float x,float feet,float scale,bool mirror=false,string dish=null,object actor=null)
        {
            Customer job=null;
            if(actor is Server waiter && waiter.job!=0)
                foreach(var guest in game.guests)if(guest.id==waiter.job){job=guest;break;}
            string expression=index>=10 && index<=12?CookFace(index-10,action):null;
            staffManager.Show(actor,index,currentFloor,x,feet,scale,mirror,action,phase,DishSprite(dish),job,DishSprite(expression));
        }
#endif
        internal static bool FacesTray(string action)=>action=="Carry" || action=="Hold" ||
            action=="Serve" || action=="Pickup" || action=="Order";
        readonly object[] cooks={new object(),new object(),new object()};
        float Cycle(int id,float duration) => (MotionClock/duration+id*.371f)%1;
        // Whole cycles per minute keep the phase continuous across the clock wrap.
        float RestPhase(int id)
        {
            int seed=id%997;
            return (MotionClock*((9+seed%3)/60f)+seed*.381966f)%1;
        }
        // Each expression is a transparent cel in head-local coordinates.
        static readonly string[][] cookFaces=Array.ConvertAll(new[]{0,1,2,3,4,5,6,7},
            i=>new[]{"Stars/Face"+i+"Focus","Stars/Face"+i+"Smile"});
        static string CookFace(int skin,string clip)
        {
            if(skin>=5 && heroArt.ContainsKey(skin))return null; // No matching expression overlay.
            int eyes=(skin-5)%4;
            int model=skin<5?skin:eyes==1?6:eyes==3?7:5;
            var set=cookFaces[model];
            switch(clip){
                case "Chop":
                case "Stir":
                case "Toss":
                case "Plate": return set[0];
                case "Present": return set[1];
                default: return null;
            }
        }
        static readonly string[] smokeFrames=Array.ConvertAll(
            new[]{0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15},n=>"Stars/CookPuff"+n);
        void ChefMotion(int index,float x,float bar,float size)
        {
            Customer order=null;
            foreach(var g in game.guests)
                if(g.phase==Phase.Cooking && g.chef==index){order=g;break;}
            string clip="Idle",food=null;
            float phase=RestPhase(index+17);
            float puff=0,workTime=0;
            if(order!=null){
                var dish=game.dishes[order.dish];
                float total=dish.cookSeconds*Diner.CookScale;
                float advance=Math.Min(order.time,tick*game.CookRate(index));
                float elapsed=total-order.time+advance;
                if(order.time-advance<1.45f){
                    food=dish.icon;
                    bool ready=order.time-advance<.72f;
                    clip=ready?"Present":"Plate";
                    phase=ready?1-(order.time-advance)/.72f:(1.45f-order.time+advance)/.73f;
                }else{
                    float work=Math.Max(.01f,total-1.45f);

                    float rate=Math.Max(.01f,game.CookRate(index));
                    workTime=elapsed/rate;
                    // Snap into the first stroke and clear the serving tray in two frames.
                    puff=Math.Max(0,Math.Min(1,Math.Min(workTime/.075f,(work-elapsed)/(.11f*rate))));
                    puff=1-(1-puff)*(1-puff);
                    // Keep the hands below the cloud. End on a full stroke at plating.
                    clip="Stir";
                    int strokes=Math.Max(1,(int)Math.Round(work/(1.6f*rate)));
                    phase=Math.Max(0,elapsed/work)*strokes%1;
                }
            }
            ShowCook(index,game.CookSkin(index),x,bar,size,clip,phase,food);
            if(puff>0){
                // Two smoke cycles per phrase. The largest burst follows the downstroke.
                int frame=((int)(phase*32)+11)%smokeFrames.Length;
                float width=Math.Min(size*.56f,focus==0?100:game.chefs==3?174:205);
                // Order 26 keeps smoke above both staff renderers but behind the counter.
                StarPart(smokeFrames[frame],x-size*.02f,bar-size*(.048f+.04f*puff),
                    width*puff,0,index==1,true,6);
            }
        }
        void ShowCook(int index,int skin,float x,float bar,float size,string clip,float phase,string food)
        {
            int rig=heroArt.TryGetValue(skin,out var rigArt)?rigArt.cookRig:-1;
            float feet=bar+size*.19f;
            if(rig<0)StarStaff(skin,true,x,feet,size,clip,phase,food,false);
            else PlayRig(rig,clip,phase,x,feet,size/200,false,food,cooks[index]);
        }

        // Riders are behind the sliding panels until both leaves clear the sill.
        bool BoardLift(int floor,float top,LiftFrame gate)
        {
            bool Boarding(Person p)=>p.ride==Ride.Inside && (p.floor==floor || p.target==floor);
            int count=0,slot=0;
            foreach(var g in game.guests)if(Boarding(g))count++;
            foreach(var w in game.staff)if(Boarding(w))count++;
            if(count==0)return false;
            bool behindFrame=true;

            void Enter(Person p,bool server)
            {
                bool arriving=p.target==floor;
                float age=Lift.Dwell-p.boardingLeft+tick;
                float t=Mathf.Clamp((age-.055f)/.54f,0,1);
                float depth=t*t*(3-2*t);
                if(depth<.99f)behindFrame=false;
                float start=DeckSize(p,gate);
                float end=gate.CabinSize(p,start);
                float size=start+(end-start)*depth;
                // Stagger riders in depth and across the car. Occupancy does
                // not change anyone's height, even if a late rider joins.
                float lane=count==1?0:slot/(float)(count-1)-.5f;
                float outside=gate.OutsideX(p,start,LiftFrame.Center);
                float spacing=server && p.skin<5?.22f:.065f;
                float x=outside+(LiftFrame.Center+gate.w*lane*spacing-outside)*depth;
                float inside=gate.InsideFeet-(slot%2)*gate.h*6/344;
                float feet=top+gate.Threshold+(inside-gate.Threshold)*depth;
                LiftPose(p,arriving,t,x,feet,size,-15-slot);
                slot++;
            }
            foreach(var g in game.guests)if(Boarding(g))Enter(g,false);
            foreach(var w in game.staff)if(Boarding(w))Enter(w,true);
            return behindFrame;
        }

        // Waiting uses the first rear frame at full size, with feet on the sill.
        // Only the boarding animation advances the stride and changes the scale.
        void LiftPose(Person p,bool arriving,float t,float x,float feet,float size,int layer)
        {
            bool server=p is Server;
            var view=arriving?WalkView.Front:WalkView.Back;
            float phase=arriving?0:t;
            float y=feet-size*.44f;
            if(p is Server waiter)
            {
                var unit=game.rules.units[p.skin];
                // Rear frame 5 has both soles at y=466/512. Ease back to the
                // walking baseline over the first step, including tray poses.
                float crewPhase=arriving?0:(5+t*(WalkCount-6))/WalkCount;
                float crewY=arriving?y:y+size*.03f*(1-Math.Min(1,t*6));
                if(waiter.carrying)
                {
                    string meal=null;
                    foreach(var order in game.guests)
                        if(order.id==waiter.job){meal=game.dishes[order.dish].icon;break;}
                    if(DrawService(unit,carryNames[(int)view],crewPhase,x,crewY,size,false,meal,layer))return;
                }
                if(DrawCrewWalk(unit,view,crewPhase,x,crewY,size,false,layer))return;
                // These waiters have their own directional art outside the legacy lift atlas.
                if(!arriving && heroArt.TryGetValue(p.skin,out var art) && art.serverRig>=0){
                    float stride=(float)Math.Sin(phase*2*Math.PI);
                    StarPart(art.rear,x,y-size*.02f*stride*stride,size,2*stride,false,false,layer);
                    return;
                }
            }
            if(arriving)
            {
                float origin=server && p.skin>=5?.475f:.44f;
                StarPart(server?Portrait(p.skin):guestFits[p.skin].south,x,feet-size*origin,size,0,false,false,layer);
            }
            else
            {
                if(!server){GuestLiftStep(p.skin,t,x,y,size,layer);return;}
                int frame=(5+p.skin)*8+((int)(t*8+.5f)%8);
                StarPart("LiftWalk",x,y,size,0,false,false,layer,frame);
            }
        }

        // Use the original 512px North painting, including while boarding.
        // Split each silhouette between its shoes on the 200-unit canvas.
        static readonly int[] guestKnees={169,171,173,165,163};
        static readonly int[] guestSplits={100,100,94,101,101};
#if !ORBIT_DESKTOP
        readonly Sprite[,] guestRearParts=new Sprite[guestKnees.Length,3];
#endif
        void GuestLiftStep(int skin,float phase,float x,float y,float size,int layer)
        {
            string art=guestFits[skin].north;
            if(phase<=0 || phase>=1){StarPart(art,x,y,size,0,false,false,layer);return;}
            int knee=guestKnees[skin],split=guestSplits[skin];
            float step=(float)Math.Sin(phase*2*Math.PI),unit=size/200;
            void Piece(int index,int u,int v,int w,int h,int pivot,float lift,float angle)
            {
                float px=x+(pivot-100)*unit/(framingShip?HullScale:1);
                float py=y+(knee-100-lift)*unit;
#if ORBIT_DESKTOP
                var saved=canvas.Save();
                canvas.TranslateTransform(px,py);
                if(framingShip)canvas.ScaleTransform(1/HullScale,1);
                canvas.RotateTransform(angle);
                Region(art,(u-pivot)*unit,(v-knee)*unit,w*unit,h*unit,u/200f,v/200f,w/200f,h/200f);
                canvas.Restore(saved);
#else
                if(!guestRearParts[skin,index])
                {
                    var tex=Texture(art);
                    float scale=tex.width/200f;
                    var rect=new Rect(u*scale,(200-v-h)*scale,w*scale,h*scale);
                    var anchor=new Vector2((pivot-u)/(float)w,1-(knee-v)/(float)h);
                    guestRearParts[skin,index]=Sprite.Create(tex,rect,anchor,100,0,SpriteMeshType.FullRect);
                }
                PlaceStarSprite(guestRearParts[skin,index],px,py,w*unit,angle,false,false,layer);
#endif
            }
            float left=Math.Max(0,-step),right=Math.Max(0,step);
            Piece(0,0,knee,split,200-knee,split-12,5*left,-4*left);
            Piece(1,split,knee,200-split,200-knee,split+12,5*right,4*right);
            Piece(2,0,0,200,knee+2,100,step*step,1.8f*step);
        }

        void GuestTravel(Customer g,float x,float feet,float size)
        {
            if(g.ride==Ride.Waiting){LiftPose(g,false,0,x,feet,size,-10);return;}
            bool walking=g.ride==Ride.Walking && g.facing!=0 && g.standTime<=0;
            string clip=walking?"Walk":"Idle";
            // The standing artwork faces right, but the authored lifted foot travels left.
            float phase=walking?1-(g.stride+tick*42/22)%1:RestPhase(g.id);
            if(g.standTime>0){clip=g.unhappy?"Angry":"Happy";phase=1-(g.standTime-tick)/.55f;}
            PlayRig(g.skin,clip,phase,x,feet-size*.06f,size/200,g.facing<0,null,g);
        }
        void SeatedMotion(Customer g,float x,float feet,float size)
        {
            float settle=1-Mathf.Clamp(g.seatedFor/.4f,0,1);
            AtTable(g,x,feet-size*(.06f+.074f*settle),size/200,false);
        }
        void AtTable(Customer g,float x,float feet,float scale,bool back)
        {
            string clip="Idle";
            float t=RestPhase(g.id);
            if(g.seatedFor<.4f){clip="Sit";t=(g.seatedFor+tick)/.4f;}
            else if(g.phase==Phase.Eating){clip="Eat";t=(7-g.time+tick)%1.75f/1.75f;}
            else if(g.patience<12){clip="Impatient";t=Cycle(g.id,1);}
            else if(g.phase==Phase.Calling||back&&g.seatedFor<.75f){clip="Call";t=Cycle(g.id,1.2f);}
            PlayRig((back?13:0)+g.skin,clip,t,x,feet,scale,false,null,g);
        }
        const float CrewRestPeriod=2.4f;
        void ServerMotion(Server w,Customer job,float x,float feet,float size)
        {
            if(w.ride==Ride.Waiting){LiftPose(w,false,0,x,feet,size,0);return;}
            bool acting=w.interaction>0 && job!=null;
            bool walk=!acting && w.ride==Ride.Walking && w.facing!=0;
            string clip=walk?"Walk":"Idle",dish=null;
            float t=walk?(w.stride+tick*42/22)%1:RestPhase(31+w.skin*7+game.staff.IndexOf(w));
            if(acting){
                t=(w.interaction+tick)/.45f;
                clip=job.phase==Phase.Calling?"Order":w.carrying?"Serve":"Pickup";
            }else if(w.carrying)clip=walk?"Carry":"Hold";
            if(job!=null && (w.carrying || clip=="Pickup"&&t>.5f))dish=game.dishes[job.dish].icon;
            int direction=focus>1 && w.ride==Ride.Walking && w.roomFacing!=0?w.roomFacing:w.facing;
            if(walk){
                var view=WalkView.Right;
                if(focus>1 && Math.Abs(height*w.roomStepY)>Math.Abs(w.roomStepX))
                    view=w.roomStepY>0?WalkView.Front:WalkView.Back;
                if(focus==0 && w.exitLeft>tick)view=WalkView.Front;
                var unit=game.rules.units[w.skin];
                if(clip=="Carry"){
                    if(DrawService(unit,carryNames[(int)view],t,x,feet-size*.5f,size,
                        view==WalkView.Right && direction<0,dish))return;
                }else if(DrawCrewWalk(unit,view,t,x,feet-size*.5f,size,direction<0))return;
            }else if(acting){
                // Both the pickup counter and the guest are left of the service position.
                string meal=clip=="Order"?null:game.dishes[job.dish].icon;
                if(DrawService(game.rules.units[w.skin],clip,t,x,feet-size*.5f,size,clip!="Order",meal))return;
            }else{
                float rest=Cycle(31+w.skin*7+game.staff.IndexOf(w),CrewRestPeriod);
                if(DrawService(game.rules.units[w.skin],clip,rest,x,feet-size*.5f,size,false,dish))return;
            }
            // The tray arm is on the left. Keep the carry stride and mirror its
            // head separately so both the face and the dish lead the motion.
            if(clip=="Walk")t=1-t;
            bool mirror=!acting && (w.carrying?direction>0:direction<0);
            int rig=heroArt.TryGetValue(w.skin,out var rigArt)?rigArt.serverRig:-1;
            if(rig<0){
                StarStaff(w.skin,false,x,feet-size*.06f,size,clip,t,dish,mirror);
                return;
            }
            PlayRig(rig,clip,t,x,feet-size*.06f,size/200,mirror,dish,w);
        }
    }
}

