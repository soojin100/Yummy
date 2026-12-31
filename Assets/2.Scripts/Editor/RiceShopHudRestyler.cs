using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

namespace RainbowBridge.EditorTools
{
    /// <summary>
    /// RiceShop HUD를 "비파괴"로 리스타일한다. 오브젝트를 삭제·재생성하지 않고
    /// (ShopUI 참조가 끊기지 않도록) 기존 패널/텍스트의 스타일만 바꾼다.
    /// RiceShopScene을 연 상태에서 Tools/Yummy/Restyle RiceShop HUD 실행.
    /// </summary>
    public static class RiceShopHudRestyler
    {
        // DESIGN 토큰(한국 전통×코지) — 3D 위에 얹히므로 한지 반투명 패널 + 먹 남청 텍스트 + 단청 주홍 액센트.
        static readonly Color Panel  = new Color(0.984f, 0.957f, 0.890f, 0.82f); // 한지 #FBF4E3 반투명
        static readonly Color PanelSoft = new Color(0.984f, 0.957f, 0.890f, 0.72f);
        static readonly Color Ink    = new Color(0.180f, 0.275f, 0.329f, 1f);    // 먹 남청 #2E4654
        static readonly Color Ink2   = new Color(0.294f, 0.369f, 0.408f, 1f);    // 보조 텍스트 #4B5E68
        static readonly Color Accent = new Color(0.776f, 0.357f, 0.235f, 1f);    // 단청 주홍 #C65B3C
        static readonly Color ShadowCol = new Color(0f, 0f, 0f, 0.26f);

        static Sprite Rounded() => AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

        [MenuItem("Tools/Yummy/Restyle RiceShop HUD")]
        public static void Restyle()
        {
            var shop = Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                             .FirstOrDefaultByTypeName("RiceShop");
            if (shop == null)
            {
                EditorUtility.DisplayDialog("Restyle RiceShop HUD",
                    "RiceShop 컴포넌트를 찾지 못했습니다. RiceShopScene을 먼저 열어주세요.", "확인");
                return;
            }

            var uiField = shop.GetType().GetField("ui", BindingFlags.NonPublic | BindingFlags.Instance);
            var ui = uiField?.GetValue(shop);
            if (ui == null) { Debug.LogWarning("[Restyle] ShopUI를 찾지 못함."); return; }

            TextMeshProUGUI T(string f) => ui.GetType().GetField(f)?.GetValue(ui) as TextMeshProUGUI;
            Image[] Imgs(string f) => ui.GetType().GetField(f)?.GetValue(ui) as Image[];
            TextMeshProUGUI[] Ts(string f) => ui.GetType().GetField(f)?.GetValue(ui) as TextMeshProUGUI[];
            GameObject GO(string f) => ui.GetType().GetField(f)?.GetValue(ui) as GameObject;

            int panels = 0, texts = 0;

            // 주요 텍스트 + 그 부모 패널.
            string[] primary = { "sales", "orderInfo", "balance" };
            string[] secondary = { "selection", "production", "guide", "action", "message" };
            foreach (var f in primary)   { var t = T(f); if (t) { StyleText(t, Ink, true);   StyleParentPanel(t, Panel, ref panels); texts++; } }
            foreach (var f in secondary) { var t = T(f); if (t) { StyleText(t, Ink2, false); StyleParentPanel(t, Panel, ref panels); texts++; } }

            // 토글 패널(안내/확장/토스트/재개).
            foreach (var f in new[] { "explore", "expansion", "toast", "resume" })
            {
                var go = GO(f);
                if (go == null) continue;
                var img = go.GetComponent<Image>();
                if (img != null) { StylePanel(img, PanelSoft); panels++; }
            }

            // 확장 메뉴 행.
            var rows = Imgs("rows");
            if (rows != null) foreach (var r in rows) if (r) { StylePanel(r, PanelSoft); panels++; }
            var rowTexts = Ts("rowTexts");
            if (rowTexts != null) foreach (var t in rowTexts) if (t) { StyleText(t, Ink, false); texts++; }

            // 떠다니는 스테이션 라벨: 둥근 어두운 반투명 + 크림 텍스트.
            var labels = Imgs("labels");
            if (labels != null) foreach (var l in labels) if (l) { StylePanel(l, Panel, shadow: false); panels++; }
            var labelTexts = Ts("labelTexts");
            if (labelTexts != null) foreach (var t in labelTexts) if (t) { StyleText(t, Ink, false); texts++; }

            // 진행 바(채움) 앰버.
            var progress = ui.GetType().GetField("progress")?.GetValue(ui) as RectTransform;
            if (progress != null)
            {
                var pimg = progress.GetComponent<Image>();
                if (pimg != null) { pimg.sprite = Rounded(); pimg.type = Image.Type.Sliced; pimg.color = Accent; }
            }

            // 에디터 뷰에서도 위계가 보이도록 sales 샘플 텍스트를 리치텍스트로 굽는다(런타임이 같은 식으로 덮어씀).
            var sales = T("sales");
            if (sales != null)
            {
                sales.richText = true;
                sales.text = "<size=56%>Yummy</size>   <b><size=150%>0</size></b><size=60%> 냥</size>    <size=72%><alpha=#BB>· 판매 0건</size>";
            }

            // 설명 과다 정리(비파괴): 항상 떠 있는 하단 조작 치트시트("WASD …")를 숨긴다.
            int hidden = 0;
            var canvasRt = ui.GetType().GetField("canvas")?.GetValue(ui) as RectTransform;
            if (canvasRt != null)
            {
                foreach (var t in canvasRt.GetComponentsInChildren<TextMeshProUGUI>(true))
                {
                    if (t == null || string.IsNullOrEmpty(t.text)) continue;
                    if (t.text.Contains("WASD"))
                    {
                        var panelGo = t.transform.parent != null ? t.transform.parent.gameObject : t.gameObject;
                        if (panelGo.activeSelf) { panelGo.SetActive(false); hidden++; }
                    }
                }
            }

            var scene = SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[Restyle] RiceShop HUD 리스타일 완료 — 패널 {panels}개, 텍스트 {texts}개, 조작 치트시트 숨김 {hidden}개 (삭제 없음).");
        }

        static void StyleText(TextMeshProUGUI t, Color color, bool strong)
        {
            t.color = color;
            if (strong) t.fontStyle |= FontStyles.Bold;
        }

        static void StyleParentPanel(Graphic child, Color color, ref int count)
        {
            var parent = child.transform.parent;
            var img = parent != null ? parent.GetComponent<Image>() : null;
            if (img != null) { StylePanel(img, color); count++; }
        }

        static void StylePanel(Image img, Color color, bool shadow = true)
        {
            img.sprite = Rounded();
            img.type = Image.Type.Sliced;
            img.color = color;
            if (shadow)
            {
                var sh = img.GetComponent<Shadow>();
                if (sh == null) sh = img.gameObject.AddComponent<Shadow>();
                sh.effectColor = ShadowCol;
                sh.effectDistance = new Vector2(0f, -3f);
            }
        }
    }

    static class McbExt
    {
        public static MonoBehaviour FirstOrDefaultByTypeName(this MonoBehaviour[] arr, string typeName)
        {
            foreach (var m in arr) if (m != null && m.GetType().Name == typeName) return m;
            return null;
        }
    }
}
