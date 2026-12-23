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
        static readonly Color Card = new Color32(255, 251, 244, 255);
        [MenuItem("Tools/Yummy/Build Title Screen")]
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

            // 좌측 메뉴 카드(둥근 패널 + 그림자).
            var card = NewImage("MenuCard", canvasGo.transform, new Color(1f, 0.985f, 0.95f, 0.92f));
            card.sprite = Rounded(); card.type = Image.Type.Sliced;
            var brt = card.rectTransform;
            brt.anchorMin = new Vector2(0, 0.5f); brt.anchorMax = new Vector2(0, 0.5f); brt.pivot = new Vector2(0, 0.5f);
            brt.anchoredPosition = new Vector2(70, -22); brt.sizeDelta = new Vector2(390, 476);
            var cardShadow = card.gameObject.AddComponent<Shadow>();
            cardShadow.effectColor = new Color(0.3f, 0.2f, 0.12f, 0.22f);
            cardShadow.effectDistance = new Vector2(0, -6);

            // 타이틀(좌상단).
            var title = NewText("TitleText", canvasGo.transform, font, "Yummy", 110, Brown, TextAlignmentOptions.TopLeft);
            var trt = title.rectTransform;
            trt.anchorMin = new Vector2(0, 1); trt.anchorMax = new Vector2(0, 1); trt.pivot = new Vector2(0, 1);
            trt.anchoredPosition = new Vector2(96, -72); trt.sizeDelta = new Vector2(780, 160);
            var titleShadow = title.gameObject.AddComponent<Shadow>();
            titleShadow.effectColor = new Color(0.3f, 0.2f, 0.12f, 0.25f);
            titleShadow.effectDistance = new Vector2(2, -3);

            // 세로 메뉴.
            string[,] items =
            {
                { "NewGameButton", "New Game" },
                { "ContinueButton", "Continue" },
                { "SettingsButton", "Settings" },
                { "LanguageButton", "Language" },
                { "ExitButton", "Exit" },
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
            img.sprite = Rounded(); img.type = Image.Type.Sliced;
            var rt = img.rectTransform;
            rt.anchorMin = new Vector2(0, 0.5f); rt.anchorMax = new Vector2(0, 0.5f); rt.pivot = new Vector2(0, 0.5f);
            rt.anchoredPosition = pos; rt.sizeDelta = new Vector2(330, 66);

            var shadow = img.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0.3f, 0.2f, 0.12f, 0.2f);
            shadow.effectDistance = new Vector2(0, -3);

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
