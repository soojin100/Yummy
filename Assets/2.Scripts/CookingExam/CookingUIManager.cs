// 추가: 조리 시험 화면과 레시피 선택 목록.
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace RainbowBridge.CookingExam
{
    public sealed class CookingUIManager : MonoBehaviour
    {
        public RectTransform Safe, Top, Bottom, Interaction, Fill, Marker;
        public Text RecipeName, Stars, Step, Instruction, Meter, Summary, ActionText;
        public Button ActionButton, Confirm;
        public GameObject ResultPanel;
        public CookingInputController Input;
        public CanvasScaler Scaler;
        public Font KoreanFont;
        [Range(.1f,.25f)] public float TopRatio = .15f;
        [Range(.15f,.32f)] public float BottomRatio = .20f;
        private readonly List<GameObject> _hidden = new();
        private Font _generatedFont;
        private Vector2 _resolution;
        private CanvasScaler.ScaleMode _scaleMode;

        public void Open()
        {
            foreach (Transform child in Scaler.transform)
            {
                if (Safe.IsChildOf(child) || !child.gameObject.activeSelf) continue;
                if (child.name != "BG" && child.name != "Header" && child.name != "GameArea" &&
                    child.name != "ActionBar" && child.name != "LogPanel") continue;
                child.gameObject.SetActive(false);
                _hidden.Add(child.gameObject);
            }
            _resolution = Scaler.referenceResolution;
            _scaleMode = Scaler.uiScaleMode;
            Scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            Scaler.referenceResolution = new Vector2(1080,1920);
            if (!KoreanFont) KoreanFont = _generatedFont = Font.CreateDynamicFontFromOSFont(
                new[] { "Malgun Gothic", "Apple SD Gothic Neo", "Noto Sans CJK KR", "Noto Sans KR" }, 40);
            if (KoreanFont)
                foreach (var label in Safe.GetComponentsInChildren<Text>(true)) label.font = KoreanFont;
            Safe.gameObject.SetActive(true);
            ResultPanel.SetActive(false);
            Bottom.gameObject.SetActive(true);
            Interaction.gameObject.SetActive(true);
        }
        private void OnDestroy()
        {
            if (_generatedFont) Destroy(_generatedFont);
        }
        public void Close()
        {
            Safe.gameObject.SetActive(false);
            Scaler.referenceResolution = _resolution;
            Scaler.uiScaleMode = _scaleMode;
            foreach (var obj in _hidden) if (obj) obj.SetActive(true);
            _hidden.Clear();
        }
        public Rect Layout()
        {
            var screen = new Vector2(Screen.width, Screen.height);
            Safe.anchorMin = Screen.safeArea.min / screen;
            Safe.anchorMax = Screen.safeArea.max / screen;
            Top.anchorMin = new Vector2(0, 1 - TopRatio);
            Bottom.anchorMax = new Vector2(1, BottomRatio);
            Interaction.anchorMin = new Vector2(0, BottomRatio);
            Interaction.anchorMax = new Vector2(1, 1 - TopRatio);
            var bounds = new Rect(Safe.anchorMin, Safe.anchorMax - Safe.anchorMin);
            bounds.y += bounds.height * BottomRatio;
            bounds.height *= 1 - TopRatio - BottomRatio;
            return bounds;
        }
        public void BeginStep(GameRow row)
        {
            Instruction.text = row.instruction;
            ActionButton.gameObject.SetActive(row.Kind != GameKind.Measuring);
            ActionButton.interactable = true;
            ActionText.text = row.Motion == FinishMotion.Flip ? "뒤집기" :
                row.Kind == GameKind.Timing ? "완료" : "현재 상태로 제출";
            bool amount = row.Kind == GameKind.Measuring || row.Kind == GameKind.Timing || row.Kind == GameKind.Shaping;
            Marker.gameObject.SetActive(amount);
            Marker.anchorMin = new Vector2(.7f,0);
            Marker.anchorMax = new Vector2(.7f,1);
        }
        public void Refresh(CookingMiniGameBase game, GameRow row)
        {
            float scale = Marker.gameObject.activeSelf ? .7f : 1;
            Fill.anchorMax = new Vector2(Mathf.Clamp01(game.Progress * scale),1);
            Meter.text = $"{game.Readout}       남은 시간 {row.duration - game.TimeUsed:0.0}초";
        }
        public void ShowResult(CookingResult result, RecipeTableRow recipe)
        {
            Bottom.gameObject.SetActive(false);
            Interaction.gameObject.SetActive(false);
            ResultPanel.SetActive(true);
            Step.text = result.IsSuccess ? $"성공   ★ {result.AwardedStar}" : $"실패   ★ {result.CurrentStar} 유지";
            var text = new System.Text.StringBuilder();
            foreach (var step in result.StepResults)
                text.AppendLine($"{step.DisplayName}    {step.Score:0.0}점");
            Summary.text = text.Append($"최종 {result.FinalScore:0.00}점   /   통과 {recipe.testScore}점").ToString();
        }
    }

    // 획득 상태와 판매 경험치에 따라 레시피 목록에서 시험 진입을 제어한다.
    internal sealed class RecipeExamMenu
    {
        // 매장의 자동 승급과 분리된 플레이 세션 내 시험 합격 기록.
        private static readonly Dictionary<string, int> Passed = new();
        public static void ResetSession() => Passed.Clear();

        private readonly CookingExamManager _owner;
        private readonly CookingUIManager _ui;
        private readonly ConfigRow _config;
        private readonly CookingStepTable _steps;
        private readonly RecipeTable _recipes;
        private readonly GameObject _page;
        private readonly ScrollRect _list;
        private readonly Text _notice, _count;
        private bool _visible, _leaving;

        public RecipeExamMenu(CookingExamManager owner, ConfigRow config, CookingStepTable steps, RecipeTable recipes)
        {
            _owner = owner;
            _ui = owner.UI;
            _config = config;
            _steps = steps;
            _recipes = recipes;
            _page = UIHelper.Panel(_ui.Safe, "RecipeBook", UIColor.BG);
            UIHelper.Stretch((RectTransform)_page.transform);
            var page = _page.transform;
            var back = UIHelper.Button(page, "‹  매장으로", Back, UIColor.Card, UIColor.TextDark, 34);
            UIHelper.SetRect((RectTransform)back.transform, .055f,.905f,.32f,.972f);
            _count = Label(page, "", 34, UIColor.TextSub, .4f,.90f,.94f,.975f, TextAnchor.MiddleRight);
            Label(page, "내 레시피", 70, UIColor.TextDark, .06f,.795f,.94f,.89f);
            _notice = Label(page, "", 34, UIColor.TextSub, .06f,.735f,.95f,.80f);
            // 추가: 비활성 Canvas에서도 카드 높이와 스크롤 영역을 명시적으로 확보한다.
            var viewport = UIHelper.Panel(page, "Recipes", Color.clear);
            var bounds = (RectTransform)viewport.transform;
            UIHelper.SetRect(bounds, .05f, .03f, .95f, .73f);
            viewport.AddComponent<RectMask2D>();
            _list = viewport.AddComponent<ScrollRect>();
            _list.horizontal = false;
            _list.movementType = ScrollRect.MovementType.Clamped;
            _list.scrollSensitivity = 40;
            _list.viewport = bounds;
            _list.content = new GameObject("Cards", typeof(RectTransform)).GetComponent<RectTransform>();
            _list.content.SetParent(bounds, false);
            _list.content.pivot = new Vector2(.5f,1);
            UIHelper.SetRect(_list.content, 0,1,1,1);
            _page.SetActive(false);
        }

        private Text Label(Transform parent, string text, int size, Color color,
            float left, float bottom, float right, float top, TextAnchor align = TextAnchor.MiddleLeft)
        {
            var label = UIHelper.Label(parent, text, size, color, align);
            if (_ui.KoreanFont) label.font = _ui.KoreanFont;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 18;
            label.resizeTextMaxSize = size;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            label.raycastTarget = false;
            UIHelper.SetRect(label.rectTransform, left, bottom, right, top);
            return label;
        }

        public void Show()
        {
            if (_visible || _leaving) return;
            _visible = true;
            _ui.Open();
            _ui.Input.Bind(null, null);
            _ui.Top.gameObject.SetActive(false);
            _ui.Interaction.gameObject.SetActive(false);
            _ui.Bottom.gameObject.SetActive(false);
            _page.SetActive(true);
            foreach (Transform child in _list.content)
            {
                child.gameObject.SetActive(false);
                Object.Destroy(child.gameObject);
            }
            // 머지 보상은 표시 이름으로도 전달된다. IsUnlocked는 샘플 두 개를 자동 생성한다.
            var acquired = RestaurantManager.Instance.GetUnlockedRecipes();
            var recipes = _steps.RecipeIds.Select(id => _recipes.Get(id))
                .Where(r => r != null)
                .OrderByDescending(r => r.id == _config.starterRecipeId).ThenBy(r => r.id).ToArray();
            bool Owned(RecipeTableRow r) => r.id == _config.starterRecipeId ||
                acquired.Contains(r.id) || acquired.Contains(r.displayName);
            _count.text = $"보유 레시피   {recipes.Count(Owned)} / {recipes.Length}";
            _notice.text = recipes.Length == 0 ? "조리할 수 있는 레시피가 없습니다" : "만들고 싶은 요리를 선택하세요";
            _list.StopMovement();
            _list.content.sizeDelta = new Vector2(0, Mathf.Max(0, recipes.Length * (CardHeight + Gap) - Gap));
            _list.content.anchoredPosition = Vector2.zero;
            for (int i = 0; i < recipes.Length; i++)
                AddCard(recipes[i], Owned(recipes[i]), i);
        }

        private static int Experience(string id) =>
            CookingManager.Instance.Progress.FirstOrDefault(p => p.recipeId == id)?.experience ?? 0;

        private const float CardHeight = 338, Gap = 26;

        private void AddCard(RecipeTableRow recipe, bool owned, int index)
        {
            Passed.TryGetValue(recipe.id, out int star);
            bool max = star >= recipe.maxStar;
            int required = star == 0 || max ? 0 : recipe.RequiredExpForNextStar(star);
            int exp = Experience(recipe.id);
            var steps = _steps.SelectSteps(recipe.id, max ? star : star + 1);
            bool ready = owned && !max && steps.Length > 0 && exp >= required;
            var card = UIHelper.Panel(_list.content, recipe.id, UIColor.Card);
            var rect = (RectTransform)card.transform;
            rect.pivot = new Vector2(.5f,1);
            UIHelper.SetRect(rect, 0,1,1,1);
            rect.sizeDelta = new Vector2(0, CardHeight);
            rect.anchoredPosition = new Vector2(0, -index * (CardHeight + Gap));
            var button = card.AddComponent<Button>();
            button.targetGraphic = card.GetComponent<Image>();
            button.interactable = ready;
            if (ready) button.onClick.AddListener(() => StartExam(recipe, star, required));

            var parent = card.transform;
            Label(parent, recipe.displayName, 55, UIColor.TextDark, .05f,.67f,.68f,.96f);
            Label(parent, !owned ? "미획득" : star == 0 ? "미개방" : $"★ {star} / {recipe.maxStar}", 34, UIColor.Accent,
                .66f,.68f,.95f,.95f, TextAnchor.MiddleRight);
            Label(parent, string.Join("  →  ", steps.Select(s => s.displayName)), 32, UIColor.TextSub,
                .05f,.40f,.95f,.68f);
            string detail = !owned ? "레시피 획득 후 이용 가능" : max ? "최고 등급" : ready ? $"{steps.Length}단계   ·   합격 {recipe.testScore}점" :
                $"판매 경험치   {exp} / {required}";
            Label(parent, detail, 32, UIColor.TextDark, .05f,.08f,.57f,.35f);
            var action = UIHelper.Panel(parent,"Action",ready ? UIColor.Primary : UIColor.Divider);
            UIHelper.SetRect((RectTransform)action.transform, .59f,.075f,.95f,.35f);
            action.GetComponent<Image>().raycastTarget = false;
            string title = !owned ? "잠김" : max ? "완료" : !ready ? "승급 대기" : star == 0 ? "만들기  ›" : $"★ {star + 1} 승급  ›";
            Label(action.transform, title, 35, UIColor.TextDark, .04f,0,.96f,1,TextAnchor.MiddleCenter);
        }

        private void StartExam(RecipeTableRow recipe, int star, int required)
        {
            if (!_visible || _leaving || Experience(recipe.id) < required) return;
            var request = new CookingRequestData
            {
                RecipeID = recipe.id, CurrentStar = star, TargetStar = star + 1,
                CookingPurpose = star == 0 ? CookingPurpose.Unlock : CookingPurpose.Upgrade
            };
            if (!_owner.TryBegin(request, OnResult))
                _notice.text = "시험 단계와 모델 설정을 확인해 주세요";
        }

        private void OnResult(CookingResult result)
        {
            if (result.IsSuccess) Passed[result.RecipeID] = result.TargetStar;
            Show();
            _notice.text = result.IsSuccess ? $"시험 합격!  ★ {result.TargetStar} 달성" : "레시피를 눌러 다시 도전하세요";
        }

        public void Layout()
        {
            if (_visible) _ui.Layout();
        }

        public void Hide()
        {
            if (!_visible) return;
            _visible = false;
            _page.SetActive(false);
            _ui.Top.gameObject.SetActive(true);
            _ui.Close();
        }

        private void Back()
        {
            if (_leaving) return;
            _leaving = true;
            SceneCtrlManager.Instance.StartLoadScene(SceneName.RestaurantScene);
        }
    }
}
