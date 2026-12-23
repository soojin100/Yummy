using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

namespace RainbowBridge.EditorTools
{
    // 가로형(16:9) 타이틀 화면을 씬에 "정적 오브젝트"로 구성한다(에디터 edit 뷰에서 바로 보이도록).
    // 버튼 동작은 TitleSceneController가 플레이 시 연결한다.
    public static class TitleScreenBuilder
    {
        const string ScenePath = "Assets/1.Scenes/TitleScene.unity";
        const string LoadingScenePath = "Assets/1.Scenes/LoadingScene.unity";
        const string KoreanFontGuid = "183c5bcb4dd94246a95b34f806ea338d";

        static readonly Color Cream = new Color32(246, 236, 220, 255);
        static readonly Color CreamDark = new Color32(228, 206, 176, 255);
        static readonly Color Brown = new Color32(74, 55, 40, 255);
        static readonly Color Gold = new Color32(245, 197, 67, 255);
        static readonly Color Card = new Color32(255, 252, 246, 255);

        [MenuItem("Tools/Yummy/Build Title Screen")]
        public static void Build()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath)
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            foreach (var n in new[] { "Canvas", "TitleUICanvas" })
            {
                var old = GameObject.Find(n);
                if (old != null) Object.DestroyImmediate(old);
            }

            var canvas = UIKit.MakeCanvas("TitleUICanvas");
            var root = canvas.transform;

            // 동작 담당 컨트롤러가 씬에 없으면 캔버스에 붙인다(버튼 바인딩의 핵심).
            if (Object.FindFirstObjectByType<RainbowBridge.TitleSceneController>() == null)
                canvas.gameObject.AddComponent<RainbowBridge.TitleSceneController>();

            // ── 배경: 크림 바탕 + 하단 딥 틴트(바닥 암시) ──
            var bg = UIKit.Img("Background", root, UIKit.Bg, rounded: false, raycast: false);
            UIKit.Stretch(bg);
            var art = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/4.Art/UI/TitleBackground.png");
            if (art != null) { var im = bg.GetComponent<Image>(); im.sprite = art; im.color = Color.white; }

            var band = UIKit.Img("BottomBand", root, UIKit.BgDeep, rounded: false, raycast: false);
            var brt = UIKit.Rect(band);
            brt.anchorMin = new Vector2(0, 0); brt.anchorMax = new Vector2(1, 0); brt.pivot = new Vector2(0.5f, 0);
            brt.anchoredPosition = Vector2.zero; brt.sizeDelta = new Vector2(0, 150);

            // 아트가 없을 때 은은한 원형 모티프로 여백에 온기를 준다.
            if (art == null)
            {
                var knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
                var soft = new Color(UIKit.SurfaceAlt.r, UIKit.SurfaceAlt.g, UIKit.SurfaceAlt.b, 0.55f);
                var c1 = UIKit.Img("Motif1", root, soft, rounded: false, raycast: false);
                c1.GetComponent<Image>().sprite = knob;
                UIKit.Anchor(c1, new Vector2(1, 1), new Vector2(420, 420), new Vector2(-40, 20));
                var c2 = UIKit.Img("Motif2", root, new Color(soft.r, soft.g, soft.b, 0.45f), rounded: false, raycast: false);
                c2.GetComponent<Image>().sprite = knob;
                UIKit.Anchor(c2, new Vector2(0, 0), new Vector2(300, 300), new Vector2(30, 40));
                c1.transform.SetSiblingIndex(1); // 배경 바로 위
                c2.transform.SetSiblingIndex(2);
            }

            // ── 워드마크 "Yummy" (상단 중앙) ──
            var title = UIKit.Txt("TitleText", root, "Yummy", UIKit.Role.Display, UIKit.Text, TextAlignmentOptions.Center, bold: true);
            title.rectTransform.pivot = new Vector2(0.5f, 1f);
            UIKit.Anchor(title.gameObject, new Vector2(0.5f, 1f), new Vector2(1000, 160), new Vector2(0, -40));
            title.rectTransform.pivot = new Vector2(0.5f, 1f);
            UIKit.AddShadow(title.gameObject, new Vector2(2, -5));

            // 골드 액센트 바
            var accent = UIKit.Img("Accent", root, UIKit.Primary, rounded: true, raycast: false);
            UIKit.Anchor(accent, new Vector2(0.5f, 1f), new Vector2(200, 8), new Vector2(0, -206));

            // 장르 서브타이틀(무엇을 하는 게임인지 안내 — UX)
            var sub = UIKit.Txt("Subtitle", root, "떡집 경영 시뮬레이션", UIKit.Role.Body, UIKit.TextMuted, TextAlignmentOptions.Center);
            sub.characterSpacing = 6f;
            UIKit.Anchor(sub.gameObject, new Vector2(0.5f, 1f), new Vector2(700, 36), new Vector2(0, -230));

            // ── 메뉴 카드 (중앙 하단) ──
            var card = UIKit.Panel("MenuCard", root, new Color(UIKit.Surface.r, UIKit.Surface.g, UIKit.Surface.b, 0.97f));
            UIKit.Anchor(card, new Vector2(0.5f, 0.5f), new Vector2(460, 398), new Vector2(0, -96));
            UIKit.VStack(card, 12f, new RectOffset(30, 30, 26, 26));

            (string name, string label, UIKit.BtnStyle style)[] items =
            {
                ("NewGameButton",  "새 게임",  UIKit.BtnStyle.Primary),
                ("ContinueButton", "이어하기", UIKit.BtnStyle.Secondary),
                ("SettingsButton", "설정",     UIKit.BtnStyle.Secondary),
                ("LanguageButton", "언어",     UIKit.BtnStyle.Secondary),
                ("ExitButton",     "나가기",   UIKit.BtnStyle.Secondary),
            };
            foreach (var it in items)
            {
                var b = UIKit.Btn(it.name, card.transform, it.label, it.style, out _);
                UIKit.Pref(b, 58f);
            }

            // ── 하단 조작 힌트 ──
            var hint = UIKit.Txt("Hint", root, "마우스로 메뉴를 선택하세요", UIKit.Role.Caption, UIKit.TextMuted, TextAlignmentOptions.Center);
            UIKit.Anchor(hint.gameObject, new Vector2(0.5f, 0f), new Vector2(700, 30), new Vector2(0, 46));

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[TitleScreenBuilder] 타이틀 화면 재구성 완료 (UIKit 디자인 시스템).");
        }

        // 로딩 화면을 타이틀과 같은 디자인 언어로 재구축한다.
        // 컨트롤러(LoadingSceneController)는 "Canvas"+"LoadingBar"가 있으면 이 정적 UI를 그대로 쓴다.
        [MenuItem("Tools/Yummy/Build Loading Screen")]
        public static void BuildLoading()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != LoadingScenePath)
                scene = EditorSceneManager.OpenScene(LoadingScenePath, OpenSceneMode.Single);

            foreach (var n in new[] { "Canvas", "LoadingUICanvas" })
            {
                var old = GameObject.Find(n);
                if (old != null) Object.DestroyImmediate(old);
            }

            var canvas = UIKit.MakeCanvas("Canvas"); // 이름 유지 → 컨트롤러가 정적 UI 사용
            var root = canvas.transform;

            var bg = UIKit.Img("Background", root, UIKit.Bg, rounded: false, raycast: false);
            UIKit.Stretch(bg);
            var band = UIKit.Img("BottomBand", root, UIKit.BgDeep, rounded: false, raycast: false);
            var brt = UIKit.Rect(band);
            brt.anchorMin = new Vector2(0, 0); brt.anchorMax = new Vector2(1, 0); brt.pivot = new Vector2(0.5f, 0);
            brt.anchoredPosition = Vector2.zero; brt.sizeDelta = new Vector2(0, 120);

            // 브랜드 워드마크 + 액센트(타이틀과 통일)
            var title = UIKit.Txt("TitleText", root, "Yummy", UIKit.Role.H1, UIKit.Text, TextAlignmentOptions.Center, bold: true);
            UIKit.Anchor(title.gameObject, new Vector2(0.5f, 0.5f), new Vector2(800, 90), new Vector2(0, 120));
            UIKit.AddShadow(title.gameObject, new Vector2(2, -4));
            var accent = UIKit.Img("Accent", root, UIKit.Primary, rounded: true, raycast: false);
            UIKit.Anchor(accent, new Vector2(0.5f, 0.5f), new Vector2(150, 7), new Vector2(0, 74));

            // 상태 라벨
            var label = UIKit.Txt("StatusText", root, "로딩 중...", UIKit.Role.Title, UIKit.Text, TextAlignmentOptions.Center);
            UIKit.Anchor(label.gameObject, new Vector2(0.5f, 0.5f), new Vector2(600, 42), new Vector2(0, 2));

            // 진행 바: track 이름 'LoadingBar'(컨트롤러 조기 return) + Primary fill
            var track = UIKit.Img("LoadingBar", root, UIKit.SurfaceAlt, rounded: true, raycast: false);
            UIKit.Anchor(track, new Vector2(0.5f, 0.5f), new Vector2(560, 22), new Vector2(0, -54));
            UIKit.AddShadow(track, new Vector2(0, -2));
            var fill = UIKit.Img("Fill", track.transform, UIKit.Primary, rounded: true, raycast: false);
            var fr = UIKit.Rect(fill);
            fr.anchorMin = new Vector2(0, 0); fr.anchorMax = new Vector2(0, 1); fr.pivot = new Vector2(0, 0.5f);
            fr.anchoredPosition = new Vector2(3, 0); fr.sizeDelta = new Vector2(560 * 0.68f - 6, -6);

            // 안내 캡션
            var cap = UIKit.Txt("Caption", root, "잠시만 기다려 주세요", UIKit.Role.Caption, UIKit.TextMuted, TextAlignmentOptions.Center);
            UIKit.Anchor(cap.gameObject, new Vector2(0.5f, 0.5f), new Vector2(600, 30), new Vector2(0, -94));

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Loading] 로딩 화면 재구성 완료 (UIKit 디자인 시스템).");
        }

        // RiceShop HUD: 겹쳐 쌓인 스테이션 라벨을 균등한 그리드로 재배치한다.
        [MenuItem("Tools/Yummy/Fix RiceShop Station Labels")]
        public static void FixRiceShopStationLabels()
        {
            var parent = GameObject.Find("Station labels");
            if (parent == null) { Debug.LogWarning("[Fix] 'Station labels' 오브젝트를 찾지 못함 (RiceShopScene을 열어두세요)."); return; }

            var children = new System.Collections.Generic.List<RectTransform>();
            foreach (Transform c in parent.transform)
                if (c is RectTransform rtc) children.Add(rtc);

            int cols = 5;
            int rows = Mathf.CeilToInt(children.Count / (float)cols);
            const float xStep = 201f, yStep = 46f, baseY = 65f;
            float startY = baseY + (rows - 1) * yStep / 2f;

            for (int i = 0; i < children.Count; i++)
            {
                int row = i / cols, col = i % cols;
                float x = (col - (cols - 1) / 2f) * xStep;
                float y = startY - row * yStep;
                children[i].anchoredPosition = new Vector2(x, y);
            }

            // 씬에 구워진 '소담 떡집' 워딩을 Yummy로 교체(런타임은 RiceShop.cs가 덮어씀).
            int renamed = 0;
            foreach (var tmp in Object.FindObjectsByType<TMPro.TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (tmp.text != null && tmp.text.Contains("소담 떡집"))
                {
                    tmp.text = tmp.text.Replace("소담 떡집", "Yummy");
                    renamed++;
                }
            }

            var scene = SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[Fix] 스테이션 라벨 {children.Count}개 재배치 ({rows}행 x {cols}열), '소담 떡집'→'Yummy' {renamed}건.");
        }

        static void MakeButton(Transform parent, string name, string label, TMP_FontAsset font, Color bg)
        {
            var img = NewImage(name, parent, bg);
            img.sprite = Rounded(); img.type = Image.Type.Sliced;
            var le = img.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = 62; le.minHeight = 62;
            AddShadow(img.gameObject, new Color(0.3f, 0.2f, 0.12f, 0.2f), new Vector2(0, -3));

            var btn = img.gameObject.AddComponent<Button>();
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1f, 0.95f, 0.80f, 1f);
            colors.pressedColor = new Color(0.90f, 0.82f, 0.65f, 1f);
            colors.selectedColor = Color.white;
            btn.colors = colors;

            var text = NewText("Label", img.transform, font, label, 30, Brown, TextAlignmentOptions.Center);
            Stretch(text.rectTransform);
        }

        static Image NewImage(string name, Transform parent, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.color = color;
            return img;
        }

        static TextMeshProUGUI NewText(string name, Transform parent, TMP_FontAsset font,
            string text, float size, Color color, TextAlignmentOptions align)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var tmp = go.AddComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.color = color;
            tmp.alignment = align;
            tmp.fontStyle = FontStyles.Bold;
            tmp.raycastTarget = false;
            return tmp;
        }

        static void AddShadow(GameObject go, Color color, Vector2 distance)
        {
            var s = go.AddComponent<Shadow>();
            s.effectColor = color;
            s.effectDistance = distance;
        }

        static Sprite Rounded() => AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
