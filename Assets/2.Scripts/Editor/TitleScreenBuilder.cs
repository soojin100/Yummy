using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

namespace RainbowBridge.EditorTools
{
    // 가로형(16:9) 타이틀 화면을 씬에 "정적 오브젝트"로 구성한다.
    // 런타임 생성 UI는 에디터 edit 뷰에 보이지 않으므로, 디자인 검토가 가능하도록
    // 메뉴를 실제 GameObject로 만들어 씬에 저장한다. 버튼 동작은 TitleSceneController가 플레이 시 연결한다.
    public static class TitleScreenBuilder
    {
        const string ScenePath = "Assets/1.Scenes/TitleScene.unity";
        const string KoreanFontGuid = "183c5bcb4dd94246a95b34f806ea338d";

        static readonly Color Cream = new Color32(245, 233, 214, 255);
        static readonly Color CreamDark = new Color32(228, 206, 176, 255);
        static readonly Color Brown = new Color32(74, 55, 40, 255);
        static readonly Color Gold = new Color32(245, 197, 67, 255);
        static readonly Color Card = new Color32(255, 248, 235, 255);
        static readonly Color Band = new Color(0.30f, 0.21f, 0.14f, 0.16f);

        [MenuItem("Tools/소담 떡집/Build Title Screen")]
        public static void Build()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath)
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                AssetDatabase.GUIDToAssetPath(KoreanFontGuid));

            // 이전 타이틀 UI(정적 플레이스홀더 캔버스, 이전 빌드 결과) 제거.
            foreach (var name in new[] { "Canvas", "TitleUICanvas" })
            {
                var old = GameObject.Find(name);
                if (old != null) Object.DestroyImmediate(old);
            }

            var canvasGo = new GameObject("TitleUICanvas",
                typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 0.5f;

            if (Object.FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>() == null)
            {
                new GameObject("EventSystem",
                    typeof(UnityEngine.EventSystems.EventSystem),
                    typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));
            }

            // 배경: 테마 크림. 아트(TitleBackground.png)가 있으면 그걸 사용.
            var bg = NewImage("Background", canvasGo.transform, Cream);
            Stretch(bg.rectTransform);
            var art = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/4.Art/UI/TitleBackground.png");
            if (art != null) { bg.sprite = art; bg.color = Color.white; bg.preserveAspect = false; }

            // 하단 은은한 그라데이션 느낌의 띠(아트 전까지 밋밋함 보완).
            var floor = NewImage("BottomTint", canvasGo.transform, CreamDark);
            var frt = floor.rectTransform;
            frt.anchorMin = new Vector2(0, 0); frt.anchorMax = new Vector2(1, 0); frt.pivot = new Vector2(0.5f, 0);
            frt.anchoredPosition = Vector2.zero; frt.sizeDelta = new Vector2(0, 150);

            // 좌측 메뉴 대비용 밴드.
            var band = NewImage("MenuBand", canvasGo.transform, Band);
            var brt = band.rectTransform;
            brt.anchorMin = new Vector2(0, 0); brt.anchorMax = new Vector2(0, 1); brt.pivot = new Vector2(0, 0.5f);
            brt.anchoredPosition = Vector2.zero; brt.sizeDelta = new Vector2(480, 0);

            // 타이틀(좌상단).
            var title = NewText("TitleText", canvasGo.transform, font, "소담 떡집", 96, Brown, TextAlignmentOptions.TopLeft);
            var trt = title.rectTransform;
            trt.anchorMin = new Vector2(0, 1); trt.anchorMax = new Vector2(0, 1); trt.pivot = new Vector2(0, 1);
            trt.anchoredPosition = new Vector2(96, -72); trt.sizeDelta = new Vector2(780, 150);

            var sub = NewText("SubtitleText", canvasGo.transform, font, "Rainbow Bridge", 26, CreamDark, TextAlignmentOptions.TopLeft);
            sub.color = new Color32(150, 120, 92, 255);
            var srt = sub.rectTransform;
            srt.anchorMin = new Vector2(0, 1); srt.anchorMax = new Vector2(0, 1); srt.pivot = new Vector2(0, 1);
            srt.anchoredPosition = new Vector2(100, -186); srt.sizeDelta = new Vector2(500, 40);

            // 세로 메뉴.
            string[,] items =
            {
                { "NewGameButton", "새 게임" },
                { "ContinueButton", "이어하기" },
                { "SettingsButton", "설정" },
                { "LanguageButton", "언어" },
                { "ExitButton", "나가기" },
            };
            float y = 120f;
            for (int i = 0; i < items.GetLength(0); i++)
            {
                MakeButton(canvasGo.transform, items[i, 0], items[i, 1], font, i == 0 ? Gold : Card, new Vector2(100, y));
                y -= 84f;
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[TitleScreenBuilder] 타이틀 화면 재구성 완료.");
        }

        static void MakeButton(Transform parent, string name, string label, TMP_FontAsset font, Color bg, Vector2 pos)
        {
            var img = NewImage(name, parent, bg);
            var rt = img.rectTransform;
            rt.anchorMin = new Vector2(0, 0.5f); rt.anchorMax = new Vector2(0, 0.5f); rt.pivot = new Vector2(0, 0.5f);
            rt.anchoredPosition = pos; rt.sizeDelta = new Vector2(330, 66);

            var btn = img.gameObject.AddComponent<Button>();
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1f, 0.97f, 0.88f, 1f);
            colors.pressedColor = new Color(0.88f, 0.82f, 0.68f, 1f);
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

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
