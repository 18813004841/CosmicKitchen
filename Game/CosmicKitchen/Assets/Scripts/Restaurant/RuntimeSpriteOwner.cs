using UnityEngine;

namespace CosmicKitchen
{
    internal sealed class RuntimeSpriteOwner : MonoBehaviour
    {
        private Sprite sprite;

        internal void Initialize(Sprite value) => sprite = value;
        private void OnDestroy() => Destroy(sprite);
    }
}
