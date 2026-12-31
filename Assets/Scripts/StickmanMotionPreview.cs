using UnityEngine;

public sealed class StickmanMotionPreview : MonoBehaviour
{
    [SerializeField] StickmanLocomotion[] actors;
    [SerializeField, Min(1)] float secondsPerMotion = 3;
    [SerializeField] bool autoCycle = true;
    [SerializeField] bool zombieDemo;
    float elapsed;
    int index;

    bool grouped;

    void Start()
    {
        grouped = TryGetComponent<StickmanPreview>(out var preview) && preview.HasGroups;
        Show();
    }

    void Update()
    {
        if (!grouped && zombieDemo && Input.GetKeyDown(KeyCode.S))
        {
            foreach (var actor in actors)
                if (actor && actor.TryGetComponent<StickmanSkin>(out var skin))
                    skin.Skin = skin.Skin == StickmanSkin.Style.Earth
                        ? StickmanSkin.Style.Original : (StickmanSkin.Style)((int)skin.Skin + 1);
        }
        elapsed += Time.deltaTime;
        if ((!grouped && Input.GetMouseButtonDown(0)) || Input.GetKeyDown(KeyCode.Space) ||
            (autoCycle && elapsed >= secondsPerMotion))
        {
            elapsed = 0;
            index = (index + 1) % 3;
            Show();
        }
    }

    void Show()
    {
        foreach (var actor in actors)
        {
            if (!actor) continue;
            if (zombieDemo && index == 2)
            {
                actor.motion = StickmanLocomotion.Motion.Idle;
                actor.PlayScratch();
            }
            else actor.motion = (StickmanLocomotion.Motion)index;
        }
    }
}

