using UnityEngine;

namespace Oisiku
{
    public sealed partial class SeolgiCooking
    {
        // 추가: 한 줄을 끝까지 그어야 다음 줄로 넘어간다. 중단한 줄만 다시 시작한다.
        private int CutCount => columns + rows - 2;
        private bool VerticalCut => completedCuts < columns - 1;

        private void PrepareCut()
        {
            dragging = false;
            cutError = cutProgress = 0f;
            int line = VerticalCut ? completedCuts + 1 : completedCuts - columns + 2;
            int divisions = VerticalCut ? columns : rows;
            stage.SetCutLine(VerticalCut, (float)line / divisions);
            string direction = VerticalCut ? "세로 ↓" : "가로 →";
            title.text = $"자르기 {completedCuts + 1}/{CutCount}   ·   {direction}   초록 점에서 노란 점까지 드래그하세요";
        }

        private void CutAlongLine(Vector2 pointer, bool clicked, bool held)
        {
            // 추가: 마지막 칼질 이후에는 꽃을 놓고 우클릭으로 조리를 마친다.
            if (completedCuts == 0) stage.ClearFlowers();
            if (completedCuts == CutCount)
            {
                if (UnityEngine.InputSystem.Mouse.current?.rightButton.wasPressedThisFrame == true)
                {
                    stage.EndFlowers();
                    EndSelection();
                    // 추가: 여러 번의 절단 점수를 공통 평균으로 계산한다.
                    FinishStep(CookingMethods.AverageScore(cutPoints, CutCount));
                }
                else stage.DragFlower(pointer, clicked, held);
                return;
            }

            if (!stage.TryCutPosition(pointer, out float along, out float distance)) return;
            if (!dragging)
            {
                if (!clicked) return;
                // 시작점을 화면에서 몇 픽셀 차이로 맞추지 못하면
                // 클릭이 완전히 무시되던 기존 판정을 제거한다.
                // 절단선 평면 위에서 클릭했다면 현재 위치를 시작점으로
                // 받아들여 드래그를 시작하고, 선 밖 이동은 아래의 진행 중
                // 판정에서 계속 검사한다.
                dragging = true;
                lastOffset = distance;
            }

            // 선에서 멀리 벗어나 다른 칸을 가르거나 중간에 놓으면 진행 중인 칼자국만 지운다.
            if (Mathf.Abs(distance) > 0.067f || along < cutProgress - 0.16f || (!held && along < 0.97f))
            {
                mistakes++;
                PrepareCut();
                liveRating.text = "이 줄만 다시 그어 주세요";
                return;
            }

            float progress = Mathf.Clamp01(along);
            float advance = Mathf.Max(0f, progress - cutProgress);
            cutError += advance * (Mathf.Abs(lastOffset) + Mathf.Abs(distance)) * 0.5f;
            lastOffset = distance;
            cutProgress += advance;
            stage.DrawCut(cutProgress, distance);

            float meanError = cutError / Mathf.Max(0.01f, cutProgress);
            int score = CookingMethods.ErrorScore(meanError, 0.011f, mistakes);
            if (cutProgress < 0.97f)
            {
                liveRating.text = $"{cutProgress:P0}   ·   {Ratings[score]}";
                return;
            }

            cutPoints += score;
            completedCuts++;
            stage.CompleteCut(completedCuts, columns, rows);
            if (completedCuts == CutCount)
            {
                // 추가: 칼질에 사용한 버튼을 놓은 뒤 장식 입력을 받는다.
                inputReady = !held;
                stage.BeginFlowers();
                liveRating.text = "오른쪽 꽃을 백설기 위로 드래그   ·   우클릭으로 완료";
                return;
            }

            mistakes = 0;
            inputReady = !held;
            PrepareCut();
            liveRating.text = $"{completedCuts}줄 완료   ·   {Ratings[score]}";
        }
    }
}
