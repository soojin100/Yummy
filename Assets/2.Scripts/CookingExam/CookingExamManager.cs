// 추가: CookingScene 직접 조리 시험 전용 코드 (기존 매장 시스템과 분리).
using UnityEngine;
using System;
using System.Collections.Generic;

namespace RainbowBridge.CookingExam
{
    [DefaultExecutionOrder(200)]
    public sealed class CookingExamManager : MonoBehaviour
    {
        public CookingUIManager UI;
        public CookingStageView Stage;
    #if UNITY_EDITOR
        public bool EditorTestMode;
        public CookingRequestData EditorRequest = new();
    #endif
        private static CookingRequestData _pending;
        private static Action<CookingResult> _callback;
        private CookingStepTable _steps;
        private CookingMiniGameTable _games;
        private CookingConfigTable _configuration;
        private RecipeTable _recipes;
        private CookingRequestData _request;
        private Action<CookingResult> _complete;
        private RecipeTableRow _recipe;
        private ConfigRow _config;
        private StepRow[] _sequence;
        private readonly List<CookingStepResult> _scores = new();
        private CookingMiniGameBase _game;
        private GameRow[] _plan;
        private bool _running;
        // 추가: 매장 레시피 버튼으로 들어온 경우에는 시험 선택 화면을 먼저 표시한다.
        private RecipeExamMenu _menu;
        public CookingResult Result { get; private set; }
        public event Action<CookingResult> Confirmed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession()
        {
            _pending = null;
            _callback = null;
            RecipeExamProgress.ResetSession();
        }

        // The caller checks sales experience before requesting an exam and owns all persistence.
        public static bool Queue(CookingRequestData request, Action<CookingResult> callback)
        {
            if (_pending != null || request == null || string.IsNullOrWhiteSpace(request.RecipeID)) return false;
            _pending = request.Copy();
            _callback = callback;
            return true;
        }

        private void Start()
        {
            UI.ActionButton.onClick.AddListener(Submit);
            UI.Confirm.onClick.AddListener(Confirm);
            if (_running) return;
            if (_pending != null)
            {
                var request = _pending;
                var callback = _callback;
                _pending = null;
                _callback = null;
                if (TryBegin(request, callback)) return;
                Debug.LogWarning("요리 시험 요청과 테이블을 확인하세요.", this);
            }
    #if UNITY_EDITOR
            else if (EditorTestMode)
            {
                if (TryBegin(EditorRequest)) return;
                Debug.LogWarning("Editor Request의 레시피, 목적, 등급을 확인하세요.", this);
            }
    #endif
            if (!LoadTables()) return;
            _menu = new RecipeExamMenu(this, _configuration.GetData(1), _steps, _recipes);
            _menu.Show();
        }

        // 추가: main의 공용 레시피 테이블과 시험 전용 테이블을 함께 사용한다.
        private bool LoadTables()
        {
            var tables = TableManager.Instance;
            if (!tables.EnsureTable<RecipeTable>() || !tables.EnsureTable<CookingConfigTable>() ||
                !tables.EnsureTable<CookingStepTable>() || !tables.EnsureTable<CookingMiniGameTable>())
                return false;

            _recipes = tables.GetTable<RecipeTable>();
            _configuration = tables.GetTable<CookingConfigTable>();
            _steps = tables.GetTable<CookingStepTable>();
            _games = tables.GetTable<CookingMiniGameTable>();
            return _configuration.GetData(1) != null;
        }

        public bool TryBegin(CookingRequestData request, Action<CookingResult> callback = null) =>
            BeginExam(request, callback, false);

        internal bool BeginFromMenu(CookingRequestData request, Action<CookingResult> callback) =>
            BeginExam(request, callback, true);

        private bool BeginExam(CookingRequestData request, Action<CookingResult> callback, bool fromMenu)
        {
            if (_running || request == null || string.IsNullOrWhiteSpace(request.RecipeID)) return false;
            if (!LoadTables()) return false;
            var recipe = _recipes.Get(request.RecipeID);
            if (recipe == null || request.CurrentStar < 0 || request.CurrentStar >= recipe.maxStar ||
                request.TargetStar != request.CurrentStar + 1 ||
                request.CookingPurpose != (request.CurrentStar == 0 ? CookingPurpose.Unlock : CookingPurpose.Upgrade))
                return false;
            _config = _configuration.GetData(1);
            _sequence = _steps.SelectSteps(request.RecipeID, request.TargetStar);
            if (_config == null || _sequence.Length == 0 || _config.transitionSeconds <= 0) return false;
            _plan = new GameRow[_sequence.Length];
            for (int i = 0; i < _sequence.Length; i++)
            {
                var step = _sequence[i];
                var game = _games.GetData(step.miniGameId)?.ForStep(step);
                if (game == null || step.weight <= 0 || game.duration <= 0 || game.tolerance <= 0 ||
                    game.requiredCount <= 0 || game.inputRate <= 0 ||
                    (game.Kind != GameKind.Placement && game.targetValue <= 0) ||
                    ((game.Kind == GameKind.Placement || game.Kind == GameKind.Shaping) && game.dropRadius <= 0) ||
                    !Stage.Has(game.toolPrefabKey) || !Stage.HasIngredient(game) ||
                    !Stage.Has(game.finishedPrefabKey) || !Stage.Rig.Points.Find(game.cameraPoint)) return false;
                _plan[i] = game;
            }
            _menu?.Hide();
            _running = true;
            _request = request.Copy();
            _recipe = recipe;
            _complete = callback;
            Result = null;
            _scores.Clear();
            Stage.gameObject.SetActive(true);
            Stage.Rig.Capture();
            UI.Open();
            UI.RecipeName.text = recipe.displayName;
            UI.Stars.text = $"현재 ★ {request.CurrentStar}     →     목표 ★ {request.TargetStar}";
            StartCoroutine(Play(fromMenu));
            return true;
        }

        private void LateUpdate()
        {
            if (!_running)
            {
                _menu?.Layout();
                return;
            }
            var viewport = UI.Layout();
            if (Result != null)
            {
                float top = viewport.yMax;
                viewport.yMin = UI.Safe.anchorMin.y + (UI.Safe.anchorMax.y - UI.Safe.anchorMin.y) * .44f;
                viewport.yMax = top;
            }
            Stage.Rig.Layout(viewport);
        }

        private void Submit()
        {
            if (_game != null && !_game.Done) _game.Finish();
        }

        private System.Collections.IEnumerator Play(bool fromMenu)
        {
            for (int i = 0; i < _sequence.Length; i++)
            {
                var step = _sequence[i];
                var row = _plan[i];
                Stage.Show(row);
                _game = CookingMiniGameBase.Create(row, Stage);
                UI.Step.text = $"{_scores.Count + 1} / {_sequence.Length}    {step.displayName}";
                UI.BeginStep(row);
                UI.Refresh(_game, row);
                UI.Input.Bind(_game, Stage);
                while (!_game.Done)
                {
                    yield return null;
                    _game.Tick(Time.deltaTime);
                    UI.Refresh(_game, row);
                }
                UI.Input.Bind(null, null);
                UI.ActionButton.interactable = false;
                float score = CookingScoreCalculator.Score(_game.Quality, _config);
                _scores.Add(new CookingStepResult { StepID = step.id, DisplayName = step.displayName,
                    Score = score, Weight = step.weight });
                UI.ActionButton.gameObject.SetActive(false);
                if (row.Motion != FinishMotion.None)
                {
                    UI.Instruction.text = step.displayName;
                    yield return Stage.PlayFinish(row.Motion, _config.transitionSeconds);
                }
                // 추가: 연출이 끝난 상태에서 조리 결과를 보여 주고 다음 단계 입력을 차단한다.
                UI.Instruction.text = $"{step.displayName}   {score:0.0}점";
                UI.Meter.text = _scores.Count == _sequence.Length ? "최종 결과로 이동합니다" :
                    $"다음 단계   {_sequence[_scores.Count].displayName}";
                yield return new WaitForSecondsRealtime(_config.resultHoldSeconds);
            }
            float average = CookingScoreCalculator.Average(_scores);
            Result = new CookingResult
            {
                RecipeID = _request.RecipeID, CurrentStar = _request.CurrentStar, TargetStar = _request.TargetStar,
                CookingPurpose = _request.CookingPurpose, IsSuccess = average >= _recipe.testScore,
                FinalScore = average, StepResults = _scores.ToArray()
            };
            // 추가: 매장 시험은 채점 즉시 반영한다. 외부 요청과 에디터 단독 시험은 호출자가 관리한다.
            if (fromMenu && Result.IsSuccess) RecipeExamProgress.Apply(Result);
            Stage.Dish();
            UI.ShowResult(Result, _recipe);
        }

        private void Confirm()
        {
            if (!_running || Result == null) return;
            var result = Result;
            var callback = _complete;
            _complete = null;
            _running = false;
            Stage.Clear();
            Stage.gameObject.SetActive(false);
            Stage.Rig.Restore();
            UI.Close();
            Confirmed?.Invoke(result);
            callback?.Invoke(result);
        }
    }

    // 추가: 매장 기본 개방 및 판매 자동 승급과 별도로 실제 시험을 통과한 등급을 추적한다.
    internal static class RecipeExamProgress
    {
        private static readonly Dictionary<string, int> Passed = new();
        public static void ResetSession() => Passed.Clear();
        public static int Star(string id) => Passed.TryGetValue(id, out var star) ? star : 0;

        public static void Apply(CookingResult result)
        {
            string id = result.RecipeID;
            if (!result.IsSuccess || Star(id) >= result.TargetStar) return;

            var progress = CookingManager.Instance.GetOrCreate(id);
            progress.isUnlocked = true;
            progress.star = Mathf.Max(progress.star, result.TargetStar);
            Passed[id] = result.TargetStar;

            var restaurant = RestaurantManager.Instance;
            if (!restaurant.GetUnlockedRecipes().Contains(id))
                restaurant.UnlockRecipe(id);
        }
    }
}
