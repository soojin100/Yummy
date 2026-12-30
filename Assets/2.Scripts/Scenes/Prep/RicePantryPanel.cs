using System.Linq;
using TMPro;
using UnityEngine;

namespace Oisiku
{
    // 추가: 재고와 한 판 배합을 같은 단위로 비교한다. 조리 중에는 다음 판 기준이다.
    public sealed class RicePantryPanel : MonoBehaviour
    {
        [SerializeField] private TextMeshProUGUI heading;
        [SerializeField] private TextMeshProUGUI summary;
        [SerializeField] private TextMeshProUGUI[] columns;
        [SerializeField] private Color shortageColor = new Color32(255, 112, 112, 255);
        [SerializeField] private Color unusedColor = new Color32(167, 189, 182, 255);

        private RiceIngredientTable.Row[] ingredients;
        private RiceCakeTable.Row lastRecipe;
        private int lastRevision = -1;
        private bool lastBatch;
        private bool lastHolding;

        public void Initialize(RiceIngredientTable table)
        {
            ingredients = table.Ingredients.OrderBy(item => item.ID).ToArray();
            // 정보 최소화: 그람 열·헤더 등 부가 텍스트는 모두 숨기고 요약 한 줄만 남긴다.
            foreach (var t in GetComponentsInChildren<TextMeshProUGUI>(true))
                if (t != heading && t != summary) t.gameObject.SetActive(false);
        }

        public void Refresh(RicePantry pantry, RiceCakeTable.Row recipe, bool batch, bool holding)
        {
            if (pantry == null || recipe == null || ingredients == null)
            {
                lastRevision = -1;
                lastRecipe = null;
                lastBatch = batch;
                lastHolding = holding;
                if (heading) heading.text = recipe == null ? "재료" : recipe.Name;
                if (summary) summary.text = pantry == null ? "재고 준비 중" : "레시피 준비 중";
                return;
            }
            if (lastRevision == pantry.Revision && lastRecipe == recipe &&
                lastBatch == batch && lastHolding == holding) return;

            lastRevision = pantry.Revision;
            lastRecipe = recipe;
            lastBatch = batch;
            lastHolding = holding;

            int shortages = 0;
            foreach (var item in ingredients)
            {
                recipe.GramsPerTray.TryGetValue(item.ID, out int grams);
                if (grams > 0 && pantry.GetGrams(item.ID) < grams) shortages++;
            }

            // 그람·표 전부 제거 — 재료명 + 부족 종수만(정보 최소).
            if (heading) heading.text = recipe.Name;
            if (summary) summary.text = shortages == 0 ? "재료 충분" : $"부족 {shortages}종";
        }
    }
}
