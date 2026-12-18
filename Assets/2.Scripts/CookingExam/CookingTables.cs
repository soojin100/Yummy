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
        public GameKind Kind => (GameKind)Enum.Parse(typeof(GameKind), miniGameType);
        public FinishMotion Motion => (FinishMotion)Enum.Parse(typeof(FinishMotion), motion);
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
