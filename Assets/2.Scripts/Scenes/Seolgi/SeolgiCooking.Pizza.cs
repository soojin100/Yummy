using UnityEngine;

namespace Oisiku
{
    public sealed partial class SeolgiCooking
    {
        private PizzaPhase pizzaPhase;
        private float spreadTime;
        private int droppedCheese;
        private int sauceScore;
        private int toppingScore;
        private readonly System.Collections.Generic.List<Vector2> olives = new();
        private readonly System.Collections.Generic.List<Vector2> pepperoni = new();

        // 추가: 두 재료의 배치 순서는 자유다. 모두 놓은 뒤 치즈 단계로 넘어간다.
        private void BeginToppings()
        {
            olives.Clear();
            pepperoni.Clear();
            pizzaPhase = PizzaPhase.Toppings;
            stage.BeginToppings();
            SelectingIngredient = true;
            EnableIngredientCursor();
            inputReady = false;
            title.text = "왼쪽 클릭 올리브   ·   오른쪽 클릭 페페로니   ·   골고루 놓으세요";
            ShowToppingCounts();
        }

        private void ShowToppingCounts()
        {
            liveRating.text = $"<size=85%>올리브 {stage.OliveCount - olives.Count}개 남음    페페로니 {stage.PepperoniCount - pepperoni.Count}개 남음</size>";
        }

        private void PlaceTopping(Vector2 screen, bool left, bool right)
        {
            if (left == right) return;
            var positions = left ? olives : pepperoni;
            int available = left ? stage.OliveCount : stage.PepperoniCount;
            if (positions.Count >= available) return;
            int placed = olives.Count + pepperoni.Count;
            if (!stage.TryPlaceTopping(screen, left, positions.Count, placed, out Vector2 point)) return;

            positions.Add(point);
            ShowToppingCounts();
            if (olives.Count < stage.OliveCount || pepperoni.Count < stage.PepperoniCount) return;

            toppingScore = CoverageScore(PizzaSurface.Distribution(stage.PizzaSize, olives, pepperoni));
            EndSelection();
            pizzaPhase = PizzaPhase.Cheese;
            spreadTime = 0f;
            droppedCheese = 0;
            tool = Vector2.zero;
            stage.BeginCheese();
            stage.UpdateCheese(tool, 0, 0f);
            title.text = "치즈   ·   왼쪽 버튼을 누르고 움직여 빈 곳에 뿌리세요. 놓으면 멈춥니다";
            liveRating.text = $"소스 {Ratings[sauceScore]}   ·   토핑 {Ratings[toppingScore]}";
            inputReady = false;
        }

        // 추가: 소스와 치즈 모두 실제 도구 위치를 사용하며, 버튼을 놓고 위치를 바꿀 수 있다.
        private void SpreadPizza(Vector2 delta, float deltaTime, bool held)
        {
            bool sauce = pizzaPhase == PizzaPhase.Sauce;
            Vector2 previous = tool;
            Vector2 limit = stage.PizzaSize * 0.5f - Vector2.one * (sauce ? 0.01f : 0.06f);
            tool.x = Mathf.Clamp(tool.x + delta.x / 400f, -limit.x, limit.x);
            tool.y = Mathf.Clamp(tool.y + delta.y / 360f, -limit.y, limit.y);

            float duration = sauce ? sauceSeconds : sprinkleSeconds;
            float before = spreadTime;
            if (held) spreadTime = Mathf.Min(duration, spreadTime + deltaTime);
            float used = spreadTime / duration;
            if (sauce)
            {
                stage.Brush(previous, tool, brushRadius, held);
                if (!held) return;
                ShowCoverage("소스", 1f - used);
                if (used < 1f && stage.Coverage < 0.99f) return;

                sauceScore = CoverageScore(stage.Coverage);
                BeginToppings();
                return;
            }

            // 프레임 속도와 무관하게 같은 간격으로 치즈를 떨어뜨린다.
            int count = stage.CheeseCount;
            int due = Mathf.FloorToInt(used * count);
            while (droppedCheese < due)
            {
                float dropTime = (droppedCheese + 1f) * duration / count;
                float fraction = Mathf.InverseLerp(before, spreadTime, dropTime);
                stage.DropCheese(droppedCheese, Vector2.Lerp(previous, tool, fraction), cheeseRadius);
                droppedCheese++;
            }
            stage.UpdateCheese(tool, droppedCheese, deltaTime);
            if (!held) return;
            ShowCoverage("치즈", 1f - used);
            if (droppedCheese < count) return;

            // 소스, 토핑, 치즈 중 가장 낮은 판정을 피자 공정 점수로 사용한다.
            int score = Mathf.Min(sauceScore, CoverageScore(stage.Coverage));
            FinishStep(Mathf.Min(score, toppingScore));
        }

        private void ShowCoverage(string name, float remaining)
        {
            liveRating.text = $"{name} 잔량 {remaining:P0}   ·   덮은 면적 {stage.Coverage:P0}";
        }

        private static int CoverageScore(float coverage)
        {
            if (coverage >= 0.88f) return 4;
            if (coverage >= 0.73f) return 3;
            if (coverage >= 0.55f) return 2;
            if (coverage >= 0.35f) return 1;
            return 0;
        }

        private void BakePizza(float deltaTime, bool clicked)
        {
            bakeElapsed += deltaTime;
            float progress = bakeElapsed / bakeSeconds;
            stage.HeatPizza(progress);
            float error = Mathf.Abs(progress - 1f);
            int score = Mathf.Clamp(4 - Mathf.FloorToInt(error / 0.1f), 0, 4);
            string hint = progress <= 0.9f ? "굽는 중" : progress < 1.1f ? "지금 꺼내기" : "너무 익었어요";
            liveRating.text = $"{hint}   ·   {Ratings[score]}";
            if (clicked || progress >= 1.5f) FinishStep(score);
        }
    }
}
