using UnityEngine;

[RequireComponent(typeof(Camera))]
public sealed class MonsterPreview : MonoBehaviour
{
    [SerializeField] MonsterSkin[] actors;
    [SerializeField] bool autoCycle = true;
    [SerializeField, Min(1)] float seconds = 4;
    float elapsed, aspect;
    int index;
    Camera preview;

    void Start() => preview = GetComponent<Camera>();

    void Update()
    {
        if (!Mathf.Approximately(aspect, preview.aspect))
        {
            aspect = preview.aspect;
            int columns = aspect < 1 ? 2 : aspect < 1.9f ? 3 : 5;
            int rows = Mathf.CeilToInt(actors.Length / (float)columns);
            preview.orthographicSize = Mathf.Max(1.15f * rows, 1.18f * columns / aspect);
            for (int i=0; i<actors.Length; i++)
            {
                int row = i / columns;
                int count = Mathf.Min(columns, actors.Length - row * columns);
                actors[i].transform.position = preview.transform.right * ((i % columns - (count-1)*.5f)*2.3f)
                    + preview.transform.up * (((rows-1)*.5f-row)*2.2f);
            }
        }
        elapsed += Time.deltaTime;
        if (Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Space) || (autoCycle && elapsed >= seconds))
        {
            elapsed = 0;
            index = (index + 1) % System.Enum.GetValues(typeof(StickmanSkin.Style)).Length;
            foreach (var actor in actors) actor.Skin = (StickmanSkin.Style)index;
        }
    }
}
