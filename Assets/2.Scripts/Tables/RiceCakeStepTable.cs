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

                // 추가: 찹쌀떡은 칼로 자르는 대신 앙금을 감싸 빚어서 완성한다.
                bool filled = steps.Contains(SeolgiCooking.Step.떡빚기) || steps.Contains(SeolgiCooking.Step.팥앙금);
                // 추가: 한정선은 오븐에서 익힌 피에 과일과 요거트를 바로 넣는다.
                bool wrapper = steps.SequenceEqual(new[] { SeolgiCooking.Step.찹쌀피반죽,
                    SeolgiCooking.Step.찹쌀피굽기, SeolgiCooking.Step.찹쌀피펴기, SeolgiCooking.Step.떡빚기 });
                if (filled && !wrapper && !steps.SequenceEqual(new[] { SeolgiCooking.Step.MixFlour,
                    SeolgiCooking.Step.FillSteamer, SeolgiCooking.Step.팥앙금, SeolgiCooking.Step.떡빚기 }))
                {
                    Debug.LogError($"[RiceCakeStepTable] {group.Key}의 반죽 → 찜기 → 팥앙금 → 떡빚기 순서를 확인하세요.");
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
