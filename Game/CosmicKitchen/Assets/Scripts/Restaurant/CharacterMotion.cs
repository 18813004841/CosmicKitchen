using System;
using UnityEngine;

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
        internal static bool FacesTray(string action)=>action=="Carry" || action=="Hold" ||
            action=="Serve" || action=="Pickup" || action=="Order";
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
        const float CrewRestPeriod=2.4f;
    }
}
