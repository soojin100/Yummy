using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;

namespace Oisiku
{
    // 추가: 레시피 ID는 테이블 연결에, DisplayOrder는 메뉴 순환에 사용한다.
    public sealed class RiceCakeTable : TableBase<RiceCakeTable.Row>
    {
        public enum Machine { None, Mill, Juicer }

        // 추가: 배열 순서가 반죽을 만드는 순서이자 찜기의 아래층부터 쌓는 순서다.
        [Serializable]
        public sealed class Dough
        {
            public string Name;
            public int FlavorID;
            public string ColorHex;
            [NonSerialized] public Color Tint;
        }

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
            public float BakeTime;
            // 추가: 속재료는 반죽과 분리하고, 빚는 박자는 메뉴별로 조정한다.
            public int[] FillingIDs;
            public float PasteSeconds;
            public int BeatBPM;
            public int BeatCount;
            public string ColorHex;
            public string RequiredMachine;
            public bool CountsForDining;
            // Resources 상대경로 아이콘(예: "MenuArt/1001"). 비면 코드가 기본값을 사용.
            public string Icon;
            public Dough[] Doughs;
            public bool IsLayered => Doughs != null && Doughs.Length > 0;

            // 전용 재료는 한 반죽에만 넣고, 공통 재료의 나머지 g은 앞쪽 반죽부터 배분한다.
            public int GramsForDough(int id, int index)
            {
                int grams = GramsPerTray[id];
                int flavor = Array.FindIndex(Doughs, dough => dough.FlavorID == id);
                if (flavor >= 0) return flavor == index ? grams : 0;
                return grams / Doughs.Length + (index < grams % Doughs.Length ? 1 : 0);
            }

            [NonSerialized] public Color Tint;
            [NonSerialized] public Machine MachineType;
            [NonSerialized] public SeolgiCooking.Step[] Steps;

            // 추가: 판매 단가는 한 조각 기준, 배합과 차감은 한 판 기준이다.
            public IReadOnlyDictionary<int, int> GramsPerTray { get; internal set; }
            public decimal TrayCost { get; internal set; }
            public decimal PieceCost => TrayCost / ProductionCount;
            public decimal CostPercent => BasePrice > 0 ? PieceCost * 100m / BasePrice : 0m;

            public int BoxesPerTray => ProductionCount / PiecesPerBox;
            public int PriceForGrade(int grade) => BasePrice + grade * GradeBonus;
        }

        protected override string RelativePath => "RiceCakeTable";
        protected override int GetID(Row row) => row.ID;

        public IEnumerable<Row> MenuRows => Rows;

        public static bool TryLoadMenu(out Row[] menu)
        {
            menu = Array.Empty<Row>();
            var manager = TableManager.Instance;
            if (!manager.EnsureTable<RiceCakeTable>() || !manager.EnsureTable<RiceCakeStepTable>())
                return false;

            if (!manager.EnsureTable<RiceIngredientTable>() || !manager.EnsureTable<RiceCakeBomTable>())
                return false;

            var ingredients = manager.GetTable<RiceIngredientTable>();
            var bom = manager.GetTable<RiceCakeBomTable>();
            var recipes = manager.GetTable<RiceCakeTable>();
            var steps = manager.GetTable<RiceCakeStepTable>();
            foreach (var recipe in recipes.Rows) recipe.Steps = null;
            if (!steps.TryBuildSequences(recipes)) return false;

            foreach (var recipe in recipes.Rows)
            {
                if (!bom.TryBind(recipe, ingredients)) return false;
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
            // 추가: 케이크도 찹쌀떡과 같은 팥앙금 배합을 사용한다.
            if (recipe.Steps.Contains(SeolgiCooking.Step.ShapeRiceCake) || recipe.Steps.Contains(SeolgiCooking.Step.AssembleCake))
            {
                var ids = recipe.FillingIDs;
                if (ids == null || ids.Length != 2 || ids[0] == ids[1] ||
                    ids.Any(id => !recipe.GramsPerTray.ContainsKey(id)) || recipe.GramsPerTray.Count <= ids.Length)
                    return "앙금용 팥과 설탕을 배합에 있는 서로 다른 ID로 지정하세요.";
                if (recipe.PasteSeconds <= 0 || recipe.BeatBPM < 40 || recipe.BeatBPM > 180 || recipe.BeatCount < 2)
                    return "앙금 시간은 양수, 박자는 40~180 BPM, 박자 수는 2 이상이어야 합니다.";
            }
            if (recipe.IsLayered)
            {
                if (recipe.Doughs.Length != 3)
                    return "삼색 반죽은 아래층부터 세 가지를 지정하세요.";
                var flavors = new HashSet<int>();
                foreach (var dough in recipe.Doughs)
                {
                    if (dough == null || string.IsNullOrWhiteSpace(dough.Name) ||
                        !ColorUtility.TryParseHtmlString(dough.ColorHex, out dough.Tint))
                        return "각 반죽의 이름과 색상을 확인하세요.";
                    if (dough.FlavorID != 0 && (!recipe.GramsPerTray.ContainsKey(dough.FlavorID) ||
                        !flavors.Add(dough.FlavorID)))
                        return "전용 재료는 배합에 있는 ID를 중복 없이 지정하세요.";
                }
                for (int i = 0; i < recipe.Doughs.Length; i++)
                    if (!recipe.GramsPerTray.Keys.Any(id => recipe.GramsForDough(id, i) > 0))
                        return "각 반죽에는 한 가지 이상의 재료가 필요합니다.";
            }
            // 추가: 피자설기는 토핑과 치즈를 얹은 다음 오븐에서 한 번만 굽는다.
            int bake = Array.IndexOf(recipe.Steps, SeolgiCooking.Step.Bake);
            int pizza = Array.IndexOf(recipe.Steps, SeolgiCooking.Step.TopPizza);
            if (pizza >= 0 || bake >= 0)
            {
                if (pizza < 0 || bake != pizza + 1 || bake != recipe.Steps.Length - 2 || recipe.BakeTime <= 0f)
                    return "TopPizza → Bake → Slice 순서와 양수인 BakeTime이 필요합니다.";
            }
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
