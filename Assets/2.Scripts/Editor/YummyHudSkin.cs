using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using TMPro;

namespace RainbowBridge.EditorTools
{
    /// <summary>
    /// 씬에 박힌 레거시 uGUI HUD(Shop Canvas / RiceShopCanvas)를 Yummy 디자인 토큰으로
    /// 비파괴 리스타일한다. 패널 배경 → 크림, 본문 텍스트 → 브라운, 버튼 → 앰버.
    /// 텍스트를 품은 패널만 재색칠하므로 아이콘/색 스와치는 건드리지 않는다.
    /// </summary>
    public static class YummyHudSkin
    {
        static readonly Color Cream   = Hex("#FBF4E3"); // 한지 패널/카드
        static readonly Color CreamHi = Hex("#F3EAD4"); // 보조 면
        static readonly Color Amber   = Hex("#C65B3C"); // 단청 주홍 — 주 액션
        static readonly Color AmberHi = Hex("#D7714E");
        static readonly Color AmberLo = Hex("#A5472C");
        static readonly Color OnAmber = Hex("#FFFFFF"); // 주홍 위 글자
        static readonly Color TextCol = Hex("#2E4654"); // 먹 남청 본문
        static readonly Color Disabled= Hex("#E2D6C2");

        [MenuItem("Tools/Yummy/Apply Yummy HUD Skin")]
        public static void Apply()
        {
            var all = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None);
            var canvases = all.Where(c => c.name == "Shop Canvas" || c.name == "RiceShopCanvas").ToArray();
            if (canvases.Length == 0) canvases = all;

            int imgN = 0, txtN = 0, btnN = 0;
            foreach (var cv in canvases)
            {
                Undo.RegisterFullObjectHierarchyUndo(cv.gameObject, "Yummy HUD Skin");

                foreach (var img in cv.GetComponentsInChildren<Image>(true))
                {
                    var btn = img.GetComponent<Button>();
                    if (btn != null)
                    {
                        img.color = Amber;
                        var cb = btn.colors;
                        cb.normalColor = Amber; cb.highlightedColor = AmberHi;
                        cb.pressedColor = AmberLo; cb.selectedColor = AmberHi; cb.disabledColor = Disabled;
                        btn.colors = cb;
                        btnN++; imgN++;
                        continue;
                    }

                    // 패널로 간주: 자식에 텍스트가 있거나 이름이 패널성일 때만.
                    bool hasText = img.GetComponentInChildren<Text>(true) != null
                                || img.GetComponentInChildren<TMP_Text>(true) != null;
                    bool panelName = IsPanelName(img.name);
                    if (!hasText && !panelName) continue; // 아이콘/스와치는 보존

                    // 한지 반투명 글래스: 3D가 비치도록 알파 고정(전체 배경막만 조금 더 불투명).
                    string ln = img.name.ToLowerInvariant();
                    float a = (ln.Contains("bg") || ln.Contains("background")) ? 0.90f : 0.82f;
                    img.color = new Color(Cream.r, Cream.g, Cream.b, a);
                    imgN++;
                }

                foreach (var txt in cv.GetComponentsInChildren<Text>(true))
                {
                    txt.color = txt.GetComponentInParent<Button>() != null ? OnAmber : TextCol;
                    txtN++;
                }
                foreach (var t in cv.GetComponentsInChildren<TMP_Text>(true))
                {
                    t.color = t.GetComponentInParent<Button>() != null ? OnAmber : TextCol;
                    txtN++;
                }

                EditorUtility.SetDirty(cv);
            }

            EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
            Debug.Log($"[Yummy HUD] 적용 완료 — 캔버스 {canvases.Length}개, 패널/이미지 {imgN}, 버튼 {btnN}, 텍스트 {txtN}");
        }

        static bool IsPanelName(string n)
        {
            n = n.ToLowerInvariant();
            return n.Contains("panel") || n.Contains("status") || n.Contains("inventory")
                || n.Contains("report") || n.Contains("payment") || n.Contains("tablet")
                || n.Contains("packing") || n.Contains("bar") || n.Contains("hint")
                || n.Contains("slot") || n.Contains("bg") || n.Contains("background");
        }

        static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }
    }
}
