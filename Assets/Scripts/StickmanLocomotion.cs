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

    void OnEnable()
    {
        animator = GetComponent<Animator>();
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

    [ContextMenu("Zombie Scratch")]
    public void PlayScratch()
    {
        if (!Application.isPlaying || !isActiveAndEnabled || !zombie) return;
        if (animator.GetCurrentAnimatorStateInfo(0).IsName("ZombieScratch") ||
            animator.GetNextAnimatorStateInfo(0).IsName("ZombieScratch")) return;
        animator.SetTrigger(Scratch);
    }
}

