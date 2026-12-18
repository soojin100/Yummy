// 추가: 조리 시험 공용 열거형과 요청 및 결과 데이터.
using System;

namespace RainbowBridge.CookingExam
{
    public enum CookingPurpose { Unlock, Upgrade }
    public enum GameKind { Measuring, Mixing, Timing, Shaping, Placement }
    public enum FinishMotion { None, Flip, Slide }

    [Serializable]
    public sealed class CookingRequestData
    {
        public string RecipeID;
        public int CurrentStar;
        public int TargetStar;
        public CookingPurpose CookingPurpose;

        public CookingRequestData Copy() => (CookingRequestData)MemberwiseClone();
    }

    [Serializable]
    public sealed class CookingStepResult
    {
        public int StepID;
        public string DisplayName;
        public float Score, Weight;
    }

    [Serializable]
    public sealed class CookingResult
    {
        public string RecipeID;
        public int CurrentStar, TargetStar;
        public CookingPurpose CookingPurpose;
        public bool IsSuccess;
        public float FinalScore;
        public CookingStepResult[] StepResults;
        public int AwardedStar => IsSuccess ? TargetStar : CurrentStar;
    }
}
