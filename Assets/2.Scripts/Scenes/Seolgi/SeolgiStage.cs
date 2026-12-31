using UnityEngine;

namespace Oisiku
{
    // 추가: 조리 상태를 작업대의 도구와 재료에 반영한다. 점수와 입력은 SeolgiCooking에서 관리한다.
    [System.Serializable]
    public sealed partial class SeolgiStage
    {
        [Header("작업대 시점")]
        [SerializeField] private Transform playerCamera;
        [Tooltip("조리 시 줄어드는 수직 시야각입니다. 0이면 앵커까지 이동만 합니다.")]
        [SerializeField, Range(0f, 12f)] private float zoomDegrees = 3f;
        [SerializeField, Min(0f)] private float cameraLift = 0.12f;
        [Tooltip("조리 단계 순서대로 작업대 아래 Camera Anchor를 연결합니다.")]
        [SerializeField] private Transform[] cameraAnchors;
        [SerializeField] private GameObject steamLid;
        [SerializeField] private GameObject[] carriedItems;
        [SerializeField] private Renderer[] carriedFood;
        [SerializeField] private GameObject cutGuide;
        [SerializeField] private Transform cutStart;
        [SerializeField] private Transform cutEnd;
        [SerializeField] private Transform[] cutMarks;
        [SerializeField] private GameObject[] stepModels;
        [SerializeField] private Renderer[] flourSurfaces;

        [Header("가루 섞기")]
        [SerializeField] private Transform spatula;
        [SerializeField] private Transform flourSwirl;
        [SerializeField] private Transform flourClumps;

        [Header("찜기")]
        [SerializeField] private Transform ladle;
        [SerializeField] private Transform stream;
        [SerializeField] private Transform[] piles;

        [Header("분쇄기")]
        [SerializeField] private Transform crank;
        [SerializeField] private Transform leaves;
        [SerializeField] private Transform powder;

        [Header("딸기")]
        [SerializeField] private Transform tongs;
        // 추가: 손질용 딸기만 묶어 도마와 카메라는 항상 유지한다.
        [SerializeField] private GameObject prepStrawberries;
        [SerializeField] private GameObject[] caps;
        [SerializeField] private Transform rotor;
        [SerializeField] private Transform chunks;
        [SerializeField] private Transform juice;
        [SerializeField] private GameObject heatLight;

        [Header("양념과 자르기")]
        [SerializeField] private Transform[] sugar;
        [SerializeField] private Transform knife;
        [SerializeField] private GameObject slab;
        [SerializeField] private Transform[] pieces;

        [SerializeField] private Transform sugarBase;
        [SerializeField] private Transform scoopContents;
        [SerializeField] private Renderer warningLamp;

        public int CubeCount => sugar.Length;
        public int BinCount => piles.Length;
        public float PickedFraction
        {
            get
            {
                int total = 0;
                int picked = 0;
                foreach (GameObject cap in caps)
                {
                    if (!cap) continue;
                    total++;
                    if (!cap.activeSelf) picked++;
                }
                return total == 0 ? 0f : (float)picked / total;
            }
        }

        [Header("삼색 반죽과 찜기")]
        [SerializeField] private Transform[] upperPiles;
        [SerializeField] private Transform doughTray;
        [SerializeField] private Transform doughRest;
        [SerializeField] private Transform carryAnchor;
        [SerializeField] private Transform steamerRest;
        [SerializeField] private GameObject steamerFront;
        [SerializeField] private Transform[] fillMarks;
        [SerializeField] private Renderer[] doughPortions;
        private RiceCakeTable.Row recipe;
        private int layer;
        private readonly LayeredCakeView cakeView = new();
        [SerializeField] private GameObject pizzaBoard;
        [SerializeField] private Renderer[] toppings;
        [SerializeField] private Transform pointer;
        [SerializeField] private Renderer sauce;
        [SerializeField] private Renderer sauceLayer;
        [SerializeField] private Transform sauceBrush;
        private PizzaSurface surfaceMap;
        public int CheeseCount => cheeseShreds.Length;
        public float Coverage => surfaceMap.Coverage;
        public Vector2 PizzaSize => new Vector2(sauceLayer.transform.localScale.x, sauceLayer.transform.localScale.y);
        [Header("피자설기 · 치즈와 오븐")]
        [SerializeField] private Renderer[] cheeseShreds;
        [SerializeField] private Transform ovenRack;
        [SerializeField] private Renderer ovenLamp;
        private Transform toppingStation;
        private bool baked;
        public int OliveCount => (toppings.Length + 1) / 2;
        public int PepperoniCount => toppings.Length / 2;

        // Unity가 씬을 역직렬화할 때는 네이티브 리소스를 생성하지 않는다.
        [System.NonSerialized] private MaterialPropertyBlock lampColor;

        public void Initialize()
        {
            lampColor ??= new MaterialPropertyBlock();
            if (!toppingStation) toppingStation = pizzaBoard.transform.parent;
        }
        private Vector3 savedPosition;
        private Quaternion savedRotation;
        private Vector3 savedWorldPosition;
        private Quaternion savedWorldRotation;
        private Transform activeAnchor;
        private Camera view;
        private float savedFieldOfView;
        private Vector3 knifeRest;
        private Quaternion knifeRotation;
        private bool knifeVisible;
        private bool inUse;
        public float CameraProgress { get; private set; }
        private float spin;
        private int currentMark;
        private Vector3 knifeScale;

        Transform ResolveCameraAnchor(int index)
        {
            if(cameraAnchors == null || cameraAnchors.Length == 0) return null;
            if(index >= 0 && index < cameraAnchors.Length && cameraAnchors[index])
                return cameraAnchors[index];
            // 레시피 단계가 앵커 배열보다 많을 수 있다. 새 좌표를 하드코딩하지
            // 않고 현재 씬에 저작된 가장 가까운 앵커를 재사용한다.
            int start=Mathf.Clamp(index,0,cameraAnchors.Length-1);
            for(int distance=0; distance<cameraAnchors.Length; distance++)
            {
                int left=start-distance;
                if(left>=0 && cameraAnchors[left]) return cameraAnchors[left];
                int right=start+distance;
                if(right<cameraAnchors.Length && cameraAnchors[right]) return cameraAnchors[right];
            }
            return null;
        }

        // 카메라 위치와 회전은 설비별 자식 Transform에서만 읽는다.
        public bool Enter(Color color, SeolgiCooking.Step step)
        {
            ClearHands();
            if(!playerCamera)
            {
                var fallback=Camera.main;
                if(fallback) playerCamera=fallback.transform;
            }
            if(!playerCamera)
            {
                Debug.LogError("[SeolgiStage] 조리 카메라가 연결되지 않았습니다.");
                inUse=false;
                return false;
            }
            activeAnchor = ResolveCameraAnchor((int)step);
            view = playerCamera.GetComponent<Camera>();
            if(!view) view=Camera.main;
            if(!view)
            {
                Debug.LogError("[SeolgiStage] 조리 카메라 컴포넌트를 찾지 못했습니다.");
                inUse=false;
                return false;
            }
            savedFieldOfView = view.fieldOfView;
            savedPosition = playerCamera.localPosition;
            savedRotation = playerCamera.localRotation;
            savedWorldPosition = playerCamera.position;
            savedWorldRotation = playerCamera.rotation;
            if (knife)
            {
                knifeRest = knife.localPosition;
                knifeScale = knife.localScale;
                knifeRotation = knife.localRotation;
                knifeVisible = knife.gameObject.activeSelf;
            }
            inUse = true;
            CameraProgress = 0f;

            if (flourSurfaces != null)
                foreach (Renderer surface in flourSurfaces) if (surface) Paint(surface, color);
            if (step == SeolgiCooking.Step.Slice && recipe != null && recipe.IsLayered && slab)
            {
                ApplyLayers(slab.GetComponent<Renderer>(), recipe);
                if (pieces != null)
                    foreach (var piece in pieces) if (piece) ApplyLayers(piece.GetComponent<Renderer>(), recipe);
            }
            return true;
        }

        // 같은 경로를 양방향으로 사용한다. 0은 플레이어 시점, 1은 작업대 앵커다.
        public void SetCameraProgress(float progress)
        {
            if(!playerCamera || !view || !activeAnchor) return;
            progress = Mathf.Clamp01(progress);
            CameraProgress = progress;
            float t = Mathf.SmoothStep(0f, 1f, progress);
            Vector3 position = Vector3.Lerp(savedWorldPosition, activeAnchor.position, t);
            position.y += cameraLift * 4f * t * (1f - t);
            Quaternion rotation = Quaternion.Slerp(savedWorldRotation, activeAnchor.rotation, t);
            playerCamera.SetPositionAndRotation(position, rotation);
            view.fieldOfView = Mathf.Max(1f, savedFieldOfView - zoomDegrees * t);
        }

        public void Exit()
        {
            if (!inUse) return;

            // SetCameraProgress moves the camera with world-space transforms.
            // Restore in the same space; restoring the cached local transform
            // here applies the parent transform a second time and can leave the
            // player view offset or below the floor after ESC.
            playerCamera.SetPositionAndRotation(savedWorldPosition, savedWorldRotation);
            view.fieldOfView = savedFieldOfView;
            CameraProgress = 0f;
            if (knife)
            {
                knife.SetLocalPositionAndRotation(knifeRest, knifeRotation);
                knife.localScale = knifeScale;
                knife.gameObject.SetActive(knifeVisible);
            }
            if (slab) slab.SetActive(false);
            if (pieces != null) foreach (Transform piece in pieces) if (piece) piece.gameObject.SetActive(false);
            HideCutGuide();
            foreach (Transform mark in cutMarks) mark.gameObject.SetActive(false);
            stepModels[(int)SeolgiCooking.Step.StackSugar].SetActive(false);
            stepModels[(int)SeolgiCooking.Step.FillSteamer].SetActive(true);
            stream.gameObject.SetActive(false);
            ladle.gameObject.SetActive(false);
            HideBerries();
            heatLight.SetActive(false);
            pizzaBoard.SetActive(false);
            Paint(ovenLamp, new Color32(65, 65, 68, 255));
            inUse = false;
        }

        public void ClearHands()
        {
            doughTray.gameObject.SetActive(false);
            foreach (GameObject item in carriedItems) item.SetActive(false);
        }

        public void Carry(SeolgiCooking.Step completed, Color color)
        {
            ClearHands();
            if (recipe.IsLayered && completed == SeolgiCooking.Step.MixFlour)
            {
                MoveDoughTray(carryAnchor);
                return;
            }
            int index = completed switch
            {
                SeolgiCooking.Step.RemoveStems => 0,
                SeolgiCooking.Step.GrindMugwort => 1,
                SeolgiCooking.Step.BlendStrawberries => 1,
                SeolgiCooking.Step.MixFlour => 1,
                SeolgiCooking.Step.Slice => 3,
                _ => 2
            };

            // 단계 수와 씬에 연결된 운반 결과 배열 수가 달라도 조리 상태가
            // 예외로 중단되지 않게 한다. 누락된 시각 결과는 건너뛰고 다음
            // 단계/판매 흐름은 계속 유지한다.
            if(carriedItems == null || index < 0 || index >= carriedItems.Length || !carriedItems[index])
                return;

            var tint = new MaterialPropertyBlock();
            tint.SetColor("_BaseColor", color);
            tint.SetColor("_Color", color);
            if(carriedFood != null)
                foreach (var food in carriedFood)
                    if(food) food.SetPropertyBlock(tint);
            if (recipe.IsLayered && index >= 2)
                if(carriedFood != null)
                    foreach (var food in carriedFood)
                        if (food && food.transform.IsChildOf(carriedItems[index].transform)) ApplyLayers(food, recipe);
            carriedItems[index].SetActive(true);
            if (completed == SeolgiCooking.Step.TopPizza || completed == SeolgiCooking.Step.Bake)
                PlacePizza(carriedItems[index].transform, Vector3.up * 0.021f, 0.21f);
        }

        public void Show(SeolgiCooking.Step step)
        {
            bool sugarStep = step == SeolgiCooking.Step.StackSugar;
            bool seasoning = sugarStep || step == SeolgiCooking.Step.TopPizza;
            sugarBase.gameObject.SetActive(sugarStep);
            foreach (var cube in sugar) cube.gameObject.SetActive(false);
            pizzaBoard.SetActive(false);
            if (step == SeolgiCooking.Step.TopPizza)
            {
                baked = false;
                PlacePizza(toppingStation, Vector3.zero, 1f);
            }
            else if (step == SeolgiCooking.Step.Bake)
            {
                baked = true;
                PlacePizza(ovenRack, Vector3.zero, 1f);
            }
            else if (step == SeolgiCooking.Step.Slice && baked)
            {
                PlacePizza(slab.transform.parent, slab.transform.localPosition - Vector3.up * 0.029f, 1f);
                baked = false;
            }
            pointer.gameObject.SetActive(seasoning && !sugarStep);
            stepModels[(int)SeolgiCooking.Step.StackSugar].SetActive(seasoning);
            stepModels[(int)SeolgiCooking.Step.FillSteamer].SetActive(!seasoning);
            ladle.gameObject.SetActive(step == SeolgiCooking.Step.FillSteamer);
            if (step != SeolgiCooking.Step.RemoveStems) HideBerries();
            bool cutting = step == SeolgiCooking.Step.Slice;
            knife.gameObject.SetActive(cutting);
            cutGuide.SetActive(cutting);
            slab.SetActive(cutting);
            if (step == SeolgiCooking.Step.FillSteamer)
            {
                steamerFront.SetActive(!recipe.IsLayered);
                float target = recipe.IsLayered ? (layer + 1f) / recipe.Doughs.Length : 1f;
                foreach (var mark in fillMarks)
                {
                    Vector3 p = mark.localPosition;
                    p.y = 0.032f + 0.107f * target;
                    mark.localPosition = p;
                }
            }
            stream.gameObject.SetActive(false);
            spin = 0f;
            currentMark = 0;
            if (cutting)
            {
                foreach (Transform piece in pieces) piece.gameObject.SetActive(false);
            }
        }

        // 가루의 바닥을 고정한 채 높이만 조절한다.
        private static void Raise(Transform surface, float height)
        {
            Vector3 scale = surface.localScale;
            scale.y = Mathf.Max(0.001f, height);
            surface.localScale = scale;
            Vector3 position = surface.localPosition;
            position.y = scale.y * 0.5f;
            surface.localPosition = position;
        }

        private void Paint(Renderer surface, Color color)
        {
            lampColor.SetColor("_BaseColor", color);
            lampColor.SetColor("_Color", color);
            surface.SetPropertyBlock(lampColor);
        }
    }
}
