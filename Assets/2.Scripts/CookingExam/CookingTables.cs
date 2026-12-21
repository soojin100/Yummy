// 추가: CookingScene 직접 조리 시험 전용 코드 (기존 매장 시스템과 분리).
using System;
using System.Linq;

namespace RainbowBridge.CookingExam
{
    [Serializable]
    public sealed class StepRow
    {
        public int id;
        public string recipeId;
        public int targetStar, stepOrder, miniGameId;
        public string displayName;
        public float weight;
        // 추가: 0이면 공통 목표를 사용한다. 등급별 조정은 해당 단계에만 적용한다.
        public float targetOverride;
        // 추가: 이 단계의 성공 구간 폭과 배치 반경에 적용하는 배율.
        public float rangeScale;
    }

    [Serializable]
    public sealed class GameRow
    {
        public int id;
        public string miniGameType, toolPrefabKey, ingredientPrefabKey;
        public float targetValue, tolerance, duration, inputRate;
        public int requiredCount;
        public string instruction, motion, cameraPoint, finishedPrefabKey;
        public float dropRadius, layoutRadius, minRadius, maxRadius, maxAngle;
        public float surfaceHeight;
        public GameKind Kind { get; private set; }
        public FinishMotion Motion { get; private set; }

        // 추가: 공용 테이블 원본을 수정하지 않고 실행용 행을 만든다.
        public GameRow ForStep(StepRow step)
        {
            if (!Enum.TryParse<GameKind>(miniGameType, out var kind) ||
                !Enum.TryParse<FinishMotion>(motion, out var finish)) return null;
            var game = (GameRow)MemberwiseClone();
            game.Kind = kind;
            game.Motion = finish;
            if (step.targetOverride > 0) game.targetValue = step.targetOverride;
            if (step.rangeScale > 0)
            {
                game.tolerance *= step.rangeScale;
                game.dropRadius *= step.rangeScale;
            }
            if (game.surfaceHeight <= 0) game.surfaceHeight = .52f;
            return game;
        }
    }

    [Serializable]
    public sealed class ConfigRow
    {
        public int id;
        public float minScore, maxScore, transitionSeconds;
        public string starterRecipeId;
        public float resultHoldSeconds;
    }

    public sealed class CookingStepTable : TableBase<StepRow>
    {
        protected override string RelativePath => nameof(CookingStepTable);
        protected override int GetID(StepRow row) => row.id;
        public System.Collections.Generic.IEnumerable<string> RecipeIds =>
            Rows.Where(row => row.targetStar == 1).Select(row => row.recipeId).Distinct();

        public StepRow[] SelectSteps(string recipe, int star) => Rows
            .Where(r => r.recipeId == recipe && r.targetStar == star).OrderBy(r => r.stepOrder).ToArray();
    }

    public sealed class CookingMiniGameTable : TableBase<GameRow>
    {
        protected override string RelativePath => nameof(CookingMiniGameTable);
        protected override int GetID(GameRow row) => row.id;
    }

    public sealed class CookingConfigTable : TableBase<ConfigRow>
    {
        protected override string RelativePath => nameof(CookingConfigTable);
        protected override int GetID(ConfigRow row) => row.id;
    }
}
