using UnityEngine;

namespace RainbowBridge.ShopPlay
{
    public enum Keeping { Normal, Refrigerated, Frozen }
    public enum Quality { D, C, B, A, S }

    [CreateAssetMenu(menuName="Oisiku/Store Product")]
    public sealed class StoreProduct : ScriptableObject
    {
        public string title;
        public Keeping storage;
        [Min(1)] public int basePrice = 10;
        [Min(1)] public int stackLimit = 24;
        public Color tint = Color.white;
        public int Price(Quality grade)
        {
            return Mathf.Max(1, Mathf.RoundToInt(basePrice * (0.6f + (int)grade * 0.2f)));
        }
    }
}
