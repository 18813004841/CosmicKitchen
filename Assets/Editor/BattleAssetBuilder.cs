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
        data.monsters=BattleData.Load().units.Where(u=>u.kind=="Monster")
            .Select(u=>AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Monsters/"+u.model+".prefab")).ToArray();
        const string gear="Assets/Art/StickmanV5/Equipment/";
        var meshes=AssetDatabase.LoadAllAssetsAtPath(gear+"Heroes.wardrobe").OfType<Mesh>();
        data.outfits=Enum.GetNames(typeof(StickmanEquipment.Role)).Select(r=>meshes.Single(m=>m.name==r+"Gear")).ToArray();
        data.material=AssetDatabase.LoadAssetAtPath<Material>(gear+"Wardrobe.mat");
        if(!data.material||data.monsters.Any(m=>!m)) throw new Exception("Missing battle assets");
        EditorUtility.SetDirty(data);
        AssetDatabase.SaveAssets();
    }
}
