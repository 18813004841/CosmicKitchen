using System.Collections.Generic;
using UnityEngine;

namespace Sanctuary.World
{
    // Player and enemy spells share one dynamic mesh and the combat simulation clock.
    internal sealed partial class HeroEffects
    {
        internal enum Skill { Punch, Sword, Arrow, Fire, Heal, Bless }
        struct Event
        {
            public Skill skill;
            public Vector3 start,end;
            public Transform source,target;
            public Color tint;
            public float age,duration,radius;
        }
        readonly List<Event> events=new List<Event>();
        readonly List<Vector3> positions=new List<Vector3>(2048),uv=new List<Vector3>(2048);
        readonly List<Color32> colors=new List<Color32>(2048);
        readonly List<int> indices=new List<int>(3072);
        readonly Mesh mesh=new Mesh{name="Skill light"};
        readonly Material material;
        readonly MeshRenderer renderer;
        readonly Vector3 up,normal;
        static readonly Vector3 Height=Vector3.up*BattleView.ProjectileHeight;
        static readonly Color Violet=new Color(.69f,.24f,1),Gold=new Color(1,.58f,.08f),
            Cyan=new Color(.12f,.77f,1),Fire=new Color(1,.22f,.025f),Leaf=new Color(.33f,1,.16f);

        public HeroEffects(Transform owner,Quaternion face)
        {
            var root=new GameObject("Hero effects");
            root.transform.SetParent(owner,false);
            root.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
            up=face*Vector3.up;
            normal=face*Vector3.forward;
            mesh.MarkDynamic();
            root.AddComponent<MeshFilter>().sharedMesh=mesh;
            material=new Material(Resources.Load<Shader>("SkillArt/SkillLight")){
                mainTexture=Resources.Load<Texture2D>("SkillArt/HeroShots")};
            material.SetTexture("_EnemyTex",Resources.Load<Texture2D>("SkillArt/EnemySkills"));
            renderer=root.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=material;
            renderer.sortingOrder=2;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows=false;
        }

        public void Dispose()
        {
            DisposeVeil();
            if(Application.isPlaying){Object.Destroy(mesh);Object.Destroy(material);}
            else{Object.DestroyImmediate(mesh);Object.DestroyImmediate(material);}
        }

        internal static Skill Type(UnitData data)=>data.job=="Warrior"?Skill.Sword:data.job=="Archer"?Skill.Arrow:
            data.job=="Mage"?Skill.Fire:Skill.Punch;

        static Color Tint(Skill skill,UnitData data)
        {
            Color color=skill==Skill.Punch?Violet:skill==Skill.Sword?Cyan:skill==Skill.Fire?Fire:
                skill==Skill.Heal?Leaf:skill==Skill.Bless?Violet:Gold;
            var element=BattleView.Tint(data);
            return skill==Skill.Punch || element==Color.white?color:Color.Lerp(color,element,.46f);
        }

        // x and y are the two half axes. UV.z selects the light profile in SkillLight.
        void Quad(Vector3 center,Vector3 x,Vector3 y,Color color,float alpha,int profile,Rect region=default)
        {
            if(alpha<=0 || positions.Count>=65532)return;
            int n=positions.Count;
            positions.Add(center-x-y);positions.Add(center+x-y);
            positions.Add(center+x+y);positions.Add(center-x+y);
            if(profile!=4 && profile!=5)region=new Rect(0,0,1,1);
            uv.Add(new Vector3(region.xMin,region.yMin,profile));uv.Add(new Vector3(region.xMax,region.yMin,profile));
            uv.Add(new Vector3(region.xMax,region.yMax,profile));uv.Add(new Vector3(region.xMin,region.yMax,profile));
            color.a=alpha;
            Color32 c=color;
            for(int j=0;j<4;j++)colors.Add(c);
            indices.Add(n);indices.Add(n+1);indices.Add(n+2);
            indices.Add(n);indices.Add(n+2);indices.Add(n+3);
        }

        void Glow(Vector3 p,float size,Color c,float a)=>Quad(p,Vector3.right*size,up*size,c,a,0);
        void Ring(Vector3 p,float r,Color c,float a)=>Quad(p,Vector3.right*(r*1.18f),Vector3.forward*(r*1.18f),c,a,2);
        void Line(Vector3 a,Vector3 b,float width,Color c,float alpha)
        {
            var half=(b-a)*.5f;
            Quad(a+half,half,Vector3.Cross(normal,half).normalized*width,c,alpha,1);
        }
        void Star(Vector3 p,float r,Color c,float a)
        {
            Glow(p,r*1.6f,c,a*.68f);
            Quad(p,Vector3.right*r,up*(r*.19f),c,a,3);
            Quad(p,Vector3.right*(r*.19f),up*r,c,a,3);
            Glow(p,r*.39f,Color.white,a);
        }
        static Vector3 Radial(float angle)=>new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));

        public void Flight(UnitData data,Vector3 start,Vector3 dir,float distance,float length)
        {
            var skill=Type(data);
            var c=Tint(skill,data);
            var axis=Vector3.ProjectOnPlane(dir,normal).normalized;
            var across=Vector3.Cross(normal,axis);
            var head=start+Height+dir*distance;
            var from=start+Height;
            float t=distance/length;
            if(skill==Skill.Fire)
            {
                // Only lift the visual. The collision path remains on the ground plane.
                float lift=Mathf.Min(1.35f,length*.3f);
                head+=Vector3.up*(4*lift*t*(1-t)-Height.y*t*t);
                var last=head;
                for(int i=1;i<=9;i++)
                {
                    float u=Mathf.Max(0,t-i*.19f/length);
                    var p=from+dir*(length*u)+Vector3.up*(4*lift*u*(1-u)-Height.y*u*u);
                    if(i==1)axis=Vector3.ProjectOnPlane(head-p,normal).normalized;
                    Line(last,p,.35f-i*.03f,c,1-i*.09f);
                    last=p;
                    if(u==0)break;
                }
                across=Vector3.Cross(normal,axis);
            }
            else if(skill==Skill.Arrow)ArrowTrail(from,head,c,1);
            else
            {
                bool punch=skill==Skill.Punch;
                Line(from,head,punch?.61f:.28f,c,.35f);
                for(int side=-1;side<=1;side+=2)
                {
                    Vector3 last=from;
                    for(int j=1;j<=10;j++)
                    {
                        float u=j*.1f;
                        float offset=punch?.39f:.16f+.07f*Mathf.Sin(u*9+t*5);
                        var p=Vector3.Lerp(from,head,u)+across*(side*offset*Mathf.Sin(u*Mathf.PI));
                        Line(last,p,.048f,c,u);
                        last=p;
                    }
                }
                if(punch)
                {
                    Quad(Vector3.Lerp(from,head,.22f),axis*.24f,across*(.42f+t*.64f),new Color(.88f,.72f,1),.85f,2);
                    Quad(Vector3.Lerp(from,head,.45f),axis*.15f,across*(.24f+t*.58f),Violet,.65f,2);
                }
                else
                {
                    for(int j=0;j<6;j++)
                    {
                        float u=(j*.37f+t)%1;
                        var spark=Vector3.Lerp(from,head,u)+across*(.29f*Mathf.Sin(23*j));
                        Line(spark-axis*.14f,spark,.022f,c,u);
                    }
                }
            }
            float size=skill==Skill.Punch?.84f:skill==Skill.Arrow?.65f:skill==Skill.Fire?.71f:.87f;
            size*=Mathf.Lerp(.38f,1,Mathf.Clamp01(distance*1.5f));
            var center=head-axis*(size*(skill==Skill.Fire?.38f:.68f));
            Glow(center,size*1.25f,c,skill==Skill.Arrow?.28f:.53f);
            int index=(int)skill;
            var region=new Rect((index%2)*.5f+.006f,index<2?.506f:.006f,.488f,.488f);
            Quad(center,axis*size,across*size,Color.white,1,4,region);
        }

        void ArrowTrail(Vector3 from,Vector3 to,Color c,float alpha)
        {
            Line(from,to,.10f,c,alpha*.4f);
            Line(from,to,.037f,c,alpha);
            var axis=Vector3.ProjectOnPlane(to-from,normal).normalized;
            for(int i=1;i<=2;i++)
            {
                if((to-from).sqrMagnitude<i*i)break;
                Quad(Vector3.Lerp(from,to,i*.3f),axis*.10f,Vector3.Cross(normal,axis)*.31f,c,alpha*.86f,2);
            }
        }

        public void Support(Fighter source,Fighter target,bool heal)
        {
            var skill=heal?Skill.Heal:Skill.Bless;
            events.Add(new Event{skill=skill,source=source.body,target=target.body,
                tint=Tint(skill,source.data),duration=heal?.82f:1.04f});
        }

        public void Impact(UnitData data,Vector3 point,Vector3 start=default)
        {
            var skill=Type(data);
            events.Add(new Event{skill=skill,start=start,end=point,tint=Tint(skill,data),
                radius=data.radius,duration=skill==Skill.Fire?.53f:.26f});
        }

        void Burst(Event e,float t)
        {
            bool fire=e.skill==Skill.Fire;
            var center=e.end+(fire?Vector3.up*.08f:Height);
            float a=1-t;
            float reach=1-a*a*a;
            Color c=e.tint;
            if(fire)
            {
                Ring(center,e.radius*reach,c,a);
                Ring(center,e.radius,new Color(1,.54f,.08f),a*.95f);
                Quad(center,Vector3.right*e.radius,Vector3.forward*e.radius,c,a*.75f,0);
                // Shift billboard flares toward the camera to avoid clipping into the road.
                center-=normal*1.4f;
                for(int i=0;i<13;i++)
                {
                    var dir=Radial(i*2.4f);
                    var foot=center+dir*(e.radius*(.16f+.24f*(i%3))*reach);
                    var top=foot+dir*(reach*.58f)+Vector3.up*(a*(.46f+.23f*(i%5)));
                    Quad((foot+top)*.5f,Vector3.right*(a*.32f),(top-foot)*.72f,c,a,3);
                    Glow(foot,.45f,Gold,a);
                    Line(foot,top,.062f,Gold,a);
                }
            }
            if(e.skill==Skill.Arrow)ArrowTrail(e.start+Height,center,c,1-t*1.8f);
            Star(center,(fire?1.15f:.64f)*a,c,1-t*t);
            int count=fire?22:9;
            for(int i=0;i<count;i++)
            {
                float angle=i*2.4f;
                Vector3 dir=Vector3.right*Mathf.Cos(angle)+up*Mathf.Sin(angle);
                float length=(.46f+(i%4)*.14f)*(fire?2.15f:1);
                var tip=center+dir*(reach*length);
                Line(tip-dir*(length*.29f*a),tip,.044f*a,c,a);
                Glow(tip,.07f,c,a);
            }
        }

        void Link(Event e,float t)
        {
            bool heal=e.skill==Skill.Heal;
            var at=e.target.position+Vector3.up*.06f;
            var end=at+Height;
            var start=e.source?e.source.position+Height:end;
            var c=e.tint;
            float a=Mathf.Clamp01((1-t)*2.3f);
            float radius=.66f*Mathf.Lerp(.55f,1,Mathf.Clamp01(t*6));
            Ring(at,radius,c,a);
            Ring(at,radius*.78f,c,a*.67f);
            Glow(at,radius*1.3f,c,a*.26f);
            if((start-end).sqrMagnitude>.01f)
            {
                int segments=heal?18:6;
                Vector3 prev=start;
                for(int j=1;j<=segments;j++)
                {
                    float u=(float)j/segments;
                    float wave=heal?Mathf.Sin(12*u-9*t):j%2==0?1:-1;
                    Vector3 p=Vector3.Lerp(start,end,u)+up*(Mathf.Sin(u*Mathf.PI)*wave*.23f);
                    Line(prev,p,heal?.11f:.05f,c,a*.6f);
                    Line(prev,p,.026f,c,a);
                    if(!heal)Star(p,.14f,Gold,a);
                    else if(j%4==0)Quad(p,Vector3.right*.09f,up*.056f,Leaf,a,3);
                    prev=p;
                }
            }
            if(heal)
            {
                for(int j=0;j<3;j++)
                {
                    float phase=(t+j/3f)%1;
                    var p=end+Vector3.right*(j==0?-.56f:j==1?.56f:-.74f)+up*(phase*1.08f-.33f);
                    float fade=a*Mathf.Sin(phase*Mathf.PI);
                    Glow(p,.38f,Leaf,fade*.66f);
                    Quad(p,Vector3.right*.16f,up*.06f,Leaf,fade,1);
                    Quad(p,up*.16f,Vector3.right*.06f,Leaf,fade,1);
                }
                Vector3 last=at;
                for(int i=0;i<=26;i++)
                {
                    float u=i/26f;
                    Vector3 p=at+Radial(t*7+u*8)*(.57f-u*.22f)+Vector3.up*(u*1.28f);
                    if(i>0)Line(last,p,.041f,c,a*(1-u));
                    last=p;
                }
            }
            else
            {
                for(int i=0;i<6;i++)
                {
                    var p=at+Radial(i*Mathf.PI/3+t*2)*radius;
                    var q=at+Radial((i+2)*Mathf.PI/3+t*2)*radius;
                    Line(p,q,.026f,Gold,a*.84f);
                    Star(p+Vector3.up*(.29f+.15f*Mathf.Sin(i+t*7)),.115f,Gold,a);
                }
                Star(end+up*.38f+Vector3.right*.72f,.32f,Gold,a);
            }
        }

        public void Recovery(Vector3 feet,float t)
        {
            var color=new Color(.12f,1,.42f);
            Ring(feet+Vector3.up*.06f,.35f+.34f*t,color,1-t);
            Glow(feet+Height*(.5f+t),.62f,color,.49f*(1-t));
        }

        // Screen-facing impact sparks share the skill batch; never move the combat pivot.
        public void Hit(Vector3 feet,float t,bool shield)
        {
            Vector3 p=feet+Height*.8f-normal*.55f;
            var color=shield?Cyan:new Color(1,.25f,.11f);
            float a=1-t;
            Glow(p,.75f,color,a*.82f);
            Glow(p,.38f,Color.white,a*a*.83f);
            if(shield)Quad(p,Vector3.right*.57f,up*.8f,Cyan,a,2);
            for(int j=0;j<6;j++)
            {
                float angle=j*Mathf.PI/3+.35f;
                Vector3 ray=Vector3.right*Mathf.Cos(angle)+up*Mathf.Sin(angle);
                var tip=p+ray*((.33f+.54f*t)*(j%2==0?1:.72f));
                Line(tip-ray*(.25f*a),tip,.055f,color,a);
            }
        }

        readonly List<(int item,Vector3 center,float age)> waves=new List<(int,Vector3,float)>();
        public void ThrowTrail(int item,Vector3 previous,Vector3 point,Vector3 landing)
        {
            var tint=item==Supplies.Fire?Fire:Cyan;
            Ring(landing+Vector3.up*.05f,Expedition.BlastRadius,tint,.36f);
            Glow(point,.75f,tint,.7f);
            Line(previous,point,.13f,tint,.88f);
            Line(previous,point,.04f,Color.white,.9f);
            Star(previous,.16f,tint,.9f);
            Star(landing+Vector3.up*.1f,.32f,tint,.75f);
        }

        void Shard(Vector3 foot,Vector3 axis,float width,float alpha)
        {
            var half=axis*.5f;
            Quad(foot+half,Vector3.Cross(normal,axis).normalized*width,half,Color.white,alpha,10);
        }

        public void IceShell(Vector3 p,float seconds)
        {
            float a=Mathf.Clamp01(seconds*4);
            p+=Vector3.up*.09f;
            Quad(p,Vector3.right*.76f,Vector3.forward*.61f,new Color(1,.3f,0),a,9);
            Glow(p+up*.45f,.94f,Cyan,.31f*a);
            float breakUp=1-a;
            for(int j=-1;j<=1;j++)
            {
                var foot=p+Vector3.right*(j*(.27f+breakUp*.26f));
                var axis=up*(j==0?1.12f:.83f+j*.09f)+Vector3.right*(j*.29f);
                Shard(foot,axis*(1-.45f*breakUp),j==0?.33f:.21f,(j==0?.42f:.94f)*a);
                if(j!=0)Star(foot+axis,.095f+.055f*Mathf.Sin(seconds*8+j),Color.white,a);
            }
        }

        void IceBurst(Vector3 center,float t)
        {
            float radius=Expedition.BlastRadius;
            float spread=1-Mathf.Pow(Mathf.Max(0,1-t*2.4f),3)*.84f;
            float fade=1-Mathf.SmoothStep(0,1,(t-.51f)*2.05f);
            float seed=Mathf.Repeat(center.x*.17f+center.z*.31f,1);
            Quad(center,Vector3.right*radius,Vector3.forward*radius,new Color(spread,seed,0),fade,9);
            float flash=Mathf.Clamp01(1-t*3);
            Glow(center+up*.39f,2.3f,Cyan,flash);
            Star(center+up*.43f,1.05f,Color.white,flash);
            for(int j=0;j<23;j++)
            {
                float phase=j*2.39996f+seed*6;
                var ray=Radial(phase);
                float size=.5f+.5f*Mathf.Sin(j*47+seed);
                float reach=.74f+.21f*size;
                float rise=Mathf.SmoothStep(0,1,(spread-reach+.12f)*5);
                if(rise>0)
                {
                    var tip=center+ray*(radius*reach);
                    var axis=(up*(.43f+size*.94f)+Vector3.right*(ray.x*.46f))*rise;
                    Shard(tip,axis,.14f+.14f*size,fade);
                    if(size>.6f)Shard(tip+Vector3.right*.22f,axis*.59f+Vector3.right*.23f,.14f,fade);
                }
                float f=Mathf.Clamp01(t*(1.05f+size*.62f));
                var fleck=center+ray*(radius*f*(.51f+.48f*size))+up*(f*(1-f)*6);
                Shard(fleck,ray*.36f+up*.21f,.096f,1-f);
                Star(fleck,.13f,Color.white,1-f);
            }
        }
        public void FieldWave(int item,Vector3 p)=>waves.Add((item,p,0));

        // Uneven runs of burning fuel around a lower, readable centre.
        static readonly Vector3[] flameBanks={
            new Vector3(-.63f,.47f,1.5f),new Vector3(-.28f,.71f,1.12f),
            new Vector3(.32f,.68f,1.83f),new Vector3(.64f,.39f,.97f),
            new Vector3(.79f,.02f,1.24f),new Vector3(.62f,-.46f,1.62f),
            new Vector3(.22f,-.7f,.84f),new Vector3(-.32f,-.71f,1.35f),
            new Vector3(-.61f,-.47f,.87f),new Vector3(-.79f,-.16f,1.8f),
            new Vector3(-.38f,.13f,.98f),new Vector3(.06f,.24f,.76f),
            new Vector3(.34f,-.1f,1.04f),new Vector3(-.15f,-.29f,.8f)
        };

        public void FirePool(Vector3 p,float time)
        {
            const float radius=Expedition.BlastRadius;
            float remaining=Expedition.FireSeconds-time;
            float fade=Mathf.SmoothStep(0,1,remaining*1.4f);
            float flash=Mathf.Clamp01(1-time*3.6f);
            float spread=1-flash*flash*.82f;
            p+=Vector3.up*.09f;
            float clock=time/Expedition.FireSeconds;
            float seed=Mathf.Repeat(p.x*.351f+p.z*.179f,1);
            Quad(p,Vector3.right*radius,Vector3.forward*radius,new Color(seed,clock,spread),Mathf.Clamp01(remaining*4),8);
            if(flash>0)
            {
                Glow(p,radius*.82f,Gold,flash);
                Ring(p,radius*spread,Gold,.7f*flash);
            }
            var rotation=Quaternion.Euler(0,seed*360,0);
            for(int j=0;j<flameBanks.Length;j++)
            {
                Vector3 bank=flameBanks[j];
                float phase=j*2.39996f+seed*6;
                Vector3 foot=p+rotation*new Vector3(bank.x,0,bank.y)*(radius*spread);
                float flicker=1+.12f*Mathf.Sin(phase+time*7)+.075f*Mathf.Sin(phase*4-time*12);
                float h=bank.z*flicker*(.82f+flash*.45f)*fade;
                float width=(1.28f+.23f*Mathf.Cos(phase))*spread;
                // Keep the light flush with the floor so it won't clip at the flame base.
                Quad(foot,Vector3.right*(width*1.52f),Vector3.forward*(width*1.16f),Fire,.59f*fade,0);
                Vector3 lift=(up+Vector3.right*.12f)*h;
                Quad(foot+lift,Vector3.right*width,lift,
                    new Color(Mathf.Repeat(phase,1),clock,0),fade,7);
                for(int k=0;k<3;k++)
                {
                    float age=Mathf.Repeat(time*(.72f+k*.19f)+phase+k*.37f,1);
                    var spark=foot+up*(age*(bank.z+1.4f))+Vector3.right*(age*age*.92f+.55f*Mathf.Sin(phase+k*4+age*3));
                    Line(spark,spark+(up+Vector3.right*.45f)*(.08f+.1f*age),.034f,Gold,fade*(1-age));
                }
            }
        }

        public void FinishFrame(float dt)
        {
            for(int i=waves.Count-1;i>=0;i--)
            {
                var w=waves[i];
                float t=Mathf.Clamp01(w.age/.64f);
                var center=w.center+Vector3.up*.08f;
                if(w.item==Supplies.Frost)IceBurst(center,t);
                else
                {
                    float radius=Expedition.BlastRadius*Mathf.Sqrt(Mathf.Min(1,t*2+.025f));
                    Ring(center,radius,Violet,1-t);
                    Ring(center,radius*.84f,Violet,.6f*(1-t));
                    for(int j=0;j<14;j++)
                    {
                        var ray=Radial(j*Mathf.PI/7);
                        var tip=center+ray*radius;
                        var bend=Vector3.Cross(Vector3.up,ray)*(.4f*Mathf.Sin(j*27+t*47));
                        var elbow=tip-ray*radius*.21f+bend;
                        var kink=tip-ray*radius*.28f-bend*.4f;
                        Line(tip-ray*radius*.45f,kink,.054f,Violet,1-t);
                        Line(kink,elbow,.064f,Violet,1-t);
                        Line(elbow,tip,.065f,Violet,1-t);
                        Star(tip,.22f,Violet,1-t);
                    }
                }
                w.age+=dt;
                if(w.age>.64f)waves.RemoveAt(i);else waves[i]=w;
            }
            DrawSupplies(dt);
            DrawEnemyEffects(dt);
            for(int i=events.Count-1;i>=0;i--)
            {
                var e=events[i];
                bool support=e.skill==Skill.Heal || e.skill==Skill.Bless;
                if(e.age>=e.duration || (support && !e.target))
                {
                    events.RemoveAt(i);
                    continue;
                }
                if(support)Link(e,e.age/e.duration);
                else Burst(e,e.age/e.duration);
                e.age+=dt;
                events[i]=e;
            }
            renderer.enabled=positions.Count>0;
            if(!renderer.enabled)return;
            mesh.Clear();
            mesh.SetVertices(positions);
            mesh.SetColors(colors);
            mesh.SetUVs(0,uv);
            mesh.SetTriangles(indices,0);
            positions.Clear();colors.Clear();uv.Clear();indices.Clear();
        }
    }
}
