using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace RainbowBridge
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

                // 자르기 직전에 찌기 대기 시간이 시작되며, 자른 뒤 완성품을 전달한다.
                if (steps.Count < 2 || steps.IndexOf(SeolgiCooking.Step.Slice) != steps.Count - 1)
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
