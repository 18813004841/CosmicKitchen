using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CosmicKitchen
{
    // Project a rounded card onto the overlay canvas. Narrow strips keep perspective
    // correct near the edge, where a single quad would shear the illustration.
    public sealed class RecruitSurface : RawImage
    {
        float yaw, sheen;
        public void Pose(float degrees,float shine)
        {
            if(yaw==degrees && sheen==shine) return;
            yaw=degrees;
            sheen=shine;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect r=rectTransform.rect, uv=uvRect;
            float radius=r.width*.075f;
            float cos=Mathf.Cos(yaw*Mathf.Deg2Rad), sin=Mathf.Sin(yaw*Mathf.Deg2Rad);
            for(int i=0;i<=48;i++)
            {
                float u=.5f-.5f*Mathf.Cos(Mathf.PI*i/48);
                float x=(u-.5f)*r.width;
                float k=1440/(1440+x*sin);
                float dx=Mathf.Max(0,Mathf.Abs(x)-r.width*.5f+radius);
                float inset=radius-Mathf.Sqrt(Mathf.Max(0,radius*radius-dx*dx));
                Color tint=color;
                if(sheen>=0) tint.a*=Mathf.Max(0,1-Mathf.Abs(u-sheen)/.16f);
                for(int j=0;j<2;j++)
                {
                    float y=(j==0?-1:1)*(r.height*.5f-inset);
                    mesh.AddVert(r.center+new Vector2(x*cos,y)*k,tint,
                        new Vector2(uv.x+uv.width*u,uv.y+uv.height*(.5f+y/r.height)));
                }
                if(i==0) continue;
                int v=i*2;
                mesh.AddTriangle(v-2,v-1,v);
                mesh.AddTriangle(v,v-1,v+1);
            }
        }
    }

    // Draw the lower part of a rounded button without stretching its corner radius.
    public sealed class SkillFill : MaskableGraphic
    {
        float fraction;
        public void Set(float value)
        {
            if(fraction==value)return;
            fraction=value;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect rect=rectTransform.rect;
            float radius=Mathf.Min(21,rect.height/2);
            float level=rect.height*fraction;
            void Row(float y)
            {
                float dy=Mathf.Max(0,radius-Mathf.Min(y,rect.height-y));
                float inset=radius-Mathf.Sqrt(Mathf.Max(0,radius*radius-dy*dy));
                int n=mesh.currentVertCount;
                mesh.AddVert(new Vector3(rect.xMin+inset,rect.yMin+y),color,Vector2.zero);
                mesh.AddVert(new Vector3(rect.xMax-inset,rect.yMin+y),color,Vector2.zero);
                if(n<2)return;
                mesh.AddTriangle(n-2,n,n-1);
                mesh.AddTriangle(n-1,n,n+1);
            }
            Row(0);
            for(int i=1;i<=10;i++)
            {
                float y=radius*(1-Mathf.Cos(i*Mathf.PI/20));
                if(y>=level)break;
                Row(y);
            }
            for(int i=10;i>0;i--)
            {
                float y=rect.height-radius*(1-Mathf.Cos(i*Mathf.PI/20));
                if(y>=level)break;
                Row(y);
            }
            Row(level);
        }
    }

    // Reuse retained UGUI widgets, including their UnityEvent bindings.
    public sealed class RestaurantPanel : MonoBehaviour
    {
        sealed class Pool<T> where T:MaskableGraphic
        {
            readonly bool clipped;
            public Pool(bool clipped=true) { this.clipped=clipped; }
            readonly List<T> list=new List<T>();
            int used;
            public T Take(Transform parent,string name,int order,float x,float y,float w,float h)
            {
                if(used==list.Count)
                {
                    var go=new GameObject(name,typeof(RectTransform),typeof(CanvasRenderer),typeof(T));
                    go.layer=parent.gameObject.layer;
                    var item=go.GetComponent<T>();
                    item.maskable=clipped;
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
        readonly Pool<SkillFill> fills=new Pool<SkillFill>();
        public void FillSkill(float x,float y,float w,float h,float fraction,Color tint)
        {
            if(fraction<=0)return;
            var fill=fills.Take(transform,"Skill recharge",order++,x,y,w,h);
            fill.color=tint;
            fill.Set(fraction);
        }
        readonly Pool<Image> boxes=new Pool<Image>();
        readonly Pool<Text> labels=new Pool<Text>();
        readonly Pool<RawImage> images=new Pool<RawImage>();
        // Full-screen layers never join SafeArea's RectMask2D, even when reused.
        readonly Pool<RawImage> backdrops=new Pool<RawImage>(false);
        readonly Pool<SpringLanterns> lanterns=new Pool<SpringLanterns>(false);
        public void Lanterns(Texture background,float top,float height,bool lobby)
        {
            var lamps=lanterns.Take(transform,"Spring lanterns",order++,0,top,720,height);
            lamps.texture=background;
            lamps.Pose(lobby,Time.unscaledTime);
        }
        readonly Pool<SpringFireworks> fireworks=new Pool<SpringFireworks>(false);
        public void Fireworks(float top,float height,bool lobby)
        {
            fireworks.Take(transform,"Spring fireworks",order++,0,top,720,height)
                .Draw(lobby,Time.unscaledTime);
        }
        readonly Pool<RecruitSurface> cards=new Pool<RecruitSurface>();
        public void CardLayer(Texture art,Rect uv,float cx,float cy,float w,float h,float yaw,float tilt,Color tint,float sheen=-1)
        {
            var card=cards.Take(transform,"RecruitCard",order++,cx,cy,w,h);
            card.rectTransform.pivot=new Vector2(.5f,.5f);
            card.rectTransform.localRotation=Quaternion.Euler(0,0,tilt);
            card.texture=art;
            card.uvRect=uv;
            card.color=tint;
            card.Pose(yaw,sheen);
        }
        readonly Pool<DayPortrait> portraits=new Pool<DayPortrait>();
        readonly Pool<Image> hits=new Pool<Image>();
        readonly List<Action> actions=new List<Action>();
        int order,index;
        public float cardOpacity=1;
        public bool Grayscale { get; set; }
        Material grayMaterial;

        Material PictureMaterial()
        {
            if(!Grayscale) return null;
            if(!grayMaterial)
                grayMaterial=new Material(Resources.Load<Shader>("KitchenGrayscale"));
            return grayMaterial;
        }

        Color DisplayColor(Color c)
        {
            if(Grayscale)
            {
                float gray=c.grayscale;
                c.r=c.g=c.b=gray;
                c.a*=.82f;
            }
            c.a*=cardOpacity;
            return c;
        }

        void OnDestroy()
        {
            if(grayMaterial) Destroy(grayMaterial);
        }
        public void Box(float x,float y,float w,float h,Color c,float radius,Sprite rounded,float angle=0)
        {
            var item=boxes.Take(transform,"Shape",order++,x,y,w,h);
            item.rectTransform.localRotation=angle==0?Quaternion.identity:Quaternion.Euler(0,0,angle);
            item.color=DisplayColor(c);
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
            item.color=DisplayColor(c);
            item.text=value;
        }
        public void Backdrop(Texture texture, Rect bounds, Color tint)
        {
            var item=backdrops.Take(transform,"Backdrop",order++,bounds.x,bounds.y,bounds.width,bounds.height);
            item.texture=texture;
            item.color=DisplayColor(tint);
        }
        public void Picture(Texture tex,Rect uv,float x,float y,float w,float h,bool shadow=false,float angle=0,Color? tint=null)
        {
            var item=images.Take(transform,"Artwork",order++,x,y,w,h);
            item.rectTransform.localRotation=angle==0?Quaternion.identity:Quaternion.Euler(0,0,angle);
            var color=tint??(shadow?Color.black:Color.white);
            item.material=PictureMaterial();
            item.color=DisplayColor(color);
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
            lanterns.Finish();
            fireworks.Finish();
            fills.Finish();boxes.Finish();labels.Finish();images.Finish();backdrops.Finish();cards.Finish();portraits.Finish();hits.Finish();
            for(int i=index;i<actions.Count;i++)actions[i]=null;
            index=order=0;

        }
    }
}
