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

            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(KoreanFontGuid));

            foreach (var n in new[] { "Canvas", "TitleUICanvas" })
            {
                var old = GameObject.Find(n);
                if (old != null) Object.DestroyImmediate(old);
            }

            var canvasGo = new GameObject("TitleUICanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = 0.5f;

            if (Object.FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>() == null)
                new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem),
                    typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));

            // 배경 (아트가 있으면 사용).
            var bg = NewImage("Background", canvasGo.transform, Cream);
            Stretch(bg.rectTransform);
            var art = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/4.Art/UI/TitleBackground.png");
            if (art != null) { bg.sprite = art; bg.color = Color.white; bg.preserveAspect = false; }

            // 하단 틴트 띠.
            var floor = NewImage("BottomTint", canvasGo.transform, CreamDark);
            var frt = floor.rectTransform;
            frt.anchorMin = new Vector2(0, 0); frt.anchorMax = new Vector2(1, 0); frt.pivot = new Vector2(0.5f, 0);
            frt.anchoredPosition = Vector2.zero; frt.sizeDelta = new Vector2(0, 120);

            // 타이틀 (상단 중앙).
            var title = NewText("TitleText", canvasGo.transform, font, "Yummy", 150, Brown, TextAlignmentOptions.Center);
            var trt = title.rectTransform;
            trt.anchorMin = new Vector2(0.5f, 1); trt.anchorMax = new Vector2(0.5f, 1); trt.pivot = new Vector2(0.5f, 1);
            trt.anchoredPosition = new Vector2(0, -56); trt.sizeDelta = new Vector2(1000, 190);
            AddShadow(title.gameObject, new Color(0.3f, 0.2f, 0.12f, 0.25f), new Vector2(2, -4));

            // 타이틀 밑 골드 액센트 바.
            var accent = NewImage("Accent", canvasGo.transform, Gold);
            accent.sprite = Rounded(); accent.type = Image.Type.Sliced;
            var acc = accent.rectTransform;
            acc.anchorMin = new Vector2(0.5f, 1); acc.anchorMax = new Vector2(0.5f, 1); acc.pivot = new Vector2(0.5f, 1);
            acc.anchoredPosition = new Vector2(0, -246); acc.sizeDelta = new Vector2(220, 8);

            // 메뉴 카드 (중앙) + 세로 레이아웃.
            var card = NewImage("MenuCard", canvasGo.transform, new Color(1f, 0.99f, 0.96f, 0.95f));
            card.sprite = Rounded(); card.type = Image.Type.Sliced;
            var crt = card.rectTransform;
            crt.anchorMin = new Vector2(0.5f, 0.5f); crt.anchorMax = new Vector2(0.5f, 0.5f); crt.pivot = new Vector2(0.5f, 0.5f);
            crt.anchoredPosition = new Vector2(0, -116); crt.sizeDelta = new Vector2(460, 440);
            AddShadow(card.gameObject, new Color(0.3f, 0.2f, 0.12f, 0.22f), new Vector2(0, -6));
            var vlg = card.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(30, 30, 28, 28);
            vlg.spacing = 16;
            vlg.childAlignment = TextAnchor.MiddleCenter;
            vlg.childControlWidth = true; vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true; vlg.childForceExpandHeight = false;

            string[,] items =
            {
                { "NewGameButton", "New Game" },
                { "ContinueButton", "Continue" },
                { "SettingsButton", "Settings" },
                { "LanguageButton", "Language" },
                { "ExitButton", "Exit" },
            };
            for (int i = 0; i < items.GetLength(0); i++)
                MakeButton(card.transform, items[i, 0], items[i, 1], font, i == 0 ? Gold : Card);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[TitleScreenBuilder] 타이틀 화면 재구성 완료.");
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
