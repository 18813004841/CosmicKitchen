using UnityEngine;

[RequireComponent(typeof(Animator)), DisallowMultipleComponent]
public sealed class StickmanLocomotion : MonoBehaviour
{
    public enum Motion { Idle, Walk, Run, Automatic }

    [Tooltip("Automatic 根据角色在地面上的实际位移切换动作，其余选项可原地播放。")]
    public Motion motion = Motion.Automatic;
    [Min(.1f), Tooltip("进入奔跑的速度，单位为场景单位/秒。")]
    public float runSpeed = 3f;

    [Tooltip("启用僵尸待机、移动和挥爪动作。")]
    public bool zombie;
    static readonly int Scratch = Animator.StringToHash("ZombieScratch");
    static readonly int Rate = Animator.StringToHash("ZombieRate");
    static readonly int Gait = Animator.StringToHash("Gait");
    Animator animator;
    Vector3 previous;
    float speed;
    Transform spine,upperR,lowerR,upperL,lowerL;
    float punchStart;

    void OnEnable()
    {
        animator = GetComponent<Animator>();
        punchStart=float.NegativeInfinity;
        previous = transform.position;
        speed = 0;
        UpdateGait();
    }

    void Update()
    {
        Vector3 delta = transform.position - previous;
        previous = transform.position;
        delta.y = 0;
        if (Time.deltaTime > 0)
        {
            // Smooth fixed-step movement to avoid toggling idle between physics ticks.
            float weight = 1f - Mathf.Exp(-Time.deltaTime * 18f);
            speed = Mathf.Lerp(speed, delta.magnitude / Time.deltaTime, weight);
        }
        UpdateGait();
    }

    void UpdateGait()
    {
        Motion gait = motion;
        if (motion == Motion.Automatic)
            gait = speed < .05f ? Motion.Idle : speed < runSpeed ? Motion.Walk : Motion.Run;
        if (zombie)
        {
            animator.SetFloat(Rate, gait == Motion.Run ? 1.65f : 1f);
            animator.SetInteger(Gait, gait == Motion.Idle ? 3 : 4);
        }
        else
        {
            animator.SetInteger(Gait, (int)gait);
            if (wasZombie) animator.ResetTrigger(Scratch);
        }
        wasZombie = zombie;
    }

    bool wasZombie;

    public void PlayPunch()
    {
        if(!spine)
        {
            var bones=GetComponent<StickmanSkin>().BodyRenderer.bones;
            Transform Bone(string name)=>System.Array.Find(bones,b=>b.name==name);
            spine=Bone("Spine");
            upperR=Bone("Arm.R");
            lowerR=Bone("Forearm.R");
            upperL=Bone("Arm.L");
            lowerL=Bone("Forearm.L");
        }
        punchStart=Time.time;
    }

    void LateUpdate()
    {
        if(zombie)
        {
            var state=animator.GetCurrentAnimatorStateInfo(0);
            if(!state.IsName("ZombieScratch"))return;
            if(!spine)spine=System.Array.Find(GetComponent<StickmanSkin>().BodyRenderer.bones,b=>b.name=="Spine");
            float phase=state.normalizedTime;
            float lunge=Mathf.SmoothStep(0,1,phase/.32f)*(1-Mathf.SmoothStep(0,1,(phase-.32f)/.46f));
            spine.Rotate(transform.right,14*lunge,Space.World);
            return;
        }
        float t=Time.time-punchStart;
        if(t>=.4f)return;

        // Blend over the current gait. Keep the feet planted by rotating only above the hips.
        float weight=Mathf.SmoothStep(0,1,t/.07f)*(1-Mathf.SmoothStep(0,1,(t-.23f)/.17f));
        float strike=Mathf.SmoothStep(0,1,(t-.07f)/.09f)*(1-Mathf.SmoothStep(0,1,(t-.21f)/.13f));
        var turn=Quaternion.Euler(12*strike,Mathf.Lerp(16,-28,strike),0);
        spine.rotation=transform.rotation*Quaternion.Slerp(Quaternion.identity,turn,weight)
            *Quaternion.Inverse(transform.rotation)*spine.rotation;

        // The forearm ends at the fist. Drive both segments down the same line at full reach.
        void Aim(Transform bone,Vector3 direction)
        {
            var delta=Quaternion.FromToRotation(bone.up,transform.TransformDirection(direction));
            bone.rotation=Quaternion.Slerp(Quaternion.identity,delta,weight)*bone.rotation;
        }
        Aim(upperR,Vector3.Slerp(new Vector3(.46f,-.76f,-.45f),new Vector3(.04f,-.06f,1),strike));
        Aim(lowerR,Vector3.Slerp(new Vector3(-.15f,.42f,.9f),new Vector3(-.12f,.04f,1),strike));
        Aim(upperL,new Vector3(-.48f,-.84f,.12f));
        Aim(lowerL,new Vector3(.2f,.7f,.69f));
    }

    [ContextMenu("Zombie Scratch")]
    public void PlayScratch()
    {
        if (!Application.isPlaying || !isActiveAndEnabled || !zombie) return;
        if (animator.GetCurrentAnimatorStateInfo(0).IsName("ZombieScratch") ||
            animator.GetNextAnimatorStateInfo(0).IsName("ZombieScratch")) return;
        animator.SetTrigger(Scratch);
    }
}

