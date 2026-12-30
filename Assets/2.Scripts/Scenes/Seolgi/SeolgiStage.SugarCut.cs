using UnityEngine;

namespace Oisiku
{
    public sealed partial class SeolgiStage
    {
        public void ResetSugar()
        {
            foreach (Transform cube in sugar) cube.gameObject.SetActive(false);
            MoveCube(0, 0f);
        }

        private Transform Support(int index) => index == 0 ? sugarBase : sugar[index - 1];

        public void MoveCube(int index, float travel)
        {
            Transform cube = sugar[index];
            Transform support = Support(index);
            cube.gameObject.SetActive(true);
            float x = Mathf.PingPong(travel, 0.9f) - 0.45f;
            float height = support.localPosition.y + (support.localScale.y + cube.localScale.y) * 0.5f;
            cube.localPosition = new Vector3(index % 2 == 0 ? x : -x, height + 0.045f, support.localPosition.z);
        }

        public float CubeOverlap(int index)
        {
            Transform cube = sugar[index];
            Transform support = Support(index);
            float distance = Mathf.Abs(cube.localPosition.x - support.localPosition.x);
            return Mathf.Clamp01(1f - distance / ((cube.localScale.x + support.localScale.x) * 0.5f));
        }

        public float PlaceCube(int index)
        {
            float overlap = CubeOverlap(index);
            Transform cube = sugar[index];
            cube.localPosition -= Vector3.up * 0.045f;
            if (overlap <= 0f) cube.gameObject.SetActive(false);
            return overlap;
        }

        // 추가: 카메라 각도와 화면 해상도에 관계없이 안내선 평면에서 실제 칼의 위치를 구한다.
        public void SetCutLine(bool vertical, float fraction)
        {
            Transform cake = slab.transform;
            float height = pizzaBoard.activeSelf ? 0.135f : cake.localScale.y * 0.5f + 0.006f;
            Vector3 center = cake.position + cake.up * height;
            Vector3 across = vertical ? cake.right : -cake.forward;
            Vector3 direction = vertical ? -cake.forward : cake.right;
            float width = vertical ? cake.localScale.x : cake.localScale.z;
            float length = vertical ? cake.localScale.z : cake.localScale.x;

            Transform guide = cutGuide.transform;
            guide.SetPositionAndRotation(center + across * ((fraction - 0.5f) * width),
                Quaternion.LookRotation(direction, cake.up));
            guide.localScale = new Vector3(0.009f, 0.003f, length);
            cutStart.position = guide.position - direction * (length * 0.5f);
            cutEnd.position = guide.position + direction * (length * 0.5f);
            cutStart.gameObject.SetActive(true);
            cutEnd.gameObject.SetActive(true);
            knife.rotation = guide.rotation * Quaternion.Euler(0, 90, 0);
            knife.localScale = new Vector3(0.115f, 0.085f, 0.014f);
            DrawCut(0, 0);
        }

        public bool TryCutPosition(Vector2 pointer, out float along, out float offset)
        {
            Transform guide = cutGuide.transform;
            Ray ray = view.ScreenPointToRay(pointer);
            var plane = new Plane(guide.up, guide.position);
            along = offset = 0;
            if (!plane.Raycast(ray, out float distance)) return false;

            Vector3 delta = ray.GetPoint(distance) - cutStart.position;
            along = Vector3.Dot(delta, guide.forward) / guide.localScale.z;
            offset = Vector3.Dot(delta, guide.right);
            return true;
        }

        public void DrawCut(float progress, float offset)
        {
            Transform guide = cutGuide.transform;
            Vector3 tip = Vector3.Lerp(cutStart.position, cutEnd.position, progress);
            float lift = progress > 0 ? 0.014f : 0.055f;
            knife.position = tip + guide.right * offset + guide.up * lift - guide.forward * 0.05f;
            if (currentMark >= cutMarks.Length) return;

            Transform trail = cutMarks[currentMark];
            trail.gameObject.SetActive(progress > 0);
            trail.SetPositionAndRotation((cutStart.position + tip) * 0.5f + guide.up * 0.003f, guide.rotation);
            trail.localScale = new Vector3(0.012f, 0.003f, guide.localScale.z * progress);
        }

        // 이미 자른 경계까지만 나누고, 남은 영역은 한 덩어리로 유지한다.
        public void CompleteCut(int completed, int columns, int rows)
        {
            DrawCut(1, 0);
            if (!pizzaBoard.activeSelf && currentMark < cutMarks.Length)
                cutMarks[currentMark].gameObject.SetActive(false);
            currentMark++;
            slab.SetActive(false);
            int vertical = Mathf.Min(completed, columns - 1);
            int horizontal = completed - vertical;
            int index = 0;
            for (int row = 0; row <= horizontal; row++)
            {
                float top = (float)row / rows;
                float bottom = row == horizontal ? 1f : (float)(row + 1) / rows;
                for (int column = 0; column <= vertical; column++)
                {
                    float left = (float)column / columns;
                    float right = column == vertical ? 1f : (float)(column + 1) / columns;
                    if (index < pieces.Length)
                        ShowPiece(pieces[index++], left, right, top, bottom);
                }
            }

            if (completed == columns + rows - 2)
            {
                knife.gameObject.SetActive(false);
                HideCutGuide();
            }
        }

        private void ShowPiece(Transform piece, float left, float right, float top, float bottom)
        {
            Transform cake = slab.transform;
            Vector3 center = new Vector3((left + right - 1) * 0.5f, 0, (1 - top - bottom) * 0.5f);
            piece.SetPositionAndRotation(cake.TransformPoint(center), cake.rotation);
            Vector3 size = cake.localScale;
            size.x = size.x * (right - left) - 0.009f;
            size.z = size.z * (bottom - top) - 0.009f;
            piece.localScale = size;
            piece.gameObject.SetActive(true);
        }

        private void HideCutGuide()
        {
            cutGuide.SetActive(false);
            cutStart.gameObject.SetActive(false);
            cutEnd.gameObject.SetActive(false);
        }
    }
}
