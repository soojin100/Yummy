using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RainbowBridge
{
    // 추가: 조리 순서, 단계별 판정, 완료 연출을 관리한다. 판매와 재고는 RiceShop이 담당한다.
    public sealed class SeolgiCooking : MonoBehaviour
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
            팥앙금,
            떡빚기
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
        [SerializeField] private MochiCooking mochi;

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
        private bool LayeredStep => recipeInProgress.IsLayered &&
            (CurrentStep == Step.MixFlour || CurrentStep == Step.FillSteamer);
        private string DoughLabel => $"{doughIndex + 1}/{recipeInProgress.Doughs.Length}  {recipeInProgress.Doughs[doughIndex].Name}";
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
        private PizzaPhase pizzaPhase;
        private float spreadTime;
        private int droppedCheese;
        private int sauceScore;
        private int toppingScore;
        private readonly System.Collections.Generic.List<Vector2> olives = new();
        private readonly System.Collections.Generic.List<Vector2> pepperoni = new();
        private float bakeSeconds;
        private float bakeElapsed;
        private float steamSeconds;
        private float steamRemaining;
        private Color batchColor;
        public bool HasBatch => sequence != null;
        public bool IsSteaming => steamRemaining > 0f;
        public int SecondsLeft => Mathf.CeilToInt(steamRemaining);

        public Step NextStep(RiceCakeTable.Row recipe) => HasBatch ? CurrentStep : recipe.Steps[0];

        public void BeginWork(RiceCakeTable.Row recipe)
        {
            if (IsCooking || IsSteaming || (!HasBatch && !HasIngredients)) return;

            if (!HasBatch)
            {
                recipeInProgress = recipe;
                stage.SetRecipe(recipe);
                sequence = recipe.Steps;
                if (sequence[sequence.Length - 1] == Step.떡빚기)
                    mochi.ReserveFilling(recipe, cabinet);
                columns = recipe.PiecesPerBox;
                rows = recipe.BoxesPerTray;
                batchColor = recipe.Tint;
                steamSeconds = recipe.SteamTime;
                bakeSeconds = recipe.BakeTime;
                stepIndex = 0;
                lowestScore = Ratings.Length - 1;
            }

            IsCooking = true;
            hudWasVisible = storeHud.activeSelf;
            storeHud.SetActive(false);
            cabinet.HideTray();
            doughIndex = 0;
            stage.Enter(batchColor, CurrentStep);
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
                if ((CurrentStep == Step.MixFlour && cabinet.HasTray) || choosingDough ||
                    CurrentStep == Step.팥앙금 || (CurrentStep == Step.Slice && CutCount > 0))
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

            if (!HasBatch || CurrentStep != Step.팥앙금) return;
            mochi.ShowStoveHint(true);
        }

        public void ClearHands() => stage.ClearHands();
        public void ApplyLayers(Renderer piece, RiceCakeTable.Row menu) => stage.ApplyLayers(piece, menu);

        // 추가: 카메라를 유지한 채 한 작업대에서 같은 공정을 반죽별로 진행한다.
        private void PrepareDough()
        {
            if (CurrentStep == Step.MixFlour)
            {
                cabinet.EmptyBowl();
                cabinet.MeasureDough(recipeInProgress, doughIndex);
            }
            stage.PrepareDough(CurrentStep, doughIndex);
        }

        private bool StartNextDough()
        {
            if (!LayeredStep || doughIndex + 1 >= recipeInProgress.Doughs.Length) return false;
            doughIndex++;
            PrepareDough();
            BeginStep();
            if (CurrentStep == Step.MixFlour || choosingDough)
            {
                SelectingIngredient = true;
                EnableIngredientCursor();
            }
            liveRating.transform.parent.gameObject.SetActive(true);
            return true;
        }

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
                    title.text = "오븐 굽기   ·   치즈가 노릇해지고 초록불이 켜지면 클릭해서 꺼내세요";
                    bakeElapsed = 0f;
                    stage.HeatPizza(0f);
                    break;
                case Step.팥앙금:
                    mochi.BeginPaste(title, liveRating);
                    break;
                case Step.떡빚기:
                    mochi.BeginShaping(title, liveRating);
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
                    BakePizza(deltaTime, clicked);
                    break;
                case Step.팥앙금:
                    if (mochi.TickPaste(deltaTime, mouse.position.ReadValue(), clicked, held, out int pasteScore))
                    {
                        EndSelection();
                        FinishStep(pasteScore);
                    }
                    break;
                case Step.떡빚기:
                    bool tap = clicked || Keyboard.current?.spaceKey.wasPressedThisFrame == true;
                    if (mochi.TickShaping(deltaTime, tap, out int rhythmScore)) FinishStep(rhythmScore);
                    break;
                case Step.Slice:
                    CutAlongLine(mouse.position.ReadValue(), clicked, held);
                    break;
            }
        }

        // 그릇 중심을 가로지르면 회전으로 세지 않는다. 반대 방향으로 되돌리면 누적 회전도 줄어든다.
        private void MixFlour(Vector2 delta)
        {
            Vector2 previous = tool;
            tool = Vector2.ClampMagnitude(tool + delta / 100f, 1.16f);
            float distance = Vector2.Distance(previous, tool);
            float radius = ((previous + tool) * 0.5f).magnitude;
            mixingError += Mathf.Abs(radius - 1.04f) * distance;
            mixingDistance += distance;

            float angle = Vector2.SignedAngle(previous, tool);
            if (radius > 0.35f && Mathf.Abs(angle) < 90f) rotation += angle;
            float progress = Mathf.Clamp01(Mathf.Abs(rotation) / 720f);
            stage.Mix(tool, progress, -angle);

            float meanError = mixingError / Mathf.Max(0.01f, mixingDistance);
            Report(progress, 4 - Mathf.FloorToInt(meanError / 0.14f));
        }

        private void FillSteamer(float deltaTime, float horizontal, bool held)
        {
            tool.x = Mathf.Clamp(tool.x + horizontal / 180f, -1f, 1f);
            if (held)
            {
                int bin = stage.NearestBin(tool.x);
                float amount = Mathf.Min(1f - flourUsed, deltaTime / pourSeconds);
                flourUsed += amount;
                portions[bin] += amount;
            }

            stage.Pour(tool.x, portions, held && flourUsed < 1f, flourUsed);


            float excess = 0f;
            foreach (float portion in portions)
                excess += Mathf.Max(0f, portion - 1f / portions.Length);
            Report(flourUsed, 4 - Mathf.FloorToInt(excess / 0.075f));
        }

        private void GrindMugwort()
        {
            bool left = Keyboard.current.aKey.wasPressedThisFrame;
            bool right = Keyboard.current.dKey.wasPressedThisFrame;
            if (left || right)
            {
                bool expectLeft = strokes % 2 == 0;
                if (left == right || left != expectLeft)
                    mistakes++;
                else
                    strokes++;
            }

            UpdateMill();
            Report((float)strokes / millStrokes, 4 - mistakes);
        }

        private void UpdateMill()
        {
            bool expectLeft = strokes % 2 == 0;
            title.text = expectLeft ? "쑥 갈기   ·   A와 D를 번갈아 누르세요   (다음 A)"
                                    : "쑥 갈기   ·   A와 D를 번갈아 누르세요   (다음 D)";
            stage.Grind((float)strokes / millStrokes, expectLeft ? 42f : -42f);
        }

        private void RemoveStems(Vector2 delta, bool clicked)
        {
            tool.x = Mathf.Clamp(tool.x + delta.x / 260f, -1f, 1f);
            tool.y = Mathf.Clamp(tool.y + delta.y / 180f, -1f, 1f);
            stage.MoveTongs(tool);
            if (!clicked) return;

            if (!stage.TryPick()) mistakes++;
            Report(stage.PickedFraction, 4 - mistakes);
        }

        private void BlendStrawberries(float deltaTime, bool held)
        {
            if (held && !cooling)
            {
                puree += deltaTime / blendSeconds;
                heat += deltaTime * 0.66f;
                if (heat >= 1f)
                {
                    heat = 1f;
                    cooling = true;
                    mistakes++;
                }
            }
            else
            {
                heat = Mathf.Max(0f, heat - deltaTime);
                if (heat <= 0f) cooling = false;
            }

            stage.Blend(Mathf.Clamp01(puree), held && !cooling, heat, deltaTime, cooling);
            Report(puree, 4 - mistakes, cooling ? "과열" : heat > 0.72f ? "버튼 놓기" : "");
        }

        private void MoveSugar(float deltaTime, bool clicked)
        {
            travel += deltaTime * sugarSpeed * 0.003f;
            stage.MoveCube(placed, travel);
            if (!clicked)
            {
                float alignment = stage.CubeOverlap(placed);
                int prediction = alignment > 0f
                    ? Mathf.RoundToInt((sugarScore + Mathf.CeilToInt(alignment * 4f)) / (placed + 1f))
                    : Mathf.RoundToInt((float)sugarScore / stage.CubeCount);
                Report((float)placed / stage.CubeCount, prediction, "지금 놓으면");
                return;
            }

            float overlap = stage.PlaceCube(placed);
            if (overlap > 0f)
            {
                sugarScore += Mathf.CeilToInt(overlap * 4f);
                placed++;
                travel = 0f;
                Report((float)placed / stage.CubeCount, Mathf.RoundToInt((float)sugarScore / placed));
                return;
            }

            FinishStep(Mathf.RoundToInt((float)sugarScore / stage.CubeCount));
        }

        // 추가: 한 줄을 끝까지 그어야 다음 줄로 넘어간다. 중단한 줄만 다시 시작한다.
        private int CutCount => columns + rows - 2;
        private bool VerticalCut => completedCuts < columns - 1;

        private void PrepareCut()
        {
            dragging = false;
            cutError = cutProgress = 0f;
            int line = VerticalCut ? completedCuts + 1 : completedCuts - columns + 2;
            int divisions = VerticalCut ? columns : rows;
            stage.SetCutLine(VerticalCut, (float)line / divisions);
            string direction = VerticalCut ? "세로 ↓" : "가로 →";
            title.text = $"자르기 {completedCuts + 1}/{CutCount}   ·   {direction}   초록 점에서 노란 점까지 드래그하세요";
        }

        private void CutAlongLine(Vector2 pointer, bool clicked, bool held)
        {
            if (!stage.TryCutPosition(pointer, out float along, out float distance)) return;
            if (!dragging)
            {
                if (!clicked) return;
                if (Mathf.Abs(along) > 0.09f || Mathf.Abs(distance) > 0.045f)
                {
                    liveRating.text = "초록 점에서 시작하세요";
                    return;
                }
                dragging = true;
                lastOffset = distance;
            }

            // 선에서 멀리 벗어나 다른 칸을 가르거나 중간에 놓으면 진행 중인 칼자국만 지운다.
            if (Mathf.Abs(distance) > 0.067f || along < cutProgress - 0.16f || (!held && along < 0.97f))
            {
                mistakes++;
                PrepareCut();
                liveRating.text = "이 줄만 다시 그어 주세요";
                return;
            }

            float progress = Mathf.Clamp01(along);
            float advance = Mathf.Max(0f, progress - cutProgress);
            cutError += advance * (Mathf.Abs(lastOffset) + Mathf.Abs(distance)) * 0.5f;
            lastOffset = distance;
            cutProgress += advance;
            stage.DrawCut(cutProgress, distance);

            float meanError = cutError / Mathf.Max(0.01f, cutProgress);
            int score = Mathf.Clamp(4 - Mathf.FloorToInt(meanError / 0.011f) - mistakes, 0, 4);
            if (cutProgress < 0.97f)
            {
                liveRating.text = $"{cutProgress:P0}   ·   {Ratings[score]}";
                return;
            }

            cutPoints += score;
            completedCuts++;
            stage.CompleteCut(completedCuts, columns, rows);
            if (completedCuts == CutCount)
            {
                EndSelection();
                FinishStep(Mathf.RoundToInt((float)cutPoints / CutCount));
                return;
            }

            mistakes = 0;
            inputReady = !held;
            PrepareCut();
            liveRating.text = $"{completedCuts}줄 완료   ·   {Ratings[score]}";
        }

        // 추가: 두 재료의 배치 순서는 자유다. 모두 놓은 뒤 치즈 단계로 넘어간다.
        private void BeginToppings()
        {
            olives.Clear();
            pepperoni.Clear();
            pizzaPhase = PizzaPhase.Toppings;
            stage.BeginToppings();
            SelectingIngredient = true;
            EnableIngredientCursor();
            inputReady = false;
            title.text = "왼쪽 클릭 올리브   ·   오른쪽 클릭 페페로니   ·   골고루 놓으세요";
            ShowToppingCounts();
        }

        private void ShowToppingCounts()
        {
            liveRating.text = $"<size=85%>올리브 {stage.OliveCount - olives.Count}개 남음    페페로니 {stage.PepperoniCount - pepperoni.Count}개 남음</size>";
        }

        private void PlaceTopping(Vector2 screen, bool left, bool right)
        {
            if (left == right) return;
            var positions = left ? olives : pepperoni;
            int available = left ? stage.OliveCount : stage.PepperoniCount;
            if (positions.Count >= available) return;
            int placed = olives.Count + pepperoni.Count;
            if (!stage.TryPlaceTopping(screen, left, positions.Count, placed, out Vector2 point)) return;

            positions.Add(point);
            ShowToppingCounts();
            if (olives.Count < stage.OliveCount || pepperoni.Count < stage.PepperoniCount) return;

            toppingScore = CoverageScore(PizzaSurface.Distribution(stage.PizzaSize, olives, pepperoni));
            EndSelection();
            pizzaPhase = PizzaPhase.Cheese;
            spreadTime = 0f;
            droppedCheese = 0;
            tool = Vector2.zero;
            stage.BeginCheese();
            stage.UpdateCheese(tool, 0, 0f);
            title.text = "치즈   ·   왼쪽 버튼을 누르고 움직여 빈 곳에 뿌리세요. 놓으면 멈춥니다";
            liveRating.text = $"소스 {Ratings[sauceScore]}   ·   토핑 {Ratings[toppingScore]}";
            inputReady = false;
        }

        // 추가: 소스와 치즈 모두 실제 도구 위치를 사용하며, 버튼을 놓고 위치를 바꿀 수 있다.
        private void SpreadPizza(Vector2 delta, float deltaTime, bool held)
        {
            bool sauce = pizzaPhase == PizzaPhase.Sauce;
            Vector2 previous = tool;
            Vector2 limit = stage.PizzaSize * 0.5f - Vector2.one * (sauce ? 0.01f : 0.06f);
            tool.x = Mathf.Clamp(tool.x + delta.x / 400f, -limit.x, limit.x);
            tool.y = Mathf.Clamp(tool.y + delta.y / 360f, -limit.y, limit.y);

            float duration = sauce ? sauceSeconds : sprinkleSeconds;
            float before = spreadTime;
            if (held) spreadTime = Mathf.Min(duration, spreadTime + deltaTime);
            float used = spreadTime / duration;
            if (sauce)
            {
                stage.Brush(previous, tool, brushRadius, held);
                if (!held) return;
                ShowCoverage("소스", 1f - used);
                if (used < 1f && stage.Coverage < 0.99f) return;

                sauceScore = CoverageScore(stage.Coverage);
                BeginToppings();
                return;
            }

            // 프레임 속도와 무관하게 같은 간격으로 치즈를 떨어뜨린다.
            int count = stage.CheeseCount;
            int due = Mathf.FloorToInt(used * count);
            while (droppedCheese < due)
            {
                float dropTime = (droppedCheese + 1f) * duration / count;
                float fraction = Mathf.InverseLerp(before, spreadTime, dropTime);
                stage.DropCheese(droppedCheese, Vector2.Lerp(previous, tool, fraction), cheeseRadius);
                droppedCheese++;
            }
            stage.UpdateCheese(tool, droppedCheese, deltaTime);
            if (!held) return;
            ShowCoverage("치즈", 1f - used);
            if (droppedCheese < count) return;

            // 소스, 토핑, 치즈 중 가장 낮은 판정을 피자 공정 점수로 사용한다.
            int score = Mathf.Min(sauceScore, CoverageScore(stage.Coverage));
            FinishStep(Mathf.Min(score, toppingScore));
        }

        private void ShowCoverage(string name, float remaining)
        {
            liveRating.text = $"{name} 잔량 {remaining:P0}   ·   덮은 면적 {stage.Coverage:P0}";
        }

        private static int CoverageScore(float coverage)
        {
            if (coverage >= 0.88f) return 4;
            if (coverage >= 0.73f) return 3;
            if (coverage >= 0.55f) return 2;
            if (coverage >= 0.35f) return 1;
            return 0;
        }

        private void BakePizza(float deltaTime, bool clicked)
        {
            bakeElapsed += deltaTime;
            float progress = bakeElapsed / bakeSeconds;
            stage.HeatPizza(progress);
            float error = Mathf.Abs(progress - 1f);
            int score = Mathf.Clamp(4 - Mathf.FloorToInt(error / 0.1f), 0, 4);
            string hint = progress <= 0.9f ? "굽는 중" : progress < 1.1f ? "지금 꺼내기" : "너무 익었어요";
            liveRating.text = $"{hint}   ·   {Ratings[score]}";
            if (clicked || progress >= 1.5f) FinishStep(score);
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
            if (completed == Step.MixFlour) cabinet.EmptyBowl();
            if (completed == Step.떡빚기) mochi.EndShaping();
            storeHud.SetActive(hudWasVisible);
            IsCooking = false;

            if (stepIndex == sequence.Length)
            {
                cabinet.FinishBatch();
                Grade = Mathf.Min(lowestScore + 1, Ratings.Length - 1);
                sequence = null;
                stage.Carry(completed, batchColor);
            }
            else if (steamSeconds > 0f && (CurrentStep == Step.팥앙금 || CurrentStep == Step.TopPizza ||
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
                stage.Carry(completed, batchColor);
            }
        }

        private void OnDestroy()
        {
            stage?.ReleaseSurface();
            mochi?.Release();
        }

        private bool quitting;

        private void OnApplicationQuit() => quitting = true;

        private void OnDisable()
        {
            if (quitting) return;
            mochi?.ShowStoveHint(false);
            if (!IsCooking) return;
            if (SelectingIngredient) EndSelection();
            if (CurrentStep == Step.팥앙금) mochi.ResetStove();
            if (CurrentStep == Step.떡빚기) mochi.EndShaping();
            if (gameObject.scene.isLoaded) stage.Exit();
            if (storeHud) storeHud.SetActive(hudWasVisible);
            IsCooking = false;
            if (panel) panel.SetActive(false);
            if (liveRating && liveRating.transform.parent)
                liveRating.transform.parent.gameObject.SetActive(false);
        }
    }
}
