using UnityEngine;

public enum StickmanType { Hero, Block, Hollow, Fang, Moss, Ember, Linen }

[CreateAssetMenu(menuName="Sanctuary/Stickman model")]
public sealed class StickmanModel : ScriptableObject
{
    public StickmanType type;
    public StickmanSkin prefab;
    public Mesh headMesh;
    [Tooltip("原色皮肤使用，留空时沿用基础材质")] public Material defaultMaterial;
    [Tooltip("仅原色皮肤需要额外几何细节时指定")] public Mesh defaultHead;
    [Tooltip("默认动作组，可以独立于材质切换")] public bool zombie;
    [Min(.01f)] public float scale = 1;
    public Color tint = Color.white;
    public StickmanSkin.Style style;

    public static StickmanModel Load(StickmanType type)
    {
        var model = Resources.Load<StickmanModel>("Stickmen/" + type);
        if (!model || !model.prefab || model.type != type || (type != StickmanType.Hero && !model.headMesh))
            throw new System.InvalidOperationException("Invalid Stickmen model: " + type);
        return model;
    }

    // feet is a world position. Use an upright parent with uniform scale.
    public static StickmanSkin Spawn(StickmanType type, Vector3 feet, Quaternion rotation,
        Transform parent = null, float size = 1, Color? tint = null, StickmanSkin.Style? style = null)
    {
        var data = Load(type);
        var skin = Instantiate(data.prefab, feet, rotation, parent);
        skin.Configure(data, size, tint, style);
        return skin;
    }
}