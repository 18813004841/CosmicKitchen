using CosmicKitchen;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine.SceneManagement;

public sealed class GalleryBuild : IProcessSceneWithReport
{
    public int callbackOrder=>0;
    public void OnProcessScene(Scene scene,BuildReport report)
    {
        if(report==null)return;
        foreach(var root in scene.GetRootGameObjects())
            if(root.TryGetComponent(out RestaurantMainScene view))view.CollectGalleryPrefabs();
    }
}
