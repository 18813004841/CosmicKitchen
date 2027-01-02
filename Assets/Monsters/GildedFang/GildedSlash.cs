using System.Collections.Generic;
using UnityEngine;

// Paired gold streaks follow the animated bite socket.
[DisallowMultipleComponent]
public sealed class GildedSlash : MonoBehaviour
{
    public Animator animator;
    public Transform bite;
    public Material metal;
    public const float Duration=45f/30, HitTime=19f/30;
    static readonly int Attack=Animator.StringToHash("Base Layer.Attack");
    Mesh mesh;
    MeshRenderer display;
    readonly List<Vector3> points=new List<Vector3>(300);
    readonly List<Vector3> uv=new List<Vector3>(300);
    readonly List<Vector2> offset=new List<Vector2>(300);
    readonly List<Color> colors=new List<Color>(300);
    readonly List<int> faces=new List<int>(450);
    readonly List<(float time,Vector3 point)> trail=new List<(float,Vector3)>(40);
    bool active,hasImpact;
    Vector3 impact;

    // Local forward reach measured at frame 19 in the scaled Beast prefab.
    const float BiteReach=3.90f;
    float pullback;

    public void PlayAttack(float distance=float.PositiveInfinity)
    {
        Cancel();
        pullback=Mathf.Clamp(BiteReach-distance/transform.lossyScale.z,0,2.1f);
        active=true;
        animator.CrossFadeInFixedTime(Attack,.055f,0,0);
    }

    public void Cancel()
    {
        active=hasImpact=false;
        if(animator)animator.transform.localPosition=Vector3.zero;
        trail.Clear();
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
        if(!active)return;
        if(!animator.isActiveAndEnabled){Cancel();return;}
        var state=animator.IsInTransition(0)?animator.GetNextAnimatorStateInfo(0):animator.GetCurrentAnimatorStateInfo(0);
        if(state.fullPathHash!=Attack){Cancel();return;}
        Sample(state.normalizedTime*Duration);
    }

    void Setup()
    {
        var go=new GameObject("Fang trails"){layer=gameObject.layer};
        go.transform.SetParent(transform,false);
        mesh=new Mesh{name="Pounce bite"};
        mesh.MarkDynamic();
        go.AddComponent<MeshFilter>().sharedMesh=mesh;
        display=go.AddComponent<MeshRenderer>();
        display.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        display.receiveShadows=false;
        display.sharedMaterial=metal;
    }

    void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,float strength,float size=0)
    {
        int n=points.Count;
        points.Add(a);points.Add(b);points.Add(c);points.Add(d);
        for(int i=0;i<4;i++)
        {
            var corner=new Vector2(i<2?-1:1,i==0 || i==3?-1:1);
            colors.Add(new Color(1,.49f,.035f,strength));
            uv.Add(new Vector3(corner.x,corner.y,size>0?1:0));
            offset.Add(corner*size);
        }
        faces.Add(n);faces.Add(n+1);faces.Add(n+2);
        faces.Add(n);faces.Add(n+2);faces.Add(n+3);
    }

    public void Sample(float t)
    {
        // Shorten the airborne part only. Never move the gameplay root.
        float advance=Mathf.SmoothStep(0,1,(t-13f/30)/(6f/30))*(1-Mathf.SmoothStep(0,1,(t-1f)/.33f));
        animator.transform.localPosition=Vector3.back*(pullback*advance);
        if(t<.38f || t>=HitTime+.34f){if(display)display.enabled=false;trail.Clear();return;}
        if(!mesh)Setup();
        Vector3 p=transform.InverseTransformPoint(bite.position);
        points.Clear();uv.Clear();colors.Clear();offset.Clear();faces.Clear();
        float intensity=Mathf.SmoothStep(0,1,(t-.38f)/.14f)*(1-Mathf.SmoothStep(0,1,(t-HitTime)/.14f));
        Quad(p,p,p,p,intensity,.13f);
        if(t>=.43f && t<=HitTime+.03f && (trail.Count==0 || t>trail[trail.Count-1].time))
            trail.Add((t,p));
        while(trail.Count>0 && t-trail[0].time>.14f)trail.RemoveAt(0);
        for(int j=-1;j<=1;j+=2)
        {
            var gap=Vector3.right*(.30f*j);
            for(int i=1;i<trail.Count;i++)
            {
                float fade=1-(t-trail[i-1].time)/.14f;
                var w=Vector3.up*.055f*Mathf.Sqrt(fade);
                var a=trail[i-1].point+gap;
                var b=trail[i].point+gap;
                Quad(a-w,a+w,b+w,b-w,fade*intensity);
            }
        }
        if(t<=HitTime || !hasImpact)impact=p;
        hasImpact=t>=HitTime;
        float age=(t-HitTime)/.34f;
        if(age>=0 && age<1)
        {
            var center=impact;
            Quad(center,center,center,center,1-age,.56f*(1-age));
            for(int i=0;i<24;i++)
            {
                float angle=2.4f*i;
                var dir=new Vector3(Mathf.Cos(angle),Mathf.Sin(angle),.7f*Mathf.Sin(i));
                var q=center+dir*age*(.64f+.23f*(i%4))+Vector3.down*age*age*.39f;
                Quad(q,q,q,q,1-age,.06f);
            }
        }
        mesh.Clear();mesh.SetVertices(points);mesh.SetColors(colors);
        mesh.SetUVs(0,uv);mesh.SetUVs(1,offset);mesh.SetTriangles(faces,0);
        var bounds=mesh.bounds;bounds.Expand(1.8f);mesh.bounds=bounds;
        display.enabled=true;
    }
}

