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
            ShapeRainbow,
            TopPizza
        }

        private static readonly string[] Ratings = { "BAD", "NOT BAD", "OKAY", "GOOD", "PERFECT" };

        // 조리 중에는 입력 안내와 판정만 표시한다.
        [SerializeField] private GameObject panel;
        [SerializeField] private GameObject storeHud;
        [SerializeField] private TextMeshProUGUI title;
        [SerializeField] private TextMeshProUGUI feedback;
        [SerializeField] private TextMeshProUGUI liveRating;
        [SerializeField] private SeolgiStage stage;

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
        private int targetsDone;
        private float traceError;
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
        private float depth;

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
        private float steamSeconds;
        private float steamRemaining;
        private Color batchColor;
        public bool HasBatch => sequence != null;
        public bool IsSteaming => steamRemaining > 0f;
        public int SecondsLeft => Mathf.CeilToInt(steamRemaining);

        public Step NextStep(RiceCakeTable.Row recipe) => HasBatch ? CurrentStep : recipe.Steps[0];

        public void BeginWork(RiceCakeTable.Row recipe)
        {
            if (IsCooking || IsSteaming) return;

            if (!HasBatch)
            {
                sequence = recipe.Steps;
                columns = recipe.PiecesPerBox;
                rows = recipe.BoxesPerTray;
                batchColor = recipe.Tint;
                steamSeconds = recipe.SteamTime;
                stepIndex = 0;
                lowestScore = Ratings.Length - 1;
            }

            IsCooking = true;
            hudWasVisible = storeHud.activeSelf;
            storeHud.SetActive(false);
            stage.Enter(batchColor, CurrentStep);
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
            if (!IsSteaming) return;

            steamRemaining = Mathf.Max(0f, steamRemaining - deltaTime);
            if (!IsSteaming)
            {
                stage.SetSteaming(false);
                stage.Carry(Step.FillSteamer, batchColor);
            }
        }

        public void ClearHands() => stage.ClearHands();

        private void BeginStep()
        {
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
                    title.text = "가루 섞기   ·   왼쪽 버튼을 누르고 그릇 가장자리를 따라 두 바퀴 돌리세요";
                    tool = Vector2.up;
                    rotation = mixingDistance = mixingError = 0f;
                    stage.Mix(tool, 0f, 0f);
                    break;
                case Step.FillSteamer:
                    title.text = "찜기에 넣기   ·   좌우로 움직이며 왼쪽 버튼으로 세 칸의 눈금까지 부으세요";
                    portions = new float[stage.BinCount];
                    flourUsed = 0f;
                    stage.Pour(0f, portions, false, 0f);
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
                case Step.ShapeRainbow:
                case Step.TopPizza:
                    bool rainbow = CurrentStep == Step.ShapeRainbow;
                    title.text = rainbow
                        ? "무지개 그리기   ·   왼쪽 버튼을 누르고 보라색 점을 따라 세 줄을 그리세요"
                        : "피자 토핑   ·   보라색 자리에 맞춰 클릭해 올리브와 페페로니를 놓으세요";
                    targetsDone = 0;
                    traceError = 0f;
                    tool = stage.StartPattern(rainbow);
                    break;
                case Step.Slice:
                    title.text = "자르기   ·   칼을 중심선에 맞추고 왼쪽 버튼을 누른 채 아래로 그으세요";
                    dragging = false;
                    depth = 0f;
                    tool.x = -0.43f;
                    stage.GuideKnife(tool.x, depth);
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
                case Step.ShapeRainbow:
                case Step.TopPizza:
                    Decorate(delta, held, clicked);
                    break;
                case Step.Slice:
                    CutAlongLine(delta, held);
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

        private void CutAlongLine(Vector2 delta, bool held)
        {
            float previousX = tool.x;
            tool.x = Mathf.Clamp(tool.x + delta.x / 195f, -1f, 1f);
            if (!held)
            {
                if (dragging) mistakes++;
                dragging = false;
                cutError = depth = 0f;
            }
            else
            {
                dragging = true;
                float next = Mathf.Clamp01(depth - delta.y / 152f);
                float deviation = (Mathf.Abs(previousX) + Mathf.Abs(tool.x)) * 0.5f;
                cutError += Mathf.Abs(next - depth) * deviation + Mathf.Max(0f, depth - next) * 0.15f;
                depth = next;
            }

            stage.GuideKnife(tool.x, depth);
            float offset = dragging ? cutError : Mathf.Abs(tool.x);
            Report(depth, 4 - mistakes - Mathf.FloorToInt(offset / 0.041f));
        }

        // 추가: 무지개는 경로를 따라 칠하고, 피자는 각 토핑 위치를 한 번씩 맞춘다.
        private void Decorate(Vector2 delta, bool held, bool clicked)
        {
            tool.x = Mathf.Clamp(tool.x + delta.x / 400f, -0.44f, 0.44f);
            tool.y = Mathf.Clamp(tool.y + delta.y / 360f, -0.28f, 0.28f);
            float distance = stage.MovePointer(tool, targetsDone);
            bool rainbow = CurrentStep == Step.ShapeRainbow;
            if (rainbow ? !held : !clicked) return;

            if (distance <= (rainbow ? 0.05f : 0.065f))
            {
                stage.PaintTarget(targetsDone);
                targetsDone++;
            }
            else if (rainbow)
            {
                // 다음 점으로 이동하는 거리는 허용하고 경로를 크게 벗어난 거리만 누적한다.
                if (distance > 0.105f) traceError += delta.magnitude / 400f;
            }
            else
            {
                mistakes++;
            }

            int score = 4 - mistakes - Mathf.FloorToInt(traceError / 0.12f);
            Report((float)targetsDone / stage.TargetCount, score);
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
            feedback.text = Ratings[score];
            resultTime = resultSeconds;
        }

        private void ShowResult(float deltaTime)
        {
            resultTime = Mathf.Max(0f, resultTime - deltaTime);
            if (CurrentStep == Step.Slice)
            {
                float progress = 1f - resultTime / resultSeconds;
                stage.Cut(progress, columns, rows);
            }

            if (resultTime > 0f) return;
            panel.SetActive(false);
            cameraMove = CameraMove.ToPlayer;
            travelTime = 0f;
        }

        private void CompleteWork()
        {
            Step completed = CurrentStep;
            stepIndex++;
            stage.Exit();
            storeHud.SetActive(hudWasVisible);
            IsCooking = false;

            if (stepIndex == sequence.Length)
            {
                Grade = Mathf.Min(lowestScore + 1, Ratings.Length - 1);
                sequence = null;
                stage.Carry(completed, batchColor);
            }
            else if (CurrentStep == Step.Slice && steamSeconds > 0f)
            {
                // 토핑이 있는 설기는 토핑까지 올린 뒤 찐다. 기다리는 동안 매장을 돌아다닐 수 있다.
                steamRemaining = steamSeconds;
                stage.SetSteaming(true);
            }
            else
            {
                stage.Carry(completed, batchColor);
            }
        }

        private void OnDisable()
        {
            if (!IsCooking) return;
            stage.Exit();
            storeHud.SetActive(hudWasVisible);
            IsCooking = false;
            panel.SetActive(false);
            liveRating.transform.parent.gameObject.SetActive(false);
        }
    }
}
