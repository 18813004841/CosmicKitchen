using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Sanctuary.Home
{
    // Enlarged view only. Ground pickups keep using the small, flat atlas.
    public sealed class ShelterCardView : MonoBehaviour, IDragHandler, IBeginDragHandler,
        IEndDragHandler, IPointerClickHandler
    {
        RectTransform frame;
        Physics2DRaycaster boardInput;
        bool restoreInput;
        int? pointer;
        float startX, target, turn, velocity;
        ShelterCardLayer[] layers;
        internal float Sin {get; private set;}
        internal float Cos {get; private set;} = 1;

        static T Add<T>(Transform parent,string label,float x,float y,float w,float h) where T:Graphic
        {
            var g=new GameObject(label,typeof(RectTransform)).AddComponent<T>();
            g.rectTransform.SetParent(parent,false);
            g.rectTransform.sizeDelta=new Vector2(w,h);
            g.rectTransform.anchoredPosition=new Vector2(x,y);
            g.raycastTarget=false;
            return g;
        }

        public static void Show(HomeScene home,int level)
        {
            if(level<1 || level>WarehouseUI.LevelColors.Length) return;
            var shade=Add<Image>(home.hud.transform,"Shelter inspection",0,0,6000,6000);
            shade.color=new Color(.015f,.025f,.06f,.86f);
            shade.raycastTarget=true;
            var view=shade.gameObject.AddComponent<ShelterCardView>();
            view.Build(home,level,true);
            view.boardInput=home.sceneCamera.GetComponent<Physics2DRaycaster>();
            view.restoreInput=view.boardInput && view.boardInput.enabled;
            if(view.restoreInput) view.boardInput.enabled=false;
        }

        internal static void Thumbnail(Transform parent,HomeScene home,int level,float height)
        {
            var view=parent.gameObject.AddComponent<ShelterCardView>();
            view.Build(home,level,false);
            view.frame.localScale=Vector3.one*(height/1100);
            view.enabled=false;
        }

        void Build(HomeScene home,int level,bool interactive)
        {
            int stage=(level-1)/5;
            var accent=WarehouseUI.LevelColors[level-1];
            frame=(RectTransform)new GameObject("Card",typeof(RectTransform)).transform;
            frame.SetParent(transform,false);
            frame.sizeDelta=new Vector2(780,1100);
            void Layer(Graphic graphic,float depth=0)
            {
                if(!interactive)return;
                var layer=graphic.gameObject.AddComponent<ShelterCardLayer>();
                layer.Init(this,depth);
            }
            void Label(Transform parent,string value,float x,float y,int size,Color tint,float width)
            {
                var text=Add<Text>(parent,value,x,y,width,size*1.6f);
                text.font=home.chineseFont;
                text.fontSize=size;
                text.text=value;
                text.alignment=TextAnchor.MiddleCenter;
                text.color=tint;
                if(parent==frame) Layer(text);
            }
            var metal=Resources.Load<Texture2D>("World/ShelterFrame");
            var back=Add<RawImage>(frame,"Back edge",0,-9,780,1100);
            back.texture=metal;
            back.color=new Color32(56,65,80,255);
            Layer(back,-19);
            // Keep the scenery inside the inner lip, behind the cut corners.
            var window=Add<Image>(frame,"Window",0,0,734,1056);
            window.gameObject.AddComponent<Mask>().showMaskGraphic=false;
            Layer(window);
            var vista=Add<RawImage>(window.transform,"Distant skyline",0,75,940,940);
            vista.texture=Resources.Load<Texture2D>("World/ShelterVista");
            vista.uvRect=new Rect((stage+.01f)/3,.275f,.98f/3,.70f);
            Layer(vista,-115);
            var building=Add<Image>(window.transform,"Shelter",0,10,570,570);
            building.sprite=home.shelters[level-1];
            building.preserveAspect=true;
            var shadow=building.gameObject.AddComponent<Shadow>();
            shadow.effectColor=new Color(0,0,0,.42f);
            shadow.effectDistance=new Vector2(0,-12);
            Layer(building,26);
            var props=Resources.Load<Texture2D>("World/ShelterProps");
            for(int i=0;i<2;i++)
            {
                var prop=Add<RawImage>(window.transform,"Foreground",i==0?-340:343,i==0?-265:-312,334,334);
                prop.texture=props;
                prop.uvRect=new Rect((stage+.01f)/3,i==0?.506f:.006f,.98f/3,.488f);
                Layer(prop,i==0?104:148);
            }
            var rim=Add<RawImage>(frame,"Armored rim",0,0,780,1100);
            rim.texture=metal;
            Layer(rim);
            void Bar(float x,float y,float w,float h)
            {
                var bar=Add<Image>(frame,"Trim",x,y,w,h);
                bar.color=accent;
                Layer(bar);
            }
            Bar(-373,6,7,282);
            Bar(373,6,7,282);
            Bar(0,-352,264,5);
            for(int i=0;i<=stage;i++) Bar((i-stage*.5f)*42,513,30,13);
            Label(frame,HomeScene.Names[level],-136,-440,57,Color.white,406);
            Label(frame,"Lv."+level,238,-440,56,accent,220);
            if(!interactive)return;
            Label(transform,"拖动    触击返回",0,-686,34,Color.white,1020);
            layers=GetComponentsInChildren<ShelterCardLayer>();
        }

        float LocalX(PointerEventData e)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(frame,e.position,e.pressEventCamera,out var point);
            return point.x;
        }
        public void OnBeginDrag(PointerEventData e)
        {
            if(pointer.HasValue) return;
            pointer=e.pointerId;
            startX=LocalX(e)-turn*360;
            e.eligibleForClick=false;
        }
        public void OnDrag(PointerEventData e)
        {
            if(pointer==e.pointerId) target=Mathf.Clamp((LocalX(e)-startX)/360,-1,1);
        }
        public void OnEndDrag(PointerEventData e)
        {
            if(pointer==e.pointerId) Release();
        }
        void Release() { pointer=null; target=0; }
        void OnApplicationFocus(bool focused) { if(!focused) Release(); }
        void OnDisable() { if(restoreInput && boardInput) boardInput.enabled=true; }
        public void OnPointerClick(PointerEventData e)
        {
            if(pointer.HasValue || e.dragging)return;
            if(Application.isPlaying)Destroy(gameObject);
            else DestroyImmediate(gameObject);
        }
        void Update()
        {
            if(turn==target && velocity==0) return;
            turn=Mathf.SmoothDamp(turn,target,ref velocity,pointer.HasValue?.045f:.17f,
                Mathf.Infinity,Time.unscaledDeltaTime);
            if(Mathf.Abs(turn-target)<.0002f && Mathf.Abs(velocity)<.005f) { turn=target; velocity=0; }
            float angle=turn*29*Mathf.Deg2Rad;
            Sin=Mathf.Sin(angle);
            Cos=Mathf.Cos(angle);
            foreach(var layer in layers) layer.Refresh();
        }
    }
}
