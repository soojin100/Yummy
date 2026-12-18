// 추가: 조리 단계별 미니게임 생성과 점수 계산.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace RainbowBridge.CookingExam
{
    public static class CookingStepController
    {
        public static CookingMiniGameBase Create(GameRow row, CookingStageView view) => row.Kind switch
        {
            GameKind.Measuring => new MeasuringMiniGame(row, view),
            GameKind.Mixing => new MixingMiniGame(row, view),
            GameKind.Timing => new TimingMiniGame(row, view),
            GameKind.Shaping => new ShapingMiniGame(row, view),
            GameKind.Placement => new PlacementMiniGame(row, view),
            _ => throw new ArgumentException(row.miniGameType)
        };
    }

    // MVP 임시 공식: 목표 오차를 선형 감점하고 미완료 항목은 0점으로 계산한다.
    public static class CookingScoreCalculator
    {
        public static float Accuracy(float error, float tolerance) =>
            Mathf.Clamp01(1f - Mathf.Abs(error) / tolerance);

        public static float Score(float fraction, ConfigRow config) =>
            Mathf.Lerp(config.minScore, config.maxScore, Mathf.Clamp01(fraction));

        public static float Average(IEnumerable<CookingStepResult> steps)
        {
            float sum = 0, weight = 0;
            foreach (var step in steps)
            {
                sum += step.Score * step.Weight;
                weight += step.Weight;
            }
            return weight > 0 ? sum / weight : 0;
        }
    }
}
