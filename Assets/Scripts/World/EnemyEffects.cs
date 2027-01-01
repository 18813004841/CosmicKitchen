using System.Collections.Generic;
using UnityEngine;

namespace Sanctuary.World
{
    internal sealed partial class HeroEffects
    {
        enum Art { Slime, Talons, Soul, Rocks, Scratch, Curse, Teeth, Leaves, Flames }
        struct EnemyEvent
        {
            public int id;
            public Fighter source,target;
            public Vector3 start,point;
            public float age,duration,radius;
        }
        readonly List<EnemyEvent> enemyEvents=new List<EnemyEvent>();
        static readonly Color Rose=new Color(1,.075f,.41f),Mint=new Color(.12f,1,.81f),
            Indigo=new Color(.36f,.31f,1);
        static readonly Vector3 Right=Vector3.right;

        void Stamp(Art art,Vector3 p,Vector3 x,Vector3 y,float alpha)
        {
            int i=(int)art;
            var rect=new Rect((i%3+.01f)/3,(2-i/3+.01f)/3,.98f/3,.98f/3);
            Quad(p,x,y,Color.white,alpha,5,rect);
        }

        Vector3 Axis(Vector3 dir)
        {
            var axis=Vector3.ProjectOnPlane(dir,normal);
            return axis.sqrMagnitude<.0001f?Right:axis.normalized;
        }

        void Wrap(Vector3 start,Vector3 end,float phase,float alpha,bool vine)
        {
            Vector3 delta=end-start;
            var side=Vector3.Cross(normal,Axis(delta));
            var last=start;
            int count=vine?12:20;
            for(int i=1;i<=count;i++)
            {
                float u=i/(float)count;
                float wave=Mathf.Sin(u*10-phase)*Mathf.Sin(u*Mathf.PI);
                var p=start+delta*u+side*(wave*(vine?.15f:.28f));
                if(vine)
                {
                    Line(last,p,.06f,Leaf,alpha);
                    if(i%4==0)Stamp(Art.Leaves,p,Right*.17f,up*.17f,alpha);
                    Glow(p,.13f,Leaf,alpha*Mathf.Pow(.5f+.5f*Mathf.Cos(phase+6*u),3));
                }
                else
                {
                    var half=(p-last)*.5f;
                    Quad(last+half,half*1.18f,Vector3.Cross(normal,Axis(half))*.085f,Color.white,alpha,6);
                }
                last=p;
            }
        }

        public void EnemyFlight(int id,Vector3 start,Vector3 point,Vector3 dir,float t)
        {
            var x=Axis(dir);
            var y=Vector3.Cross(normal,x);
            var p=point+Height;
            if(id==3006)
            {
                Wrap(start+Height,p,t*5,1,false);
                Star(p,.17f,Gold,1);
                return;
            }
            if(id==2001)
            {
                for(int j=4;j>=0;j--)
                {
                    float u=Mathf.Max(0,t-j*.075f);
                    float size=j==0?.56f:.28f-j*.038f;
                    var drop=Vector3.Lerp(start,point,u/Mathf.Max(.001f,t))+
                        Vector3.up*(.70f*(1-u)+2.9f*u*(1-u));
                    Glow(drop,size,Cyan,.5f);
                    Stamp(Art.Slime,drop,x*size,y*(size*1.32f),1);
                }
                return;
            }
            bool bat=id==2002;
            float sizeX=bat?.85f:.74f;
            var tint=bat?Rose:Mint;
            for(int sign=-1;sign<=1;sign+=2)
            {
                var prev=p;
                for(int j=1;j<=9;j++)
                {
                    float u=j/9f;
                    var trail=Vector3.Lerp(p,start+Height,u)+y*(Mathf.Sin(u*Mathf.PI)*
                        (sign*.17f+(bat?.21f:.12f*Mathf.Sin(t*10-u*8))));
                    Line(prev,trail,.082f,tint,(1-u)*.76f);
                    prev=trail;
                }
            }
            Glow(p,.62f,tint,.47f);
            Stamp(bat?Art.Talons:Art.Soul,p-x*.28f,x*sizeX,y*sizeX,1);
        }

        // One area graphic per strike, independent of how many targets were struck.
        public void EnemyArea(Fighter attacker,Vector3 point)
        {
            int id=attacker.data.id;
            enemyEvents.Add(new EnemyEvent{id=id,point=point,start=id==2003?attacker.Pos:point,
                radius=attacker.data.radius,duration=id==2005?.62f:.48f});
        }

        public void EnemyHit(Fighter attacker,Fighter target,Vector3 origin,float lost)
        {
            var d=attacker.data;
            if(d.id==2002 && lost<=0)return;
            int hitId=d.kind=="Zombie" && (d.element=="无" || d.id==3201)?3001:d.id;
            var e=new EnemyEvent{id=hitId,start=origin,point=target.Pos,source=attacker,target=target,
                duration=d.duration>0?d.duration:hitId==3001?.24f:d.id==3003?.33f:.49f};
            // Refresh a lingering status instead of layering identical graphics on one actor.
            if(d.duration>0)
                for(int i=enemyEvents.Count-1;i>=0;i--)
                    if(enemyEvents[i].target==target && enemyEvents[i].id==d.id)
                    {
                        enemyEvents[i]=e;
                        return;
                    }
            enemyEvents.Add(e);
        }

        void DrawEnemyEffects(float dt)
        {
            for(int i=enemyEvents.Count-1;i>=0;i--)
            {
                var e=enemyEvents[i];
                if(e.age>=e.duration || (e.target!=null && e.age>0 && (!e.target.Alive || !e.target.body)))
                {
                    enemyEvents.RemoveAt(i);
                    continue;
                }
                float t=e.age/e.duration;
                if(e.target==null)Area(e,t);
                else Contact(e,t);
                e.age+=dt;
                enemyEvents[i]=e;
            }
        }

        void Area(EnemyEvent e,float t)
        {
            var p=e.point+Vector3.up*.07f;
            float r=e.radius,a=1-t*t;
            float reach=1-Mathf.Pow(1-t,4);
            if(e.id==2003)
            {
                var from=e.start+Height;
                var delta=p+Height-from;
                var axis=Axis(delta);
                var side=Vector3.Cross(normal,axis);
                for(int i=0;i<5;i++)
                {
                    float u=(i+.45f+.55f*t)/5;
                    float size=.22f+.78f*u;
                    var at=from+delta*u;
                    Quad(at,axis*(size*.39f),side*size,Indigo,a,2);
                    Quad(at,axis*(size*.37f),side*(size*.95f),Cyan,a*.48f,2);
                }
                for(int j=0;j<24;j++)
                {
                    var at=from+delta*(j/24f);
                    var v=side*(.045f+.11f*Mathf.Abs(Mathf.Sin(j*2+t*12)));
                    Line(at-v,at+v,.024f,Indigo,a);
                }
                Ring(p,r,Cyan,a);
                Ring(p,r*reach,Indigo,a);
                return;
            }
            bool slime=e.id==2001,rock=e.id==2005;
            var c=slime?Cyan:rock?Gold:Fire;
            Ring(p,r,c,a*.91f);
            Ring(p,r*reach,c,a*.64f);
            Quad(p,Right*r,Vector3.forward*r,c,a*.38f,0);
            int count=rock?13:9;
            for(int i=0;i<count;i++)
            {
                var dir=Radial(2*Mathf.PI*i/count);
                var edge=p+dir*(r*reach);
                float size=.24f+.095f*(i%3);
                if(slime)
                {
                    var drop=edge+Vector3.up*(Mathf.Sin(t*Mathf.PI)*size*1.7f);
                    var axis=Axis(dir);
                    Stamp(Art.Slime,drop,axis*size,Vector3.Cross(normal,axis)*(size*1.25f),a);
                    Glow(drop,.19f,Cyan,a);
                    continue;
                }
                var bend=p+dir*(r*.52f*reach)+Radial(i*13)*.16f;
                Line(p,bend,.043f,c,a);
                Line(bend,edge,.034f,c,a);
                var basePoint=rock?edge:Vector3.Lerp(p,edge,.62f);
                float h=size*(rock?1:1.16f)*a;
                Stamp(rock?Art.Rocks:Art.Flames,basePoint+Vector3.up*h,Right*size,up*h,rock?a:a*.85f);
                Glow(basePoint,.42f,c,a*.68f);
                var debris=edge+Vector3.up*(size*3*Mathf.Sin(t*Mathf.PI));
                Quad(debris,Right*.055f,up*.095f,c,a,3);
            }
        }

        void Contact(EnemyEvent e,float t)
        {
            var feet=(e.target.body?e.target.Pos:e.point)+Vector3.up*.055f;
            var p=feet+Height*.84f-normal*.36f;
            var source=e.source.Alive && e.source.body?e.source.Pos:e.start;
            float a=1-t*t;
            float phase=e.age*7;
            float flash=Mathf.Clamp01(1-e.age*2.6f);
            float sign=source.x>feet.x?-1:1;
            switch(e.id)
            {
                case 2001: // Viscous slow
                    Ring(feet,.48f,Cyan,a*.83f);
                    for(int j=0;j<3;j++)
                    {
                        var drop=feet+Radial(j*2.1f+phase*.3f)*.28f;
                        Stamp(Art.Slime,drop,Right*.25f,up*.29f,a);
                    }
                    break;
                case 2002: // Return life along a separate arc.
                    Stamp(Art.Talons,p,Right*(sign*.75f),up*.69f,flash);
                    if(!e.source.Alive || !e.source.body)break;
                    for(int j=0;j<10;j++)
                    {
                        float u=Mathf.Clamp01(t*1.21f-.026f*j);
                        var at=Vector3.Lerp(e.point,source,u)+Height-up*(.39f*Mathf.Sin(Mathf.PI*u));
                        Glow(at,.19f,Rose,a*(1-.09f*j));
                        if(j==0)Star(at,.16f,Rose,a);
                    }
                    break;
                case 2003:
                case 3002: // Weakness
                    if(e.id==3002)
                    {
                        Stamp(Art.Curse,p,Right*.32f,up*.32f,Mathf.Clamp01(1.5f-e.age*1.8f));
                        Line(source+Height,p,.14f,Violet,flash);
                    }
                    for(int j=0;j<2;j++)
                    {
                        var mark=p+Right*.47f+up*(.19f+.21f*j+.054f*Mathf.Sin(phase));
                        Line(mark,mark+up*.14f+Right*.14f,.055f,Violet,a);
                        Line(mark,mark+up*.14f-Right*.14f,.055f,Violet,a);
                    }
                    break;
                case 2004: // Orbiting soul fire
                    for(int j=0;j<3;j++)
                    {
                        var wisp=p+Radial(phase*.55f+j*2.0944f)*.56f;
                        Glow(wisp,.24f,Mint,a*.7f);
                        Stamp(Art.Soul,wisp,Right*.23f,up*.23f,a);
                    }
                    break;
                case 2005:
                    for(int j=0;j<3;j++)
                    {
                        var v=Radial(phase+2.0944f*j);
                        Star(p+up*.41f+Right*(v.x*.49f)+up*(v.z*.12f),.16f,Gold,a);
                    }
                    break;
                case 3001: // Close-range rake
                    Stamp(Art.Scratch,p+Right*(sign*(t-.78f)*.67f),Right*(sign*.57f),up*.69f,a);
                    for(int j=0;j<4;j++)
                        Star(p+Right*(sign*t*.7f)+up*((j-1.5f)*t*.51f),.09f,Gold,a);
                    break;
                case 3003: // Closing jaws and broken armor
                    Stamp(Art.Teeth,p,Right*(sign*.72f),up*(.88f-.54f*Mathf.Sin(Mathf.PI*t)),a);
                    for(int j=0;j<7;j++)
                    {
                        var v=Radial(j*2.4f);
                        var shard=p+(Right*v.x+up*v.z)*(.22f+.76f*t);
                        Quad(shard,Right*.07f,up*.13f,Gold,a,3);
                    }
                    break;
                case 3004:
                    if(e.source.Alive && e.source.body)Wrap(source+Height,p,phase*2,a,true);
                    Ring(feet,.52f,Leaf,a);
                    break;
                case 3005:
                    for(int j=0;j<3;j++)
                    {
                        var ember=feet+Radial(j*2.0944f+phase*.42f)*.39f;
                        Stamp(Art.Flames,ember+Vector3.up*.22f,Right*.19f,up*(.28f+.09f*Mathf.Sin(phase+j)),a);
                    }
                    break;
                case 3006:
                    if(flash>0)Wrap(e.start+Height,p,phase,flash,false);
                    Ring(feet,.54f,Gold,a);
                    for(int j=0;j<3;j++)
                    {
                        var axis=(Right+up*(j==1?.25f:-.21f)).normalized;
                        var at=p-up*(.37f-.19f*j);
                        Quad(at,axis*.32f,Vector3.Cross(normal,axis)*.089f,Color.white,a,6);
                    }
                    break;
            }
        }
    }
}
