using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CosmicKitchen
{
    // The hold target is separate from pooled click targets. Selecting the
    // last ingredient cannot transfer that pointer press to the cook button.
    [RequireComponent(typeof(Image))]
    public sealed class CookHold : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public Action<bool> changed;
        int? pointer;
        public void OnPointerDown(PointerEventData e)
        {
            if(pointer.HasValue||e.button!=PointerEventData.InputButton.Left)return;
            pointer=e.pointerId;
            changed?.Invoke(true);
        }
        public void OnPointerUp(PointerEventData e)
        {
            if(pointer==e.pointerId)Release();
        }
        public void OnPointerExit(PointerEventData e)=>OnPointerUp(e);
        public void Release()
        {
            pointer=null;
            changed?.Invoke(false);
        }
        void OnApplicationPause(bool pause){if(pause)Release();}
        void OnDisable()=>Release();
        void OnApplicationFocus(bool focus){if(!focus)Release();}
    }
}
