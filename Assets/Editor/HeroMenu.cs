using Sanctuary.World;
using UnityEditor;
using UnityEngine;

namespace Sanctuary.Home.Editor
{
    public static class HeroMenu
    {
        const string Add="Sanctuary/Demo/添加所有英雄";
        const string Restore="Sanctuary/Demo/恢复原有英雄";

        [MenuItem(Add,false,100)]
        public static void AddAll() => Apply(true);

        [MenuItem(Restore,false,101)]
        public static void ResetRoster() => Apply(false);

        [MenuItem(Add,true)]
        static bool ValidateAdd()
        {
            Menu.SetChecked(Add,Expedition.EditorAllHeroes);
            return true;
        }

        [MenuItem(Restore,true)]
        static bool ValidateRestore() => Expedition.EditorAllHeroes;

        static void Apply(bool all)
        {
            Expedition.EditorAllHeroes=all;
            Menu.SetChecked(Add,all);
            Debug.Log((all?"启用全部测试卡":"关闭全部测试卡")+"，下次初始化 Demo 生效，不影响正式存档。");
        }
    }
}
