using System;
using UnityEngine;
using UnityEngine.UI;

namespace Sanctuary
{
    // One reusable modal per HUD. Button listeners are registered only once.
    public sealed class ConfirmDialog
    {
        readonly RectTransform shade;
        readonly Text heading, body, accept, cancel;
        readonly Font defaultFont;
        readonly Image icon;
        readonly RawImage primary,materialIcon;
        Action onConfirm, onCancel;
        public bool IsOpen => shade.gameObject.activeSelf;

        public ConfirmDialog(Canvas hud, Font font) : this(hud.transform,font) {}

        public ConfirmDialog(Transform parentRoot, Font font)
        {
            Image Box(Transform parent,string name,float x,float y,float w,float h,Color color)
            {
                var image=new GameObject(name,typeof(RectTransform),typeof(Image)).GetComponent<Image>();
                var rect=image.rectTransform;
                rect.SetParent(parent,false);
                rect.sizeDelta=new Vector2(w,h);
                rect.anchoredPosition=new Vector2(x,y);
                image.color=color;
                image.raycastTarget=false;
                return image;
            }
            defaultFont=font;
            Text Label(Transform parent,string name,int y,int w,int h,int size,Color tint)
            {
                var text=new GameObject(name,typeof(RectTransform),typeof(Text)).GetComponent<Text>();
                text.rectTransform.SetParent(parent,false);
                text.rectTransform.sizeDelta=new Vector2(w,h);
                text.rectTransform.anchoredPosition=Vector2.up*y;
                text.font=font;
                text.alignment=TextAnchor.MiddleCenter;
                text.fontSize=size;
                text.color=tint;
                text.raycastTarget=false;
                return text;
            }
            var overlay=Box(parentRoot,"Confirmation",0,0,0,0,new Color(.035f,.023f,.015f,.63f));
            overlay.sprite=null;
            overlay.raycastTarget=true;
            shade=overlay.rectTransform;
            shade.anchorMin=Vector2.zero;
            shade.anchorMax=Vector2.one;
            shade.sizeDelta=Vector2.one*4000;
            var rim=WorkbenchArt.Plate(shade,"Rim",WorkbenchArt.Panel,0,0,904,610);
            var card=Box(rim.transform,"Dialog",0,0,880,584,Color.clear).transform;
            heading=Label(card,"Title",181,690,80,50,new Color32(255,217,145,255));
            WorkbenchArt.Engrave(heading);
            icon=Box(card,"Icon",-254,24,188,182,Color.white);
            icon.preserveAspect=true;
            materialIcon=new GameObject("Material",typeof(RectTransform)).AddComponent<RawImage>();
            materialIcon.rectTransform.SetParent(card,false);
            materialIcon.rectTransform.anchoredPosition=new Vector2(-294,24);
            materialIcon.rectTransform.sizeDelta=Vector2.one*155;
            materialIcon.raycastTarget=false;
            body=Label(card,"Message",24,700,194,35,new Color32(255,246,227,255));
            body.lineSpacing=1.22f;
            body.gameObject.AddComponent<Shadow>();
            primary=WorkbenchArt.Plate(card,"Confirm",WorkbenchArt.Red,183,-152,358,145);
            var secondary=WorkbenchArt.Plate(card,"Cancel",WorkbenchArt.Steel,-183,-152,358,145);
            Text Bind(RawImage image,bool confirm)
            {
                image.raycastTarget=true;
                var button=image.gameObject.AddComponent<Button>();
                button.targetGraphic=image;
                button.navigation=new Navigation {mode=Navigation.Mode.None};
                button.onClick.AddListener(()=>Resolve(confirm));
                var caption=Label(image.transform,"Label",3,270,87,40,new Color32(255,247,231,255));
                WorkbenchArt.Engrave(caption);
                return caption;
            }
            accept=Bind(primary,true);
            cancel=Bind(secondary,false);
            shade.gameObject.SetActive(false);
        }

        public bool Show(string title,string message,Action confirmed,Action cancelled=null,
            string confirmText="确认",string cancelText="取消",Sprite illustration=null,bool destructive=false,Font typeface=null,
            int materialIndex=-1)
        {
            if(IsOpen)return false;
            heading.font=body.font=accept.font=cancel.font=typeface?typeface:defaultFont;
            heading.text=title;
            var materialAtlas=materialIndex>=0?World.Supplies.Atlas(materialIndex):null;
            materialIcon.gameObject.SetActive(materialAtlas!=null);
            if(materialAtlas)
            {
                materialIcon.texture=materialAtlas;
                materialIcon.uvRect=World.Supplies.IconUV(materialIndex);
                World.ElementShine.Bind(materialIcon.gameObject,materialIndex);
            }
            body.fontSize=materialAtlas?29:35;
            body.resizeTextForBestFit=materialAtlas!=null;
            body.resizeTextMinSize=22;
            body.resizeTextMaxSize=body.fontSize;
            body.text=message;
            icon.enabled=illustration!=null;
            icon.sprite=illustration;
            body.rectTransform.anchoredPosition=new Vector2(illustration?102:materialAtlas?84:0,24);
            body.rectTransform.sizeDelta=new Vector2(illustration?522:materialAtlas?562:710,194);
            accept.text=confirmText;
            cancel.text=cancelText;
            primary.uvRect=destructive?WorkbenchArt.Red:WorkbenchArt.Steel;
            accept.color=destructive?Color.white:new Color32(255,214,121,255);
            onConfirm=confirmed;
            onCancel=cancelled;
            shade.SetAsLastSibling();
            shade.gameObject.SetActive(true);
            return true;
        }

        public void Cancel()=>Resolve(false);

        void Resolve(bool confirmed)
        {
            if(!IsOpen)return;
            var callback=confirmed?onConfirm:onCancel;
            onConfirm=onCancel=null;
            shade.gameObject.SetActive(false);
            callback?.Invoke();
        }
    }
}
