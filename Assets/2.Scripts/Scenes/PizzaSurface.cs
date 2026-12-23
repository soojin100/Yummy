using System.Collections.Generic;
using UnityEngine;

namespace RainbowBridge
{
    // 추가: 소스 자국과 치즈 분포를 같은 크기의 격자로 계산한다.
    // 이미 덮은 칸은 다시 세지 않아서 한 곳에 쌓은 양은 점수에 영향을 주지 않는다.
    internal sealed class PizzaSurface
    {
        private const int Width = 128;
        private const int Height = 80;
        private readonly Color32[] pixels = new Color32[Width * Height];
        private readonly bool[] covered = new bool[Width * Height];
        private readonly Vector2 size;
        private readonly Texture2D texture;
        private int count;

        public float Coverage => (float)count / covered.Length;
        public Texture2D Texture => texture;

        public PizzaSurface(Vector2 boardSize)
        {
            size = boardSize;
            texture = new Texture2D(Width, Height, TextureFormat.RGBA32, false)
            {
                name = "Pizza Sauce",
                wrapMode = TextureWrapMode.Clamp
            };
        }

        public void ClearSauce()
        {
            ResetCoverage();
            System.Array.Fill(pixels, new Color32(255, 242, 211, 255));
            Upload();
        }

        public void ResetCoverage()
        {
            System.Array.Clear(covered, 0, covered.Length);
            count = 0;
        }

        public void Upload()
        {
            texture.SetPixels32(pixels);
            texture.Apply(false);
        }

        // 붓 주변의 칸만 검사한다. 치즈는 실제 3D 조각이 보이므로 소스 색을 유지한다.
        public void Cover(Vector2 center, float radius, bool sauce)
        {
            Vector2 origin = center + size * 0.5f;
            int left = Mathf.Max(0, Mathf.FloorToInt((origin.x - radius) * Width / size.x));
            int right = Mathf.Min(Width - 1, Mathf.CeilToInt((origin.x + radius) * Width / size.x));
            int bottom = Mathf.Max(0, Mathf.FloorToInt((origin.y - radius) * Height / size.y));
            int top = Mathf.Min(Height - 1, Mathf.CeilToInt((origin.y + radius) * Height / size.y));

            for (int y = bottom; y <= top; y++)
            {
                float dy = (y + 0.5f) * size.y / Height - origin.y;
                for (int x = left; x <= right; x++)
                {
                    int index = y * Width + x;
                    if (covered[index]) continue;
                    float dx = (x + 0.5f) * size.x / Width - origin.x;
                    if (dx * dx + dy * dy > radius * radius) continue;

                    covered[index] = true;
                    count++;
                    if (sauce) pixels[index] = new Color32(201, 56, 32, 255);
                }
            }
        }

        // 추가: 각 지점에서 가장 가까운 토핑까지의 거리로 분포를 평가한다.
        // 전체 배치 60%, 올리브와 페페로니 각각 20%. 고정된 정답 위치는 없다.
        public static float Distribution(Vector2 size, IReadOnlyList<Vector2> olives,
            IReadOnlyList<Vector2> pepperoni)
        {
            const int columns = 40;
            const int rows = 25;
            float area = size.x * size.y;
            float allRadiusSquared = 0.52f * area / (olives.Count + pepperoni.Count);
            float oliveRadiusSquared = 0.52f * area / olives.Count;
            float pepperoniRadiusSquared = 0.52f * area / pepperoni.Count;
            float coveredArea = 0f;

            for (int row = 0; row < rows; row++)
            {
                for (int column = 0; column < columns; column++)
                {
                    Vector2 sample = new Vector2(
                        ((column + 0.5f) / columns - 0.5f) * size.x,
                        ((row + 0.5f) / rows - 0.5f) * size.y);
                    float olive = NearestSquared(sample, olives);
                    float meat = NearestSquared(sample, pepperoni);
                    if (Mathf.Min(olive, meat) <= allRadiusSquared) coveredArea += 0.6f;
                    if (olive <= oliveRadiusSquared) coveredArea += 0.2f;
                    if (meat <= pepperoniRadiusSquared) coveredArea += 0.2f;
                }
            }

            // 두 종류를 같은 자리에 겹쳐 놓아도 각각의 분포만으로 높은 점수를 받지 않게 한다.
            float overlap = 0f;
            foreach (var olive in olives)
            {
                float distance = Mathf.Sqrt(NearestSquared(olive, pepperoni));
                overlap += Mathf.Clamp01(1f - distance / 0.11f);
            }
            return Mathf.Clamp01(coveredArea / (columns * rows) - 0.3f * overlap / olives.Count);
        }

        private static float NearestSquared(Vector2 sample, IReadOnlyList<Vector2> pieces)
        {
            float nearest = float.MaxValue;
            for (int i = 0; i < pieces.Count; i++)
                nearest = Mathf.Min(nearest, (pieces[i] - sample).sqrMagnitude);
            return nearest;
        }

        public void Release() => Object.Destroy(texture);
    }
}
