using UnityEngine;
using UnityEngine.InputSystem;

namespace RainbowBridge
{
    // 추가: 마트 연동 전 테스트용. RiceShop에서 이 컴포넌트와 파일만 제거하면 된다.
    public sealed class RicePantryDebug : MonoBehaviour
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        [SerializeField] private bool fillOnStart = true;
        [SerializeField, Min(1)] private int gramsPerIngredient = 100000;

        private void Start()
        {
            if (fillOnStart) Refill();
        }

        private void Update()
        {
            if (Keyboard.current?.f8Key.wasPressedThisFrame == true) Refill();
        }

        [ContextMenu("메뉴별 원가와 보유 재료 확인")]
        private void PrintCosts()
        {
            if (!Application.isPlaying || !TryGetComponent(out RiceShop shop)) return;
            var manager = TableManager.Instance;
            var ingredients = manager.GetTable<RiceIngredientTable>();
            var recipes = manager.GetTable<RiceCakeTable>();
            if (ingredients == null || recipes == null) return;

            var report = new System.Text.StringBuilder();
            foreach (var recipe in recipes.MenuRows)
            {
                report.AppendLine($"{recipe.Name}  한 판 {recipe.TrayCost:N0}냥  한 조각 {recipe.PieceCost:N2}냥  원가율 {recipe.CostPercent:F1}%");
                foreach (var item in recipe.GramsPerTray)
                {
                    string name = ingredients.GetData(item.Key).Name;
                    report.AppendLine($"  {name}  필요 {item.Value:N0}g / 보유 {shop.Pantry.GetGrams(item.Key):N0}g");
                }
            }
            Debug.Log(report.ToString());
        }

        [ContextMenu("모든 재료 채우기")]
        private void Refill()
        {
            if (!Application.isPlaying || !TryGetComponent(out RiceShop shop)) return;
            var manager = TableManager.Instance;
            if (!manager.EnsureTable<RiceIngredientTable>()) return;

            foreach (var item in manager.GetTable<RiceIngredientTable>().Ingredients)
            {
                int missing = gramsPerIngredient - shop.Pantry.GetGrams(item.ID);
                if (missing > 0) shop.Pantry.AddGrams(item.ID, missing);
            }
            Debug.Log($"주방 재료를 각각 {gramsPerIngredient:N0}g까지 채웠습니다.");
        }
#endif
    }
}
