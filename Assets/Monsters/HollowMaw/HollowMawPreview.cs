using UnityEngine;

// Only attached to the preview camera, never to a gameplay instance.
public sealed class HollowMawPreview : MonoBehaviour
{
    [SerializeField] Animator target;
    Camera preview;
    void Awake() => preview = GetComponent<Camera>();

    float nextAttack = 1.6f;

    public void Bind(Animator animator) => target = animator;

    void Update()
    {
        if (preview) preview.orthographicSize = Mathf.Max(2.12f, 2.84f / preview.aspect);
        if (!target) return;
        nextAttack -= Time.deltaTime;
        if (nextAttack > 0f) return;
        target.SetTrigger("Attack");
        nextAttack = 3.2f;
    }
}


