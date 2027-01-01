using UnityEngine;
using UnityEngine.EventSystems;

namespace Sanctuary.World
{
    public sealed class WorldPack : MonoBehaviour,IPointerDownHandler,IDragHandler,IPointerUpHandler
    {
        internal ExpeditionUI ui;
        int? pointer;
        public void OnPointerDown(PointerEventData e)
        {
            if(pointer.HasValue || e.button!=PointerEventData.InputButton.Left || !ui.OpenPack())return;
            pointer=e.pointerId;
        }
        public void OnDrag(PointerEventData e)
        {
            if(pointer==e.pointerId && RectTransformUtility.ScreenPointToLocalPointInRectangle(
                (RectTransform)transform,e.position,e.pressEventCamera,out var p))ui.AimPack(p);
        }
        public void OnPointerUp(PointerEventData e)
        {
            if(pointer!=e.pointerId)return;
            OnDrag(e);
            Release(true);
        }
        void Release(bool use)
        {
            if(!pointer.HasValue)return;
            pointer=null;
            if(ui)ui.ClosePack(use);
        }
        void OnDisable()=>Release(false);
        void OnApplicationFocus(bool focus){if(!focus)Release(false);}
        void OnApplicationPause(bool pause){if(pause)Release(false);}
    }
}
