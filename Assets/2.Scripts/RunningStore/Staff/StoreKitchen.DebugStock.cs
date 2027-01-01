using UnityEngine;

namespace Oisiku.Boxes
{
    // 추가: 이 파일을 삭제하면 Inspector 옵션과 임시 재고 처리가 함께 제거된다.
    public sealed partial class StoreKitchen
    {
        [SerializeField, InspectorName("디버그 · 재료 전부 채우기")]
        [Tooltip("모든 조리 재료에 임시 재고 10kg을 더합니다. 끄면 실제 보유량으로 돌아갑니다.")]
        private bool fillAllIngredients;

        private const int DebugStockGrams = 10000;
        private bool debugStockActive;

        private void FixedUpdate()
        {
            if (Ingredients == null || fillAllIngredients == debugStockActive) return;
            SetDebugStock(fillAllIngredients);
        }

        private void SetDebugStock(bool enabled)
        {
            if (enabled)
            {
                pantry.Consumed -= Consume;
                pantry.Consumed += RefillDebugIngredient;
                foreach (var item in Ingredients)
                    pantry.AddGrams(item.ID, DebugStockGrams);
            }
            else
            {
                pantry.Consumed -= RefillDebugIngredient;
                pantry.Consumed += Consume;
                foreach (var item in Ingredients)
                    pantry.RemoveGrams(item.ID, DebugStockGrams);
            }
            debugStockActive = enabled;
        }

        // 추가: 디버그 중 조리에 쓴 양만 복원해 입고와 폐기 내역을 유지한다.
        private void RefillDebugIngredient(int id, int grams) => pantry.AddGrams(id, grams);

        private void OnDisable()
        {
            if (debugStockActive) SetDebugStock(false);
        }
    }
}
