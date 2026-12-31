using UnityEngine;
using UnityEngine.UI;

namespace Sanctuary.Home
{
    // Decoration only. The entry button owns the touch area.
    [RequireComponent(typeof(CanvasGroup), typeof(CanvasRenderer))]
    public sealed class OrbitMenu : MaskableGraphic
    {
        CanvasGroup group;
        Vector2 center;
        float anchorX, phase;
        bool open;

        public void Show(Vector2 anchor)
        {
            if (!group)
            {
                group = GetComponent<CanvasGroup>();
                rectTransform.sizeDelta=new Vector2(174,80);
                var button=GetComponentInChildren<Button>(true);
                var rect=(RectTransform)button.transform;
                rect.anchoredPosition=Vector2.zero;
                rect.sizeDelta=new Vector2(172,80);
                var label=button.GetComponentInChildren<Text>(true);
                label.rectTransform.anchoredPosition=Vector2.zero;
                label.fontSize=27;
                label.fontStyle=FontStyle.Bold;
                label.color=HomeScene.ColorOf(0x251508);
                label.GetComponent<Outline>().enabled=false;
            }
            var limit = 510 - rectTransform.rect.width * .5f;
            var next = new Vector2(Mathf.Clamp(anchor.x,-limit,limit),anchor.y-125);
            if (!open || next != center || anchor.x != anchorX) phase = 0;
            center = next;
            anchorX = anchor.x;
            open = true;
            gameObject.SetActive(true);
            SetVerticesDirty();
            Apply(Application.isPlaying ? phase : 1);
        }

        public void Hide(bool immediate)
        {
            open = false;
            if (!gameObject.activeSelf) return;
            group.blocksRaycasts = false;
            if (immediate || !Application.isPlaying) Apply(0);
        }

        void Update()
        {
            float goal = open ? 1 : 0;
            if (phase != goal)
                Apply(Mathf.MoveTowards(phase,goal,Time.unscaledDeltaTime / (open ? .16f : .1f)));
        }

        void Apply(float value)
        {
            phase = value;
            float t = 1 - Mathf.Pow(1-value,3);
            float scale = .32f + .68f*t;
            rectTransform.localScale = Vector3.one*scale;
            // Scale around the pointer, even when the menu is clamped to a screen edge.
            rectTransform.anchoredPosition = center + new Vector2(anchorX-center.x,76)*(1-scale);
            group.alpha = t;
            group.blocksRaycasts = open && t > .55f;
            if (!open && value == 0) gameObject.SetActive(false);
        }

        static void Pill(VertexHelper vh,float x,float y,float w,float h,int rgb)
        {
            int start=vh.currentVertCount;
            var c=HomeScene.ColorOf(rgb);
            vh.AddVert(new Vector2(x,y),c,Vector2.zero);
            for(int i=0;i<26;i++)
            {
                float a=(i%13/12f-.5f+(i/13))*Mathf.PI;
                vh.AddVert(new Vector2(x+(i<13?1:-1)*(w-h)+h*Mathf.Cos(a),y+h*Mathf.Sin(a)),c,Vector2.zero);
                vh.AddTriangle(start,start+1+(i+1)%26,start+1+i);
            }
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            float pin=anchorX-center.x;
            vh.AddVert(new Vector2(pin,58),HomeScene.Gold,Vector2.zero);
            vh.AddVert(new Vector2(pin+15,32),HomeScene.Gold,Vector2.zero);
            vh.AddVert(new Vector2(pin-15,32),HomeScene.Gold,Vector2.zero);
            vh.AddTriangle(0,1,2);
            Pill(vh,0,-4,83,32,0x170E08);
            Pill(vh,0,-2,80,29,0xAC5B00);
            Pill(vh,0,2,79,27,0xFFF2A0);
            Pill(vh,0,0,76,25,0xFFCA16);
        }
    }
}
