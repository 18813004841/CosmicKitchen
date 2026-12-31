using System.Collections.Generic;
using UnityEngine;

namespace Sanctuary.World
{
    public class BattleView : MonoBehaviour
    {
        readonly Dictionary<string,Sprite> sprites=new Dictionary<string,Sprite>();
        readonly Dictionary<Fighter,Transform> bars=new Dictionary<Fighter,Transform>();
        readonly List<SpriteRenderer> flashes=new List<SpriteRenderer>();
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
        public Transform Projectile(string key,Vector3 pos,Vector3 dir,float size,UnitData d)
        {
            var t=Draw(key,pos+Vector3.up*ProjectileHeight,size,Tint(d)).transform;
            t.rotation=Face*Quaternion.Euler(0,0,Mathf.Atan2(dir.z*.819f,dir.x)*Mathf.Rad2Deg);
            return t;
        }
        public void Flash(string key,Vector3 point,float size,Color color)
        {
            bool ring=key=="Ring";
            var r=Draw(key,point+Vector3.up*(ring?.04f:1.5f*BattleAssets.CombatScale),size,color);
            if(ring)r.transform.rotation=Quaternion.Euler(90,0,0);
            flashes.Add(r);
        }
        public void UpdateEffects(float dt)
        {
            for(int i=flashes.Count-1;i>=0;i--)
            {
                var r=flashes[i];
                var c=r.color;
                c.a-=dt*3;
                r.color=c;
                if(c.a>0)continue;
                Remove(r.gameObject);
                flashes.RemoveAt(i);
            }
        }
        public void Register(Fighter f)
        {
            var bg=Draw("Bar",f.Pos,1,Color.black).transform;
            bg.localScale=new Vector3(f.Hero?1.1f*BattleAssets.CombatScale:1.42f,.126f,1);
            var fill=Draw("Bar",f.Pos,1,f.Hero?Home.HomeScene.Green:new Color(1,.27f,.24f));
            fill.sortingOrder=4;
            fill.transform.SetParent(bg,false);
            fill.transform.localRotation=Quaternion.identity;
            bars.Add(f,bg);
            Health(f);
        }
        public void Health(Fighter f)
        {
            var bar=bars[f];
            bar.position=f.Pos+Vector3.up*((f.Hero?2.2f:2.6f)*BattleAssets.CombatScale);
            if(!f.Hero)bar.position+=Vector3.forward*.35f;
            var fill=bar.GetChild(0);
            fill.localPosition=new Vector3((f.Ratio-1)*.48f,0,-.01f);
            fill.localScale=new Vector3(f.Ratio*.96f,.7f,1);
            if(f.Hero)fill.GetComponent<SpriteRenderer>().color=f.shield>0?Color.cyan:
                f.blessing!=null?Home.HomeScene.Gold:Home.HomeScene.Green;
        }
        public void Unregister(Fighter f)
        {
            Remove(bars[f].gameObject);
            bars.Remove(f);
            Remove(f.body.gameObject);
        }
        void OnDestroy()
        {
            foreach(var s in sprites.Values)
                if(Application.isPlaying)Destroy(s);else DestroyImmediate(s);
        }
    }
}
