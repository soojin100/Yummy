using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using UnityEditor;

namespace RainbowBridge.EditorTools
{
    /// <summary>
    /// Yummy 공용 UI 디자인 시스템. 모든 씬 빌더가 이 토큰/팩토리를 사용해
    /// 팔레트·타이포 스케일·여백 리듬·버튼 상태를 일관되게 적용한다.
    /// (에디터 전용 — 정적 GameObject를 씬에 굽는다.)
    /// </summary>
    public static class UIKit
    {
        // ── 팔레트 (따뜻한 디저트 가게 톤) ──────────────────────────────
        public static readonly Color Bg          = Hex("#F7EEE0"); // 크림 배경
        public static readonly Color BgDeep      = Hex("#EFE0C9"); // 배경 하단 틴트
        public static readonly Color Surface     = Hex("#FFFDF8"); // 카드/패널
        public static readonly Color SurfaceAlt  = Hex("#F3E7D2"); // 보조 면
        public static readonly Color Primary     = Hex("#E79A2B"); // 주 액션(앰버)
        public static readonly Color PrimaryHi   = Hex("#F4AE44"); // 호버
        public static readonly Color PrimaryLo   = Hex("#C97E18"); // 누름
        public static readonly Color OnPrimary   = Hex("#3B2611"); // 앰버 위 글자
        public static readonly Color Text        = Hex("#4A3728"); // 본문
        public static readonly Color TextMuted   = Hex("#9A8471"); // 보조 텍스트
        public static readonly Color Line        = Hex("#E6D5B8"); // 구분선/보더
        public static readonly Color Disabled    = Hex("#E2D6C2"); // 비활성 면
        public static readonly Color OnDisabled  = Hex("#B3A890"); // 비활성 글자
        public static readonly Color ShadowCol   = new Color(0.29f, 0.22f, 0.16f, 0.22f);
        public static readonly Color Accent      = Hex("#D98C4A"); // 액센트 바

        // ── 타이포 스케일 ───────────────────────────────────────────────
        public enum Role { Display, H1, H2, Title, Body, Label, Caption }
        public static float Size(Role r) => r switch
        {
            Role.Display => 132f,
            Role.H1      => 64f,
            Role.H2      => 40f,
            Role.Title   => 30f,
            Role.Body    => 24f,
            Role.Label   => 24f,
            Role.Caption => 18f,
            _            => 24f,
        };

        // ── 여백 유닛 (8pt 그리드) ─────────────────────────────────────
        public const float S = 8f, M = 16f, L = 24f, XL = 32f, XXL = 48f;

        public enum BtnStyle { Primary, Secondary }

        // ── 폰트 ────────────────────────────────────────────────────────
        public static TMP_FontAsset Font()
        {
            // 한글 TMP 폰트(프로젝트 검증 guid). Latin("Yummy")도 함께 렌더됨.
            var p = AssetDatabase.GUIDToAssetPath("183c5bcb4dd94246a95b34f806ea338d");
            var f = string.IsNullOrEmpty(p) ? null : AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(p);
            return f != null ? f : TMP_Settings.defaultFontAsset;
        }

        public static Sprite Rounded()
            => AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

        static Color Hex(string hex)
        {
            // 오타 방지용: 파싱 실패 시 중간 회색.
            return ColorUtility.TryParseHtmlString(hex, out var c) ? c : new Color(0.6f, 0.55f, 0.48f);
        }

        // ── 캔버스 ──────────────────────────────────────────────────────
        public static Canvas MakeCanvas(string name)
        {
            EnsureEventSystem();
            var go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var sc = go.GetComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1280f, 720f);
            sc.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            sc.matchWidthOrHeight = 0.5f;
            return canvas;
        }

        public static void EnsureEventSystem()
        {
            var es = Object.FindFirstObjectByType<EventSystem>();
            if (es == null)
                es = new GameObject("EventSystem", typeof(EventSystem)).GetComponent<EventSystem>();

            // 구(舊) StandaloneInputModule은 새 Input System에서 동작 안 함 → 제거.
            var legacy = es.GetComponent<StandaloneInputModule>();
            if (legacy != null) Object.DestroyImmediate(legacy);

            // 새 Input System UI 모듈 보장 + 기본 액션 할당(없으면 UI 클릭이 안 먹음).
            var mod = es.GetComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
            if (mod == null) mod = es.gameObject.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
            mod.AssignDefaultActions();
        }

        // ── 기본 요소 ───────────────────────────────────────────────────
        public static RectTransform Rect(GameObject go)
        {
            var rt = go.GetComponent<RectTransform>();
            if (rt == null) rt = go.AddComponent<RectTransform>();
            return rt;
        }

        public static GameObject Img(string name, Transform parent, Color color, bool rounded = true, bool raycast = true)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = raycast;
            if (rounded) { img.sprite = Rounded(); img.type = Image.Type.Sliced; }
            return go;
        }

        public static void AddShadow(GameObject go, Vector2 dist)
        {
            var sh = go.GetComponent<Shadow>();
            if (sh == null) sh = go.AddComponent<Shadow>();
            sh.effectColor = ShadowCol;
            sh.effectDistance = dist;
        }

        public static TextMeshProUGUI Txt(string name, Transform parent, string text, Role role, Color color,
                                           TextAlignmentOptions align = TextAlignmentOptions.Center, bool bold = false)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TextMeshProUGUI>();
            t.font = Font();
            t.text = text;
            t.fontSize = Size(role);
            t.color = color;
            t.alignment = align;
            t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Overflow;
            if (bold) t.fontStyle = FontStyles.Bold;
            return t;
        }

        /// <summary>둥근 카드 패널(그림자 포함).</summary>
        public static GameObject Panel(string name, Transform parent, Color? color = null, bool shadow = true)
        {
            var go = Img(name, parent, color ?? Surface, rounded: true, raycast: true);
            if (shadow) AddShadow(go, new Vector2(0f, -6f));
            return go;
        }

        /// <summary>
        /// 상태(기본/호버/누름/비활성)를 가진 둥근 버튼. 자식 "Label"에 TMP.
        /// image.color=흰색 + ColorBlock가 실제 색을 곱하므로 호버 밝아짐도 표현됨.
        /// </summary>
        public static GameObject Btn(string name, Transform parent, string label, BtnStyle style,
                                        out TextMeshProUGUI labelTmp)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = Rounded();
            img.type = Image.Type.Sliced;
            img.color = Color.white; // ColorBlock가 실제 색을 담당
            AddShadow(go, new Vector2(0f, -4f));

            var btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            btn.transition = Selectable.Transition.ColorTint;

            Color baseC, hiC, loC, txtC;
            if (style == BtnStyle.Primary) { baseC = Primary; hiC = PrimaryHi; loC = PrimaryLo; txtC = OnPrimary; }
            else { baseC = Surface; hiC = SurfaceAlt; loC = Line; txtC = Text; }

            var cb = btn.colors;
            cb.normalColor = baseC;
            cb.highlightedColor = hiC;
            cb.pressedColor = loC;
            cb.selectedColor = baseC;
            cb.disabledColor = Disabled;
            cb.colorMultiplier = 1f;
            cb.fadeDuration = 0.12f;
            btn.colors = cb;

            labelTmp = Txt("Label", go.transform, label, Role.Label, txtC, TextAlignmentOptions.Center, bold: style == BtnStyle.Primary);
            Stretch(labelTmp.gameObject);
            return go;
        }

        // ── 레이아웃 헬퍼 ───────────────────────────────────────────────
        public static void Stretch(GameObject go, float l = 0, float r = 0, float t = 0, float b = 0)
        {
            var rt = Rect(go);
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(l, b); rt.offsetMax = new Vector2(-r, -t);
        }

        public static void Anchor(GameObject go, Vector2 anchor, Vector2 size, Vector2 pos)
        {
            var rt = Rect(go);
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
        }

        public static VerticalLayoutGroup VStack(GameObject go, float spacing, RectOffset pad = null)
        {
            var v = go.AddComponent<VerticalLayoutGroup>();
            v.spacing = spacing;
            v.childAlignment = TextAnchor.MiddleCenter;
            v.childControlWidth = true; v.childControlHeight = true;
            v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            if (pad != null) v.padding = pad;
            return v;
        }

        public static LayoutElement Pref(GameObject go, float h, float w = -1)
        {
            var le = go.GetComponent<LayoutElement>() ?? go.AddComponent<LayoutElement>();
            le.preferredHeight = h;
            if (w > 0) le.preferredWidth = w;
            return le;
        }
    }
}
