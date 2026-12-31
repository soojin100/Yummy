using System.IO;
using UnityEditor;
using UnityEngine;

namespace Oisiku.Boxes.EditorTools
{
    // 고품질 한지 UI 패널 스프라이트를 PNG로 굽는다(9-slice) → Resources/UI/hanji_panel.png.
    // 섬유 질감 + 종이 결 + 안쪽 음영 + 먹 남청 잉크 테두리 + 단청 주홍 이너 라인.
    public static class YummyUiBaker
    {
        const string OutDir = "Assets/Resources/UI";

        [MenuItem("Tools/Yummy/Bake UI Panels")]
        public static void Bake()
        {
            Directory.CreateDirectory(OutDir);
            BakePanel($"{OutDir}/hanji_panel.png", 256, 44, 4f, 11f);
            AssetDatabase.Refresh();

            Set9Slice($"{OutDir}/hanji_panel.png", 44);
            Debug.Log("[UiBaker] 완료 — Resources/UI/hanji_panel.png (9-slice 44)");
        }

        static float Hash(float x, float y)
        {
            float v = Mathf.Sin(x * 12.9898f + y * 78.233f) * 43758.5453f;
            return v - Mathf.Floor(v);
        }

        static void BakePanel(string path, int s, float r, float inkW, float accentOffset)
        {
            var baseC  = new Color(0.984f, 0.957f, 0.890f); // 한지 #FBF4E3
            var ink    = new Color(0.157f, 0.247f, 0.302f); // 먹 남청
            var accent = new Color(0.776f, 0.357f, 0.235f); // 단청 주홍 #C65B3C
            float half = s / 2f;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };

            for (int y = 0; y < s; y++) for (int x = 0; x < s; x++)
            {
                float px = x + 0.5f - half, py = y + 0.5f - half;
                float dx = Mathf.Abs(px) - (half - r), dy = Mathf.Abs(py) - (half - r);
                float ox = Mathf.Max(dx, 0f), oy = Mathf.Max(dy, 0f);
                float dist = Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(dx, dy), 0f) - r; // <0 안쪽
                float cov = Mathf.Clamp01(0.5f - dist);
                if (cov <= 0f) { tex.SetPixel(x, y, new Color(0, 0, 0, 0)); continue; }

                // 종이 질감: 2옥타브 값 노이즈 + 가로 섬유결 + 큰 얼룩.
                float n1 = (Hash(x * 0.41f, y * 0.23f) - 0.5f) * 0.045f;
                float n2 = (Hash(x * 0.11f, y * 0.13f) - 0.5f) * 0.03f;
                float fiber = Mathf.Sin(y * 0.55f + Hash(y * 0.8f, 2.7f) * 6.283f) * 0.012f;
                float t = n1 + n2 + fiber;
                var col = new Color(baseC.r + t, baseC.g + t, baseC.b + t * 0.8f);

                // 위→아래 세로 그라데이션(위 밝게, 아래 따뜻하게).
                float vy = (py + half) / s;                 // 0 바닥 → 1 상단
                float grad = (vy - 0.5f) * 0.05f;
                col = new Color(col.r + grad, col.g + grad, col.b + grad * 0.7f);

                // 상단 안쪽 하이라이트(종이가 빛을 받는 느낌).
                float topHi = Mathf.Clamp01((vy - 0.72f) / 0.28f) * Mathf.Clamp01((-dist - inkW) / 10f) * 0.07f;
                col = new Color(col.r + topHi, col.g + topHi, col.b + topHi);

                // 안쪽 가장자리 음영(깊이).
                float inner = Mathf.Clamp01((-dist - inkW) / 18f);
                float shade = Mathf.Lerp(0.9f, 1f, inner);
                col = new Color(col.r * shade, col.g * shade, col.b * shade);

                // 먹 남청 잉크 테두리 — 또렷한 프레임.
                float inkBand = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(1f - Mathf.Abs(dist + 4f) / 3f)) * cov;
                col = Color.Lerp(col, ink, inkBand);

                // 단청 주홍 이너 라인.
                float accentBand = Mathf.Clamp01(1f - Mathf.Abs(dist + accentOffset) / 1.2f) * cov;
                col = Color.Lerp(col, accent, accentBand * 0.9f);

                tex.SetPixel(x, y, new Color(col.r, col.g, col.b, cov * 0.95f));
            }
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        static void Set9Slice(string path, int border)
        {
            if (AssetImporter.GetAtPath(path) is TextureImporter ti)
            {
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteBorder = new Vector4(border, border, border, border);
                ti.alphaIsTransparency = true;
                ti.mipmapEnabled = false;
                ti.SaveAndReimport();
            }
        }
    }
}
