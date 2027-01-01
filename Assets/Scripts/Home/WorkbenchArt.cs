using UnityEngine;
using UnityEngine.UI;

namespace Sanctuary
{
    internal static class WorkbenchArt
    {
        static Rect Region(int x,int y,int width,int height) =>
            new Rect(x/1024f,1-(y+height)/1536f,width/1024f,height/1536f);

        public static readonly Rect Panel=Region(0,116,1024,692);
        public static readonly Rect Leather=Region(117,226,790,444);
        public static readonly Rect Steel=Region(5,866,502,242);
        public static readonly Rect Red=Region(521,866,503,242);
        public static readonly Rect Bin=Region(0,1154,1024,334);

        public static RawImage Plate(Transform parent,string name,Rect uv,float x,float y,float width,float height)
        {
            var type=uv==Panel || uv==Red || uv==Steel ? typeof(WorkbenchButtonPlate) : typeof(RawImage);
            var img=new GameObject(name,typeof(RectTransform),type).GetComponent<RawImage>();
            img.rectTransform.SetParent(parent,false);
            img.rectTransform.anchoredPosition=new Vector2(x,y);
            img.rectTransform.sizeDelta=new Vector2(width,height);
            img.texture=Resources.Load<Texture2D>("Home/WorkbenchControls");
            img.uvRect=uv;
            img.raycastTarget=false;
            return img;
        }

        public static void Engrave(Text label)
        {
            label.fontStyle=FontStyle.Bold;
            var shadow=label.gameObject.AddComponent<Shadow>();
            shadow.effectColor=new Color(0,0,0,.95f);
            shadow.effectDistance=new Vector2(1,-3);
        }
    }
}
