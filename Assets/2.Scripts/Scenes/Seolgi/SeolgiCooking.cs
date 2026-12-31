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
            MakeRedBeanPaste,
            ShapeRiceCake,
            // 추가: 기존 카메라 인덱스를 유지하도록 한정선 공정을 끝에 둔다.
            MixWrapperDough,
            BakeWrapper,
            KneadAndFlattenWrapper,
            // 추가: 딸기 크림 혼합과 조각 케이크 조립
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
        public int Grade { get; private set; }
        private Step CurrentStep => sequence[stepIndex];
        private bool HasCurrentStep => sequence != null && sequence.Length > 0 &&
            stepIndex >= 0 && stepIndex < sequence.Length;

        private void Awake()
        {
            stage.Initialize();
            panel.SetActive(false);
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

        public Step NextStep(RiceCakeTable.Row recipe) => HasBatch ? CurrentStep : recipe.Steps[0];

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
                    chapssal.ReserveFilling(recipe, cabinet);
                columns = recipe.PiecesPerBox;
                rows = recipe.BoxesPerTray;
                batchColor = recipe.Tint;
                steamSeconds = recipe.SteamTime;
                bakeSeconds = recipe.BakeTime;
                stepIndex = 0;
                lowestScore = Ratings.Length - 1;
            }

            IsCooking = true;
            // 추가: 씬 병합으로 매장 HUD 연결이 빠져도 조리 진입을 허용한다.
            hudWasVisible = storeHud && storeHud.activeSelf;
            if (storeHud) storeHud.SetActive(false);
            cabinet.HideTray();
            doughIndex = 0;
            // 추가: 한정선 전용 단계는 기존 작업대의 카메라를 공유한다.
            stage.Enter(batchColor, WrapperCamera(CurrentStep));
            if (LayeredStep) PrepareDough();
            cameraMove = CameraMove.ToStation;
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
            stage.SetCameraProgress(entering ? progress : 1f - progress);
            if (progress < 1f) return;

            cameraMove = CameraMove.None;
            if (entering)
            {
                inputReady = !Mouse.current.leftButton.isPressed;
                if (IsCakeStep || IsWrapperStep || (CurrentStep == Step.MixFlour && cabinet.HasTray) || choosingDough ||
                    // 추가: 한정선 빚기 중에 드래그용 커서를 활성화한다.
                    (CurrentStep == Step.ShapeRiceCake && chapssal.IsFruitShaping) ||
                    CurrentStep == Step.MakeRedBeanPaste || (CurrentStep == Step.Slice && CutCount > 0))
                {
                    SelectingIngredient = true;
                    EnableIngredientCursor();
                }
                panel.SetActive(true);
                liveRating.transform.parent.gameObject.SetActive(true);
            }
            else
            {
                CompleteWork();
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

<<<<<<< HEAD
            if (!HasBatch || CurrentStep != Step.MakeRedBeanPaste) return;
            chapssal.ShowStoveHint(true);
=======
            if (!HasCurrentStep || CurrentStep != Step.팥앙금) return;
            mochi.ShowStoveHint(true);
>>>>>>> origin/main
        }

        public void ClearHands() => stage.ClearHands();
        public void ApplyLayers(Renderer piece, RiceCakeTable.Row menu) => stage.ApplyLayers(piece, menu);

        private void BeginStep()
        {
            choosingDough = LayeredStep && CurrentStep == Step.FillSteamer;
            stage.Show(CurrentStep);
            inputReady = !Mouse.current.leftButton.isPressed;
            mistakes = 0;
            resultTime = 0f;
            tool = Vector2.zero;
            feedback.text = string.Empty;
            liveRating.text = "준비";

            // 추가: 한정선의 반죽, 오븐, 성형 동작을 각 작업대에 연결한다.
            if (IsWrapperStep)
            {
                BeginWrapper();
                return;
            }
            // 추가: 크림과 조각 케이크는 기존 작업대의 시점과 입력을 공유한다.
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
                    // 추가: 오븐 시작과 판정은 CookingMethods에서 공유한다.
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
                    // 추가: 한정선은 과일과 반죽을 순서대로 드래그하면 완료한다.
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
                stage.Carry(completed, batchColor);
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
                // 추가: 한정선 반죽은 볼에 담아 오븐과 손질대 사이를 이동한다.
                stage.Carry(IsWrapperStage(completed) ? Step.MixFlour : completed, batchColor);
            }
        }

        // ESC cancels the current interaction without completing the step.
        // The current batch/step is retained so leaving the cooking camera does
        // not corrupt the recipe; the player can resume the same step later.
        public void CancelCooking()
        {
            if (!IsCooking) return;
            if (SelectingIngredient) EndSelection();
            choosingDough = false;
            cameraMove = CameraMove.None;
            travelTime = 0f;
            resultTime = 0f;
            mochi?.ShowStoveHint(false);
            if (CurrentStep == Step.팥앙금) mochi?.ResetStove();
            if (CurrentStep == Step.떡빚기) mochi?.EndShaping();
            stage?.Exit();
            if (storeHud) storeHud.SetActive(hudWasVisible);
            if (panel) panel.SetActive(false);
            if (liveRating && liveRating.transform.parent)
                liveRating.transform.parent.gameObject.SetActive(false);
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            IsCooking = false;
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
            // 추가: 조리 도중 작업대를 벗어나면 공용 게이지도 닫는다.
            HideCookingGauge();
            if (!IsCooking) return;
            if (SelectingIngredient) EndSelection();
            if (IsWrapperStep) EndWrapper();
            if (IsCakeStep) EndCake();
            if (CurrentStep == Step.MakeRedBeanPaste) chapssal.ResetStove();
            if (CurrentStep == Step.ShapeRiceCake) chapssal.EndShaping();
            if (gameObject.scene.isLoaded) stage.Exit();
            if (storeHud) storeHud.SetActive(hudWasVisible);
            IsCooking = false;
            if (panel) panel.SetActive(false);
            if (liveRating && liveRating.transform.parent)
                liveRating.transform.parent.gameObject.SetActive(false);
        }
    }
}
