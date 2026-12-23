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

        public void Release() => Object.Destroy(texture);
    }
}
