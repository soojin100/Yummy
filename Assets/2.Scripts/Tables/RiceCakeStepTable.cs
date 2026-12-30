using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Oisiku
{
    // 추가: 같은 설기의 단계를 StepOrder 순으로 묶어 조리 시작 전에 검증한다.
    public sealed class RiceCakeStepTable : TableBase<RiceCakeStepTable.Row>
    {
        [Serializable]
        public sealed class Row
        {
            public int ID;
            public int RiceCakeID;
            public int StepOrder;
            public string StepType;
        }

        protected override string RelativePath => "RiceCakeStepTable";
        protected override int GetID(Row row) => row.ID;

        internal bool TryBuildSequences(RiceCakeTable recipes)
        {
            foreach (var group in Rows.GroupBy(row => row.RiceCakeID))
            {
                var recipe = recipes.GetData(group.Key);
                if (recipe == null)
                {
                    Debug.LogError($"[RiceCakeStepTable] 등록되지 않은 RiceCakeID {group.Key}");
                    return false;
                }

                var steps = new List<SeolgiCooking.Step>();
                int previousOrder = 0;
                foreach (var row in group.OrderBy(row => row.StepOrder))
                {
                    if (row.StepOrder <= previousOrder ||
                        !Enum.TryParse(row.StepType, out SeolgiCooking.Step step) ||
                        step.ToString() != row.StepType || !Enum.IsDefined(typeof(SeolgiCooking.Step), step))
                    {
                        Debug.LogError($"[RiceCakeStepTable] ID {row.ID}의 StepOrder 또는 StepType을 확인하세요.");
                        return false;
                    }

                    previousOrder = row.StepOrder;
                    steps.Add(step);
                }

                // 추가: 찹쌀떡과 한정선은 찹쌀피를 같은 방식으로 익히고 속재료에 따라 공정을 나눈다.
                // 추가: 케이크는 팥앙금을 만든 뒤 과일 크림을 섞고 한 작업대에서 조립한다.
                if (steps.Contains(SeolgiCooking.Step.AssembleCake) || steps.Contains(SeolgiCooking.Step.MixBerryCream))
                {
                    if (!steps.SequenceEqual(new[] { SeolgiCooking.Step.MixWrapperDough, SeolgiCooking.Step.BakeWrapper,
                        SeolgiCooking.Step.KneadAndFlattenWrapper, SeolgiCooking.Step.MakeRedBeanPaste,
                        SeolgiCooking.Step.BlendStrawberries, SeolgiCooking.Step.MixBerryCream, SeolgiCooking.Step.AssembleCake }))
                    {
                        Debug.LogError($"[RiceCakeStepTable] {group.Key}의 찹쌀조각 케이크 조리 순서를 확인하세요.");
                        return false;
                    }
                    recipe.Steps = steps.ToArray();
                    continue;
                }
                bool filled = steps.Contains(SeolgiCooking.Step.ShapeRiceCake) || steps.Contains(SeolgiCooking.Step.MakeRedBeanPaste);
                if (filled && !steps.SequenceEqual(new[] { SeolgiCooking.Step.MixWrapperDough,
                    SeolgiCooking.Step.BakeWrapper, SeolgiCooking.Step.KneadAndFlattenWrapper, SeolgiCooking.Step.ShapeRiceCake })
                    && !steps.SequenceEqual(new[] { SeolgiCooking.Step.MixWrapperDough, SeolgiCooking.Step.BakeWrapper,
                        SeolgiCooking.Step.KneadAndFlattenWrapper, SeolgiCooking.Step.MakeRedBeanPaste, SeolgiCooking.Step.ShapeRiceCake }))
                {
                    Debug.LogError($"[RiceCakeStepTable] {group.Key}의 찹쌀피 반죽 → 오븐 → 펴기 → (팥앙금) → 떡 빚기 순서를 확인하세요.");
                    return false;
                }
                if (!filled && (steps.Count < 2 || steps.IndexOf(SeolgiCooking.Step.Slice) != steps.Count - 1))
                {
                    Debug.LogError($"[RiceCakeStepTable] {group.Key}의 마지막 단계에만 Slice를 한 번 지정하세요.");
                    return false;
                }
                recipe.Steps = steps.ToArray();
            }
            return true;
        }
    }
}
