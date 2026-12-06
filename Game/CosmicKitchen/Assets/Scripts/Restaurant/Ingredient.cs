using System;
using UnityEngine;
using UnityEngine.Serialization;

namespace CosmicKitchen
{
    [Serializable]
    public sealed class Ingredient
    {
        [SerializeField] private string id;
        [SerializeField] private string label;
        [SerializeField] private string icon;
        [SerializeField, FormerlySerializedAs("unitPrice")] private int salePrice;
        [SerializeField] private int initialStock;
        [SerializeField] private string unlockDishId;

        public string Id => id;
        public string Label => label;
        public string IconPath => icon;
        public int SalePrice => salePrice;
        public int InitialStock => initialStock;
        internal string UnlockDishId => unlockDishId;
    }
}
