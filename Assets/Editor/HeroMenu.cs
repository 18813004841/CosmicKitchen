using Sanctuary.World;
using UnityEditor;
using UnityEngine;

namespace Sanctuary.Home.Editor
{
    public static class HeroMenu
    {
        const string Add="Sanctuary/添加所有英雄";
        const string Restore="Sanctuary/恢复原有英雄";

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
            var trip=Object.FindObjectOfType<Expedition>();
            if(trip)trip.RefreshEditorRoster();
            Debug.Log((all?"已添加所有英雄":"已恢复原有英雄")+"（仅编辑器）。"+
                (trip && trip.Exploring?"当前战斗阵容不变，下次选人时生效。":""));
        }
    }
}
