using UnityEngine;
using System.Collections.Generic;
using static UnityEngine.Mathf;

// Render after the Animator and the three targeted attack components update their sockets.
[DefaultExecutionOrder(100), DisallowMultipleComponent]
public sealed class BossImpact : MonoBehaviour
{
    public enum Kind { Fire, Thrust, Roots, Shadow, Sand, Metal, Sunlight, Water }
    public Kind kind;
    public Animator actor;
    public Material material;
    public Transform left, right;
    readonly List<Vector3> vertices = new(2400), uv = new(2400);
    readonly List<Vector2> offset = new(2400);
    readonly List<Color> colors = new(2400);
    readonly List<int> indices = new(3600);
    Mesh mesh;
    MeshRenderer display;
    static readonly int Attack = Animator.StringToHash("Attack");
    static readonly Vector3 X=Vector3.right,Y=Vector3.up,Z=Vector3.forward;
    static readonly Color Fire=new(1,.18f,.015f), Amber=new(1,.64f,.09f), Lime=new(.4f,1,.08f),
        Violet=new(.66f,.085f,1), Dust=new(.97f,.54f,.17f), Ice=new(.72f,.86f,1);

    void Setup()
    {
        var go=new GameObject(kind+" impact"){layer=gameObject.layer};
        go.transform.SetParent(transform,false);
        mesh=new Mesh{name="Boss attack geometry"};
        mesh.MarkDynamic();
        go.AddComponent<MeshFilter>().sharedMesh=mesh;
        display=go.AddComponent<MeshRenderer>();
        display.sharedMaterial=material;
        display.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        display.receiveShadows=false;
    }

    void Hide(){if(display)display.enabled=false;}
    void OnDisable()=>Hide();
    void OnDestroy(){if(!mesh)return; if(Application.isPlaying)Destroy(mesh); else DestroyImmediate(mesh);}

    void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color color,float opacity,float size=0)
    {
        if(opacity<=0)return;
        int n=vertices.Count;
        vertices.Add(a);vertices.Add(b);vertices.Add(c);vertices.Add(d);
        color.a=Clamp01(opacity);
        for(int i=0;i<4;i++){
            Vector2 corner=new(i<2?-1:1,i==0||i==3?-1:1);
            offset.Add(corner*Max(0,size));
            colors.Add(color);
            uv.Add(new Vector3(corner.x,corner.y,size<0?2:size>0?1:0));
        }
        indices.Add(n);indices.Add(n+1);indices.Add(n+2);
        indices.Add(n);indices.Add(n+2);indices.Add(n+3);
    }
    void Glow(Vector3 p,float r,Color c,float a)=>Quad(p,p,p,p,c,a,r);
    static Vector3 Dir(float a)=>X*Cos(a)+Z*Sin(a);
    static float Phase(float t,float start,float length)=>Clamp01((t-start)/length);
    void Ring(Vector3 p,float r,float width,Color c,float alpha,bool upright=false)
    {
        if(alpha<=0||r<=0)return;
        Vector3 prev=X;
        for(int i=1;i<=56;i++){
            float angle=i*(2*PI/56);
            var v=X*Cos(angle)+(upright?Y:Z)*Sin(angle);
            Quad(p+prev*(r-width),p+prev*(r+width),p+v*(r+width),p+v*(r-width),c,alpha);
            prev=v;
        }
    }
    void Burst(Vector3 p,float t,Color c,float reach)
    {
        if(t<=0||t>=1)return;
        Glow(p,.95f*(1-t),c,1-t);
        for(int i=0;i<32;i++){
            var v=Dir(i*2.4f)*(.5f+.16f*(i%6))+Y*(.4f+.3f*(i%5));
            var q=p+reach*t*(v-Y*(1.5f*t));
            if(q.y<0)continue;
            var w=X*.038f+Y*.027f;
            var end=q+(v-Y*(3*t))*(.14f*(1-t));
            Quad(q-w,q+w,end,end,c,1-t);
            Glow(q,.07f,c,1-t);
        }
    }
    // Two shaded faces and a luminous edge for each tapered thorn or stone.
    void Shard(Vector3 p,Vector3 v,float r,Color c,float a)
    {
        var tip=p+v;
        var edge=p+Z*r;
        Quad(p-X*r,edge,tip,tip,c*.46f,a,-1);
        Quad(edge,p+X*r,tip,tip,c*.87f,a,-1);
        Quad(edge-X*.038f,edge+X*.038f,tip,tip,c,a);
    }
    void Erupt(float t,bool wood)
    {
        var c=wood?Lime:Dust;
        var origin=Z*(wood?1.66f:2.04f)+Y*.055f;
        float u=Phase(t,wood?.54f:.42f,wood?.39f:.48f);
        if(u<=0||u>=1)return;
        float fade=1-u*u;
        Burst(origin,u,c,1.45f);
        Ring(origin,1.94f*Sqrt(u),.16f,c,fade);
        Ring(origin,1.5f*u,.06f,c,fade);
        for(int i=0;i<15;i++){
            var d=Dir(i*2.4f);
            float h=Sin(PI*Phase(u,.018f*i,.69f));
            var p=origin+d*(.63f+(i%4)*.33f);
            if(h>.01f){
                var v=(Y*(.69f+(i%3)*.32f)+d*.39f)*h;
                Shard(p,v,(wood?.16f:.28f)*h,wood?new Color(.38f,.68f,.09f):Dust,fade);
                if(wood)Shard(p+v*.48f,(X*Cos(i*4)+Y*.44f)*h*.41f,.08f*h,Lime,fade);
            }
            Glow(p+Y*u*(1+i%4)*.36f,wood?.09f:.36f,c,fade*.62f);
        }
    }
    void Rake(float t,float start,float side)
    {
        float u=Phase(t,start,.32f);
        if(u<=0||u>=1)return;
        for(int j=-1;j<=1;j++){
            Vector3 prev=default;
            for(int i=0;i<=24;i++){
                float f=i/24f;
                float a=Lerp(Max(0,2*u-1),Min(1,u*1.8f),f);
                var q=new Vector3(side*(1.96f-3.35f*a),2.28f-1.42f*a+j*.19f,1.03f+1.53f*Sin(a*PI));
                var w=Y*(.125f*Sin(f*PI));
                if(i>0)Quad(prev-w,prev+w,q+w,q-w,Violet,Min(1,3*(1-u)));
                prev=q;
            }
        }
        Burst(Z*2.45f+Y*1.45f,Phase(u,.4f,.6f),Violet,.73f);
    }
    Vector3 Point(Transform bone)=>transform.InverseTransformPoint(bone.position);
    void Draw(float t)
    {
        float u;
        switch(kind){
            case Kind.Fire:
                u=Phase(t,.21f,.66f);
                if(u<=0||u>=1)return;
                var head=Point(left)+Z*.9f;
                for(int i=0;i<50;i++){
                    float f=Repeat(i*.618f-u*2,1);
                    var p=head+X*((i%2==0?1:-1)*(.79f+.59f*f))+Y*(f*f*1.33f-.55f+.14f*Sin(i*12))-Z*(f*2.3f);
                    Glow(p,.68f*(1-f)+.12f,Color.Lerp(Amber,Fire,f*3),.63f*Sin(u*PI));
                    Glow(p+Y*.38f,.072f,Fire,Sin(u*PI));
                }
                Burst(Z*2.25f+Y*.64f,Phase(t,.46f,.34f),Fire,1.36f);
                break;
            case Kind.Thrust:
                u=Phase(t,.31f,.39f);
                if(u<=0||u>=1)return;
                for(int side=0;side<2;side++){
                    var p=Point(side==0?left:right);
                    float power=Sin(PI*u);
                    for(int j=-1;j<=1;j++){
                        var tip=p+X*(j*.135f)+Z*(.36f+power*1.38f);
                        var w=X*.089f;
                        Quad(p-Z*.69f+j*X*.15f-w,p-Z*.69f+j*X*.15f+w,tip,tip,Ice,power);
                    }
                    Ring(p+Z*u,.68f*u,.077f,Ice,power*.52f,true);
                    Burst(p+Z*.42f,Phase(u,.33f,.67f),Ice,.65f);
                }
                break;
            case Kind.Roots:
                Glow(Point(left),.72f,Lime,Sin(PI*Phase(t,.15f,.43f)));
                Glow(Point(right),.72f,Lime,Sin(PI*Phase(t,.15f,.43f)));
                Erupt(t,true);break;
            case Kind.Shadow: Rake(t,.18f,1);Rake(t,.49f,-1);break;
            case Kind.Sand: Erupt(t,false);break;
            case Kind.Metal:
                u=Phase(t,.415f,.24f);
                if(u<=0||u>=1)return;
                var bite=Point(left)+Z*.28f;
                for(int i=-1;i<=1;i+=2){
                    var axis=(X*i+Y)*(.32f+.47f*u);
                    var w=(X*i-Y)*.115f*(1-u);
                    Quad(bite-axis,bite-axis,bite+w,bite-w,Amber,1-u);
                    Quad(bite-w,bite+w,bite+axis,bite+axis,Amber,1-u);
                }
                break;
        }
    }
    void Billboard(Vector3 p,float width,float height,int mode,Color color,float alpha,float phase)
    {
        if(alpha<=0)return;
        int n=vertices.Count;
        color.a=Clamp01(alpha);
        for(int i=0;i<4;i++){
            float x=i<2?-1:1,y=i==0||i==3?-1:1;
            vertices.Add(p);
            colors.Add(color);
            uv.Add(new Vector3(x,y,mode+.1f+.8f*Repeat(phase,1)));
            offset.Add(new Vector2(x*width,y*height));
        }
        indices.Add(n);indices.Add(n+1);indices.Add(n+2);
        indices.Add(n);indices.Add(n+2);indices.Add(n+3);
    }

    void Mantle(float time,bool attack)
    {
        var body=Point(right);
        for(int i=0;i<19;i++){
            float seed=i*.618034f;
            float z=(i/2)*.206f-.98f;
            float side=(i%2==0?1:-1);
            var p=body+Z*z+X*(side*(.91f-.32f*Abs(z)))+Y*(.46f+.28f*Cos(z*2));
            float pulse=.73f+.19f*Sin(7*time+i)+.11f*Sin(time*13+2*i);
            float height=(.47f+.23f*Repeat(seed,1))*pulse*(attack?1.24f:1);
            Billboard(p+Y*height*.48f,.33f,height,3,Fire,.92f,seed);
            float u=Repeat(seed+time*.94f,1);
            Glow(p+Y*(u*1.1f)+X*(.18f*Sin(i+u*5))-Z*u*.55f,.045f+.023f*(1-u),Amber,1-u);
        }
    }

    void Mist(float time)
    {
        var center=Point(left);
        for(int i=0;i<22;i++){
            float seed=i*.618034f;
            float u=Repeat(seed+time*(.51f+.06f*(i%4)),1);
            float a=PI*(1.5f+.54f*Sin(i*2.4f+time*.86f+u));
            Vector3 p=center+Dir(a)*(1.12f+.33f*u)+Y*(-.82f+u*2.36f);
            p.x+=.16f*Sin(6*u+i);
            float size=.26f+.32f*u;
            Billboard(p,size,size*1.47f,4,new Color(.012f,.005f,.026f),Sin(PI*u)*.78f,seed);
            Glow(p+Y*.27f,.054f,Violet,Sin(PI*u)*.65f);
        }
    }

    void Sun(float time,bool attack)
    {
        Vector3 p=Point(left)+Y*.06f-Z*.08f;
        float radius=1.04f+.026f*Sin(time*3);
        var gold=new Color(1,.68f,.16f);
        Ring(p,radius,.123f,gold,.96f,true);
        Ring(p,radius+.14f,.035f,gold,.83f,true);
        Ring(p,radius,.32f,Amber,.25f,true);
        for(int i=0;i<24;i++){
            float a=i*PI/12+time*.38f;
            var d=X*Cos(a)+Y*Sin(a);
            var w=(-X*Sin(a)+Y*Cos(a))*.058f;
            var q=p+d*(radius+.14f);
            var tip=q+d*(i%3==0?.31f:.1f)*(attack?1.25f:1);
            Quad(q-w,q+w,tip,tip,gold,.95f);
            if(i%3==0)Glow(q,.154f,gold,.83f);
        }
    }

    struct Rupture { public Vector3 center; public float born,angle; }
    readonly Rupture[] ruptures=new Rupture[2];
    int step;
    float nextStep;
    void OnEnable()
    {
        if(kind==Kind.Thrust){lastHeight=descent=0;landed=-10;}
        if(kind!=Kind.Sand)return;
        nextStep=0;
        for(int i=0;i<ruptures.Length;i++)ruptures[i].born=-10;
    }

    void Fracture(float time,bool walking)
    {
        // Anchor each break to the ground so the slabs stay put as the queen turns.
        if(!walking)nextStep=0;
        else if(time>=nextStep){
            ruptures[step%2]=new Rupture{center=transform.position,born=time,angle=step*.87f};
            step=(step+1)%101;
            nextStep=time+.46f;
        }
        foreach(var hit in ruptures){
            float age=(time-hit.born)/.88f;
            if(age>=1)continue;
            var center=transform.InverseTransformPoint(hit.center);
            float fade=Clamp01((1.55f-center.magnitude)*1.8f)*Clamp01((1-age)*3);
            if(fade<=0)continue;
            center.y=.035f;
            for(int i=0;i<10;i++){
                float angle=hit.angle+i*PI*.2f;
                float s=.5f+.5f*Sin(angle*13+2);
                float t=Clamp01((age-s*.09f)*1.1f);
                if(t<=0)continue;
                var d=transform.InverseTransformDirection(Dir(angle+.14f*s));
                var side=Vector3.Cross(Y,d)*(i%2==0?1:-1);
                float spread=1-Pow(1-Clamp01(t*3.5f),3);
                float lift=Sin(PI*Sqrt(t));
                float alpha=fade*Clamp01(t*13);
                var dark=new Color(.115f,.055f,.033f);
                var earth=Color.Lerp(new Color(.41f,.225f,.105f),new Color(.74f,.48f,.26f),s);
                var a=center+d*.36f;
                var b=a+(d*.62f+side*.19f)*spread;
                var c=b+(d*.31f-side*.15f)*spread;
                var tip=c+(d*(.34f+.51f*s)+side*.22f)*spread;
                var w=side*(.06f+.045f*lift);
                Quad(a-w,a+w,b+w,b-w,dark,alpha,-1);
                Quad(b-w,b+w,c+w*.55f,c-w*.55f,dark,alpha,-1);
                Quad(c-w*.55f,c+w*.55f,tip,tip,dark,alpha,-1);
                var fork=b+(d*.45f+side*.56f)*spread;
                Quad(b-w,b+w,fork,fork,dark,alpha,-1);
                Quad(c-w*.55f,c-w,tip,tip,earth*1.6f,alpha,-1);

                // Lift a broken wedge, exposing its darker cut faces.
                var p=b+side*.08f;
                var q=p+side*(.24f+.13f*s);
                var lip=p+Y*(.18f+.3f*s)*lift;
                var edge=q+Y*.19f*lift+d*.07f;
                var outer=q+d*.35f-side*.12f;
                var end=p+d*(.28f+.23f*s)-side*.09f;
                Quad(p,q,edge,lip,earth*.54f,alpha,-1);
                Quad(p,lip,end,end,earth*.36f,alpha,-1);
                Quad(q,edge,outer,outer,earth*.68f,alpha,-1);
                Quad(lip,edge,outer,end,earth*1.22f,alpha,-1);
                Quad(lip,edge,Vector3.Lerp(edge,outer,.12f),Vector3.Lerp(lip,end,.12f),earth*1.65f,alpha,-1);
                float u=Clamp01(t*1.6f);
                if(u<1){
                    var rock=b+d*(.18f+u*.64f)+Y*(4*u*(1-u)*(.42f+.52f*s));
                    Shard(rock,(Y*Cos(u*6)+side*Sin(u*6))*.19f,.115f,earth,alpha);
                }
                Billboard(c+d*.37f*t+Y*.24f*lift,.42f+.72f*t,.5f,5,new Color(.72f,.51f,.32f),.32f*lift*alpha,s);
            }
        }
    }


    public Transform crown;
    static readonly Color Aqua=new(.09f,.73f,1);

    // Blade ridges are in Spine space so the highlights follow the leap and recovery.
    Vector3 OnBlade(Vector3 p)=>transform.InverseTransformPoint(right.TransformPoint(p));

    void Gild(float time)
    {
        for(int i=0;i<5;i++){
            float side=i==0?0:i%2==0?1:-1;
            var start=new Vector3(side*.31f,.65f,1.03f);
            var tip=i==0?new Vector3(0,1.63f,-.75f):
                    i<=2?new Vector3(side*.50f,1.29f,.01f):new Vector3(side*.71f,1,.08f);
            float u=Repeat(time*.89f-i*.14f,1);
            Vector3 prev=default;
            for(int j=0;j<=12;j++){
                float f=j/12f;
                float v=Clamp01(u*1.36f-.36f*(1-f));
                var p=OnBlade(Vector3.Lerp(start,tip,v)+(Y+X*side*.5f)*(.22f*Sin(PI*v)));
                var w=(Y+X*.72f*side)*(.076f*f);
                if(j>0)Quad(prev-w,prev+w,p+w,p,Amber,f*.88f);
                prev=p;
            }
            float glint=Pow(Max(0,Sin(PI*u)),2);
            Glow(prev,.24f,Amber,glint);
            var peak=OnBlade(tip);
            float flash=Pow(Max(0,1-Abs(u-.76f)*6),2);
            Glow(peak,.29f,Amber,flash);
            for(int k=0;k<4;k++){
                var axis=(k%2==0?X:Y)*(k<2?1:-1);
                var span=(k%2==0?Y:X)*.054f;
                var end=peak+axis*(k%2==0?.19f:.34f)*flash;
                Quad(peak-span,peak+span,end,end,Amber,flash);
            }
            for(int k=0;k<3;k++){
                float f=Repeat(time*.94f+i*.37f+k*.333f,1);
                var spark=peak+new Vector3(Sin(i*7+k)*f*.51f,.32f*f,-f*.85f);
                Glow(spark,.076f,Amber,Sin(PI*f));
            }
        }
    }

    void Canopy(float time)
    {
        var center=Point(crown);
        for(int i=0;i<16;i++){
            float f=Repeat(i*.381f+time*(.29f+.043f*(i%4)),1);
            float angle=i*1.78f+time*1.36f+.25f*Sin(i+time*2);
            var d=Dir(angle);
            var p=center+d*(1.8f+.34f*Sin(i*4+time)) +Y*(1.29f-2.06f*f+.17f*Sin(3*angle));
            float flutter=Sin(time*5+i*2.4f);
            float size=.2f*Sin(PI*f);
            var axis=(Dir(angle+PI/2)+Y*flutter*.8f)*size;
            var fold=(Y+d*flutter)*size*.48f;
            var middle=p+Y*size*.18f;
            var tint=Color.Lerp(new Color(.16f,.68f,.09f),new Color(.86f,1,.14f),.5f+.5f*flutter);
            Quad(p-axis,p+fold,p+axis,middle,tint,1,-1);
            Quad(p-axis,middle,p+axis,p-fold,tint*.55f,1,-1);
            Glow(p,.16f,Lime,.34f*Sin(PI*f));
        }
        for(int i=0;i<34;i++){
            float u=Repeat(time*(.29f+.057f*(i%5))+i*.441f,1);
            var p=center+Dir(i*2.4f+u*.9f)*(.98f+.99f*Repeat(i*.37f,1))+Y*(u*1.82f-.55f);
            Glow(p,.055f+.068f*Repeat(i*.74f,1),Lime,Sin(PI*u)*.86f);
        }
    }

    void Current(float time)
    {
        var center=Point(left);
        for(int band=0;band<3;band++){
            Vector3 prev=default;
            for(int j=0;j<=32;j++){
                float f=j/32f;
                float a=time*1.93f+band*2.094f+f*2.42f;
                var dir=Dir(a);
                float h=.13f+.20f*Sin(2*a+time)+.57f*f-.52f*Max(0,dir.z);
                var p=center+new Vector3(dir.x*1.73f,h,dir.z*1.26f);
                var w=Y*(.114f*Sin(f*PI));
                if(j>0)Quad(prev-w,prev+w,p+w,p-w,Aqua,.69f*Sin(PI*f));
                if(j%6==0)Glow(p,.092f,Aqua,Sin(f*PI));
                prev=p;
            }
        }
        for(int i=0;i<29;i++){
            float f=Repeat(i*.618034f+time*(.42f+.04f*(i%4)),1);
            var d=Dir(i*2.4f+time*.34f);
            var p=center+new Vector3(d.x*1.68f+.09f*Sin(11*f+i),f*2.08f-.63f,d.z*1.37f);
            float r=.048f+.089f*Repeat(i*.41f,1);
            Billboard(p,r,r,6,Aqua,Sin(f*PI)*.91f,0);
        }
    }

    public Transform robe, boot;
    float lastHeight, descent, landed;
    Vector3 footprint;

    void Seal(Vector3 p,float tilt,float wave,float fade)
    {
        var across=X*Cos(tilt)+Y*Sin(tilt);
        var down=X*Sin(tilt)-Y*Cos(tilt);
        var prev=p;
        for(int i=1;i<=6;i++){
            float u=i/6f;
            var next=p+down*(.62f*u)+Z*(.105f*Sin(wave+5*u)*u)+across*(.075f*Sin(wave+4*u)*u);
            int n=vertices.Count;
            for(int k=0;k<4;k++){
                float x=k==0||k==3?-1:1;
                bool bottom=k>=2;
                vertices.Add((bottom?next:prev)+across*(.112f*x));
                uv.Add(new Vector3(x,(i-(bottom?0:1))/6f,7));
                colors.Add(new Color(1,.8f,.36f,fade));
                offset.Add(Vector2.zero);
            }
            indices.Add(n);indices.Add(n+1);indices.Add(n+2);
            indices.Add(n);indices.Add(n+2);indices.Add(n+3);
            prev=next;
        }
    }

    void Emperor(float time,float strike)
    {
        var center=Point(robe);
        // Keep the front of the face and both hands clear during the thrust.
        float thrust=Sin(PI*Phase(strike,.24f,.52f));
        for(int i=0;i<6;i++){
            float angle=i*PI/3+time*1.5f;
            float front=Max(0,Sin(angle));
            var p=center+Dir(angle)*(1.58f+.16f*Sin(i+time*3)+.33f*thrust)
                    +Y*(.63f+.32f*Sin(angle*2+time)-.98f*front);
            float tilt=.34f*Cos(angle)+.18f*Sin(i*4+time*5)+thrust*.36f;
            Seal(p,tilt,time*6+i,1-.35f*front);
        }
        for(int i=0;i<26;i++){
            float u=Repeat(i*.618f+time*(.63f+.08f*(i%4)),1);
            var hand=Point(i%2==0?left:right);
            var p=Vector3.Lerp(center,hand,.64f)+X*(Sin(i*17)*(.23f+u*.54f))
                  +Y*(u*1.21f-.63f)-Z*(u*.81f);
            float w=.038f*Sin(PI*u);
            var d=(X*Cos(time*5+i)+Y*Sin(time*5+i))*w;
            var v=Vector3.Cross(d,Z)*.58f;
            Quad(p-d,p+v,p+d,p-v,i%3==0?new Color(.35f,.19f,.14f):new Color(.94f,.87f,.72f),.88f,-1);
        }
        float height=Point(boot).y;
        if(lastHeight>height)descent+=lastHeight-height;
        else {
            if(descent>.065f && time-landed>.29f){
                landed=time;
                footprint=transform.TransformPoint(Z*Point(boot).z);
            }
            descent=0;
        }
        lastHeight=height;
        float age=Phase(time,landed,.48f);
        if(age>=1)return;
        var origin=transform.InverseTransformPoint(footprint);
        for(int i=0;i<18;i++){
            var p=origin+Dir(i*2.4f)*(.42f+age*(.67f+.11f*(i%5)))+Y*(.07f+age*.23f);
            Billboard(p,.25f+.31f*age,.14f+age*.19f,5,new Color(.76f,.72f,.66f),.48f*(1-age),i*.37f);
        }
    }

    void LateUpdate()
    {
        if(!actor || !actor.isActiveAndEnabled){Hide();return;}
        var state=actor.GetCurrentAnimatorStateInfo(0);
        bool attack=state.shortNameHash==Attack && state.normalizedTime<1;

        if(!mesh)Setup();
        vertices.Clear();indices.Clear();uv.Clear();offset.Clear();colors.Clear();
        switch(kind){
            case Kind.Thrust: Emperor(Time.time,attack?state.normalizedTime:0);break;
            case Kind.Metal: Gild(Time.time);break;
            case Kind.Roots: Canopy(Time.time);break;
            case Kind.Water: Current(Time.time);break;
            case Kind.Fire: Mantle(Time.time,attack);break;
            case Kind.Shadow: Mist(Time.time);break;
            case Kind.Sand: Fracture(Time.time,state.IsName("Base Layer.Walk") && actor.speed>0);break;
            case Kind.Sunlight: Sun(Time.time,attack);break;
        }
        if(attack)Draw(state.normalizedTime);
        display.enabled=vertices.Count!=0;
        if(!display.enabled)return;
        mesh.Clear();mesh.SetVertices(vertices);mesh.SetColors(colors);
        mesh.SetUVs(0,uv);mesh.SetUVs(1,offset);mesh.SetTriangles(indices,0);
        var bounds=mesh.bounds;bounds.Expand(3);mesh.bounds=bounds;
    }
}



