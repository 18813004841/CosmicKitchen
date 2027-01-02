using System;
using System.Linq;
using Sanctuary.World;
using UnityEditor;
using UnityEngine;

public static class BattleAssetBuilder
{
    [MenuItem("Tools/Sanctuary/Refresh battle assets")]
    public static void Build()
    {
        const string path="Assets/Configs/Resources/BattleAssets.asset";
        var data=AssetDatabase.LoadAssetAtPath<BattleAssets>(path);
        if(!data) {
            data=ScriptableObject.CreateInstance<BattleAssets>();
            AssetDatabase.CreateAsset(data,path);
        }
        // Keep the boss available for spawning independently of the current wave roster.
        data.monsters=BattleData.Load().units.Where(u=>u.kind=="Monster")
            .Select(u=>u.model).Concat(BossRoster.Models).Distinct()
            .Select(model=>AssetDatabase.LoadAssetAtPath<GameObject>(model=="InfernoBoar"
                ? "Assets/Monsters/BossTrio/InfernoBoar/InfernoBoar.prefab"
                : BossRoster.Models.Contains(model)
                ? $"Assets/Monsters/{model}/{model}.prefab"
                : "Assets/Monsters/"+model+".prefab")).ToArray();
        const string gear="Assets/Art/StickmanV5/Equipment/";
        var meshes=AssetDatabase.LoadAllAssetsAtPath(gear+"Heroes.wardrobe").OfType<Mesh>();
        data.outfits=Enum.GetNames(typeof(StickmanEquipment.Role)).Select(r=>meshes.Single(m=>m.name==r+"Gear")).ToArray();
        data.material=AssetDatabase.LoadAssetAtPath<Material>(gear+"Wardrobe.mat");
        if(!data.material||data.monsters.Any(m=>!m)) throw new Exception("Missing battle assets");
        EditorUtility.SetDirty(data);
        AssetDatabase.SaveAssets();
    }
}
