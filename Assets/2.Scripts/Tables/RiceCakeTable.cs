using System;
using System.Linq;
using UnityEngine;

namespace RainbowBridge
{
    // 추가: 레시피 ID는 테이블 연결에, DisplayOrder는 메뉴 순환에 사용한다.
    public sealed class RiceCakeTable : TableBase<RiceCakeTable.Row>
    {
        public enum Machine { None, Mill, Juicer }

        [Serializable]
        public sealed class Row
        {
            public int ID;
            public string Name;
            public int DisplayOrder;
            public int BasePrice;
            public int GradeBonus;
            public int ProductionCount;
            public int PiecesPerBox;
            public float SteamTime;
            public string ColorHex;
            public string RequiredMachine;
            public bool CountsForDining;

            [NonSerialized] public Color Tint;
            [NonSerialized] public Machine MachineType;
            [NonSerialized] public SeolgiCooking.Step[] Steps;

            public int BoxesPerTray => ProductionCount / PiecesPerBox;
            public int PriceForGrade(int grade) => BasePrice + grade * GradeBonus;
        }

        protected override string RelativePath => "RiceCakeTable";
        protected override int GetID(Row row) => row.ID;

        public static bool TryLoadMenu(out Row[] menu)
        {
            menu = Array.Empty<Row>();
            var manager = TableManager.Instance;
            if (!manager.EnsureTable<RiceCakeTable>() || !manager.EnsureTable<RiceCakeStepTable>())
                return false;

            var recipes = manager.GetTable<RiceCakeTable>();
            var steps = manager.GetTable<RiceCakeStepTable>();
            foreach (var recipe in recipes.Rows) recipe.Steps = null;
            if (!steps.TryBuildSequences(recipes)) return false;

            foreach (var recipe in recipes.Rows)
            {
                string error = Validate(recipe);
                if (error == null) continue;

                Debug.LogError($"[RiceCakeTable] ID {recipe.ID} · {error}");
                return false;
            }

            menu = recipes.Rows.OrderBy(row => row.DisplayOrder).ThenBy(row => row.ID).ToArray();
            if (menu.Any(row => row.MachineType == Machine.None)) return true;

            Debug.LogError("[RiceCakeTable] 처음부터 만들 수 있는 메뉴가 필요합니다.");
            return false;
        }

        private static string Validate(Row recipe)
        {
            if (string.IsNullOrWhiteSpace(recipe.Name) || recipe.Steps == null)
                return "이름과 조리 단계가 필요합니다.";
            if (recipe.BasePrice < 0 || recipe.GradeBonus < 0 || recipe.SteamTime < 0f)
                return "가격, 등급 보너스, 찌는 시간은 음수가 될 수 없습니다.";
            if (recipe.PiecesPerBox <= 0 || recipe.ProductionCount <= 0 ||
                recipe.ProductionCount % recipe.PiecesPerBox != 0)
                return "한 판의 생산량은 포장 수량으로 나누어떨어져야 합니다.";
            if (!ColorUtility.TryParseHtmlString(recipe.ColorHex, out recipe.Tint))
                return "ColorHex는 #RRGGBB 형식으로 입력하세요.";
            if (!Enum.TryParse(recipe.RequiredMachine, out recipe.MachineType) ||
                Enum.GetName(typeof(Machine), recipe.MachineType) != recipe.RequiredMachine)
                return "RequiredMachine에는 None, Mill, Juicer 중 하나를 지정하세요.";

            // 과즙기는 분쇄기를 산 뒤 구매할 수 있고 딸기 손질대도 함께 열린다.
            if (recipe.MachineType != Machine.Juicer &&
                (recipe.Steps.Contains(SeolgiCooking.Step.RemoveStems) ||
                 recipe.Steps.Contains(SeolgiCooking.Step.BlendStrawberries)))
                return "딸기 손질과 분쇄에는 Juicer가 필요합니다.";
            if (recipe.MachineType == Machine.None && recipe.Steps.Contains(SeolgiCooking.Step.GrindMugwort))
                return "쑥 분쇄에는 Mill이 필요합니다.";
            return null;
        }
    }
}
