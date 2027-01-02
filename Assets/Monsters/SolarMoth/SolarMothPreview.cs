using UnityEngine;

[RequireComponent(typeof(Camera))]
public sealed class SolarMothPreview : MonoBehaviour
{
    public SolarBeam moth;
    float elapsed;
    float next=2;
    Camera view;

    void Awake()=>view=GetComponent<Camera>();

    void Update()
    {
        elapsed+=Time.deltaTime;
        if(elapsed>=next)
        {
            moth.PlayAttack(new Vector3(0,1.18f,5));
            next+=5;
        }
        Frame(view,elapsed%5);
    }

    public static void Frame(Camera camera,float time)
    {
        float active=Mathf.SmoothStep(0,1,(time-1.75f)/1.16f)
            *(1-Mathf.SmoothStep(0,1,(time-4.18f)/.8f));
        Vector3 center=new Vector3(0,1.97f-.29f*active,.13f+1.85f*active);
        float angle=.22f+.82f*active;
        camera.transform.position=center+new Vector3(10*Mathf.Sin(angle),3.8f,10*Mathf.Cos(angle));
        camera.transform.LookAt(center);
        camera.orthographicSize=(2.23f+.59f*active)*Mathf.Max(1,1.6f/camera.aspect);
    }
}
