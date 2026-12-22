using UnityEngine;

namespace RainbowBridge.Store
{
    [CreateAssetMenu(
        fileName = "NewItem",
        menuName = "RiceShop/Item Data")]
    public class ItemData : ScriptableObject
    {
        [Header("기본 정보")]
        public string itemId;
        public string itemName;

        [TextArea]
        public string description;

        [Header("리소스")]
        public Sprite icon;
        public GameObject prefab;

        [Header("보관 유형")]
        public StorageType storageType;

        [Header("판매 정보")]
        [Min(0)]
        public int basePrice = 10;

        [Header("최대 중첩 수량")]
        [Min(1)]
        public int maxStack = 100;

        // 품질 등급에 따른 개당 판매 가격
        public int GetSellPrice(FoodGrade grade)
        {
            float multiplier = 1f;

            switch (grade)
            {
                case FoodGrade.D:
                    multiplier = 0.6f;
                    break;

                case FoodGrade.C:
                    multiplier = 0.8f;
                    break;

                case FoodGrade.B:
                    multiplier = 1f;
                    break;

                case FoodGrade.A:
                    multiplier = 1.3f;
                    break;

                case FoodGrade.S:
                    multiplier = 1.6f;
                    break;
            }

            return Mathf.RoundToInt(
                basePrice * multiplier);
        }
    }
}