using UnityEditor;
using UnityEngine;

public static class MonsterPaint
{
    public static void Build()
    {
        foreach (string name in new[]{"Golem","Ghost","Slime","RoundBat","CaveBat"})
        {
            string path="Assets/Monsters/"+name;
            string paint=path+"Paint";
            var importer=(TextureImporter)AssetImporter.GetAtPath(paint+".png");
            importer.wrapMode=TextureWrapMode.Clamp;
            importer.maxTextureSize=512;
            importer.textureCompression=TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
            var mat=AssetDatabase.LoadAssetAtPath<Material>(paint+".mat");
            if(!mat)
            {
                mat=new Material(Shader.Find("Sanctuary/MonsterPaint"));
                AssetDatabase.CreateAsset(mat,paint+".mat");
            }
            mat.mainTexture=AssetDatabase.LoadAssetAtPath<Texture2D>(paint+".png");
            mat.SetFloat("_Gloss",name=="Slime"?.38f:.14f);
            EditorUtility.SetDirty(mat);
            using(var scope=new PrefabUtility.EditPrefabContentsScope(path+".prefab"))
            {
                var skin=scope.prefabContentsRoot.GetComponent<MonsterSkin>();
                var model=skin.transform.Find("Model");
                if (name=="RoundBat" || name=="CaveBat")
                {
                    bool round=name=="RoundBat";
                    model.localScale=round?new Vector3(.354f,.322f,.33f):new Vector3(.367f,.283f,.28f);
                    model.localPosition=new Vector3(0,round?.31f:.36f,0);
                    model.localRotation=Quaternion.Euler(0,round?-10:12,0);
                }
                var data=new SerializedObject(skin);
                data.FindProperty("materials").GetArrayElementAtIndex(0).objectReferenceValue=mat;
                data.ApplyModifiedPropertiesWithoutUndo();
                skin.Skin=StickmanSkin.Style.Original;
            }
        }
        AssetDatabase.SaveAssets();
        SetUpPreview();
        MonsterBuild.Check();
    }

    static void SetUpPreview()
    {
        var scene=UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/MonsterPreview.scene");
        var cam=Object.FindObjectOfType<Camera>();
        cam.backgroundColor=new Color(.072f,.116f,.215f);
        const string path="Assets/Monsters/PreviewShadow.mat";
        var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!mat)
        {
            mat=new Material(Shader.Find("Sanctuary/MonsterPreviewShadow"));
            AssetDatabase.CreateAsset(mat,path);
        }
        foreach(var actor in Object.FindObjectsOfType<MonsterSkin>())
        {
            if(actor.transform.Find("Studio Shadow"))continue;
            var quad=GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name="Studio Shadow";
            Object.DestroyImmediate(quad.GetComponent<Collider>());
            quad.transform.SetParent(actor.transform,false);
            quad.transform.localPosition=new Vector3(0,.069f,-.2f);
            quad.transform.localScale=new Vector3(2.08f,.31f,1);
            quad.transform.rotation=cam.transform.rotation;
            var r=quad.GetComponent<MeshRenderer>();
            r.sharedMaterial=mat;
            r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows=false;
        }
        UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
    }
}


