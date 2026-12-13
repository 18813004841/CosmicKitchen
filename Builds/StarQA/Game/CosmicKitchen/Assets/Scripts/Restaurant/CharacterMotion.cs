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
            if(action=="Walk")pose[1].angle-=4;
            if(faceTray)pose[2].x-=4;
            if(actor!=null)BlendPose(actor,rig,clip);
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
                float w=scale*q.scale*region.w,h=scale*q.scale*region.h;
                float u=(region.u+((mirror^turn)?region.sw:0))/1024f;
                var saved=canvas.Save();
                canvas.TranslateTransform(cx,cy);
                canvas.RotateTransform(region.tray?0:-sign*q.angle);
                Region(rig.texture,-w/2,-h/2,w,h,u,region.v/1024f,(turn?-sign:sign)*region.sw/1024f,region.sh/1024f);
                canvas.Restore(saved);
                if(region.tray && dish!=null)Image(dish,cx,cy-40*scale,60*scale,44*scale);
            }
        }

#else
        float MotionClock => game.motionTime+tick;
        void PlayRig(int index,string action,float phase,float x,float feet,float scale,bool mirror=false,string dish=null,object actor=null)
        {
            Customer job=null;
            if(actor is Server waiter && waiter.job!=0)
                foreach(var guest in game.guests)if(guest.id==waiter.job){job=guest;break;}
            staffManager.Show(actor,index,currentFloor,x,feet,scale,mirror,action,phase,DishSprite(dish),job);
        }
#endif
        internal static bool FacesTray(string action)=>action=="Carry" || action=="Hold" ||
            action=="Serve" || action=="Pickup" || action=="Order";
        readonly object[] cooks={new object(),new object(),new object()};
        float Cycle(int id,float duration=2.5f) => (MotionClock/duration+id*.371f)%1;
        void ChefMotion(int index,float x,float bar,float size)
        {
            Customer order=null;
            foreach(var g in game.guests)
                if(g.phase==Phase.Cooking && g.chef==index){order=g;break;}
            string clip="Idle",food=null;
            float phase=Cycle(index);
            if(order!=null){
                var dish=game.dishes[order.dish];
                float total=dish.cookSeconds*Diner.CookScale;
                float advance=tick;
                float elapsed=total-order.time+advance;
                if(order.time<1.45f){
                    food=dish.icon;
                    bool ready=order.time<.72f;
                    clip=ready?"Present":"Plate";
                    phase=ready?1-(order.time-advance)/.72f:(1.45f-order.time+advance)/.73f;
                }else{
                    float fraction=elapsed/total;
                    clip=fraction<.27f?"Chop":fraction<.54f?"Stir":"Toss";
                    phase=(elapsed/(clip=="Chop"?.55f:clip=="Stir"?1:1.25f))%1;
                }
            }
            int skin=game.CookSkin(index);
            if(skin>=3){
                StarStaff(skin,true,x,bar+size*.19f,size,clip,phase,food,false);
                return;
            }
            PlayRig(10+skin,clip,phase,x,bar+size*.19f,size/200,false,food,cooks[index]);
        }
        void GuestTravel(Customer g,float x,float feet,float size)
        {
            bool walking=g.ride==Ride.Walking && g.facing!=0 && g.standTime<=0;
            string clip=walking?"Walk":"Idle";
            // The standing artwork faces right, but the authored lifted foot travels left.
            float phase=walking?1-(g.stride+tick*42/22)%1:Cycle(g.id);
            if(g.standTime>0){clip=g.unhappy?"Angry":"Happy";phase=1-(g.standTime-tick)/.55f;}
            PlayRig(g.skin,clip,phase,x,feet-size*.06f,size/200,g.facing<0,null,g);
        }
        void SeatedMotion(Customer g,float x,float feet,float size,bool back)
        {
            float settle=1-Mathf.Clamp(g.seatedFor/.4f,0,1);
            if(back)RearAction(g,x,feet-size*(.055f+.074f*settle),size*.77f);
            else AtTable(g,x,feet-size*(.06f+.074f*settle),size/200,false);
        }
        void RearAction(Customer g,float x,float feet,float h)
        {
            AtTable(g,x,feet,h*2.172f/580,true);
        }
        void AtTable(Customer g,float x,float feet,float scale,bool back)
        {
            string clip="Idle";
            float t=Cycle(g.id);
            if(g.seatedFor<.4f){clip="Sit";t=(g.seatedFor+tick)/.4f;}
            else if(g.phase==Phase.Eating){clip="Eat";t=(7-g.time+tick)%1.75f/1.75f;}
            else if(g.patience<12){clip="Impatient";t=Cycle(g.id,1);}
            else if(g.phase==Phase.Calling||back&&g.seatedFor<.75f){clip="Call";t=Cycle(g.id,1.2f);}
            PlayRig((back?13:0)+g.skin,clip,t,x,feet,scale,false,null,g);
        }
        void ServerMotion(Server w,Customer job,float x,float feet,float size)
        {
            bool acting=w.interaction>0 && job!=null;
            bool walk=!acting && w.ride==Ride.Walking && w.facing!=0;
            string clip=walk?"Walk":"Idle",dish=null;
            float t=walk?(w.stride+tick*42/22)%1:Cycle(w.skin);
            if(acting){
                t=(w.interaction+tick)/.45f;
                clip=job.phase==Phase.Calling?"Order":w.carrying?"Serve":"Pickup";
            }else if(w.carrying)clip=walk?"Carry":"Hold";
            if(job!=null && (w.carrying || clip=="Pickup"&&t>.5f))dish=game.dishes[job.dish].icon;
            int direction=focus>1 && w.ride==Ride.Walking && w.roomFacing!=0?w.roomFacing:w.facing;
            // The tray arm is on the left. Keep the carry stride and mirror its
            // head separately so both the face and the dish lead the motion.
            if(clip=="Walk")t=1-t;
            bool mirror=!acting && (w.carrying?direction>0:direction<0);
            if(w.skin>=5){
                StarStaff(w.skin,false,x,feet-size*.06f,size,clip,t,dish,mirror);
                return;
            }
            PlayRig(5+w.skin,clip,t,x,feet-size*.06f,size/200,mirror,dish,w);
        }
    }
}
