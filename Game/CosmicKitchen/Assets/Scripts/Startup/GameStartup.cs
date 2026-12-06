using System;
using System.Collections;
using QFramework;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CosmicKitchen
{
    public sealed class GameStartup : MonoBehaviour
    {
        internal const string ScenePath = "Assets/Scenes/FirstScene.scene";
        private const string MainScenePath = RestaurantMainScene.ScenePath;

        [SerializeField] private LoadingScreen loadingPrefab;

        private IEnumerator Start()
        {
            var loading = Instantiate(loadingPrefab);
            DontDestroyOnLoad(loading.gameObject);
            DontDestroyOnLoad(gameObject);

            // Give the loading canvas a rendered frame before starting initialization.
            yield return null;

            InitializeSdks();
            CheckForUpdates();
            if (!LoadConfiguration())
            {
                loading.ShowSceneLoadFailure();
                Destroy(gameObject);
                yield break;
            }

            var load = BeginMainSceneLoad();
            if (load != null)
            {
                yield return load;
                if (SceneManager.GetActiveScene().path == MainScenePath)
                {
                    Destroy(loading.gameObject);
                    Destroy(gameObject);
                    yield break;
                }
            }

            Debug.LogError($"Failed to activate {MainScenePath}.", this);
            loading.ShowSceneLoadFailure();
            Destroy(gameObject);
        }

        private static AsyncOperation BeginMainSceneLoad()
        {
            try
            {
                return SceneManager.LoadSceneAsync(MainScenePath, LoadSceneMode.Single);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                return null;
            }
        }

        private static void InitializeSdks() { }

        private static void CheckForUpdates() { }

        private static bool LoadConfiguration()
        {
            try
            {
                KitchenArchitecture.Interface.GetUtility<RestaurantConfiguration>().Validate();
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                return false;
            }
        }
    }
}

