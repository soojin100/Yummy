using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace RainbowBridge
{
    public sealed class PrototypeUIController : MonoBehaviour
    {
        private readonly Dictionary<string, GameObject> _panels = new();
        private Text _statusText;
        private Text _logText;
        private Text _cookingText;
        private Text _employeeText;
        private Text _battleText;
        private Text _mergeText;
        private Transform _contentRoot;

        private void Awake()
        {
            BuildCanvas();
            ShowPanel("home");
            RefreshStatus();
            AppendLog("시스템 프로토타입 준비 완료");
        }

        private void BuildCanvas()
        {
            var canvasObject = new GameObject("PrototypeCanvas");
            canvasObject.transform.SetParent(transform, false);
            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvasObject.AddComponent<CanvasScaler>().referenceResolution = new Vector2(720f, 1280f);
            canvasObject.AddComponent<GraphicRaycaster>();

            var eventSystem = FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>();
            if (eventSystem == null)
            {
                var eventObject = new GameObject("EventSystem");
                eventObject.AddComponent<UnityEngine.EventSystems.EventSystem>();
                eventObject.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
            }

            var background = CreatePanel(canvasObject.transform, "Background", new Color(0.08f, 0.1f, 0.14f, 1f));
            Stretch(background.GetComponent<RectTransform>());

            var header = CreatePanel(canvasObject.transform, "Header", new Color(0.12f, 0.16f, 0.23f, 1f));
            SetRect(header.GetComponent<RectTransform>(), 0.03f, 0.88f, 0.97f, 0.98f);
            AddText(header.transform, "RESTAURANT SYSTEM PROTOTYPE", 24, Color.white, TextAnchor.MiddleLeft);

            var status = CreatePanel(canvasObject.transform, "Status", new Color(0.16f, 0.21f, 0.3f, 1f));
            SetRect(status.GetComponent<RectTransform>(), 0.03f, 0.78f, 0.97f, 0.87f);
            _statusText = AddText(status.transform, "", 18, Color.white, TextAnchor.MiddleLeft);

            var nav = CreatePanel(canvasObject.transform, "Navigation", new Color(0.1f, 0.13f, 0.19f, 1f));
            SetRect(nav.GetComponent<RectTransform>(), 0.03f, 0.70f, 0.97f, 0.76f);
            AddActionButtonAt(nav.transform, "운영", () => ShowPanel("home"), 0);
            AddActionButtonAt(nav.transform, "요리", () => ShowPanel("cooking"), 1);
            AddActionButtonAt(nav.transform, "직원", () => ShowPanel("employees"), 2);
            AddActionButtonAt(nav.transform, "전투", () => ShowPanel("battle"), 3);
            AddActionButtonAt(nav.transform, "머지", () => ShowPanel("merge"), 4);

            _contentRoot = canvasObject.transform;
            CreateHomePanel(canvasObject.transform);
            CreateCookingPanel(canvasObject.transform);
            CreateEmployeePanel(canvasObject.transform);
            CreateBattlePanel(canvasObject.transform);
            CreateMergePanel(canvasObject.transform);

            var logPanel = CreatePanel(canvasObject.transform, "Log", new Color(0.06f, 0.08f, 0.11f, 1f));
            SetRect(logPanel.GetComponent<RectTransform>(), 0.03f, 0.04f, 0.97f, 0.25f);
            _logText = AddText(logPanel.transform, "", 16, new Color(0.75f, 0.82f, 0.9f), TextAnchor.UpperLeft);
        }

        private void CreateHomePanel(Transform parent)
        {
            var panel = CreateContentPanel(parent, "home", "식당 운영");
            AddActionButton(panel.transform, "다음 단계", () => { GameManager.Instance?.AdvancePhase(); RefreshStatus(); });
            AddActionButton(panel.transform, "하루 자동 진행", () => { GameManager.Instance?.AutoDay(); RefreshStatus(); });
            AddActionButton(panel.transform, "팬케이크 판매 실행", () => { RestaurantManager.Instance?.ProcessCustomerWave(1); RefreshStatus(); });
            AddActionButton(panel.transform, "손님 웨이브 처리", () => { RestaurantManager.Instance?.ProcessCustomerWave(1); RefreshStatus(); });
        }

        private void CreateEmployeePanel(Transform parent)
        {
            var panel = CreateContentPanel(parent, "employees", "직원 관리");
            AddActionButton(panel.transform, "직원 상태 새로고침", RefreshStatus);
            AddActionButton(panel.transform, "랜덤 직원 고용", () => { EmployeeManager.Instance?.HireRandom(0); RefreshStatus(); });
            _employeeText = AddText(panel.transform, "", 17, Color.white, TextAnchor.UpperLeft);
        }

        private void CreateCookingPanel(Transform parent)
        {
            var panel = CreateContentPanel(parent, "cooking", "요리 테스트·성급");
            AddActionButton(panel.transform, "팬케이크 요리 테스트", () => RunCookingTest("pancake"));
            AddActionButton(panel.transform, "팬케이크 성급 테스트", () => RunStarTest("pancake"));
            _cookingText = AddText(panel.transform, "", 17, Color.white, TextAnchor.UpperLeft);
        }

        private void RunCookingTest(string recipeId)
        {
            var passed = CookingManager.Instance?.CompleteCookingTest(recipeId, 100) == true;
            AppendLog(passed ? $"{recipeId} 요리 테스트 통과" : $"{recipeId} 요리 테스트 실패 또는 데이터 없음");
            RefreshStatus();
        }

        private void RunStarTest(string recipeId)
        {
            var passed = CookingManager.Instance?.CompleteStarTest(recipeId, 100) == true;
            AppendLog(passed ? $"{recipeId} 성급 테스트 통과" : $"{recipeId} 경험치 부족 또는 테스트 실패");
            RefreshStatus();
        }

        private void CreateBattlePanel(Transform parent)
        {
            var panel = CreateContentPanel(parent, "battle", "전투");
            AddActionButton(panel.transform, "전투 씬 열기", OpenBattleScene);
            _battleText = AddText(panel.transform, "BattleScene에서 경비원 3명 vs 빌런 4~5마리 전투를 실행합니다.", 17, Color.white, TextAnchor.UpperLeft);
        }

        private void CreateMergePanel(Transform parent)
        {
            var panel = CreateContentPanel(parent, "merge", "머지·자동화");
            AddActionButton(panel.transform, "전투 보상 받기", () => { MergeManager.Instance?.ProcessBattleRewards(DefineHelper.PrototypeBattleStage); RefreshStatus(); });
            AddActionButton(panel.transform, "기계 생산 틱", () => { MergeManager.Instance?.TickMachines(); RefreshStatus(); });
            _mergeText = AddText(panel.transform, "전투 재료 → 레시피·동물 → 자동화 기계 흐름", 17, Color.white, TextAnchor.UpperLeft);
        }

        private void OpenBattleScene()
        {
            UnityEngine.SceneManagement.SceneManager.LoadScene("BattleScene");
        }

        private void RefreshStatus()
        {
            if (_statusText == null) return;
            var game = GameManager.Instance;
            var restaurant = RestaurantManager.Instance;
            var employees = EmployeeManager.Instance;
            var builder = new StringBuilder();
            builder.Append($"DAY {game?.Day ?? 0}   ");
            builder.Append($"GOLD {game?.Gold ?? 0}   ");
            builder.Append($"PHASE {game?.GetPhaseDisplayName() ?? "-"}   ");
            builder.Append($"REP {restaurant?.Reputation ?? 0}   ");
            builder.Append($"EMP {employees?.Employees.Count ?? 0}/{employees?.MaxEmployees ?? 0}");
            _statusText.text = builder.ToString();

            if (_employeeText != null && employees != null)
            {
                var employeeBuilder = new StringBuilder();
                foreach (var employee in employees.Employees)
                    employeeBuilder.AppendLine($"{employee.displayName} | {employee.role} | Lv.{employee.level} | 스트레스 {employee.stress}");
                _employeeText.text = employeeBuilder.Length > 0 ? employeeBuilder.ToString() : "직원 없음";
            }

            if (_cookingText != null)
            {
                var recipe = CookingManager.Instance?.GetOrCreate("pancake");
                _cookingText.text = recipe == null
                    ? "요리 데이터 없음"
                    : $"팬케이크 | 해금 {recipe.isUnlocked} | ★{recipe.star} | 판매 {recipe.salesCount}회 | 경험치 {recipe.experience} | 성급 테스트 준비 {recipe.starTestReady}";
            }
        }

        private void AppendLog(string message)
        {
            if (_logText == null) return;
            _logText.text = $"• {message}\n" + _logText.text;
        }

        private GameObject CreateContentPanel(Transform parent, string id, string title)
        {
            var panel = CreatePanel(parent, id, new Color(0.12f, 0.16f, 0.23f, 1f));
            SetRect(panel.GetComponent<RectTransform>(), 0.03f, 0.30f, 0.97f, 0.68f);
            AddText(panel.transform, title, 28, Color.white, TextAnchor.UpperLeft);
            _panels[id] = panel;
            UIManager.Instance?.Register(ToUIName(id), panel);
            return panel;
        }

        private GameObject CreatePanel(Transform parent, string name, Color color)
        {
            var objectRoot = new GameObject(name);
            objectRoot.transform.SetParent(parent, false);
            var image = objectRoot.AddComponent<Image>();
            image.color = color;
            return objectRoot;
        }

        private Text AddText(Transform parent, string value, int size, Color color, TextAnchor alignment)
        {
            var textObject = new GameObject("Text");
            textObject.transform.SetParent(parent, false);
            var text = textObject.AddComponent<Text>();
            text.text = value;
            text.font = Resources.GetBuiltinResource<Font>(DefineHelper.DefaultFontResource + ".ttf");
            text.fontSize = size;
            text.color = color;
            text.alignment = alignment;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            Stretch(text.GetComponent<RectTransform>(), 18f);
            return text;
        }

        private void AddActionButton(Transform parent, string label, System.Action action)
        {
            var button = CreateButton(parent, label, parent.childCount);
            button.GetComponent<PrototypeButtonEventTrigger>().Bind(action);
        }

        private void AddActionButtonAt(Transform parent, string label, System.Action action, int index)
        {
            var button = CreateButton(parent, label, index);
            button.GetComponent<PrototypeButtonEventTrigger>().Bind(action);
        }

        private GameObject CreateButton(Transform parent, string label, int index)
        {
            var buttonObject = new GameObject(label);
            buttonObject.transform.SetParent(parent, false);
            buttonObject.AddComponent<Image>().color = new Color(0.25f, 0.48f, 0.78f, 1f);
            var rect = buttonObject.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.04f + (index % 4) * 0.24f, 0.72f - (index / 4) * 0.12f);
            rect.anchorMax = new Vector2(0.26f + (index % 4) * 0.24f, 0.80f - (index / 4) * 0.12f);
            AddText(buttonObject.transform, label, 17, Color.white, TextAnchor.MiddleCenter);
            buttonObject.AddComponent<PrototypeButtonEventTrigger>();
            return buttonObject;
        }

        private void ShowPanel(string id)
        {
            foreach (var panel in _panels.Values) panel.SetActive(false);
            if (_panels.TryGetValue(id, out var selected)) selected.SetActive(true);
            UIManager.Instance?.Open(ToUIName(id));
        }

        private static UIName ToUIName(string id)
        {
            return id switch
            {
                "home" => UIName.Main,
                "cooking" => UIName.Cooking,
                "employees" => UIName.Employees,
                "battle" => UIName.Battle,
                "merge" => UIName.Merge,
                _ => UIName.Log
            };
        }

        private static void SetRect(RectTransform rect, float xMin, float yMin, float xMax, float yMax)
        {
            rect.anchorMin = new Vector2(xMin, yMin);
            rect.anchorMax = new Vector2(xMax, yMax);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static void Stretch(RectTransform rect, float inset = 0f)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(inset, inset);
            rect.offsetMax = new Vector2(-inset, -inset);
        }
    }
}
