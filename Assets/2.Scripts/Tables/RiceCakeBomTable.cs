using System;
using System.Collections.Generic;
using UnityEngine;

namespace RainbowBridge
{
    // 추가: ID는 메뉴 ID다. BaseID가 있으면 기본 배합에 Items를 더한다.
    public sealed class RiceCakeBomTable : TableBase<RiceCakeBomTable.Row>
    {
        [Serializable]
        public sealed class Row
        {
            public int ID;
            public string Name;
            public int BaseID;
            public Item[] Items;
        }

        [Serializable]
        public sealed class Item
        {
            public int IngredientID;
            public int Grams;
        }

        protected override string RelativePath => "RiceCakeBomTable";
        protected override int GetID(Row row) => row.ID;

        internal bool TryBind(RiceCakeTable.Row recipe, RiceIngredientTable ingredients)
        {
            var visited = new HashSet<int>();
            var amounts = new Dictionary<int, int>();
            int id = recipe.ID;
            decimal cost = 0;
            while (id != 0)
            {
                var row = GetData(id);
                if (row?.Items == null || !visited.Add(id))
                    return Invalid(recipe, $"배합 누락 또는 순환 참조 {id}");

                foreach (var item in row.Items)
                {
                    var ingredient = ingredients.GetData(item?.IngredientID ?? 0);
                    if (item == null || item.Grams <= 0 || ingredient == null || ingredient.PricePerKg < 0)
                        return Invalid(recipe, $"재료 ID, 단가, 중량 확인 필요 ({id})");

                    amounts.TryGetValue(ingredient.ID, out int grams);
                    if (grams > int.MaxValue - item.Grams) return Invalid(recipe, "중량 초과");
                    amounts[ingredient.ID] = grams + item.Grams;
                    cost += (decimal)ingredient.PricePerKg * item.Grams / 1000m;
                }
                id = row.BaseID;
            }

            if (amounts.Count == 0) return Invalid(recipe, "빈 배합");
            recipe.GramsPerTray = amounts;
            recipe.TrayCost = cost;
            return true;
        }

        private static bool Invalid(RiceCakeTable.Row recipe, string reason)
        {
            Debug.LogError($"[RiceCakeBomTable] {recipe.Name} · {reason}");
            return false;
        }
    }
}
