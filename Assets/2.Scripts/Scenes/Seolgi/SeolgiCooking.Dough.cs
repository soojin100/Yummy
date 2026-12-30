using UnityEngine;

namespace Oisiku
{
    public sealed partial class SeolgiCooking
    {
        private bool LayeredStep => recipeInProgress.IsLayered &&
            (CurrentStep == Step.MixFlour || CurrentStep == Step.FillSteamer);
        private string DoughLabel => $"{doughIndex + 1}/{recipeInProgress.Doughs.Length}  {recipeInProgress.Doughs[doughIndex].Name}";

        // 추가: 카메라를 유지한 채 한 작업대에서 같은 공정을 반죽별로 진행한다.
        private void PrepareDough()
        {
            if (CurrentStep == Step.MixFlour)
            {
                cabinet.EmptyBowl();
                cabinet.MeasureDough(recipeInProgress, doughIndex);
            }
            stage.PrepareDough(CurrentStep, doughIndex);
        }

        private bool StartNextDough()
        {
            if (!LayeredStep || doughIndex + 1 >= recipeInProgress.Doughs.Length) return false;
            doughIndex++;
            PrepareDough();
            BeginStep();
            if (CurrentStep == Step.MixFlour || choosingDough)
            {
                SelectingIngredient = true;
                EnableIngredientCursor();
            }
            liveRating.transform.parent.gameObject.SetActive(true);
            return true;
        }

        // 그릇 중심을 가로지르면 회전으로 세지 않는다. 반대 방향으로 되돌리면 누적 회전도 줄어든다.
        private void MixFlour(Vector2 delta)
        {
            Vector2 previous = tool;
            tool = Vector2.ClampMagnitude(tool + delta / 100f, 1.16f);
            float distance = Vector2.Distance(previous, tool);
            float radius = ((previous + tool) * 0.5f).magnitude;
            mixingError += Mathf.Abs(radius - 1.04f) * distance;
            mixingDistance += distance;

            // 추가: 회전 입력과 두 바퀴 기준을 찹쌀피 반죽과 공유한다.
            // 추가: 반죽 진행도와 도구 회전에 같은 각도를 사용한다.
            float angle = CookingMethods.TurnAngle(previous, tool);
            if (radius > 0.35f) rotation += angle;
            float progress = Mathf.Clamp01(Mathf.Abs(rotation) / CookingMethods.TwoTurns);
            stage.Mix(tool, progress, -angle);

            float meanError = mixingError / Mathf.Max(0.01f, mixingDistance);
            Report(progress, CookingMethods.ErrorScore(meanError, 0.14f));
        }

        private void FillSteamer(float deltaTime, float horizontal, bool held)
        {
            tool.x = Mathf.Clamp(tool.x + horizontal / 180f, -1f, 1f);
            if (held)
            {
                int bin = stage.NearestBin(tool.x);
                float amount = Mathf.Min(1f - flourUsed, deltaTime / pourSeconds);
                flourUsed += amount;
                portions[bin] += amount;
            }

            stage.Pour(tool.x, portions, held && flourUsed < 1f, flourUsed);

            float excess = 0f;
            foreach (float portion in portions)
                excess += Mathf.Max(0f, portion - 1f / portions.Length);
            Report(flourUsed, CookingMethods.ErrorScore(excess, 0.075f));
        }
    }
}
