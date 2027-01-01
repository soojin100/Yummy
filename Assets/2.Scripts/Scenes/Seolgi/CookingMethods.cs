using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Oisiku
{
    // 추가: 메뉴별 연출과 무관하게 사용하는 조리 판정과 입력 계산을 모은다.
    internal static class CookingMethods
    {
        private const float OvenTolerance = .1f;
        internal const float OvenReady = 1f - OvenTolerance;
        internal const float OvenLate = 1f + OvenTolerance;
        internal const float OvenLimit = 1.5f;
        internal const float MinHeat = .35f;
        internal const float MaxHeat = .75f;
        internal const float TwoTurns = 720f;

        internal static bool IsWarm(float heat) => heat >= MinHeat && heat <= MaxHeat;

        internal static float TurnAngle(Vector2 previous, Vector2 current)
        {
            if (previous == Vector2.zero || current == Vector2.zero) return 0f;
            float angle = Vector2.SignedAngle(previous, current);
            return Mathf.Abs(angle) < 90f ? angle : 0f;
        }

        internal static int AverageScore(int points, int count) =>
            Mathf.RoundToInt((float)points / Mathf.Max(1, count));

        internal static int ErrorScore(float error, float tolerance, int mistakes = 0) =>
            Mathf.Clamp(4 - Mathf.FloorToInt(error / tolerance) - mistakes, 0, 4);

        internal enum OvenState { Baking, Ready, Overdone }

        internal static OvenState OvenStatus(float progress) =>
            progress < OvenReady ? OvenState.Baking : progress < OvenLate ? OvenState.Ready : OvenState.Overdone;

        // 추가: 경계의 부동소수점 오차로 초록불과 최고점이 엇갈리지 않게 한다.
        internal static int OvenScore(float progress)
        {
            if (OvenStatus(progress) == OvenState.Ready) return 4;
            return Mathf.Min(3, ErrorScore(Mathf.Abs(progress - 1f), OvenTolerance));
        }
    }

    public sealed partial class SeolgiStage
    {
        // 추가: 오븐 램프와 슬라이더가 같은 시점에 색을 바꾸도록 한다.
        internal void ShowOvenHeat(float progress, bool pizza)
        {
            if (pizza) HeatPizza(progress);
            Color light = CookingMethods.OvenStatus(progress) switch
            {
                CookingMethods.OvenState.Ready => Color.green,
                CookingMethods.OvenState.Overdone => Color.red,
                _ => Color.yellow
            };
            Paint(ovenLamp, light);
        }
    }

    public sealed partial class SeolgiCooking
    {
        // 추가: 피자설기와 찹쌀피는 예열 표시부터 꺼내기 판정까지 같은 타이머를 쓴다.
        private float bakeSeconds;
        private float bakeElapsed;
        private float OvenDuration => Mathf.Max(.1f, bakeSeconds);
        private float OvenProgress => bakeElapsed / OvenDuration;

        private void BeginOven()
        {
            bakeElapsed = 0f;
            title.text = CurrentStep == Step.Bake
                ? "오븐 굽기   ·   치즈가 노릇해지고 초록불이 켜지면 클릭해서 꺼내세요"
                : "찹쌀피 익히기   ·   초록불이 켜지면 클릭해서 꺼내세요";
            stage.ShowOvenHeat(0f, CurrentStep == Step.Bake);
        }

        private void TickOven(float dt, bool clicked)
        {
            bakeElapsed += dt;
            float progress = OvenProgress;
            stage.ShowOvenHeat(progress, CurrentStep == Step.Bake);
            int score = CookingMethods.OvenScore(progress);
            string hint = CookingMethods.OvenStatus(progress) switch
            {
                CookingMethods.OvenState.Ready => "지금 꺼내세요!",
                CookingMethods.OvenState.Overdone => "너무 익었어요",
                _ => "익히는 중"
            };
            liveRating.text = $"{hint}   ·   {progress:P0}   ·   {Ratings[score]}";
            if (!clicked && progress < CookingMethods.OvenLimit) return;
            if (SelectingIngredient) EndSelection();
            FinishStep(score);
        }

        // 추가: 조리 입력과 결과 처리가 끝난 프레임의 화력을 표시한다.
        private void LateUpdate()
        {
            // 추가: 오븐은 판정이 끝날 때까지 진행 시간과 꺼낼 구간을 표시한다.
            bool active = IsCooking && HasBatch && liveRating.transform.parent.gameObject.activeInHierarchy;
            if (active && (CurrentStep == Step.BakeWrapper || CurrentStep == Step.Bake))
                ShowOvenGauge();
            else if (active && CurrentStep == Step.MakeRedBeanPaste && chapssal != null && chapssal.ShowPasteHeat)
                ShowHeatGauge(chapssal.PasteHeat, chapssal.HeatingPaste);
            else
                HideCookingGauge();
        }
    }

    public sealed partial class ChapssalCooking
    {
        // 추가: 공유 게이지에 팥앙금을 끓이는 동안의 화력만 전달한다.
        internal bool ShowPasteHeat => phase == Phase.Simmer && !UsesYogurt &&
            guide && guide.isActiveAndEnabled && spoon && spoon.gameObject.activeInHierarchy;
        internal float PasteHeat => heat;
        internal bool HeatingPaste => heating;

        // 추가: 팥앙금과 요거트의 진행률을 냄비 안 속재료 높이에 반영한다.
        private void SetFillingProgress(float progress)
        {
            paste.localScale = new Vector3(.42f, .008f + progress * .024f, .42f);
        }
    }

    public sealed partial class SeolgiCooking
    {
        // 추가: 클릭을 가로채지 않는 표시용 슬라이더로 실제 화력과 적정 구간을 비교한다.
        private Slider heatGauge;
        private TextMeshProUGUI heatHint;
        private Image heatMarker;
        private RectTransform safeRange, hotRange, ovenTarget;
        private TextMeshProUGUI gaugeRange;
        private bool ovenMode;
        private static readonly Color32 GaugeInk = new Color32(46, 70, 84, 255);
        private static readonly Color32 GaugeCool = new Color32(62, 122, 110, 255);
        private static readonly Color32 GaugeWarm = new Color32(94, 140, 110, 255);
        private static readonly Color32 GaugeHot = new Color32(178, 58, 46, 255);

        private void HideCookingGauge()
        {
            if (heatGauge && heatGauge.gameObject.activeSelf) heatGauge.gameObject.SetActive(false);
        }

        private void ShowHeatGauge(float heat, bool heating)
        {
            DisplayGauge(title, heat);
            bool cold = heat < CookingMethods.MinHeat;
            bool hot = heat > CookingMethods.MaxHeat;
            string action = !heating ? "눌러서 시작" : cold ? "눌러서 가열" : hot ? "놓아서 식히기" : "적정 온도  ·  계속 저으세요";
            heatHint.text = $"화력 {heat:P0}    {action}";
            heatHint.color = hot ? GaugeHot : cold ? GaugeCool : GaugeInk;
            heatMarker.color = hot ? GaugeHot : cold ? GaugeCool : GaugeInk;
        }

        // 추가: 오븐은 제한 시간 전체를 표시해 적정 구간을 지난 뒤에도 눈금이 움직인다.
        private void ShowOvenGauge()
        {
            float progress = OvenProgress;
            DisplayGauge(title, progress / CookingMethods.OvenLimit, OvenDuration);
            var state = CookingMethods.OvenStatus(progress);
            bool ready = state == CookingMethods.OvenState.Ready;
            bool late = state == CookingMethods.OvenState.Overdone;
            string action = ready ? "지금 클릭해서 꺼내세요!" : late ? "바로 꺼내세요!" : "익히는 중";
            heatHint.text = $"{bakeElapsed:F1}초    {action}";
            heatHint.color = late ? GaugeHot : ready ? GaugeCool : GaugeInk;
            heatMarker.color = late ? GaugeHot : GaugeInk;
        }

        private void DisplayGauge(TextMeshProUGUI heading, float value, float ovenSeconds = 0f)
        {
            bool oven = ovenSeconds > 0f;
            bool created = !heatGauge;
            if (created) CreateHeatGauge(heading);
            if (created || ovenMode != oven || !heatGauge.gameObject.activeSelf)
            {
                ovenMode = oven;
                safeRange.anchorMin = new Vector2(oven ? CookingMethods.OvenReady / CookingMethods.OvenLimit : CookingMethods.MinHeat, 0);
                safeRange.anchorMax = new Vector2(oven ? CookingMethods.OvenLate / CookingMethods.OvenLimit : CookingMethods.MaxHeat, 1);
                hotRange.anchorMin = new Vector2(safeRange.anchorMax.x, 0);
                ovenTarget.gameObject.SetActive(oven);
                gaugeRange.text = oven ? $"목표 {ovenSeconds:F1}초" : $"적정 {CookingMethods.MinHeat:P0}~{CookingMethods.MaxHeat:P0}";
                heatGauge.gameObject.SetActive(true);
            }
            heatGauge.SetValueWithoutNotify(value);
        }

        private void CreateHeatGauge(TextMeshProUGUI heading)
        {
            RectTransform panel = GaugeRect("조리 슬라이더", heading.rectTransform.parent,
                new Vector2(.5f, 1), new Vector2(.5f, 1), Vector2.up * 16, new Vector2(480, 88));
            panel.pivot = new Vector2(.5f, 0);
            GaugeImage(panel, new Color32(251, 244, 227, 255));
            heatGauge = panel.gameObject.AddComponent<Slider>();
            heatGauge.interactable = false;
            heatGauge.transition = Selectable.Transition.None;
            heatGauge.navigation = new Navigation { mode = Navigation.Mode.None };

            heatHint = GaugeLabel(panel, "조리 안내", TextAlignmentOptions.MidlineLeft, heading.font);
            gaugeRange = GaugeLabel(panel, "적정 구간", TextAlignmentOptions.MidlineRight, heading.font);
            var track = GaugeRect("화력 범위", panel, Vector2.zero, Vector2.right,
                Vector2.up * 28, new Vector2(-48, 16));
            var sand = new Color32(239, 229, 206, 255);
            GaugeImage(track, sand);
            safeRange = GaugeRect("적정", track, Vector2.zero, Vector2.one,
                Vector2.zero, Vector2.zero);
            GaugeImage(safeRange, GaugeWarm);
            hotRange = GaugeRect("과열", track, Vector2.right, Vector2.one,
                Vector2.zero, Vector2.zero);
            GaugeImage(hotRange, GaugeHot);
            ovenTarget = GaugeRect("오븐 목표 시점", track, new Vector2(1f / CookingMethods.OvenLimit, 0),
                new Vector2(1f / CookingMethods.OvenLimit, 1), Vector2.zero, new Vector2(4, 8));
            GaugeImage(ovenTarget, GaugeInk);
            var marker = GaugeRect("현재 화력", track, Vector2.zero, Vector2.up,
                Vector2.zero, new Vector2(12, 12));
            GaugeImage(marker, Color.white);
            var core = GaugeRect("눈금", marker, Vector2.zero, Vector2.one,
                Vector2.zero, new Vector2(-4, -4));
            heatMarker = GaugeImage(core, GaugeInk);
            heatGauge.handleRect = marker;
        }

        private TextMeshProUGUI GaugeLabel(RectTransform parent, string name, TextAlignmentOptions align, TMP_FontAsset font)
        {
            var rect = GaugeRect(name, parent, Vector2.up, Vector2.one, Vector2.down * 28, new Vector2(-48, 24));
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font;
            label.fontSize = 18;
            label.alignment = align;
            label.color = GaugeInk;
            label.raycastTarget = false;
            return label;
        }

        private static Image GaugeImage(RectTransform rect, Color color)
        {
            Image image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static RectTransform GaugeRect(string name, Transform parent, Vector2 min, Vector2 max,
            Vector2 position, Vector2 size)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.gameObject.layer = parent.gameObject.layer;
            rect.SetParent(parent, false);
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }
    }
}
