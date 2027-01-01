using UnityEngine;
using UnityEngine.UI;

namespace Sanctuary.World
{
    // The same two soft highlights are shared by inventory icons and camera-facing loot.
    public sealed class ElementShine : MonoBehaviour
    {
        static readonly Color[] hues={
            new Color(1,.9f,.57f),new Color(.83f,.35f,1),new Color(1,.72f,.2f),
            new Color(.48f,1,.25f),new Color(.25f,.87f,1),new Color(1,.42f,.06f),new Color(1,.63f,.24f)};
        static Sprite glow,star;
        Image uiGlow,uiStar;
        SpriteRenderer worldGlow,worldStar;
        int element;

        static Sprite Highlight(bool rays)
        {
            const int n=64;
            var tex=new Texture2D(n,n,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
            for(int y=0;y<n;y++)
            for(int x=0;x<n;x++)
            {
                float u=Mathf.Abs((x+.5f)*2/n-1),v=Mathf.Abs((y+.5f)*2/n-1);
                float r=Mathf.Sqrt(u*u+v*v);
                float a=Mathf.Clamp01(1-r);
                if(rays)a*=Mathf.Exp(-32*Mathf.Min(u,v))+.75f*Mathf.Exp(-10*r);
                else a*=a;
                tex.SetPixel(x,y,new Color(1,1,1,Mathf.Clamp01(a)));
            }
            tex.Apply(false,true);
            return Sprite.Create(tex,new Rect(0,0,n,n),Vector2.one*.5f,n,0,SpriteMeshType.FullRect);
        }

        public static void Bind(GameObject icon,int index)
        {
            if(index<Supplies.CoreStart || index>=Supplies.Count)return;
            if(!glow)glow=Highlight(false);
            if(!star)star=Highlight(true);
            var fx=icon.GetComponent<ElementShine>() ?? icon.AddComponent<ElementShine>();
            fx.element=index-Supplies.CoreStart;
            if(!fx.uiGlow && !fx.worldGlow)fx.Build();
            fx.Update();
        }

        void Build()
        {
            var glint=new Vector3(.24f,.30f,0);
            if(transform is RectTransform rect)
            {
                Image Layer(string label,Sprite sprite,Vector3 offset,float size)
                {
                    var image=new GameObject(label,typeof(RectTransform)).AddComponent<Image>();
                    image.rectTransform.SetParent(rect,false);
                    image.rectTransform.sizeDelta=rect.sizeDelta*size;
                    image.rectTransform.anchoredPosition=offset*rect.sizeDelta.x;
                    image.sprite=sprite;
                    image.raycastTarget=false;
                    return image;
                }
                uiGlow=Layer("Heart glow",glow,Vector3.zero,.96f);
                uiStar=Layer("Facet glint",star,glint,.48f);
                return;
            }
            var source=GetComponent<SpriteRenderer>();
            SpriteRenderer WorldLayer(string label,Sprite sprite,Vector3 offset,float size)
            {
                var layer=new GameObject(label).AddComponent<SpriteRenderer>();
                layer.transform.SetParent(transform,false);
                layer.sprite=sprite;
                layer.transform.localScale=Vector3.one*(source.sprite.bounds.size.y*size);
                layer.transform.localPosition=offset*source.sprite.bounds.size.y;
                layer.sortingOrder=source.sortingOrder+1;
                return layer;
            }
            worldGlow=WorldLayer("Heart glow",glow,Vector3.zero,1.25f);
            worldStar=WorldLayer("Facet glint",star,glint,.77f);
        }

        void Update()
        {
            float t=(uiGlow?Time.unscaledTime:Time.time)*2.6f+element*1.37f;
            Color light=hues[element];
            light.a=.30f+.18f*Mathf.Sin(t);
            float flash=Mathf.Pow(.5f+.5f*Mathf.Cos(t),8);
            var white=new Color(1,1,1,.15f+.85f*flash);
            if(uiGlow)
            {
                uiGlow.color=light;
                uiStar.color=white;
            }
            else
            {
                worldGlow.color=light;
                worldStar.color=white;
            }
        }
    }
}
