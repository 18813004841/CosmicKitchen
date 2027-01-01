using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Sanctuary.World
{
    public static class Supplies
    {
        // Append-only save indices. Each block of nine uses its own 3x3 sheet.
        public const string Elements="光暗金木水火土";
        public const int CoreStart=27,Count=CoreStart+7;
        public const int Food=6,Wood=7,Iron=8,Water=19,Stone=20;
        public const int First=20001,Rage=9,Frost=10,Fire=11,Pulse=12,Cloak=13,Barrier=14,
            Key=15,Scanner=16,Magnet=17,Map=18,Blueprint=21,Wild=26;
        public static readonly int[] Equipment={0,1,2,3,4,5,Rage,Frost,Fire,Pulse,Cloak,Barrier,Key,Scanner,Magnet,Map,Wild};
        public static readonly int[] Materials={6,7,8,19,20,21,22,23,24,25,27,28,29,30,31,32,33};
        public static readonly string[] Names={"小药瓶","中型红药瓶","高级红药瓶","移速鞋","正义之剑","不屈之盾","粮食","木材","铁块",
            "狂暴针剂","冰冻手雷","燃烧瓶","电磁脉冲弹","隐身斗篷","能量护罩","万能钥匙","宝箱探测器","强力磁铁",
            "城市地图","净化水","石材","建筑图纸","能量电池","精钢","零件","稀有合金","万能英雄卡",
            "光核心","暗核心","金核心","木核心","水核心","火核心","土核心"};
        public static readonly string[] Effects={"全队回复 3% 生命","全队回复 10% 生命","全队回复 30% 生命",
            "全队移速 +30% · 10秒","全队攻击 +30% · 10秒","全队防御 +30% · 10秒","基础材料","基础材料","基础材料",
            "全队暴击率 +30% · 10秒","冻结周围敌人 3秒","范围灼烧 5秒","眩晕周围敌人 2秒","全队隐身停火 5秒","全队 30% 护盾 · 10秒",
            "立即打开附近宝箱","标记32米内未开宝箱","吸取附近掉落物 15秒","清除城市迷雾","基础材料","基础材料",
            "属性避难所建设","属性避难所建设","属性避难所建设","属性避难所建设","属性避难所建设","替代一张升级材料卡",
            "光属性避难所建设","暗属性避难所建设","金属性避难所建设","木属性避难所建设","水属性避难所建设","火属性避难所建设","土属性避难所建设"};
        static readonly float[] Recovery={.03f,.1f,.3f};
        public static bool IsItem(int id)=>id>=First && id<First+Count;
        public static bool Exploration(int i)=>i>=Key && i<=Map;
        public static bool Usable(int i)=>i>=0 && i<6 || i>=Rage && i<=Map;
        public static bool Advanced(int i)=>i>=Blueprint && i<Wild;

        public static bool Apply(int i,List<Fighter> party)
        {
            if(!Usable(i) || Exploration(i) || i>=Frost && i<=Pulse)return false;
            bool used=false;
            foreach(var hero in party)
            {
                if(!hero.Alive)continue;
                if(i<Recovery.Length)used|=hero.Heal(hero.Max*Recovery[i])>0;
                else
                {
                    if(i==3)hero.bootsTime=10;
                    if(i==4)hero.swordTime=10;
                    if(i==5)hero.guardTime=10;
                    if(i==Rage)hero.rageTime=10;
                    if(i==Cloak)hero.cloakTime=5;
                    if(i==Barrier)hero.Protect();
                    used=true;
                }
            }
            return used;
        }

        static Font face;
        public static Font Font
        {
            get
            {
                // WeChat cannot reliably resolve device fonts. Include the glyphs in the game.
                if(!face)face=Resources.Load<Font>("Home/GameUI");
                return face;
            }
        }

        internal static Texture2D Atlas(int i)=>Resources.Load<Texture2D>(i<9?"Home/Supplies":i<18?"Home/FieldItems":i<CoreStart?"Home/Salvage":"Home/ElementCores");
        internal static Rect IconUV(int i)
        {
            int col=i%3,row=2-i%9/3;
            return new Rect(col/3f,row/3f,1f/3,1f/3);
        }
        public static RawImage Icon(Transform parent,int i,float x,float y,float size,bool highlight=true)
        {
            var icon=new GameObject(Names[i],typeof(RectTransform)).AddComponent<RawImage>();
            icon.rectTransform.SetParent(parent,false);
            icon.rectTransform.anchoredPosition=new Vector2(x,y);
            icon.rectTransform.sizeDelta=Vector2.one*size;
            icon.texture=Atlas(i);
            icon.uvRect=IconUV(i);
            icon.raycastTarget=false;
            if(highlight)ElementShine.Bind(icon.gameObject,i);
            return icon;
        }
    }
}
