using System;
using UnityEngine;

namespace Sanctuary.World
{
    [Serializable] public class UnitData
    {
        [NonSerialized] public int cardKey;
        public int FormationId => cardKey==0?id:cardKey;
        public UnitData Copy() => (UnitData)MemberwiseClone();
        public int id,level,skillId,unlock;
        public string name,role,element,kind,model,skin,job,skill;
        public bool owned;
        public UnitData NeutralRecruit(int newId)
        {
            var unit=(UnitData)MemberwiseClone();
            unit.id=newId;
            unit.level=1;
            unit.name=role;
            unit.element="无";
            unit.skin="Original";
            unit.owned=false;
            unit.a=unit.b=unit.c=0;
            return unit;
        }
        public float hp,attack,armor,hpGain,attackGain,armorGain,speed,speedGain;
        public float power,a,b,c,cd,duration,range,width,radius,velocity,effectTime,spread;
    }
    [Serializable] public class BattleData
    {
        [Serializable] public class Item { public int id; public float flat,rate; }
        public UnitData[] units;
        public Item[] items;
        public UnitData Get(int id) => Array.Find(units,u=>u.id==id) ?? throw new ArgumentException("Unknown role "+id);
        public static BattleData Load() => JsonUtility.FromJson<BattleData>(Resources.Load<TextAsset>("Battle").text);
    }

    public class BattleAssets : ScriptableObject
    {
        public GameObject[] monsters;
        public Mesh[] outfits;
        public Material material;
        public const float CombatScale=2f/3f;
        public Transform Spawn(UnitData u, Vector3 point, Transform parent, float size=1f)
        {
            var rotation=Quaternion.Euler(0,180,0);
            if(u.kind=="Monster")
            {
                var monster=Instantiate(Array.Find(monsters,m=>m.name==u.model),point,rotation,parent).transform;
                monster.localScale*=size;
                return monster;
            }
            var skin=StickmanModel.Spawn((StickmanType)Enum.Parse(typeof(StickmanType),u.model),point,
                rotation,parent,size,style:(StickmanSkin.Style)Enum.Parse(typeof(StickmanSkin.Style),u.skin));
            if(Enum.TryParse(u.job,out StickmanEquipment.Role role))
                skin.gameObject.AddComponent<StickmanEquipment>().Equip(role,outfits[(int)role],material,Color.white);
            return skin.transform;
        }
    }
}
