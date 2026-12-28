using System;
using UnityEngine;
using UnityEngine.UI;

namespace RainbowBridge
{
    public static class UIColor
    {
        public static readonly Color BG = new Color32(245, 230, 210, 255);
        public static readonly Color Card = new Color32(255, 248, 235, 255);
        public static readonly Color CardBorder = new Color32(200, 180, 150, 255);
        public static readonly Color NavBar = new Color32(235, 218, 195, 255);
        public static readonly Color Primary = new Color32(245, 197, 67, 255);
        public static readonly Color PrimaryDark = new Color32(220, 170, 50, 255);
        public static readonly Color Accent = new Color32(107, 142, 90, 255);
        public static readonly Color Danger = new Color32(220, 100, 90, 255);
        public static readonly Color TextDark = new Color32(74, 55, 40, 255);
        public static readonly Color TextSub = new Color32(140, 120, 100, 255);
        public static readonly Color Divider = new Color32(210, 195, 175, 255);
        public static readonly Color ButtonText = new Color32(74, 55, 40, 255);
        public static readonly Color White = new Color32(255, 252, 245, 255);
    }

    public static class UIHelper
    {
        static Font _font;
        static Font GetFont()
        {
            if (_font == null)
                _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return _font;
        }

        public static GameObject CreateCanvas(string name)
        {
            var obj = new GameObject(name);
            var canvas = obj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = obj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 0.5f;
            obj.AddComponent<GraphicRaycaster>();
            EnsureEventSystem();
            return obj;
        }

        public static void EnsureEventSystem()
        {
            if (UnityEngine.Object.FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<UnityEngine.EventSystems.EventSystem>();
                es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
            }
        }

        public static GameObject Panel(Transform parent, string name, Color color)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            obj.AddComponent<RectTransform>();
            obj.AddComponent<Image>().color = color;
            return obj;
        }

        public static GameObject RoundedCard(Transform parent, string name, Color bgColor, Color borderColor)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            obj.AddComponent<RectTransform>();

            var border = obj.AddComponent<Image>();
            border.color = borderColor;

            var inner = Panel(obj.transform, "Inner", bgColor);
            Stretch(inner.GetComponent<RectTransform>(), 2f);

            return obj;
        }

        public static GameObject VLayout(Transform parent, string name, float spacing = 8f,
            RectOffset padding = null)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            obj.AddComponent<RectTransform>();
            var vl = obj.AddComponent<VerticalLayoutGroup>();
            vl.spacing = spacing;
            vl.padding = padding ?? new RectOffset(16, 16, 12, 12);
            vl.childForceExpandWidth = true;
            vl.childForceExpandHeight = false;
            vl.childControlWidth = true;
            vl.childControlHeight = true;
            var fitter = obj.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return obj;
        }

        public static GameObject HLayout(Transform parent, string name, float spacing = 8f,
            RectOffset padding = null)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            obj.AddComponent<RectTransform>();
            var hl = obj.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = spacing;
            hl.padding = padding ?? new RectOffset(0, 0, 0, 0);
            hl.childForceExpandWidth = true;
            hl.childForceExpandHeight = true;
            hl.childControlWidth = true;
            hl.childControlHeight = true;
            return obj;
        }

        public static Text Label(Transform parent, string text, int size, Color color,
            TextAnchor anchor = TextAnchor.MiddleLeft, float height = 0f)
        {
            var obj = new GameObject("Label");
            obj.transform.SetParent(parent, false);
            var t = obj.AddComponent<Text>();
            t.text = text;
            t.font = GetFont();
            t.fontSize = size;
            t.color = color;
            t.alignment = anchor;
            t.fontStyle = FontStyle.Bold;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            if (height > 0f)
            {
                var le = obj.AddComponent<LayoutElement>();
                le.preferredHeight = height;
                le.minHeight = height;
            }
            return t;
        }

        public static GameObject Button(Transform parent, string label, Action onClick,
            Color? bg = null, Color? textColor = null, int fontSize = 22, float height = 56f)
        {
            var obj = new GameObject(label);
            obj.transform.SetParent(parent, false);
            obj.AddComponent<Image>().color = bg ?? UIColor.Primary;
            var le = obj.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            le.minHeight = height;

            var btn = obj.AddComponent<Button>();
            btn.onClick.AddListener(() => onClick?.Invoke());
            var colors = btn.colors;
            colors.pressedColor = new Color(0.85f, 0.85f, 0.85f);
            colors.highlightedColor = new Color(1f, 1f, 1f, 0.9f);
            btn.colors = colors;

            var textObj = new GameObject("Label");
            textObj.transform.SetParent(obj.transform, false);
            var t = textObj.AddComponent<Text>();
            t.text = label;
            t.font = GetFont();
            t.fontSize = fontSize;
            t.color = textColor ?? UIColor.ButtonText;
            t.alignment = TextAnchor.MiddleCenter;
            t.fontStyle = FontStyle.Bold;
            Stretch(t.GetComponent<RectTransform>());

            return obj;
        }

        public static GameObject NavButton(Transform parent, string label, Action onClick, bool active = false)
        {
            Color bg = active ? UIColor.Primary : UIColor.Card;
            Color text = active ? UIColor.ButtonText : UIColor.TextSub;
            var obj = Button(parent, label, onClick, bg, text, 18, 48f);
            return obj;
        }

        public static GameObject Spacer(Transform parent, float height)
        {
            var obj = new GameObject("Spacer");
            obj.transform.SetParent(parent, false);
            obj.AddComponent<RectTransform>();
            var le = obj.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            le.minHeight = height;
            le.flexibleWidth = 1;
            return obj;
        }

        public static GameObject Divider(Transform parent, float height = 1f)
        {
            var obj = Panel(parent, "Divider", UIColor.Divider);
            var le = obj.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            le.minHeight = height;
            le.flexibleWidth = 1;
            return obj;
        }

        public static Slider ProgressBar(Transform parent, Color fillColor, float height = 14f)
        {
            var obj = new GameObject("ProgressBar");
            obj.transform.SetParent(parent, false);
            var le = obj.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            le.minHeight = height;

            var slider = obj.AddComponent<Slider>();
            slider.interactable = false;
            slider.transition = Selectable.Transition.None;

            var bgObj = Panel(obj.transform, "BG", UIColor.Divider);
            Stretch(bgObj.GetComponent<RectTransform>());

            var fillArea = new GameObject("FillArea");
            fillArea.transform.SetParent(obj.transform, false);
            Stretch(fillArea.AddComponent<RectTransform>(), 2f);

            var fill = Panel(fillArea.transform, "Fill", fillColor);
            fill.GetComponent<RectTransform>().sizeDelta = Vector2.zero;

            slider.fillRect = fill.GetComponent<RectTransform>();
            slider.value = 0f;
            return slider;
        }

        public static ScrollRect ScrollView(Transform parent, string name, Color bgColor)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            obj.AddComponent<Image>().color = bgColor;
            var sr = obj.AddComponent<ScrollRect>();
            sr.horizontal = false;
            sr.movementType = ScrollRect.MovementType.Clamped;
            sr.scrollSensitivity = 30f;

            var viewport = new GameObject("Viewport");
            viewport.transform.SetParent(obj.transform, false);
            viewport.AddComponent<Image>().color = Color.clear;
            viewport.AddComponent<Mask>().showMaskGraphic = false;
            Stretch(viewport.GetComponent<RectTransform>());
            sr.viewport = viewport.GetComponent<RectTransform>();

            var content = VLayout(viewport.transform, "Content", 6f,
                new RectOffset(12, 12, 8, 8));
            var rt = content.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0, 1);
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 1);
            sr.content = rt;

            return sr;
        }

        public static void SetRect(RectTransform rect, float xMin, float yMin, float xMax, float yMax)
        {
            rect.anchorMin = new Vector2(xMin, yMin);
            rect.anchorMax = new Vector2(xMax, yMax);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        public static void Stretch(RectTransform rect, float inset = 0f)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(inset, inset);
            rect.offsetMax = new Vector2(-inset, -inset);
        }
    }
}
