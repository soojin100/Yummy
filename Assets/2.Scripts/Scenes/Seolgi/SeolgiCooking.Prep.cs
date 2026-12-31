using UnityEngine;
using UnityEngine.InputSystem;

namespace Oisiku
{
    public sealed partial class SeolgiCooking
    {
        private void GrindMugwort()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            bool left = keyboard.aKey.wasPressedThisFrame;
            bool right = keyboard.dKey.wasPressedThisFrame;
            if (left || right)
            {
                bool expectLeft = strokes % 2 == 0;
                if (left == right || left != expectLeft)
                    mistakes++;
                else
                    strokes++;
            }

            UpdateMill();
            Report((float)strokes / millStrokes, 4 - mistakes);
        }

        private void UpdateMill()
        {
            bool expectLeft = strokes % 2 == 0;
            title.text = expectLeft ? "쑥 갈기   ·   A와 D를 번갈아 누르세요   (다음 A)"
                                    : "쑥 갈기   ·   A와 D를 번갈아 누르세요   (다음 D)";
            stage.Grind((float)strokes / millStrokes, expectLeft ? 42f : -42f);
        }

        private void RemoveStems(Vector2 delta, bool clicked)
        {
            tool.x = Mathf.Clamp(tool.x + delta.x / 260f, -1f, 1f);
            tool.y = Mathf.Clamp(tool.y + delta.y / 180f, -1f, 1f);
            stage.MoveTongs(tool);
            if (!clicked) return;

            if (!stage.TryPick()) mistakes++;
            Report(stage.PickedFraction, 4 - mistakes);
        }

        private void BlendStrawberries(float deltaTime, bool held)
        {
            if (held && !cooling)
            {
                puree += deltaTime / blendSeconds;
                heat += deltaTime * 0.66f;
                if (heat >= 1f)
                {
                    heat = 1f;
                    cooling = true;
                    mistakes++;
                }
            }
            else
            {
                heat = Mathf.Max(0f, heat - deltaTime);
                if (heat <= 0f) cooling = false;
            }

            stage.Blend(Mathf.Clamp01(puree), held && !cooling, heat, deltaTime, cooling);
            Report(puree, 4 - mistakes, cooling ? "과열" : heat > 0.72f ? "버튼 놓기" : "");
        }

        private void MoveSugar(float deltaTime, bool clicked)
        {
            travel += deltaTime * sugarSpeed * 0.003f;
            stage.MoveCube(placed, travel);
            if (!clicked)
            {
                float alignment = stage.CubeOverlap(placed);
                int prediction = alignment > 0f
                    ? CookingMethods.AverageScore(sugarScore + Mathf.CeilToInt(alignment * 4f), placed + 1)
                    : CookingMethods.AverageScore(sugarScore, stage.CubeCount);
                Report((float)placed / stage.CubeCount, prediction, "지금 놓으면");
                return;
            }

            float overlap = stage.PlaceCube(placed);
            if (overlap > 0f)
            {
                sugarScore += Mathf.CeilToInt(overlap * 4f);
                placed++;
                travel = 0f;
                // 추가: 쌓는 중과 완성 시 같은 평균 점수 기준을 사용한다.
                Report((float)placed / stage.CubeCount, CookingMethods.AverageScore(sugarScore, placed));
                return;
            }

            FinishStep(CookingMethods.AverageScore(sugarScore, stage.CubeCount));
        }
    }
}
