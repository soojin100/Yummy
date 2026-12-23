using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;

namespace RainbowBridge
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
        }

        public void Refresh(RicePantry pantry, RiceCakeTable.Row recipe, bool batch, bool holding)
        {
            if (lastRevision == pantry.Revision && lastRecipe == recipe &&
                lastBatch == batch && lastHolding == holding) return;

            lastRevision = pantry.Revision;
            lastRecipe = recipe;
            lastBatch = batch;
            lastHolding = holding;
            heading.text = $"{recipe.Name}   ·   {(batch ? "다음 한 판" : "한 판")} 재료";

            var names = new StringBuilder();
            var owned = new StringBuilder();
            var required = new StringBuilder();
            var missing = new StringBuilder();
            int shortages = 0;

            foreach (var item in ingredients)
            {
                int stock = pantry.GetGrams(item.ID);
                recipe.GramsPerTray.TryGetValue(item.ID, out int grams);
                int deficit = grams - stock;
                if (deficit > 0) shortages++;

                Color tint = deficit > 0 ? shortageColor : grams == 0 ? unusedColor : Color.white;
                string color = ColorUtility.ToHtmlStringRGB(tint);
                names.AppendLine($"<color=#{color}>{item.Name}</color>");
                owned.AppendLine($"<color=#{color}>{stock:N0}</color>");
                required.AppendLine($"<color=#{color}>{(grams > 0 ? grams.ToString("N0") : "-")}</color>");
                missing.AppendLine(deficit > 0 ? $"<color=#{color}>{deficit:N0} 부족</color>" : grams > 0 ? "충분" : "-");
            }

            columns[0].text = names.ToString();
            columns[1].text = owned.ToString();
            columns[2].text = required.ToString();
            columns[3].text = missing.ToString();

            string state = shortages == 0 ? "재료 충분" : $"재료 {shortages}종 부족";
            string hint = batch ? "현재 판은 차감 완료" : holding ? "진열 후 메뉴 변경" : "Q  메뉴 변경";
            summary.text = $"{state}      ·      {hint}      ·      I  닫기";
        }
    }
}
