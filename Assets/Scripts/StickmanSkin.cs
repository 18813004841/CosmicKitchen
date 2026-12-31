using UnityEngine;

[ExecuteAlways, DisallowMultipleComponent]
public sealed class StickmanSkin : MonoBehaviour
{
    public enum Style { Original, [InspectorName("虚空")] Phantom, Water, [InspectorName("光 · 极光")] Sunlight, Forest, Gold, Fire, Earth }

    [SerializeField] StickmanType modelType;
    [SerializeField] Style skin;
    [SerializeField, Min(.01f)] float size = 1;
    [SerializeField] Color tint = Color.white;
    [SerializeField, HideInInspector] SkinnedMeshRenderer body;
    [SerializeField, HideInInspector] MeshRenderer effects;
    [SerializeField, HideInInspector] Material[] materials;
    [SerializeField, HideInInspector] Material[] overlays;
    [SerializeField, HideInInspector] Transform head;
    [SerializeField, HideInInspector] Vector3 headCenter;
    [SerializeField, HideInInspector] Mesh original, torso;
    [SerializeField, HideInInspector] MeshFilter socket;
    [SerializeField, HideInInspector] MeshRenderer face;
    [SerializeField, HideInInspector] Transform rig, left, right;
    [SerializeField, HideInInspector] Vector3[] leftSole, rightSole;
    static readonly int WorldToHero = Shader.PropertyToID("_WorldToHero");
    static readonly int Head = Shader.PropertyToID("_Head");
    static readonly int TintID = Shader.PropertyToID("_Tint");
    static readonly int FireOffset = Shader.PropertyToID("_FireOffset");
    static readonly int Modular = Shader.PropertyToID("_ModularHead");
    static readonly int Kind = Shader.PropertyToID("_Kind");
    StickmanModel profile;
    MaterialPropertyBlock properties;
    Style applied;
    StickmanType loaded;
    Color lastColor;
    float lastSize;
    Animator animator;
    static readonly int Run = Animator.StringToHash("Run");
    static readonly int Sprint = Animator.StringToHash("Sprint");

    public StickmanType ModelType => modelType;
    public SkinnedMeshRenderer BodyRenderer => body;
    public Style Skin { get => skin; set { skin=value; Apply(); } }
    public float Size { get => size; set { size=Mathf.Max(.01f,value); Apply(); } }
    public Color Tint { get => tint; set { tint=value; Apply(); } }

    public void Configure(StickmanModel model, float multiplier = 1, Color? color = null, Style? style = null)
    {
        if (!model) throw new System.ArgumentNullException(nameof(model));
        modelType=model.type;
        skin=style ?? model.style;
        tint=color ?? model.tint;
        size=Mathf.Max(.01f,model.scale*multiplier);
        if (TryGetComponent<StickmanLocomotion>(out var motion)) motion.zombie=model.zombie;
        Apply(model);
        if (rig && left && right && animator) Ground();
    }

    void OnEnable()
    {
        if (!Application.IsPlaying(gameObject))
        {
            // Property blocks are not serialized with the scene.
            if (body && head && effects) UpdateMaterials();
            return;
        }
        animator=GetComponent<Animator>();
        Apply();
    }

    public void Apply() => Apply(null);

    void Apply(StickmanModel model)
    {
        if (!body || !effects) return;
        int index=(int)skin;
        if (index<0 || index>=materials.Length || !materials[index]) return;
        if (model) profile=model;
        bool standalone=modelType!=StickmanType.Hero;
        if (standalone && (!profile || profile.type!=modelType))
            profile=StickmanModel.Load(modelType);
        if (!standalone) profile=null;

        bool painted=profile && skin==Style.Original && profile.defaultMaterial;
        var surface=painted ? profile.defaultMaterial : materials[index];
        if (socket)
        {
            socket.sharedMesh=!standalone ? null :
                (painted && profile.defaultHead ? profile.defaultHead : profile.headMesh);
            face.enabled=standalone;
            face.sharedMaterial=standalone ? surface : null;
            body.sharedMesh=standalone ? torso : original;
        }
        size=Mathf.Max(.01f,size);
        transform.localScale=Vector3.one*size;
        body.sharedMaterial=surface;
        effects.enabled=overlays[index]!=null;
        effects.sharedMaterial=overlays[index];
        loaded=modelType;applied=skin;lastSize=size;lastColor=tint;
        UpdateMaterials();
    }

    void LateUpdate()
    {
        if (!animator) return;
        if (rig && left && right && animator.isInitialized) Ground();
        if (loaded!=modelType || applied!=skin || lastColor!=tint || lastSize!=size) Apply();
        else if (skin!=Style.Original) UpdateMaterials();
    }

    // Sample the rigid sole hulls baked in foot-bone space. Only offset the skeleton,
    // keeping the actor pivot and its ground FX at the requested contact point.
    void Ground()
    {
        var local=transform.worldToLocalMatrix;
        float min=Mathf.Min(Lowest(local*left.localToWorldMatrix,leftSole),
                            Lowest(local*right.localToWorldMatrix,rightSole));
        Vector3 offset=rig.localPosition;
        float clearance=min-offset.y;
        int state=animator.isInitialized ? animator.GetCurrentAnimatorStateInfo(0).shortNameHash : 0;
        bool airborne=state==Run || state==Sprint;
        float lift=airborne ? Mathf.Max(0,clearance-.012f) : 0;
        offset.y=lift-clearance;
        rig.localPosition=offset;
    }

    static float Lowest(Matrix4x4 m, Vector3[] points)
    {
        float y=float.PositiveInfinity;
        foreach(var p in points)
            y=Mathf.Min(y,m.m10*p.x+m.m11*p.y+m.m12*p.z+m.m13);
        return y;
    }

    void UpdateMaterials()
    {
        properties ??= new MaterialPropertyBlock();
        properties.Clear();
        properties.SetColor(TintID,tint);
        if (skin==Style.Original) properties.SetFloat(Kind,(int)modelType);
        // Keep each flame at its own phase while the actor moves.
        if (skin == Style.Fire) properties.SetFloat(FireOffset, ((GetInstanceID() * 73) & 1023) / 512f);
        properties.SetMatrix(WorldToHero,transform.worldToLocalMatrix);
        properties.SetVector(Head,transform.InverseTransformPoint(head.TransformPoint(headCenter)));
        properties.SetFloat(Modular,0);
        body.SetPropertyBlock(properties);
        if (effects.enabled) effects.SetPropertyBlock(properties);
        if (face && face.enabled)
        {
            properties.SetFloat(Modular,1);
            face.SetPropertyBlock(properties);
        }
    }
}
