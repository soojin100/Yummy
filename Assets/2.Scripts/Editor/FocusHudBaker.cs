using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace RainbowBridge.EditorTools
{
    public static class FocusHudBaker
    {
        const string ScenePath = "Assets/1.Scenes/RiceShopScene.unity";
        const string RoundedPath = "Assets/Resources/UI/RoundedPanel.png";

        [MenuItem("Tools/Yummy/Bake Focus HUD")]
        public static void Bake()
        {
            var scene = SceneManager.GetActiveScene();
            if(scene.path != ScenePath)
            {
                Debug.LogWarning("[FocusHudBaker] RiceShopScene을 연 상태에서 실행하세요.");
                return;
            }
            // BoxBarUI binds the actual HUD Canvas named StoreUI. RiceShopCanvas
            // is the outer scene canvas and does not directly own these cards.
            var canvas = GameObject.Find("StoreUI");
            if(!canvas)
            {
                Debug.LogError("[FocusHudBaker] StoreUI를 찾지 못했습니다.");
                return;
            }

            // Keep one authored explanation-card hierarchy. These inactive
            // legacy panels were a second visual source and made the HUD look
            // different after entering Play mode.
            foreach(var legacyName in new[]
            {
                "FocusBackdrop", "FocusName", "FocusAction",
                "MouseHintBackdrop", "MouseHintText"
            })
            {
                var legacy = canvas.transform.Find(legacyName);
                if(legacy) Undo.DestroyObjectImmediate(legacy.gameObject);
            }

            var root = canvas.transform.Find("FocusStack") as RectTransform;
            if(!root)
            {
                root = new GameObject("FocusStack", typeof(RectTransform), typeof(VerticalLayoutGroup)).GetComponent<RectTransform>();
                root.SetParent(canvas.transform, false);
                Undo.RegisterCreatedObjectUndo(root.gameObject, "Bake Focus HUD");
            }
            root.anchorMin = root.anchorMax = new Vector2(.5f, 0f);
            root.pivot = new Vector2(.5f, 0f);
            root.anchoredPosition = new Vector2(0f, 92f);
            root.sizeDelta = new Vector2(520f, 220f);
            var layout = root.GetComponent<VerticalLayoutGroup>();
            layout.spacing = 8f;
            layout.childAlignment = TextAnchor.LowerCenter;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;

            var rounded = AssetDatabase.LoadAssetAtPath<Sprite>(RoundedPath);
            var font = GameObject.Find("Reputation")?.GetComponent<Text>()?.font ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            MakeCard(root, "FocusNameCard", "FocusNameValue", new Vector2(360f, 48f), false, rounded, font);
            for(int i=0;i<3;i++)
                MakeCard(root, "FocusActionCard"+i, "FocusActionValue"+i, new Vector2(420f, 52f), true, rounded, font);

            foreach(Transform child in root) child.gameObject.SetActive(false);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[FocusHudBaker] FocusStack + 이름 카드 1개 + 행동 카드 3개를 씬에 구웠습니다.");
        }

        static GameObject MakeCard(RectTransform root, string cardName, string textName, Vector2 size, bool withKey, Sprite rounded, Font font)
        {
            var card = root.Find(cardName)?.gameObject;
            if(!card) card = new GameObject(cardName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(LayoutElement));
            if(card.transform.parent != root) card.transform.SetParent(root, false);
            var rt = card.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(.5f,0f);
            rt.pivot = new Vector2(.5f,.5f);
            rt.sizeDelta = size;
            var image = card.GetComponent<Image>();
            image.sprite = rounded;
            image.type = Image.Type.Simple;
            image.color = new Color(.055f,.065f,.075f,.9f);
            image.raycastTarget = false;
            var le = card.GetComponent<LayoutElement>();
            le.preferredWidth = size.x;
            le.preferredHeight = size.y;

            var textGo = card.transform.Find(textName)?.gameObject;
            if(!textGo) textGo = new GameObject(textName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            textGo.transform.SetParent(card.transform, false);
            var text = textGo.GetComponent<Text>();
            text.font = font;
            text.fontSize = 20;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = new Color(.96f,.97f,.98f,1f);
            text.raycastTarget = false;
            var tr = text.rectTransform;
            tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one;
            tr.offsetMin = new Vector2(14f,0f); tr.offsetMax = new Vector2(-14f,0f);

            if(withKey)
            {
                var key = card.transform.Find("FocusKeyIcon")?.gameObject;
                if(!key) key = new GameObject("FocusKeyIcon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                key.transform.SetParent(card.transform, false);
                var ki = key.GetComponent<Image>();
                ki.sprite = rounded; ki.type = Image.Type.Simple;
                ki.color = new Color(.86f,.88f,.91f,1f); ki.raycastTarget = false;
                var kr = ki.rectTransform;
                kr.anchorMin = kr.anchorMax = new Vector2(0f,.5f);
                kr.pivot = new Vector2(.5f,.5f); kr.anchoredPosition = new Vector2(28f,0f); kr.sizeDelta = new Vector2(34f,30f);
                var keyTextGo = key.transform.Find("Key")?.gameObject;
                if(!keyTextGo) keyTextGo = new GameObject("Key", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
                keyTextGo.transform.SetParent(key.transform, false);
                var kt = keyTextGo.GetComponent<Text>(); kt.font=font; kt.fontSize=17; kt.alignment=TextAnchor.MiddleCenter;
                kt.color=new Color(.05f,.06f,.07f,1f); kt.text="E"; kt.raycastTarget=false;
                var ktr=kt.rectTransform; ktr.anchorMin=Vector2.zero; ktr.anchorMax=Vector2.one; ktr.offsetMin=Vector2.zero; ktr.offsetMax=Vector2.zero;
                tr.anchorMin=tr.anchorMax=new Vector2(0f,.5f); tr.pivot=new Vector2(0f,.5f); tr.anchoredPosition=new Vector2(54f,0f); tr.sizeDelta=new Vector2(size.x-66f,42f);
            }
            return card;
        }
    }
}
