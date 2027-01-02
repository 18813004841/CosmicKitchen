using UnityEngine.UI;
using Sanctuary.World;
using UnityEngine;

[RequireComponent(typeof(Camera))]
public sealed class BossLineupPreview : MonoBehaviour
{
    public Animator[] melee;
    public TorrentFX tide;
    public SolarBeam moth;
    public GildedSlash fang;
    public Transform fangShadow;
    public float cycleSeconds = 5.4f;
    public float firstAttack = 1.6f;

    public Font labelFont;

    // Preview labels are anchored to the spawn points, independent of attack lunges.
    static (string name, string element, string tint) Identity(string id) => id switch
    {
        "InfernoBoar" => ("熔狱獠王", "火", "#FF8860"),
        "JiangshiThrust" => ("千年尸皇", "无", "#D2DBE6"),
        "SporeTitan" => ("朽冠古王", "木", "#ADFA7B"),
        "Tidebreaker" => ("覆海巨魁", "水", "#77D4FF"),
        "HollowMaw" => ("噬渊魔", "暗", "#DBA5FF"),
        "GildedFang" => ("裂金剑齿兽", "金", "#FFE176"),
        "SandQueen" => ("噬沙虫后", "土", "#F8BF91"),
        "SolarMoth" => ("蚀日天蛾", "光", "#9EFFF4"),
        _ => (id, "无", "#D2DBE6")
    };

    static T Part<T>(Transform parent, string id, float x, float width, float height, Color color) where T : Graphic
    {
        var item = new GameObject(id, typeof(RectTransform)).AddComponent<T>();
        var rect = item.rectTransform;
        rect.SetParent(parent, false);
        rect.sizeDelta = new Vector2(width, height);
        rect.anchoredPosition = new Vector2(x, 0);
        item.color = color;
        item.raycastTarget = false;
        return item;
    }

    void Caption(Transform plate, string value, float x, float width, int size, Color color)
    {
        var text = Part<Text>(plate, value, x, width, 46, color);
        text.font = labelFont;
        text.fontSize = size;
        text.alignment = TextAnchor.MiddleCenter;
        text.text = value;
    }

    void BuildLabels()
    {
        var canvas = new GameObject("Boss attributes", typeof(RectTransform)).AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = view;
        canvas.transform.SetParent(transform, false);
        canvas.transform.localPosition = Vector3.forward * 2;
        canvas.transform.localScale = Vector3.one / 58f;
        ((RectTransform)canvas.transform).sizeDelta = new Vector2(1536, 800);
        void Label(Transform actor)
        {
            var (title, element, hex) = Identity(actor.name);
            ColorUtility.TryParseHtmlString(hex, out var tint);
            var anchor = transform.InverseTransformPoint(actor.position);
            var plate = Part<Image>(canvas.transform, actor.name, anchor.x * 58, 238, 48, new Color32(20, 28, 47, 244));
            plate.rectTransform.anchoredPosition = new Vector2(anchor.x * 58, anchor.y > 0 ? 358 : -373);
            Part<Image>(plate.transform, "Accent", -117, 4, 48, tint);
            int index = Supplies.Elements.IndexOf(element);
            if (index >= 0)
                Supplies.Icon(plate.transform, Supplies.CoreStart + index, -90, 0, 43, false);
            Caption(plate.transform, title, index < 0 ? -52 : -10, 128, title.Length > 4 ? 21 : 24, Color.white);
            Caption(plate.transform, element + "属性", index < 0 ? 53 : 81, 77, 20, tint);
        }
        foreach (var actor in melee) Label(actor.transform.root);
        Label(tide.transform);
        Label(fang.transform);
        Label(moth.transform);
    }


    Camera view;
    float next;
    void Awake()
    {
        view = GetComponent<Camera>();
        next = firstAttack;
        BuildLabels();
        Fit();
    }

    void Fit() => view.orthographicSize = Mathf.Max(6.7f, 13.25f / view.aspect);

    void Update()
    {
        Fit();
        next -= Time.deltaTime;
        if (next > 0) return;
        next = Mathf.Max(3.5f, cycleSeconds);
        foreach (var actor in melee) actor.SetTrigger("Attack");
        tide.PlayAttack(3.85f);
        moth.PlayAttack(moth.transform.position + moth.transform.forward * 4.5f + Vector3.up * .7f);
        fang.PlayAttack();
    }

    void LateUpdate()
    {
        var state = fang.animator.GetCurrentAnimatorStateInfo(0);
        float t = state.IsName("Base Layer.Attack") ? state.normalizedTime * GildedSlash.Duration : 0f;
        var distance = Mathf.SmoothStep(0, 2.05f, (t - .4f) / .25f)
                     * (1 - Mathf.SmoothStep(0, 1, (t - 1) / .33f));
        fangShadow.position = fang.transform.position + fang.transform.forward * distance;
    }
}



