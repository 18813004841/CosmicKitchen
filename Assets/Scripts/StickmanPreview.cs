using UnityEngine;

// Keeps the samples in frame on both mobile and desktop.
[RequireComponent(typeof(Camera))]
public sealed class StickmanPreview : MonoBehaviour
{
    [SerializeField] Transform[] samples;
    Camera preview;
    float lastAspect;

    [SerializeField] Transform[] monsterGroups;
    int focus = -1;
    public bool HasGroups => monsterGroups != null && monsterGroups.Length > 0;

    void Update()
    {
        if (!HasGroups) return;
        if (Input.GetMouseButtonDown(0))
        {
            int selected = -1;
            if (focus < 0)
            {
                float closest = float.MaxValue;
                for (int i = 0; i < monsterGroups.Length; i++)
                {
                    Vector3 center = preview.WorldToScreenPoint(monsterGroups[i].position + transform.up * 1.1f);
                    float distance = ((Vector2)(center - Input.mousePosition)).sqrMagnitude;
                    if (distance < closest) { closest = distance; selected = i; }
                }
            }
            LayoutGroups(preview.aspect, selected);
        }
        else if (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.RightArrow))
            LayoutGroups(preview.aspect, (focus + 1) % monsterGroups.Length);
        else if (Input.GetKeyDown(KeyCode.LeftArrow))
            LayoutGroups(preview.aspect, focus <= 0 ? monsterGroups.Length - 1 : focus - 1);
        else if (Input.GetKeyDown(KeyCode.Escape))
            LayoutGroups(preview.aspect, -1);
    }

    // Also used by the scene builder to save a framed view before Play.
    public void LayoutGroups(float aspect, int selected)
    {
        preview = GetComponent<Camera>();
        focus = selected;
        lastAspect = aspect;
        bool single = focus >= 0;
        int columns = single || aspect < 1.32f ? 1 : aspect > 3.9f ? 3 : 2;
        int rows = single ? 1 : Mathf.CeilToInt(monsterGroups.Length / (float)columns);
        int countPerGroup = monsterGroups[0].childCount;
        int perRow = single && aspect < 1.95f ? (aspect < .86f ? 3 : 4) : countPerGroup;
        int lines = Mathf.CeilToInt(countPerGroup / (float)perRow);
        const float step = 1.35f, height = 2.8f;
        float width = step * perRow + (single ? .12f : .68f);
        float totalHeight = height * rows * lines;
        preview.orthographicSize = Mathf.Max(totalHeight, columns * width / aspect) * .5f;
        for (int i = 0; i < monsterGroups.Length; i++)
        {
            var group = monsterGroups[i];
            group.gameObject.SetActive(!single || i == focus);
            if (!group.gameObject.activeSelf) continue;
            float x = single ? 0 : (i % columns - (columns - 1) * .5f) * width;
            float y = single ? 0 : ((rows - 1) * .5f - i / columns) * height;
            group.position = transform.right * x + transform.up * y;
            for (int j = 0; j < group.childCount; j++)
            {
                int count = Mathf.Min(perRow, group.childCount - j / perRow * perRow);
                float dx = (j % perRow - (count - 1) * .5f) * step;
                float dy = ((lines - 1) * .5f - j / perRow) * height;
                group.GetChild(j).position = group.position + transform.right * dx + transform.up * dy;
            }
        }
    }

    void OnEnable()
    {
        preview = GetComponent<Camera>();
        lastAspect = 0;
    }

    void LateUpdate()
    {
        if (Mathf.Approximately(preview.aspect, lastAspect)) return;
        if (HasGroups) { LayoutGroups(preview.aspect, focus); return; }
        lastAspect = preview.aspect;
        bool variants = samples.Length == 5;
        bool heads = samples.Length == 6;
        int columns = lastAspect < 1.1f ? 2 : heads && lastAspect < 2.1f ? 3 :
            samples.Length == 7 && lastAspect < 2.35f ? 4 : samples.Length;
        int rows = Mathf.CeilToInt(samples.Length / (float)columns);
        float width = variants ? 2.1f : heads || samples.Length == 7 ? 1.38f : 1.12f;
        float height = variants ? 3.45f : heads || samples.Length == 7 ? 2.78f : 2.45f;
        preview.orthographicSize = Mathf.Max((height * rows + .07f) * .5f,
            (width + .08f) * columns * .5f / lastAspect);
        for (int i = 0; i < samples.Length; i++)
        {
            int count = Mathf.Min(columns, samples.Length - i / columns * columns);
            float x = (i % columns - (count - 1) * .5f) * width;
            float y = ((rows - 1) * .5f - i / columns) * height;
            samples[i].position = transform.right * x + transform.up * y;
        }
    }
}

