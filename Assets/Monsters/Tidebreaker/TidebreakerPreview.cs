using UnityEngine;

[RequireComponent(typeof(Camera))]
public sealed class TidebreakerPreview : MonoBehaviour
{
    public TorrentFX target;
    public Renderer surface;
    Camera view;
    float elapsed;
    float nextAttack=1.6f;
    MaterialPropertyBlock block;

    void Awake()
    {
        view=GetComponent<Camera>();
        block=new MaterialPropertyBlock();
    }

    void Update()
    {
        elapsed+=Time.deltaTime;
        if(elapsed>=nextAttack)
        {
            target.PlayAttack(4.1f);
            nextAttack+=4f;
        }
        var phase=(elapsed%4f)-1.6f;
        float charge=Mathf.SmoothStep(0,1,(phase+.08f)/.96f)
                    *(1-Mathf.SmoothStep(0,1,(phase-2.14f)/.26f));
        var center=new Vector3(0,1.25f-.17f*charge,.38f+1.25f*charge);
        float angle=.26f+.61f*charge;
        transform.position=center+new Vector3(10*Mathf.Sin(angle),4.55f,10*Mathf.Cos(angle));
        transform.LookAt(center);
        view.orthographicSize=(2.24f+.42f*charge)*Mathf.Max(1,1.5f/view.aspect);
        block.SetFloat("clockT",elapsed*1.5f);
        block.SetFloat("power",charge*.58f);
        block.SetFloat("wave",-1);
        surface.SetPropertyBlock(block);
    }
}
