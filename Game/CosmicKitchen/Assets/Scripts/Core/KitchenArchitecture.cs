using QFramework;
using UnityEngine;

namespace CosmicKitchen
{
    public sealed class KitchenArchitecture : Architecture<KitchenArchitecture>
    {
        // Static fields can survive between Play Mode sessions when Domain Reload is disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetForPlaySession()
        {
            mArchitecture?.Deinit();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void InitializeForPlaySession()
        {
            InitArchitecture();
        }

        protected override void Init()
        {
            RegisterUtility(new RestaurantConfiguration());
            RegisterModel(new UserDataModel());
        }
    }
}

