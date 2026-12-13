using UnityEngine;
using UnityEngine.SceneManagement;

namespace CosmicKitchen
{
    public sealed class GameStartup : MonoBehaviour
    {
        void Start() => SceneManager.LoadScene("MainScene");
    }
}
