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
        public void BindNavigation(Font font,Sprite rounded,params Action[] actions)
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
                foreach(var image in button.GetComponentsInChildren<Image>())
                {
                    image.sprite=rounded;
                    image.type=Image.Type.Sliced;
                    image.pixelsPerUnitMultiplier=image.name=="Highlight"?16:1.33f;
                }
                if(i==0)
                {
                    modeLabel=label;
                    modeIcon=button.GetComponentInChildren<RawImage>();
                }
            }
        }
        public void ShowNavigation(bool overview)
        {
            modeLabel.text=overview?"单层":"总览";
            modeIcon.uvRect=new Rect(0,overview?0:2/3f,1/3f,1/3f);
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
        readonly Pool<Image> hits=new Pool<Image>();
        readonly List<Action> actions=new List<Action>();
        int order,index;
        public void Box(float x,float y,float w,float h,Color c,float radius,Sprite rounded)
        {
            var item=boxes.Take(transform,"Shape",order++,x,y,w,h);
            item.color=c;
            item.sprite=radius>0?rounded:null;
            item.type=radius>0?Image.Type.Sliced:Image.Type.Simple;
            if(radius>0)item.pixelsPerUnitMultiplier=32/radius;
        }
        public void Label(float x,float y,float w,float h,string value,int size,Color c,bool start,Font font)
        {
            var item=labels.Take(transform,"Label",order++,x,y,w,h);
            item.font=font;
            item.fontSize=size;
            item.fontStyle=FontStyle.Bold;
            item.horizontalOverflow=HorizontalWrapMode.Overflow;
            item.verticalOverflow=VerticalWrapMode.Overflow;
            item.alignment=start?TextAnchor.MiddleLeft:TextAnchor.MiddleCenter;
            item.color=c;
            item.text=value;
        }
        public void Picture(Texture tex,Rect uv,float x,float y,float w,float h,bool shadow=false,bool clipToSafeArea=true)
        {
            var item=images.Take(transform,"Artwork",order++,x,y,w,h);
            // A pooled battle backdrop may become a regular icon on the next page.
            if(item.maskable!=clipToSafeArea){
                item.maskable=clipToSafeArea;
                item.RecalculateClipping();
            }
            item.color=shadow?Color.black:Color.white;
            item.texture=tex;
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
            boxes.Finish();labels.Finish();images.Finish();hits.Finish();
            for(int i=index;i<actions.Count;i++)actions[i]=null;
            index=order=0;
            if(controls && controls.GetSiblingIndex()!=transform.childCount-1)controls.SetAsLastSibling();
        }
    }
}
