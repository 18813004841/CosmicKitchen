using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Change=Sanctuary.World.Fighter.Change;

namespace Sanctuary.World
{
    internal sealed class CombatFeedback
    {
        const float Lifetime=.86f, HitTime=.19f;
        const int Limit=64;
        readonly BattleView view;
        readonly RectTransform canvas;
        readonly Quaternion face;
        readonly Font font;
        readonly List<Popup> active=new List<Popup>();
        readonly Stack<Popup> pool=new Stack<Popup>();
        readonly List<Reaction> hits=new List<Reaction>();

        sealed class Popup
        {
            public Fighter owner;
            public Text label;
            public Change kind;
            public Vector3 origin;
            public float age,amount,lift,drift;
        }

        struct Reaction
        {
            public Fighter owner;
            public Vector3 scale;
            public float age;
            public bool shield;
        }

        public CombatFeedback(BattleView view,Quaternion face)
        {
            this.view=view;
            this.face=face;
            font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var layer=new GameObject("Combat feedback",typeof(RectTransform)).AddComponent<Canvas>();
            layer.renderMode=RenderMode.WorldSpace;
            layer.sortingOrder=10;
            canvas=(RectTransform)layer.transform;
            canvas.SetParent(view.transform,false);
            canvas.rotation=face;
            canvas.localScale=Vector3.one*.01f;
        }

        Popup Create()
        {
            var text=new GameObject("Combat number",typeof(RectTransform)).AddComponent<Text>();
            text.rectTransform.SetParent(canvas,false);
            text.rectTransform.sizeDelta=new Vector2(320,88);
            text.font=font;
            text.fontStyle=FontStyle.Bold;
            text.fontSize=50;
            text.alignment=TextAnchor.MiddleCenter;
            text.raycastTarget=false;
            var outline=text.gameObject.AddComponent<Outline>();
            outline.effectColor=new Color(.045f,.025f,.065f,.97f);
            outline.effectDistance=new Vector2(2.6f,-2.6f);
            return new Popup{label=text};
        }

        static Color Tint(Change kind,bool hero)
        {
            if(kind==Change.Healing)return new Color32(87,255,147,255);
            if(kind!=Change.Damage)return new Color32(99,226,255,255);
            return hero?new Color32(255,97,84,255):new Color32(255,220,99,255);
        }

        public void Show(Fighter f,Change kind,float amount)
        {
            if(kind==Change.Damage || kind==Change.Absorbed)
            {
                int hit=hits.Count-1;
                while(hit>=0 && hits[hit].owner!=f)hit--;
                var reaction=hit<0?new Reaction{owner=f,scale=f.body.localScale}:hits[hit];
                reaction.shield=kind==Change.Absorbed;
                reaction.age=0;
                if(hit<0)hits.Add(reaction);else hits[hit]=reaction;
            }

            // Combine simultaneous hits before rounding. Keep damage, recovery and shields separate.
            for(int i=active.Count-1;i>=0;i--)
            {
                var other=active[i];
                if(other.owner==f && other.kind==kind && other.age<.065f)
                {
                    other.amount+=amount;
                    SetAmount(other);
                    return;
                }
            }
            if(active.Count==Limit)Recycle(0);
            var p=pool.Count>0?pool.Pop():Create();
            p.owner=f;
            p.origin=BattleView.BarPosition(f);
            p.age=p.lift=0;
            p.amount=amount;
            p.kind=kind;
            p.drift=kind==Change.Absorbed || kind==Change.ShieldGain?-.34f:.22f;
            p.label.color=Tint(kind,f.Hero);
            p.label.gameObject.SetActive(true);
            p.label.transform.SetAsLastSibling();
            SetAmount(p);
            // Reserve the lowest line for the newest value, moving older numbers upward.
            float line=.57f;
            for(int i=active.Count-1;i>=0;i--)
            {
                var other=active[i];
                if(other.owner!=f)continue;
                other.lift=Mathf.Max(other.lift,line-other.age*1.15f);
                line+=.54f;
            }
            active.Add(p);
            Position(p);
        }

        static void SetAmount(Popup p)
        {
            string sign=p.kind==Change.Healing || p.kind==Change.ShieldGain?"+":"-";
            p.label.text=sign+(p.amount<1?Mathf.Max(.1f,p.amount).ToString("0.#"):Mathf.RoundToInt(p.amount).ToString());
        }

        void Position(Popup p)
        {
            float t=p.age/Lifetime;
            if(p.owner!=null && p.age<.18f)p.origin=BattleView.BarPosition(p.owner);
            float pop=1+.24f*Mathf.Sin(Mathf.Clamp01(t*4)*Mathf.PI);
            p.label.transform.localScale=Vector3.one*(pop*(1-.22f*t));
            p.label.transform.position=p.origin+face*new Vector3(p.drift*t,.57f+p.lift+p.age*1.15f,-.15f);
            p.label.canvasRenderer.SetAlpha(1-Mathf.SmoothStep(0,1,(t-.57f)/.43f));
        }

        void Recycle(int index)
        {
            var p=active[index];
            p.owner=null;
            p.label.gameObject.SetActive(false);
            active.RemoveAt(index);
            pool.Push(p);
        }

        // A lethal hit must stay visible after its body is returned to the enemy pool.
        public void Detach(Fighter f)
        {
            foreach(var p in active)if(p.owner==f)p.owner=null;
            for(int i=hits.Count-1;i>=0;i--)
                if(hits[i].owner==f)
                {
                    f.body.localScale=hits[i].scale;
                    view.Skills.Hit(f.Pos,0,hits[i].shield);
                    hits.RemoveAt(i);
                }
        }

        public void Step(float dt)
        {
            for(int i=active.Count-1;i>=0;i--)
            {
                var p=active[i];
                p.age+=dt;
                if(p.age>=Lifetime)Recycle(i);
                else
                {
                    Position(p);
                    if(p.owner!=null && p.kind==Change.Healing && p.age<.32f)
                        view.Skills.Recovery(p.owner.Pos,p.age/.32f);
                }
            }
            for(int i=hits.Count-1;i>=0;i--)
            {
                var h=hits[i];
                h.age+=dt;
                if(h.age>=HitTime)
                {
                    h.owner.body.localScale=h.scale;
                    hits.RemoveAt(i);
                    continue;
                }
                float t=h.age/HitTime;
                float kick=(1-t)*Mathf.Sin(2*Mathf.PI*t)*(h.shield?.07f:.19f);
                h.owner.body.localScale=Vector3.Scale(h.scale,new Vector3(1+kick*.6f,1-kick,1+kick*.6f));
                view.Skills.Hit(h.owner.Pos,t,h.shield);
                hits[i]=h;
            }
        }
    }
}
