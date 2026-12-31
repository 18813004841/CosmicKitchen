using UnityEngine;

[ExecuteAlways, DisallowMultipleComponent]
public sealed class MonsterSkin : MonoBehaviour
{
    [SerializeField] StickmanSkin.Style skin;
    [SerializeField] Color tint = Color.white;
    [SerializeField, HideInInspector] Renderer[] parts;
    [SerializeField, HideInInspector] MeshRenderer effects;
    [SerializeField, HideInInspector] Material[] materials, overlays;
    [SerializeField, HideInInspector] Vector3 center;

    public StickmanSkin.Style Skin
    {
        get => skin;
        set { skin = value; Apply(); }
    }

    static readonly int World = Shader.PropertyToID("_WorldToHero");
    static readonly int Head = Shader.PropertyToID("_Head");
    static readonly int Tint = Shader.PropertyToID("_Tint");
    static readonly int Modular = Shader.PropertyToID("_ModularHead");
    MaterialPropertyBlock block;
    Matrix4x4 previous;
    Color previousTint;
    StickmanSkin.Style applied;

    void OnEnable() => Apply();

    void LateUpdate()
    {
        if (skin != applied || previousTint != tint) Apply();
        else if (skin != StickmanSkin.Style.Original && previous != transform.worldToLocalMatrix)
            UpdateBlock();
    }

    void Apply()
    {
        int i = (int)skin;
        if (!effects || materials == null || i >= materials.Length) return;
        foreach (var part in parts)
            if (part.sharedMaterial != materials[i]) part.sharedMaterial = materials[i];
        effects.enabled = overlays[i] != null;
        effects.sharedMaterial = overlays[i];
        applied = skin;
        UpdateBlock();
    }

    void UpdateBlock()
    {
        block ??= new MaterialPropertyBlock();
        previous = transform.worldToLocalMatrix;
        previousTint = tint;
        block.SetMatrix(World, previous);
        block.SetColor(Tint, tint);
        block.SetFloat(Modular, 2);
        block.SetVector(Head, center);
        foreach (var part in parts) part.SetPropertyBlock(block);
        if (effects.enabled)
        {
            block.SetVector(Head, effects.transform.InverseTransformPoint(transform.TransformPoint(center)));
            effects.SetPropertyBlock(block);
        }
    }
}

