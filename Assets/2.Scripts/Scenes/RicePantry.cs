using System.Collections.Generic;

namespace RainbowBridge
{
    // 추가: 입고와 생산이 공유하는 주방 재고. 모든 재료를 확인한 뒤 한 번에 차감한다.
    public sealed class RicePantry
    {
        private readonly Dictionary<int, int> stock = new();

        public int Revision { get; private set; }

        public int GetGrams(int id) => stock.TryGetValue(id, out int grams) ? grams : 0;

        public bool AddGrams(int id, int grams)
        {
            if (grams <= 0 || grams > int.MaxValue - GetGrams(id)) return false;
            var manager = TableManager.Instance;
            if (!manager.EnsureTable<RiceIngredientTable>() ||
                manager.GetTable<RiceIngredientTable>().GetData(id) == null) return false;

            stock[id] = GetGrams(id) + grams;
            Revision++;
            return true;
        }

        public event System.Action<int, int> Consumed;

        public bool RemoveGrams(int id, int grams)
        {
            if (grams <= 0 || GetGrams(id) < grams) return false;
            stock[id] -= grams;
            Revision++;
            return true;
        }

        public bool TryConsumeTray(RiceCakeTable.Row recipe, out string shortage)
        {
            foreach (var item in recipe.GramsPerTray)
            {
                int missing = item.Value - GetGrams(item.Key);
                if (missing <= 0) continue;

                var ingredient = TableManager.Instance.GetTable<RiceIngredientTable>().GetData(item.Key);
                shortage = $"{ingredient.Name} {missing:N0}g 부족";
                return false;
            }

            foreach (var item in recipe.GramsPerTray)
                stock[item.Key] -= item.Value;
            foreach (var item in recipe.GramsPerTray)
                Consumed?.Invoke(item.Key, item.Value);
            shortage = null;
            Revision++;
            return true;
        }
    }
}
