using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CosmicKitchen
{
    // Reuse retained UGUI widgets, including their UnityEvent bindings.
    public sealed class RestaurantPanel : MonoBehaviour
    {
        public Button[] navigation;
        Text modeLabel;
        RawImage modeIcon;
        RectTransform controls;
        public void BindNavigation(Font font,params Action[] actions)
        {
            if(navigation.Length!=actions.Length)throw new InvalidOperationException("Missing HUD buttons");
            controls=(RectTransform)navigation[0].transform.parent;
            for(int i=0;i<navigation.Length;i++)
            {
                var button=navigation[i];
                var handler=actions[i];
                button.onClick.AddListener(()=>handler());
                var label=button.GetComponentInChildren<Text>();
                label.font=font;
                label.fontSize=23;
                label.color=new Color32(16,35,62,255);
                label.rectTransform.anchoredPosition=new Vector2(0,12);
                label.rectTransform.sizeDelta=new Vector2(180,36);
                var icon=button.GetComponentInChildren<RawImage>();
                icon.texture=Resources.Load<Texture2D>("CabinIcons");
                icon.uvRect=new Rect(i*.25f,2/3f,.25f,1/3f);
                icon.rectTransform.anchoredPosition=new Vector2(59,43);
                icon.rectTransform.sizeDelta=new Vector2(62,62);
                var rect=(RectTransform)button.transform;
                rect.anchoredPosition=new Vector2(180*i,0);
                rect.sizeDelta=new Vector2(180,112);
                foreach(var image in button.GetComponentsInChildren<Image>())
                {
                    if(image!=button.targetGraphic){image.enabled=false;continue;}
                    image.color=Color.clear;
                    image.rectTransform.sizeDelta=rect.sizeDelta;
                }
                button.targetGraphic=icon;
                if(i==0)
                {
                    modeLabel=label;
                    modeIcon=icon;
                }
            }
        }
        public void ShowNavigation(bool overview)
        {
            modeLabel.text=overview?"单层":"总览";
            modeIcon.uvRect=new Rect(overview?.5f:0,overview?1/3f:2/3f,.25f,1/3f);
        }
        sealed class Pool<T> where T:Graphic
        {
            readonly List<T> list=new List<T>();
            int used;
            public T Take(Transform parent,string name,int order,float x,float y,float w,float h)
            {
                if(used==list.Count)
                {
                    var go=new GameObject(name,typeof(RectTransform),typeof(CanvasRenderer),typeof(T));
                    go.layer=parent.gameObject.layer;
                    var item=go.GetComponent<T>();
                    item.raycastTarget=false;
                    var r=item.rectTransform;
                    r.SetParent(parent,false);
                    r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,1);
                    list.Add(item);
                }
                var result=list[used++];
                if(!result.gameObject.activeSelf)result.gameObject.SetActive(true);
                var rect=result.rectTransform;
                if(rect.GetSiblingIndex()!=order)rect.SetSiblingIndex(order);
                rect.anchoredPosition=new Vector2(x,-y);
                rect.sizeDelta=new Vector2(w,h);
                return result;
            }
            public void Finish()
            {
                for(int i=used;i<list.Count;i++)if(list[i].gameObject.activeSelf)list[i].gameObject.SetActive(false);
                used=0;
            }
        }
        readonly Pool<Image> boxes=new Pool<Image>();
        readonly Pool<Text> labels=new Pool<Text>();
        readonly Pool<RawImage> images=new Pool<RawImage>();
        readonly Pool<DayPortrait> portraits=new Pool<DayPortrait>();
        readonly Pool<Image> hits=new Pool<Image>();
        readonly List<Action> actions=new List<Action>();
        int order,index;
        public float cardOpacity=1;
        public void Box(float x,float y,float w,float h,Color c,float radius,Sprite rounded,float angle=0)
        {
            var item=boxes.Take(transform,"Shape",order++,x,y,w,h);
            item.rectTransform.localRotation=angle==0?Quaternion.identity:Quaternion.Euler(0,0,angle);
            c.a*=cardOpacity;item.color=c;
            item.sprite=radius>0?rounded:null;
            item.type=radius>0?Image.Type.Sliced:Image.Type.Simple;
            if(radius>0)item.pixelsPerUnitMultiplier=32/radius;
        }
        public void Label(float x,float y,float w,float h,string value,int size,Color c,bool start,Font font,float angle=0,float widthScale=1)
        {
            var item=labels.Take(transform,"Label",order++,x,y,w/widthScale,h);
            item.rectTransform.localScale=new Vector3(widthScale,1,1);
            item.rectTransform.localRotation=angle==0?Quaternion.identity:Quaternion.Euler(0,0,angle);
            item.font=font;
            item.fontSize=size;
            item.fontStyle=FontStyle.Bold;
            item.horizontalOverflow=HorizontalWrapMode.Overflow;
            item.verticalOverflow=VerticalWrapMode.Overflow;
            item.alignment=start?TextAnchor.MiddleLeft:TextAnchor.MiddleCenter;
            c.a*=cardOpacity;item.color=c;
            item.text=value;
        }
        public void Picture(Texture tex,Rect uv,float x,float y,float w,float h,bool shadow=false,bool clipToSafeArea=true,float angle=0)
        {
            var item=images.Take(transform,"Artwork",order++,x,y,w,h);
            item.rectTransform.localRotation=angle==0?Quaternion.identity:Quaternion.Euler(0,0,angle);
            // A pooled battle backdrop may become a regular icon on the next page.
            if(item.maskable!=clipToSafeArea){
                item.maskable=clipToSafeArea;
                item.RecalculateClipping();
            }
            var color=shadow?Color.black:Color.white;
            color.a*=cardOpacity;item.color=color;
            item.texture=tex;
            item.uvRect=uv;
        }
        public void Portrait(Texture texture,Rect uv,float cx,float cy,float size)
        {
            var item=portraits.Take(transform,"Helper",order++,cx-size/2,cy-size/2,size,size);
            item.texture=texture;
            item.uvRect=uv;
        }
        public void Hit(float x,float y,float w,float h,Action action)
        {
            var target=hits.Take(transform,"Button",order++,x,y,w,h);
            int id=index++;
            if(actions.Count==id)
            {
                actions.Add(null);
                target.raycastTarget=true;
                target.color=Color.clear;
                var button=target.gameObject.AddComponent<Button>();
                button.targetGraphic=target;
                button.transition=Selectable.Transition.None;
                button.navigation=new Navigation{mode=Navigation.Mode.None};
                button.onClick.AddListener(()=>actions[id]?.Invoke());
            }
            actions[id]=action;
        }
        public void Finish()
        {
            boxes.Finish();labels.Finish();images.Finish();portraits.Finish();hits.Finish();
            for(int i=index;i<actions.Count;i++)actions[i]=null;
            index=order=0;
            if(controls && controls.GetSiblingIndex()!=transform.childCount-1)controls.SetAsLastSibling();
        }
    }
}
