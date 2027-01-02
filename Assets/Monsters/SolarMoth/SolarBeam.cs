using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

[DisallowMultipleComponent]
public sealed class SolarBeam : MonoBehaviour
{
    public Transform eye;
    public Animator animator;
    public Material lightMaterial;
    public const float Duration=3f, HitTime=31f/24f;
    static readonly int Attack=Animator.StringToHash("Base Layer.Attack");
    static readonly Color Amber=new Color(1,.33f,.015f);
    static readonly Color Gold=new Color(1,.64f,.065f);
    readonly List<Vector3> vertices=new List<Vector3>(800), uv=new List<Vector3>(800);
    readonly List<Vector2> offsets=new List<Vector2>(800);
    readonly List<Color> colors=new List<Color>(800);
    readonly List<int> indices=new List<int>(1200);
    Mesh mesh;
    MeshRenderer display;
    Transform target;
    Vector3 destination;
    bool casting;

    public void PlayAttack(Vector3 point,Transform follow=null)
    {
        destination=point;
        target=follow;
        casting=true;
        animator.CrossFadeInFixedTime(Attack,.06f,0,0);
    }

    public void Cancel()
    {
        target=null;
        casting=false;
        if(display)display.enabled=false;
    }

    void OnDisable()=>Cancel();
    void OnDestroy()
    {
        if(!mesh)return;
        if(Application.isPlaying)Destroy(mesh);
        else DestroyImmediate(mesh);
    }

    void LateUpdate()
    {
        if(!casting)return;
        if(!animator.isActiveAndEnabled){Cancel();return;}
        var state=animator.GetCurrentAnimatorStateInfo(0);
        if(animator.IsInTransition(0))state=animator.GetNextAnimatorStateInfo(0);
        if(state.fullPathHash!=Attack){Cancel();return;}
        if(target && target.gameObject.activeInHierarchy)
            destination=target.position+Vector3.up*Sanctuary.World.BattleView.ProjectileHeight;
        Sample(state.normalizedTime*Duration,destination);
    }

    void Setup()
    {
        var go=new GameObject("Sunlight"){layer=gameObject.layer};
        go.transform.SetParent(transform,false);
        mesh=new Mesh{name="Solar beam and sparks"};
        mesh.MarkDynamic();
        go.AddComponent<MeshFilter>().sharedMesh=mesh;
        display=go.AddComponent<MeshRenderer>();
        display.sharedMaterial=lightMaterial;
        display.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        display.receiveShadows=false;
    }

    void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color color,float power,float size=0)
    {
        int n=vertices.Count;
        vertices.Add(a);vertices.Add(b);vertices.Add(c);vertices.Add(d);
        color.a=power;
        for(int i=0;i<4;i++)
        {
            var corner=new Vector2(i<2 ? -1:1,i==0 || i==3 ? -1:1);
            uv.Add(new Vector3(corner.x,corner.y,size>0 ? 1:0));
            offsets.Add(corner*size);
            colors.Add(color);
        }
        indices.Add(n);indices.Add(n+1);indices.Add(n+2);
        indices.Add(n);indices.Add(n+2);indices.Add(n+3);
    }

    void Glow(Vector3 p,float size,Color color,float power)
    {
        if(size>.001f)Quad(p,p,p,p,color,power,size);
    }

    // t follows the imported attack clip (24 fps), independent of playback speed.
    public void Sample(float t,Vector3 worldPoint)
    {
        if(t<=0 || t>=2.45f){if(display)display.enabled=false;return;}
        if(!mesh)Setup();
        vertices.Clear();indices.Clear();colors.Clear();uv.Clear();offsets.Clear();
        Vector3 src=transform.InverseTransformPoint(eye.position);
        Vector3 end=transform.InverseTransformPoint(worldPoint);
        Vector3 axis=(end-src).normalized;
        Vector3 right=Vector3.Cross(Abs(axis.y)>.98f ? Vector3.forward:Vector3.up,axis).normalized;
        Vector3 up=Vector3.Cross(axis,right);
        Vector3 Radial(float a)=>right*Cos(a)+up*Sin(a);
        float Ramp(float start,float length)=>SmoothStep(0,1,(t-start)/length);
        float charge=Ramp(.04f,1.04f)*(1-Ramp(1.09f,.19f));
        float beam=Ramp(27f/24,.10f)*(1-Ramp(2,.25f));
        float pulse=1+.065f*Sin(49*t);
        float flash=Ramp(HitTime-.035f,.035f)*(1-Ramp(2.03f,.4f));
        var tip=Vector3.Lerp(src,end,Ramp(27f/24,4f/24));
        void Ring(Vector3 p,float r,float strength)
        {
            const int steps=32;
            for(int i=0;i<steps;i++)
            {
                var a=Radial(i*2*PI/steps);
                var b=Radial((i+1)*2*PI/steps);
                Quad(p+a*r*.85f,p+a*r*1.15f,p+b*r*1.15f,p+b*r*.85f,Gold,strength);
            }
        }
        Glow(src,.63f*(charge+beam)*pulse,Amber,1);
        Glow(src,.29f*(charge+beam),Gold,1);
        Ring(src+axis*.09f,.25f*(charge+beam)*pulse,charge+beam);
        if(charge>0)
            for(int i=0;i<32;i++)
            {
                float q=Repeat(i*.618f-t*1.6f,1);
                Glow(src+Radial(i*2.4f+q)*q*.86f+axis*(1-q)*.13f,.042f,Gold,charge*Sin(q*PI));
            }
        if(beam>0)
        {
            for(int i=0;i<3;i++)
            {
                Vector3 w=Radial(i*PI/3)*(.245f*beam*pulse);
                Quad(src-w,src+w,tip+w,tip-w,Amber,.85f*beam);
                float q=Repeat(t*1.76f+i/3f,1);
                Ring(Vector3.Lerp(src,tip,q),.16f+.16f*q,beam*Sin(PI*q));
            }
            for(int i=0;i<23;i++)
            {
                float q=Repeat(i*.381f+t*2.25f,1);
                Glow(Vector3.Lerp(src,tip,q)+Radial(i*2.4f+t*6)*(.09f+.08f*q),.035f,Gold,beam);
            }
        }
        if(flash>0)
        {
            // A rotating sunburst at the actual contact plane.
            float radius=.48f+.13f*Sin(16*t);
            Ring(end,radius,flash*.82f);
            for(int ray=0;ray<12;ray++)
            {
                float angle=ray*PI/6+t*1.8f;
                var d=Radial(angle);
                var edge=end+d*radius;
                var spread=Radial(angle+PI/2)*.055f;
                var point=edge+d*(ray%2==0?.44f:.21f);
                Quad(edge-spread,edge+spread,point,point,Gold,flash);
            }
            Glow(end,.73f,Amber,flash);
            Glow(end,.32f,Gold,flash);
            for(int i=0;i<21;i++)
            {
                float q=Repeat(i*.37f+(t-HitTime)*2.8f,1);
                var dir=Radial(i*2.4f)-axis*.45f;
                var p=end+dir*q*.53f;
                var w=Radial(i*2.4f+PI/2)*.021f;
                Quad(p-w,p+w,p+w+dir*.1f,p-w+dir*.1f,Gold,flash*(1-q));
            }
        }
        mesh.Clear();
        mesh.SetVertices(vertices);mesh.SetColors(colors);
        mesh.SetUVs(0,uv);mesh.SetUVs(1,offsets);
        mesh.SetTriangles(indices,0);
        var bounds=mesh.bounds;bounds.Expand(1.7f);mesh.bounds=bounds;
        display.enabled=true;
    }
}
