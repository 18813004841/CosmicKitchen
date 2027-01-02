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
    Animator animator;
    int attackState,restState;

    public void PlayAttack(string model)
    {
        if(!animator)animator=GetComponentInChildren<Animator>();
        if(!animator || !animator.isActiveAndEnabled)return;
        string clip=model=="Golem"?"Punch":model=="Ghost"?"Headbutt":
            model=="CaveBat"?"Attack2":"Attack";
        string rest=model=="Slime"?"Idle":model=="Golem" || model=="Ghost"?"Flying_Idle":"Flying";
        restState=Animator.StringToHash("Base Layer."+rest);
        attackState=Animator.StringToHash("Base Layer."+clip);
        animator.CrossFadeInFixedTime(attackState,.05f,0,0);
    }

    void OnEnable() => Apply();

    void LateUpdate()
    {
        // Monster controllers have no outgoing transitions from their attack clips.
        if(attackState!=0 && animator && !animator.IsInTransition(0))
        {
            var state=animator.GetCurrentAnimatorStateInfo(0);
            if(state.fullPathHash==attackState && state.normalizedTime>=.85f)
            {
                animator.CrossFadeInFixedTime(restState,.1f,0,0);
                attackState=0;
            }
        }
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

