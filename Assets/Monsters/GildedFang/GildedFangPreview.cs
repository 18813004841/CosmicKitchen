using UnityEngine;

[RequireComponent(typeof(Camera))]
public sealed class GildedFangPreview : MonoBehaviour
{
    public GildedSlash beast;
    Camera view;
    float time,next=2;
    void Awake()=>view=GetComponent<Camera>();
    void Update()
    {
        time+=Time.deltaTime;
        if(time>=next){beast.PlayAttack();next+=4;}
        Frame(view,time%4);
    }
    public static void Frame(Camera camera,float t)
    {
        float strike=Mathf.SmoothStep(0,1,(t-2.38f)/.28f)*(1-Mathf.SmoothStep(0,1,(t-2.98f)/.4f));
        float a=-.59f+.46f*Mathf.Cos(t*Mathf.PI*.5f);
        var center=new Vector3(0,1.22f,1.87f*strike);
        camera.transform.position=center+new Vector3(10*Mathf.Sin(a),3,10*Mathf.Cos(a));
        camera.transform.LookAt(center);
        camera.orthographicSize=1.79f*Mathf.Max(1,1.56f/camera.aspect);
    }
}

