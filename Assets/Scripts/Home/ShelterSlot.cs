using UnityEngine;
using UnityEngine.EventSystems;

namespace Sanctuary.Home
{
    public class ShelterSlot : MonoBehaviour, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public HomeScene home;
        public int index;
        public SpriteRenderer border, face, house, plusH, plusV, badge, shadow;
        Vector3 rest, scale;
        bool focused;
        float selectedAt;

        // Project the miniature's silhouette onto the workbench, opposite the lamp.
        public void SetHouse(Sprite sprite,bool visible,bool dimmed)
        {
            house.sprite=sprite;
            house.enabled=visible && sprite;
            house.color=new Color(1,1,1,dimmed ? .22f : 1f);
            shadow.drawMode=SpriteDrawMode.Simple;
            shadow.sprite=sprite;
            shadow.enabled=house.enabled && !dimmed;
            if (!focused) ProjectShadow(0);
        }

        void ProjectShadow(float lift)
        {
            shadow.transform.localPosition=new Vector3(9+lift*6,-37-lift*4,0);
            shadow.transform.localScale=Vector3.Scale(house.transform.localScale,
                new Vector3(1.02f-.18f*lift,.57f-.13f*lift,1));
            shadow.color=new Color(.01f,.008f,.005f,.78f-.38f*lift);
        }

        public void Focus(bool active)
        {
            if (active == focused) return;
            focused = active;
            house.sortingOrder = active ? 10 : 6;
            if (active)
            {
                rest = house.transform.localPosition;
                scale = house.transform.localScale;
                selectedAt = Time.unscaledTime;
                Lift(Application.isPlaying ? 0 : 1, 0);
            }
            else
            {
                house.transform.localPosition = rest;
                house.transform.localScale = scale;
                ProjectShadow(0);
            }
        }

        void Update()
        {
            if (!focused) return;
            float age = Time.unscaledTime - selectedAt;
            Lift(Mathf.SmoothStep(0,1,age / .14f), Mathf.Sin(age * 3.6f));
        }

        void Lift(float amount, float wave)
        {
            house.transform.localPosition = rest + Vector3.up * ((28 + 4 * wave) * amount);
            house.transform.localScale = scale * (1 + .08f * amount);
            ProjectShadow(amount*(1+.08f*wave));
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (!e.dragging && e.button == PointerEventData.InputButton.Left) home.Tap(index);
        }

        public void OnBeginDrag(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left) return;
            e.eligibleForClick = false;
            home.BeginDrag(index, e.pointerId, e.position);
        }

        public void OnDrag(PointerEventData e) => home.Drag(e.pointerId, e.position);
        public void OnEndDrag(PointerEventData e) => home.EndDrag(e.pointerId, e.position);
    }
}
