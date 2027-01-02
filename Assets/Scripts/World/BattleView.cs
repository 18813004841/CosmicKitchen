using System.Collections.Generic;
using UnityEngine;

namespace Sanctuary.World
{
    public class BattleView : MonoBehaviour
    {
        readonly Dictionary<string,Sprite> sprites=new Dictionary<string,Sprite>();
        readonly Dictionary<Fighter,HealthBar> bars=new Dictionary<Fighter,HealthBar>();
        readonly Stack<HealthBar> idleBars=new Stack<HealthBar>();
        HeroEffects effects;
        CombatFeedback feedback;
        internal CombatSounds Sounds {get; private set;}
        internal void EnableSounds()
        {
            if(Application.isPlaying && Home.InterfaceSounds.EffectsEnabled)
                Sounds??=new CombatSounds(gameObject);
        }
        internal HeroEffects Skills=>effects??=new HeroEffects(transform,Face);
        static readonly Quaternion Face=Quaternion.Euler(55,0,0);
        public static Color Tint(UnitData d)
        {
            if(d.id==1001)return new Color(1,.7f,.21f);
            switch(d.element)
            {
                case "金":return new Color(1,.79f,.22f);
                case "水":return new Color(.25f,.85f,1);
                case "木":return new Color(.35f,1,.55f);
                case "土":return new Color(.95f,.62f,.34f);
                case "火":return new Color(1,.36f,.13f);
                case "暗":return new Color(.84f,.47f,1);
                default:return Color.white;
            }
        }
        public void Remove(GameObject go)
        {
            go.SetActive(false);
            if(Application.isPlaying)Destroy(go);else DestroyImmediate(go);
        }
        public Sprite Icon(string key)
        {
            if(!sprites.TryGetValue(key,out var sprite))
            {
                var tex=key=="Bar"?Texture2D.whiteTexture:Resources.Load<Texture2D>("SkillArt/"+key);
                sprite=Sprite.Create(tex,new Rect(0,0,tex.width,tex.height),Vector2.one*.5f,tex.width,0,SpriteMeshType.FullRect);
                sprites.Add(key,sprite);
            }
            return sprite;
        }
        SpriteRenderer Draw(string key,Vector3 pos,float size,Color color)
        {
            var r=new GameObject(key).AddComponent<SpriteRenderer>();
            r.transform.SetParent(transform,false);
            r.transform.SetPositionAndRotation(pos,Face);
            r.transform.localScale=Vector3.one*size;
            r.sprite=Icon(key);
            r.color=color;
            r.sortingOrder=3;
            return r;
        }
        public const float ProjectileHeight=1.2f*BattleAssets.CombatScale;
        public void UpdateEffects(float dt)
        {
            feedback?.Step(dt);
            effects?.FinishFrame(dt);
        }
        sealed class HealthBar
        {
            public SpriteRenderer rail;
            public TextMesh label;
            public Vector4 values;
            public Vector3 position;
            public bool blessed;
        }
        Font levelFont;
        Material vitals;
        MaterialPropertyBlock properties;
        static readonly int Vitals=Shader.PropertyToID("_Vitals");
        static readonly int HideLevel=Shader.PropertyToID("_HideLevel");

        HealthBar MakeBar(bool hero,bool showLevel)
        {
            if(!vitals)vitals=new Material(Resources.Load<Shader>("SkillArt/Vitals"));
            var rail=Draw("Bar",Vector3.zero,1,Color.white);
            rail.sharedMaterial=vitals;
            rail.sortingOrder=5;
            float width=hero?1.02f:1.26f;
            rail.transform.localScale=new Vector3(width,width*48/128,1);
            if(!showLevel)return new HealthBar{rail=rail};
            var label=new GameObject("LevelText").AddComponent<TextMesh>();
            label.transform.SetParent(rail.transform,false);
            label.transform.localScale=new Vector3(1,128f/48,1);
            label.transform.localPosition=new Vector3(22f/128-.5f,.015f,-.02f);
            if(!levelFont)levelFont=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.font=levelFont;
            var renderer=label.GetComponent<MeshRenderer>();
            renderer.sharedMaterial=levelFont.material;
            renderer.sortingOrder=6;
            label.anchor=TextAnchor.MiddleCenter;
            label.fontStyle=FontStyle.Bold;
            label.fontSize=48;
            return new HealthBar{rail=rail,label=label};
        }

        public void Register(Fighter f)
        {
            f.Changed+=ShowChange;
            var bar=!f.Hero && idleBars.Count>0?idleBars.Pop():MakeBar(f.Hero,f.data.job!="Civilian");
            if(bar.label)
            {
                bar.label.text=f.level.ToString();
                bar.blessed=false;
                bar.label.color=Color.white;
                bar.label.characterSize=f.level<10?.058f:.043f;
            }
            bar.values=new Vector4(-1,0,0,0);
            bar.rail.gameObject.SetActive(true);
            bars.Add(f,bar);
            Health(f);
        }
        void ShowChange(Fighter f,Fighter.Change change,float amount)
        {
            if(change==Fighter.Change.Damage || change==Fighter.Change.Absorbed)
                Sounds?.Hit();
            feedback??=new CombatFeedback(this,Face);
            feedback.Show(f,change,amount);
        }

        internal static Vector3 BarPosition(Fighter f)=>f.Pos+Vector3.up*(2.8f*BattleAssets.CombatScale)
            +(f.data.kind=="Monster"?Vector3.forward*.35f:Vector3.zero);

        public void Health(Fighter f,float dt=0)
        {
            if(f.Frozen>0)Skills.IceShell(f.Pos,f.Frozen);
            var bar=bars[f];
            var position=BarPosition(f);
            if(bar.values.x<0 || bar.position!=position)
                bar.rail.transform.position=bar.position=position;
            float hp=Mathf.Clamp01(f.Ratio);
            float trail=Mathf.MoveTowards(Mathf.Max(hp,bar.values.y),hp,dt*.75f);
            var next=new Vector4(hp,trail,Mathf.Clamp01(f.shield/f.Max),f.Hero?1:0);
            if(bar.values!=next)
            {
                bar.values=next;
                properties??=new MaterialPropertyBlock();
                properties.SetVector(Vitals,next);
                properties.SetFloat(HideLevel,bar.label?0:1);
                bar.rail.SetPropertyBlock(properties);
            }
            if(bar.label && bar.blessed!=(f.blessing!=null))
            {
                bar.blessed=f.blessing!=null;
                bar.label.color=bar.blessed?Home.HomeScene.Gold:Color.white;
            }
        }
        public void Unregister(Fighter f,bool destroyBody=true)
        {
            f.Changed-=ShowChange;
            feedback?.Detach(f);
            var bar=bars[f];
            if(destroyBody)
            {
                Remove(bar.rail.gameObject);
                Remove(f.body.gameObject);
            }
            else
            {
                bar.rail.gameObject.SetActive(false);
                idleBars.Push(bar);
            }
            bars.Remove(f);
        }
        void OnDestroy()
        {
            foreach(var f in bars.Keys)f.Changed-=ShowChange;
            effects?.Dispose();
            if(vitals)
            {
                if(Application.isPlaying)Destroy(vitals);else DestroyImmediate(vitals);
            }
            foreach(var s in sprites.Values)
                if(Application.isPlaying)Destroy(s);else DestroyImmediate(s);
        }
    }
}
