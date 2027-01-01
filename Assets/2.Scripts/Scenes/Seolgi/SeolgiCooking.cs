using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Oisiku
{
    // 추가: 조리 순서, 단계별 판정, 완료 연출을 관리한다. 판매와 재고는 RiceShop이 담당한다.
    public sealed partial class SeolgiCooking : MonoBehaviour
    {
        public enum Step
        {
            GrindMugwort,
            RemoveStems,
            BlendStrawberries,
            MixFlour,
            FillSteamer,
            StackSugar,
            Slice,
            TopPizza,
            Bake,
            // 추가: 공용 메뉴의 공정 표시는 새 단계의 이름을 그대로 사용한다.
            // 추가: 병합 전 단계 순서와 레시피 테이블의 영문 키를 유지한다.
            MakeRedBeanPaste,
            ShapeRiceCake,
            MixWrapperDough,
            BakeWrapper,
            KneadAndFlattenWrapper,
            MixBerryCream,
            AssembleCake
        }

        private static readonly string[] Ratings = { "BAD", "NOT BAD", "OKAY", "GOOD", "PERFECT" };

        // 조리 중에는 입력 안내와 판정만 표시한다.
        [SerializeField] private GameObject panel;
        [SerializeField] private GameObject storeHud;
        [SerializeField] private TextMeshProUGUI title;
        [SerializeField] private TextMeshProUGUI feedback;
        [SerializeField] private TextMeshProUGUI liveRating;
        [SerializeField] private SeolgiStage stage;
        [SerializeField] private IngredientCabinet cabinet;
        [SerializeField] private ChapssalCooking chapssal;

        public void ConnectPantry(RicePantry pantry) => cabinet.ConnectPantry(pantry);
        public bool HasIngredients => cabinet.HasTray;
        public bool SelectingIngredient { get; private set; }

        public IngredientCabinet Cabinet => cabinet;

        public void EnableIngredientCursor()
        {
            Cursor.lockState = CursorLockMode.Confined;
            Cursor.visible = true;
        }

        private void EndSelection()
        {
            SelectingIngredient = false;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        [Header("카메라 전환 시간 (초)")]
        [SerializeField, Min(0.05f)] private float zoomInSeconds = 0.65f;
        [SerializeField, Min(0.05f)] private float zoomOutSeconds = 0.55f;

        private enum CameraMove { None, ToStation, ToPlayer }
        private CameraMove cameraMove;
        private float travelTime;
        private bool cancellingCameraExit;
        private float cancelStartProgress;

        [Header("조작 및 판정")]
        [SerializeField, Min(0.1f)] private float resultSeconds = 1f;
        [SerializeField, Min(0.01f)] private float pointerSensitivity = 0.6f;
        [SerializeField, Min(1f)] private float pourSeconds = 3f;
        [SerializeField, Min(2)] private int millStrokes = 10;
        [SerializeField, Min(1f)] private float blendSeconds = 4f;
        [SerializeField, Min(1f)] private float sugarSpeed = 210f;

        private Step[] sequence;
        private int stepIndex;
        private int lowestScore;
        private RiceCakeTable.Row recipeInProgress;
        private int doughIndex;
        private bool choosingDough;
        private int columns;
        private int rows;
        private float resultTime;
        private bool inputReady;
        private bool hudWasVisible;

        private Vector2 tool;
        private float rotation;
        private float mixingError;
        private float mixingDistance;
        private float[] portions;
        private float flourUsed;
        private int strokes;
        private int mistakes;
        private float heat;
        private float puree;
        private bool cooling;
        private int placed;
        private int sugarScore;
        private float travel;
        private bool dragging;
        private float cutError;
        private float cutProgress;
        private float lastOffset;
        private int completedCuts;
        private int cutPoints;

        public bool IsCooking { get; private set; }
        // ESC로 카메라를 되돌리는 동안에는 일시정지 상태여도 복귀 보간이
        // 멈추지 않도록 StoreKitchen이 unscaledDeltaTime을 사용할 수 있게 한다.
        public bool IsCameraMoving => cameraMove != CameraMove.None;
        public int Grade { get; private set; }
        private Step CurrentStep => sequence[stepIndex];
        private bool HasCurrentStep => sequence != null && sequence.Length > 0 &&
            stepIndex >= 0 && stepIndex < sequence.Length;

        private void Awake()
        {
            if (stage != null) stage.Initialize();
            if (panel) panel.SetActive(false);
            if (liveRating && liveRating.transform.parent)
                liveRating.transform.parent.gameObject.SetActive(false);
        }

        // 한 판의 진행 상태는 작업대에서 나와도 유지한다.
        [Header("피자설기 · 누르고 있는 동안에만 재료 소모")]
        [SerializeField, Min(0.5f)] private float sauceSeconds = 5f;
        [SerializeField, Min(0.01f)] private float brushRadius = 0.092f;
        [SerializeField, Min(0.5f)] private float sprinkleSeconds = 6f;
        [SerializeField, Min(0.01f)] private float cheeseRadius = 0.09f;

        private enum PizzaPhase { Sauce, Toppings, Cheese }
        private float steamSeconds;
        private float steamRemaining;
        private Color batchColor;
        public bool HasBatch => sequence != null;
        public bool IsSteaming => steamRemaining > 0f;
        public int SecondsLeft => Mathf.CeilToInt(steamRemaining);

        public Step NextStep(RiceCakeTable.Row recipe)
        {
            if (HasCurrentStep) return CurrentStep;
            // ESC/재료 선택 취소 직후에도 Required가 임시로 조회될 수 있다.
            // 테이블이 아직 연결되지 않은 프레임에 Steps[0]을 직접 읽으면
            // IndexOutOfRangeException으로 상호작용 전체가 멈춘다.
            if (recipe != null && recipe.Steps != null && recipe.Steps.Length > 0)
                return recipe.Steps[0];
            return Step.MixFlour;
        }

        public void BeginWork(RiceCakeTable.Row recipe)
        {
            if (recipe == null || recipe.Steps == null || recipe.Steps.Length == 0) return;
            if (IsCooking || IsSteaming || (!HasBatch && !HasIngredients)) return;

            if (!HasBatch)
            {
                recipeInProgress = recipe;
                stage.SetRecipe(recipe);
                sequence = recipe.Steps;
                if (sequence[sequence.Length - 1] is Step.ShapeRiceCake or Step.AssembleCake)
                    chapssal?.ReserveFilling(recipe, cabinet);
                columns = recipe.PiecesPerBox;
                rows = recipe.BoxesPerTray;
                batchColor = recipe.Tint;
                steamSeconds = recipe.SteamTime;
                bakeSeconds = recipe.BakeTime;
                stepIndex = 0;
                lowestScore = Ratings.Length - 1;
            }

            IsCooking = true;
            hudWasVisible = storeHud && storeHud.activeSelf;
            // 요리 중에도 authored HUD(좌상단 레시피/단계, 우상단 재화)는 유지한다.
            // 예전에는 StoreUI 전체를 꺼서 새 단계 HUD 대신 구형 중앙 안내 패널만 남았다.
            cabinet.HideTray();
            doughIndex = 0;
            if (stage == null || !stage.Enter(batchColor, WrapperCamera(CurrentStep)))
            {
                IsCooking = false;
                sequence = null;
                Debug.LogError("[SeolgiCooking] 조리 스테이지를 시작할 수 없습니다. 카메라/작업대 연결을 확인하세요.", this);
                return;
            }
            if (LayeredStep) PrepareDough();
            cameraMove = CameraMove.ToStation;
            cancellingCameraExit = false;
            travelTime = 0f;
            BeginStep();
        }

        // 왕복 이동이 끝날 때까지 IsCooking을 유지해 플레이어 이동과 조리 입력을 막는다.
        private void MoveCamera(float deltaTime)
        {
            bool entering = cameraMove == CameraMove.ToStation;
            float duration = entering ? zoomInSeconds : zoomOutSeconds;
            travelTime += deltaTime;
            float progress = Mathf.Clamp01(travelTime / Mathf.Max(0.05f, duration));
            stage.SetCameraProgress(entering
                ? progress
                : Mathf.Lerp(cancelStartProgress, 0f, progress));
            if (progress < 1f) return;

            cameraMove = CameraMove.None;
            if (entering)
            {
                inputReady = !(Mouse.current?.leftButton.isPressed ?? false);
                // 추가: 찹쌀피, 케이크, 과일 빚기의 드래그 입력을 활성화한다.
                if (IsWrapperStep || IsCakeStep || (CurrentStep == Step.ShapeRiceCake && chapssal.IsFruitShaping) ||
                    (CurrentStep == Step.MixFlour && cabinet.HasTray) || choosingDough ||
                    CurrentStep == Step.MakeRedBeanPaste || (CurrentStep == Step.Slice && CutCount > 0))
                {
                    SelectingIngredient = true;
                    EnableIngredientCursor();
                }
                // 구형 중앙 설명 패널은 발표 HUD에서 사용하지 않는다.
                // 단계 아이콘 띠와 대상별 상호작용 카드가 유일한 안내 UI다.
                if (panel) panel.SetActive(false);
                if (liveRating && liveRating.transform.parent)
                    liveRating.transform.parent.gameObject.SetActive(false);
            }
            else
            {
                if (cancellingCameraExit) CompleteCancel();
                else CompleteWork();
            }
        }

        public void WaitForSteam(float deltaTime)
        {
            if (IsSteaming)
            {
                steamRemaining = Mathf.Max(0f, steamRemaining - deltaTime);
                if (IsSteaming) return;

                stage.SetSteaming(false);
                stage.Carry(Step.FillSteamer, batchColor);
            }

            if (!HasCurrentStep || CurrentStep != Step.MakeRedBeanPaste) return;
            chapssal.ShowStoveHint(true);
        }

        public void ClearHands() => stage.ClearHands();
        public void ApplyLayers(Renderer piece, RiceCakeTable.Row menu) => stage.ApplyLayers(piece, menu);

        private void BeginStep()
        {
            choosingDough = LayeredStep && CurrentStep == Step.FillSteamer;
            stage.Show(CurrentStep);
            inputReady = !(Mouse.current?.leftButton.isPressed ?? false);
            mistakes = 0;
            resultTime = 0f;
            tool = Vector2.zero;
            feedback.text = string.Empty;
            liveRating.text = "준비";

            // 추가: 메뉴별 공정은 전용 작업대에서 시작한다.
            if (IsWrapperStep)
            {
                BeginWrapper();
                return;
            }
            if (IsCakeStep)
            {
                BeginCake();
                return;
            }

            switch (CurrentStep)
            {
                case Step.MixFlour:
                    if (cabinet.HasTray)
                    {
                        cabinet.ArrangeAtBasin();
                        title.text = LayeredStep ? $"{DoughLabel}   ·   계량된 재료를 클릭하세요" : "다라이 양옆의 재료를 하나씩 클릭하세요";
                        liveRating.text = cabinet.Progress;
                        break;
                    }
                    title.text = LayeredStep
                        ? $"{DoughLabel}   ·   왼쪽 버튼을 누르고 두 바퀴 섞으세요"
                        : "가루 섞기   ·   왼쪽 버튼을 누르고 그릇 가장자리를 따라 두 바퀴 돌리세요";
                    tool = Vector2.up;
                    rotation = mixingDistance = mixingError = 0f;
                    stage.Mix(tool, 0f, 0f);
                    break;
                case Step.FillSteamer:
                    title.text = LayeredStep
                        ? $"{doughIndex + 1}층   ·   찜기 뒤쪽의 {recipeInProgress.Doughs[doughIndex].Name} 그릇을 클릭하세요"
                        : "찜기에 넣기   ·   좌우로 움직이며 왼쪽 버튼으로 세 칸의 눈금까지 부으세요";
                    portions = new float[stage.BinCount];
                    flourUsed = 0f;
                    stage.Pour(0f, portions, false, 0f);
                    if (choosingDough) stage.WaitForDough();
                    break;
                case Step.GrindMugwort:
                    strokes = 0;
                    UpdateMill();
                    break;
                case Step.RemoveStems:
                    title.text = "꼭지 따기   ·   집게 끝을 초록색 꼭지에 맞춰 클릭하세요";
                    stage.ResetBerries();
                    break;
                case Step.BlendStrawberries:
                    title.text = "딸기 갈기   ·   왼쪽 버튼을 누르고 주황불이 켜지면 놓아서 식히세요";
                    puree = heat = 0f;
                    cooling = false;
                    stage.Blend(0f, false, 0f, 0f, false);
                    break;
                case Step.StackSugar:
                    title.text = "각설탕 쌓기   ·   아래 블록에 맞춰 클릭하세요";
                    placed = sugarScore = 0;
                    travel = 0f;
                    stage.ResetSugar();
                    break;
                case Step.TopPizza:
                    pizzaPhase = PizzaPhase.Sauce;
                    spreadTime = 0f;
                    stage.BeginSauce();
                    stage.Brush(tool, tool, brushRadius, false);
                    title.text = "토마토소스   ·   왼쪽 버튼을 누르고 빈 곳을 따라 골고루 펴 바르세요";
                    ShowCoverage("소스", 1f);
                    break;
                case Step.Bake:
                    BeginOven();
                    break;
                case Step.MakeRedBeanPaste:
                    chapssal.BeginPaste(title, liveRating);
                    break;
                case Step.ShapeRiceCake:
                    chapssal.BeginShaping(title, liveRating);
                    break;
                case Step.Slice:
                    completedCuts = cutPoints = 0;
                    if (CutCount == 0)
                    {
                        FinishStep(4);
                        break;
                    }
                    PrepareCut();
                    liveRating.text = "한 줄씩 자르세요";
                    break;
            }
        }

        public void Tick(float deltaTime, bool clicked)
        {
            if (!IsCooking) return;
            if (cameraMove != CameraMove.None)
            {
                MoveCamera(deltaTime);
                return;
            }
            if (resultTime > 0f)
            {
                ShowResult(deltaTime);
                return;
            }

            var mouse = Mouse.current;
            if (mouse == null) return;
            bool held = mouse.leftButton.isPressed;
            if (!inputReady)
            {
                inputReady = !held;
                return;
            }

            if (choosingDough)
            {
                if (!clicked) return;
                if (!stage.PickDough(mouse.position.ReadValue(), doughIndex))
                {
                    liveRating.text = $"{recipeInProgress.Doughs[doughIndex].Name} 차례입니다";
                    return;
                }

                choosingDough = false;
                EndSelection();
                inputReady = false;
                title.text = $"{DoughLabel}   ·   좌우로 움직이며 왼쪽 버튼으로 세 칸에 고르게 부으세요";
                liveRating.text = $"{doughIndex + 1}층 채우기";
                return;
            }

            // 추가: 재료를 전부 담은 뒤에만 기존 섞기 판정과 회전 입력을 시작한다.
            if (SelectingIngredient && CurrentStep == Step.MixFlour)
            {
                bool ready = cabinet.TickPour(deltaTime, mouse.position.ReadValue(), clicked, out string hint);
                title.text = LayeredStep ? $"{DoughLabel}   ·   {hint}" : hint;
                liveRating.text = cabinet.Progress;
                if (ready)
                {
                    EndSelection();
                    BeginStep();
                }
                return;
            }

            if (IsWrapperStep)
            {
                TickWrapper(deltaTime, mouse.position.ReadValue(), clicked, held);
                return;
            }
            if (IsCakeStep)
            {
                TickCake(deltaTime, mouse.position.ReadValue(), clicked, held);
                return;
            }
            Vector2 delta = mouse.delta.ReadValue() * pointerSensitivity;
            switch (CurrentStep)
            {
                case Step.MixFlour:
                    if (held) MixFlour(delta);
                    break;
                case Step.FillSteamer:
                    FillSteamer(deltaTime, delta.x, held);
                    break;
                case Step.GrindMugwort:
                    GrindMugwort();
                    break;
                case Step.RemoveStems:
                    RemoveStems(delta, clicked);
                    break;
                case Step.BlendStrawberries:
                    BlendStrawberries(deltaTime, held);
                    break;
                case Step.StackSugar:
                    MoveSugar(deltaTime, clicked);
                    break;
                case Step.TopPizza:
                    if (pizzaPhase == PizzaPhase.Toppings)
                        PlaceTopping(mouse.position.ReadValue(), clicked, mouse.rightButton.wasPressedThisFrame);
                    else SpreadPizza(delta, deltaTime, held);
                    break;
                case Step.Bake:
                    TickOven(deltaTime, clicked);
                    break;
                case Step.MakeRedBeanPaste:
                    if (chapssal.TickPaste(deltaTime, mouse.position.ReadValue(), clicked, held, out int pasteScore))
                    {
                        EndSelection();
                        FinishStep(pasteScore);
                    }
                    break;
                case Step.ShapeRiceCake:
                    // 추가: 과일을 감싼 뒤 단면을 확인하고 마무리한다.
                    if (chapssal.IsFruitShaping)
                    {
                        if (chapssal.DragFruitChapssal(mouse.position.ReadValue(), clicked, held))
                        {
                            EndSelection();
                            FinishStep(4);
                        }
                        break;
                    }
                    bool tap = clicked || Keyboard.current?.spaceKey.wasPressedThisFrame == true;
                    if (chapssal.TickShaping(deltaTime, tap, out int rhythmScore)) FinishStep(rhythmScore);
                    break;
                case Step.Slice:
                    CutAlongLine(mouse.position.ReadValue(), clicked, held);
                    break;
            }
        }

        // 추가: 현재까지의 실수로 예상 판정을 표시하고 완료 시 같은 값으로 확정한다.
        private void Report(float progress, int score, string hint = "")
        {
            score = Mathf.Clamp(score, 0, Ratings.Length - 1);
            if (progress >= 1f)
            {
                FinishStep(score);
                return;
            }

            string color = score >= 3 ? "#98F3BD" : score == 2 ? "#FFDB83" : "#FF938B";
            liveRating.text = $"{Mathf.FloorToInt(progress * 100)}%   ·   예상 <color={color}>{Ratings[score]}</color>   {hint}";
        }

        private void FinishStep(int score)
        {
            score = Mathf.Clamp(score, 0, Ratings.Length - 1);
            lowestScore = Mathf.Min(lowestScore, score);
            if (liveRating && liveRating.transform.parent)
                liveRating.transform.parent.gameObject.SetActive(false);
            title.text = string.Empty;
            feedback.text = LayeredStep ? $"{DoughLabel}   {Ratings[score]}" : Ratings[score];
            if (LayeredStep && CurrentStep == Step.MixFlour) stage.StoreDough(doughIndex);
            resultTime = resultSeconds;
        }

        private void ShowResult(float deltaTime)
        {
            resultTime = Mathf.Max(0f, resultTime - deltaTime);
            if (CurrentStep == Step.TopPizza)
                stage.UpdateCheese(tool, droppedCheese, deltaTime);
            if (resultTime > 0f || StartNextDough()) return;
            if (CurrentStep == Step.RemoveStems) stage.HideBerries();
            panel.SetActive(false);
            cameraMove = CameraMove.ToPlayer;
            travelTime = 0f;
        }

        private void CompleteWork()
        {
            Step completed = CurrentStep;
            stepIndex++;
            stage.Exit();
            if (IsWrapperStage(completed)) EndWrapper();
            if (IsCakeStage(completed)) EndCake();
            if (completed == Step.MixFlour) cabinet.EmptyBowl();
            if (completed == Step.ShapeRiceCake) chapssal.EndShaping();
            if (storeHud) storeHud.SetActive(hudWasVisible);
            IsCooking = false;

            if (stepIndex == sequence.Length)
            {
                cabinet.FinishBatch();
                Grade = Mathf.Min(lowestScore + 1, Ratings.Length - 1);
                sequence = null;
                stage.Carry(IsWrapperStage(completed) ? Step.MixFlour : completed, batchColor);
            }
            else if (steamSeconds > 0f && (CurrentStep == Step.MakeRedBeanPaste || CurrentStep == Step.TopPizza ||
                     (CurrentStep == Step.Slice && completed != Step.Bake)))
            {
                // 피자설기는 토핑 전에 찌고, 오븐에서 나온 뒤에는 다시 찌지 않는다.
                steamRemaining = steamSeconds;
                stage.SetSteaming(true);
            }
            else if (cabinet.HasTray)
            {
                cabinet.ShowTray();
            }
            else
            {
                stage.Carry(IsWrapperStage(completed) ? Step.MixFlour : completed, batchColor);
            }
        }

        // ESC cancels the current interaction without completing the step.
        // The current batch/step is retained so leaving the cooking camera does
        // not corrupt the recipe; the player can resume the same step later.
        public void CancelCooking()
        {
            if (!IsCooking) return;
            // 절단선을 모두 끝낸 뒤 ESC를 누르면, 아직 꽃 장식/우클릭
            // 마무리만 남은 상태라도 이미 완성된 떡을 취소해서는 안 된다.
            // 기존에는 이 경로가 바로 취소되어 stage.Carry가 호출되지 않아
            // 화면에서 떡이 사라졌다.
            if (HasCurrentStep && CurrentStep == Step.Slice && completedCuts >= CutCount)
            {
                EndSelection();
                resultTime = 0f;
                CompleteWork();
                return;
            }
            if (SelectingIngredient) EndSelection();
            if (HasCurrentStep && IsWrapperStep) EndWrapper();
            if (HasCurrentStep && IsCakeStep) EndCake();
            choosingDough = false;
            cameraMove = CameraMove.None;
            travelTime = 0f;
            resultTime = 0f;
            chapssal?.ShowStoveHint(false);
            HideCookingGauge();
            if (CurrentStep == Step.MakeRedBeanPaste) chapssal?.ResetStove();
            if (CurrentStep == Step.ShapeRiceCake) chapssal?.EndShaping();
            // 현재 카메라 진행률에서 0까지 부드럽게 복귀한다. 작업대 앵커를
            // 기준으로 새 역보간을 시작하면 ESC 순간 화면이 점프할 수 있다.
            cancelStartProgress = stage != null ? stage.CameraProgress : 0f;
            cancellingCameraExit = true;
            cameraMove = CameraMove.ToPlayer;
            travelTime = 0f;
            if (panel) panel.SetActive(false);
            if (liveRating && liveRating.transform.parent)
                liveRating.transform.parent.gameObject.SetActive(false);
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        private void CompleteCancel()
        {
            stage?.Exit();
            if (storeHud) storeHud.SetActive(hudWasVisible);
            IsCooking = false;
            cancellingCameraExit = false;
            cameraMove = CameraMove.None;
        }

        private void OnDestroy()
        {
            stage?.ReleaseSurface();
            chapssal?.Release();
        }

        private bool quitting;

        private void OnApplicationQuit() => quitting = true;

        private void OnDisable()
        {
            if (quitting) return;
            chapssal?.ShowStoveHint(false);
            HideCookingGauge();
            if (!IsCooking) return;
            if (SelectingIngredient) EndSelection();
            if (HasCurrentStep && IsWrapperStep) EndWrapper();
            if (HasCurrentStep && IsCakeStep) EndCake();
            if (CurrentStep == Step.MakeRedBeanPaste) chapssal?.ResetStove();
            if (CurrentStep == Step.ShapeRiceCake) chapssal?.EndShaping();
            if (gameObject.scene.isLoaded) stage.Exit();
            if (storeHud) storeHud.SetActive(hudWasVisible);
            IsCooking = false;
            if (panel) panel.SetActive(false);
            if (liveRating && liveRating.transform.parent)
                liveRating.transform.parent.gameObject.SetActive(false);
        }
    }
}
