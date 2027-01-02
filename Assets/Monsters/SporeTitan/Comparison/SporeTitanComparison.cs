using UnityEngine;

[RequireComponent(typeof(Camera))]
public sealed class SporeTitanComparison : MonoBehaviour
{
    [SerializeField] Animator[] models;
    Camera preview;
    float remaining = 2.4f;
    public void Bind(Animator[] actors) => models = actors;

    void Awake() => preview = GetComponent<Camera>();

    void Update()
    {
        preview.orthographicSize = Mathf.Max(2.75f, (2.48f * models.Length + .11f) / preview.aspect);
        remaining -= Time.deltaTime;
        if (remaining > 0f) return;
        foreach (var model in models) model.SetTrigger("Attack");
        remaining += 4f;
    }
}
