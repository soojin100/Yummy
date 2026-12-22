using System;

namespace RainbowBridge.Store
{
    [Serializable]
    public class ItemStack
    {
        public ItemData itemData;
        public FoodGrade grade;
        public int quantity;

        public ItemStack(
            ItemData itemData,
            FoodGrade grade,
            int quantity)
        {
            this.itemData = itemData;
            this.grade = grade;
            this.quantity = quantity;
        }

        public bool IsEmpty => quantity <= 0;

        public int UnitPrice =>
            itemData != null
                ? itemData.GetSellPrice(grade)
                : 0;

        public int TotalPrice =>
            UnitPrice * quantity;

        public bool CanStack(
            ItemData data,
            FoodGrade foodGrade)
        {
            return itemData == data &&
                   grade == foodGrade;
        }
    }
}