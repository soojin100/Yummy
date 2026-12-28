using UnityEngine;

namespace RainbowBridge
{
    // 추가: 조리 상태를 작업대의 도구와 재료에 반영한다. 점수와 입력은 SeolgiCooking에서 관리한다.
    [System.Serializable]
    public sealed class SeolgiStage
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
        private Transform activeAnchor;
        private Camera view;
        private float savedFieldOfView;
        private Vector3 knifeRest;
        private Quaternion knifeRotation;
        private bool knifeVisible;
        private bool inUse;
        private float spin;
        private int currentMark;
        private Vector3 knifeScale;

        // 카메라 위치와 회전은 설비별 자식 Transform에서만 읽는다.
        public void Enter(Color color, SeolgiCooking.Step step)
        {
            ClearHands();
            activeAnchor = cameraAnchors[(int)step];
            view = playerCamera.GetComponent<Camera>();
            savedFieldOfView = view.fieldOfView;
            savedPosition = playerCamera.localPosition;
            savedRotation = playerCamera.localRotation;
            knifeRest = knife.localPosition;
            knifeScale = knife.localScale;
            knifeRotation = knife.localRotation;
            knifeVisible = knife.gameObject.activeSelf;
            inUse = true;

            foreach (Renderer surface in flourSurfaces) Paint(surface, color);
            if (step == SeolgiCooking.Step.Slice && recipe.IsLayered)
            {
                ApplyLayers(slab.GetComponent<Renderer>(), recipe);
                foreach (var piece in pieces) ApplyLayers(piece.GetComponent<Renderer>(), recipe);
            }
        }

        // 같은 경로를 양방향으로 사용한다. 0은 플레이어 시점, 1은 작업대 앵커다.
        public void SetCameraProgress(float progress)
        {
            float t = Mathf.SmoothStep(0f, 1f, progress);
            Transform parent = playerCamera.parent;
            Vector3 origin = parent.TransformPoint(savedPosition);
            Quaternion facing = parent.rotation * savedRotation;

            Vector3 position = Vector3.Lerp(origin, activeAnchor.position, t);
            position.y += cameraLift * 4f * t * (1f - t);
            Quaternion rotation = Quaternion.Slerp(facing, activeAnchor.rotation, t);
            playerCamera.SetPositionAndRotation(position, rotation);
            view.fieldOfView = Mathf.Max(1f, savedFieldOfView - zoomDegrees * t);
        }

        public void Exit()
        {
            if (!inUse) return;

            playerCamera.SetLocalPositionAndRotation(savedPosition, savedRotation);
            view.fieldOfView = savedFieldOfView;
            knife.SetLocalPositionAndRotation(knifeRest, knifeRotation);
            knife.localScale = knifeScale;
            knife.gameObject.SetActive(knifeVisible);
            slab.SetActive(false);
            foreach (Transform piece in pieces) piece.gameObject.SetActive(false);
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

        public void SetSteaming(bool active)
        {
            doughTray.gameObject.SetActive(false);
            steamLid.SetActive(active);
            if (!active)
            {
                HidePiles();
                steamerFront.SetActive(true);
            }
        }

        private void HidePiles()
        {
            foreach (var pile in piles) pile.gameObject.SetActive(false);
            foreach (var pile in upperPiles) pile.gameObject.SetActive(false);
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

            var tint = new MaterialPropertyBlock();
            tint.SetColor("_BaseColor", color);
            tint.SetColor("_Color", color);
            foreach (var food in carriedFood) food.SetPropertyBlock(tint);
            if (recipe.IsLayered && index >= 2)
                foreach (var food in carriedFood)
                    if (food.transform.IsChildOf(carriedItems[index].transform)) ApplyLayers(food, recipe);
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

        public void Mix(Vector2 offset, float progress, float movement)
        {
            Vector2 point = Vector2.ClampMagnitude(offset, 1.16f);
            spatula.localPosition = new Vector3(point.x * 0.27f, 0.14f, point.y * 0.27f);
            spatula.localRotation = Quaternion.Euler(14f * point.y, 0f, -20f * point.x);
            spin += movement;
            flourSwirl.localRotation = Quaternion.Euler(0f, spin, 0f);
            flourClumps.localScale = Vector3.one * (1f - progress);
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

        public int NearestBin(float horizontal)
        {
            float x = horizontal * 0.33f;
            int nearest = 0;
            for (int i = 1; i < piles.Length; i++)
            {
                if (Mathf.Abs(piles[i].localPosition.x - x) < Mathf.Abs(piles[nearest].localPosition.x - x))
                    nearest = i;
            }
            return nearest;
        }

        // 추가: 조리와 진열에 같은 층 순서와 색상을 사용한다.
        public void SetRecipe(RiceCakeTable.Row menu)
        {
            recipe = menu;
            layer = 0;
            HidePiles();
            foreach (var portion in doughPortions) portion.transform.parent.gameObject.SetActive(false);
        }

        public void ApplyLayers(Renderer piece, RiceCakeTable.Row menu) => cakeView.Apply(piece, menu, pieces[0]);

        private void MoveDoughTray(Transform anchor)
        {
            doughTray.SetParent(anchor, false);
            doughTray.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            doughTray.localScale = Vector3.one;
            doughTray.gameObject.SetActive(true);
        }

        public void StoreDough(int index)
        {
            var portion = doughPortions[index];
            Paint(portion, recipe.Doughs[index].Tint);
            portion.transform.parent.gameObject.SetActive(true);
        }

        public void PrepareDough(SeolgiCooking.Step step, int index)
        {
            layer = index;
            Color tint = recipe.Doughs[index].Tint;
            if (step == SeolgiCooking.Step.MixFlour)
            {
                MoveDoughTray(doughRest);
                foreach (var surface in flourSurfaces) Paint(surface, tint);
                return;
            }

            MoveDoughTray(steamerRest);
            Paint(scoopContents.GetComponent<Renderer>(), tint);
            Paint(stream.GetComponent<Renderer>(), tint);
            for (int bin = 0; bin < piles.Length; bin++)
            {
                Transform pile = PileAt(index, bin);
                Paint(pile.GetComponent<Renderer>(), tint);
                pile.gameObject.SetActive(true);
            }
        }

        // 추가: 다음 층에 해당하는 그릇을 골라야 국자에 반죽이 담긴다.
        public void WaitForDough() => ladle.gameObject.SetActive(false);

        public bool PickDough(Vector2 screen, int index)
        {
            Ray ray = view.ScreenPointToRay(screen);
            var portion = doughPortions[index];
            var dish = portion.transform.parent.GetComponentInChildren<Renderer>();
            if (!portion.bounds.IntersectRay(ray) && !dish.bounds.IntersectRay(ray)) return false;
            portion.transform.parent.gameObject.SetActive(false);
            ladle.gameObject.SetActive(true);
            return true;
        }

        private Transform PileAt(int level, int bin) =>
            level == 0 ? piles[bin] : upperPiles[(level - 1) * piles.Length + bin];

        // 같은 칸에 이미 담긴 높이에서 다음 층을 시작한다.
        private void FillBin(int bin, float amount)
        {
            float bottom = 0f;
            for (int i = 0; i < layer; i++)
                bottom += PileAt(i, bin).localScale.y;
            Transform pile = PileAt(layer, bin);
            float thickness = amount * 0.32f / (recipe.IsLayered ? recipe.Doughs.Length : 1);
            Raise(pile, thickness);
            pile.localPosition += Vector3.up * bottom;
            pile.gameObject.SetActive(amount > 0f);
        }

        public void Pour(float horizontal, float[] portions, bool pouring, float used)
        {
            int bin = NearestBin(horizontal);
            scoopContents.localScale = new Vector3(0.188f, 0.075f, 0.188f) * Mathf.Sqrt(1f - used);
            for (int i = 0; i < piles.Length; i++)
                FillBin(i, portions[i]);

            float x = Mathf.Clamp(horizontal, -1f, 1f) * 0.33f;
            ladle.localPosition = new Vector3(x, 0.43f, 0.1f);
            ladle.localRotation = Quaternion.Euler(pouring ? -54f : 0f, 0f, 0f);
            stream.gameObject.SetActive(pouring);
            if (!pouring) return;

            Vector3 start = ladle.localPosition + new Vector3(0f, -0.06f, -0.07f);
            Transform activePile = PileAt(layer, bin);
            Vector3 end = activePile.localPosition + Vector3.up * (activePile.localScale.y * 0.5f);
            stream.localPosition = (start + end) * 0.5f;
            stream.localRotation = Quaternion.FromToRotation(Vector3.up, start - end);
            stream.localScale = new Vector3(0.036f, Vector3.Distance(start, end) * 0.5f, 0.036f);
        }

        public void Grind(float progress, float angle)
        {
            crank.localRotation = Quaternion.RotateTowards(crank.localRotation, Quaternion.Euler(0f, angle, 0f), 650f * Time.deltaTime);
            leaves.localScale = Vector3.one * (1f - progress);
            Raise(powder, progress * 0.11f);
        }

        public void ResetBerries()
        {
            foreach (GameObject cap in caps)
                if (cap) cap.SetActive(true);
            if (prepStrawberries) prepStrawberries.SetActive(true);
            tongs.gameObject.SetActive(true);
            MoveTongs(Vector2.zero);
        }

        public void HideBerries()
        {
            if (prepStrawberries) prepStrawberries.SetActive(false);
            if (tongs) tongs.gameObject.SetActive(false);
        }

        public void MoveTongs(Vector2 tip)
        {
            tongs.localPosition = new Vector3(tip.x * 0.46f, 0.16f, tip.y * 0.32f);
        }

        // 집게 끝과 꼭지를 같은 작업대 좌표에서 비교한다.
        public bool TryPick()
        {
            Vector3 tip = tongs.TransformPoint(new Vector3(0f, 0f, 0.012f));
            foreach (GameObject cap in caps)
            {
                if (!cap || !cap.activeInHierarchy) continue;
                Vector3 offset = cap.transform.InverseTransformPoint(tip);
                if (offset.x * offset.x + offset.z * offset.z > 0.065f * 0.065f) continue;

                cap.SetActive(false);
                return true;
            }
            return false;
        }

        public void Blend(float progress, bool running, float heat, float deltaTime, bool cooling)
        {
            if (running) spin += deltaTime * 640f;
            rotor.localRotation = Quaternion.Euler(0f, spin, 0f);
            chunks.localRotation = Quaternion.Euler(0f, spin * 0.55f, 0f);
            chunks.localScale = Vector3.one * (1f - progress);
            Raise(juice, progress * 0.18f);

            heatLight.SetActive(cooling || heat >= 0.65f);
            Color color = cooling ? Color.red : new Color(1f, 0.48f, 0.02f);
            // 플레이 중 스크립트 리로드로 비직렬화 필드가 초기화된 경우에도 복구한다.
            if (lampColor == null) Initialize();
            lampColor.SetColor("_BaseColor", color);
            lampColor.SetColor("_Color", color);
            warningLamp.SetPropertyBlock(lampColor);
        }

        // 추가: 화면의 클릭 지점을 설기 표면에 투영한다. 바깥쪽 클릭은 재료를 소모하지 않는다.
        public void BeginToppings()
        {
            sauceBrush.gameObject.SetActive(false);
            pointer.gameObject.SetActive(false);
        }

        public bool TryPlaceTopping(Vector2 screen, bool olive, int number, int placed, out Vector2 point)
        {
            point = default;
            Transform board = pizzaBoard.transform;
            Ray ray = view.ScreenPointToRay(screen);
            var plane = new Plane(board.up, sauceLayer.transform.position);
            if (!plane.Raycast(ray, out float distance)) return false;

            Vector3 local = board.InverseTransformPoint(ray.GetPoint(distance));
            Vector2 edge = PizzaSize * 0.5f;
            if (Mathf.Abs(local.x) > edge.x || Mathf.Abs(local.z) > edge.y) return false;

            // 씬 배열은 올리브와 페페로니가 교대로 연결돼 있다.
            Renderer piece = toppings[number * 2 + (olive ? 0 : 1)];
            float radius = piece.transform.localScale.x * 0.5f;
            edge -= Vector2.one * radius;
            point = new Vector2(Mathf.Clamp(local.x, -edge.x, edge.x),
                                Mathf.Clamp(local.z, -edge.y, edge.y));
            piece.transform.localPosition = new Vector3(point.x, 0.113f + placed * 0.001f, point.y);
            Paint(piece, olive ? new Color32(51, 56, 32, 255) : new Color32(197, 42, 24, 255));
            piece.gameObject.SetActive(true);
            return true;
        }

        // 추가: 토핑을 붙인 한 판을 그대로 운반하고, 오븐과 자르기 작업대에서도 유지한다.
        private void PlacePizza(Transform parent, Vector3 offset, float scale)
        {
            Transform board = pizzaBoard.transform;
            board.SetParent(parent, false);
            board.SetLocalPositionAndRotation(offset, Quaternion.identity);
            board.localScale = Vector3.one * scale;
            pizzaBoard.SetActive(true);
        }

        // 추가: 표면의 실제 칠해진 영역을 표시하고 같은 데이터로 채점한다.
        public void BeginSauce()
        {
            surfaceMap ??= new PizzaSurface(PizzaSize);
            surfaceMap.ClearSauce();
            var properties = new MaterialPropertyBlock();
            properties.SetTexture("_BaseMap", surfaceMap.Texture);
            properties.SetTexture("_MainTex", surfaceMap.Texture);
            sauceLayer.SetPropertyBlock(properties);
            Paint(sauce, new Color32(255, 242, 211, 255));
            foreach (var topping in toppings) topping.gameObject.SetActive(false);
            foreach (var shred in cheeseShreds)
            {
                shred.gameObject.SetActive(false);
                Paint(shred, new Color32(255, 243, 181, 255));
            }
            pointer.gameObject.SetActive(false);
            sauceBrush.gameObject.SetActive(true);
        }

        public void ReleaseSurface()
        {
            surfaceMap?.Release();
            cakeView.Release();
        }

        public void Brush(Vector2 from, Vector2 to, float radius, bool held)
        {
            sauceBrush.localPosition = new Vector3(to.x, held ? 0.105f : 0.145f, to.y);
            if (!held) return;

            // 프레임 사이에 붓이 멀리 움직여도 선이 끊기지 않게 보간한다.
            int samples = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(from, to) / (radius * 0.35f)));
            for (int i = 0; i <= samples; i++)
                surfaceMap.Cover(Vector2.Lerp(from, to, (float)i / samples), radius, true);
            surfaceMap.Upload();
        }

        public void BeginCheese()
        {
            surfaceMap.ResetCoverage();
            pointer.gameObject.SetActive(true);
            Paint(pointer.GetComponent<Renderer>(), new Color32(255, 247, 160, 255));
        }

        public void DropCheese(int index, Vector2 point, float radius)
        {
            surfaceMap.Cover(point, radius, false);
            Transform shred = cheeseShreds[index].transform;
            shred.localPosition = new Vector3(point.x, 0.29f, point.y);
            shred.localScale = new Vector3(0.113f, 0.014f, 0.028f);
            shred.gameObject.SetActive(true);
        }

        public void UpdateCheese(Vector2 point, int dropped, float deltaTime)
        {
            pointer.localPosition = new Vector3(point.x, 0.17f, point.y);
            if (dropped == CheeseCount) pointer.gameObject.SetActive(false);
            for (int i = 0; i < dropped; i++)
            {
                Transform shred = cheeseShreds[i].transform;
                Vector3 position = shred.localPosition;
                position.y = Mathf.MoveTowards(position.y, 0.14f + i * 0.0002f, deltaTime * 1.2f);
                shred.localPosition = position;
            }
        }

        public void HeatPizza(float progress)
        {
            Color gold = new Color32(255, 185, 53, 255);
            Color tint = progress < 1f
                ? Color.Lerp(new Color32(255, 243, 181, 255), gold, progress)
                : Color.Lerp(gold, new Color32(87, 40, 18, 255), (progress - 1f) * 2f);
            float melt = Mathf.Clamp01(progress);
            foreach (var shred in cheeseShreds)
            {
                Paint(shred, tint);
                shred.transform.localScale = Vector3.Lerp(new Vector3(0.113f, 0.014f, 0.028f),
                    new Vector3(0.144f, 0.009f, 0.063f), melt);
            }
            Paint(ovenLamp, progress <= 0.9f ? Color.yellow : progress < 1.1f ? Color.green : Color.red);
        }

        private void Paint(Renderer surface, Color color)
        {
            lampColor.SetColor("_BaseColor", color);
            lampColor.SetColor("_Color", color);
            surface.SetPropertyBlock(lampColor);
        }

        public void ResetSugar()
        {
            foreach (Transform cube in sugar) cube.gameObject.SetActive(false);
            MoveCube(0, 0f);
        }

        private Transform Support(int index) => index == 0 ? sugarBase : sugar[index - 1];

        public void MoveCube(int index, float travel)
        {
            Transform cube = sugar[index];
            Transform support = Support(index);
            cube.gameObject.SetActive(true);
            float x = Mathf.PingPong(travel, 0.9f) - 0.45f;
            float height = support.localPosition.y + (support.localScale.y + cube.localScale.y) * 0.5f;
            cube.localPosition = new Vector3(index % 2 == 0 ? x : -x, height + 0.045f, support.localPosition.z);
        }

        public float CubeOverlap(int index)
        {
            Transform cube = sugar[index];
            Transform support = Support(index);
            float distance = Mathf.Abs(cube.localPosition.x - support.localPosition.x);
            return Mathf.Clamp01(1f - distance / ((cube.localScale.x + support.localScale.x) * 0.5f));
        }

        public float PlaceCube(int index)
        {
            float overlap = CubeOverlap(index);
            Transform cube = sugar[index];
            cube.localPosition -= Vector3.up * 0.045f;
            if (overlap <= 0f) cube.gameObject.SetActive(false);
            return overlap;
        }

        // 추가: 카메라 각도와 화면 해상도에 관계없이 안내선 평면에서 실제 칼의 위치를 구한다.
        public void SetCutLine(bool vertical, float fraction)
        {
            Transform cake = slab.transform;
            float height = pizzaBoard.activeSelf ? 0.135f : cake.localScale.y * 0.5f + 0.006f;
            Vector3 center = cake.position + cake.up * height;
            Vector3 across = vertical ? cake.right : -cake.forward;
            Vector3 direction = vertical ? -cake.forward : cake.right;
            float width = vertical ? cake.localScale.x : cake.localScale.z;
            float length = vertical ? cake.localScale.z : cake.localScale.x;

            Transform guide = cutGuide.transform;
            guide.SetPositionAndRotation(center + across * ((fraction - 0.5f) * width),
                Quaternion.LookRotation(direction, cake.up));
            guide.localScale = new Vector3(0.009f, 0.003f, length);
            cutStart.position = guide.position - direction * (length * 0.5f);
            cutEnd.position = guide.position + direction * (length * 0.5f);
            cutStart.gameObject.SetActive(true);
            cutEnd.gameObject.SetActive(true);
            knife.rotation = guide.rotation * Quaternion.Euler(0, 90, 0);
            knife.localScale = new Vector3(0.115f, 0.085f, 0.014f);
            DrawCut(0, 0);
        }

        public bool TryCutPosition(Vector2 pointer, out float along, out float offset)
        {
            Transform guide = cutGuide.transform;
            Ray ray = view.ScreenPointToRay(pointer);
            var plane = new Plane(guide.up, guide.position);
            along = offset = 0;
            if (!plane.Raycast(ray, out float distance)) return false;

            Vector3 delta = ray.GetPoint(distance) - cutStart.position;
            along = Vector3.Dot(delta, guide.forward) / guide.localScale.z;
            offset = Vector3.Dot(delta, guide.right);
            return true;
        }

        public void DrawCut(float progress, float offset)
        {
            Transform guide = cutGuide.transform;
            Vector3 tip = Vector3.Lerp(cutStart.position, cutEnd.position, progress);
            float lift = progress > 0 ? 0.014f : 0.055f;
            knife.position = tip + guide.right * offset + guide.up * lift - guide.forward * 0.05f;
            if (currentMark >= cutMarks.Length) return;

            Transform trail = cutMarks[currentMark];
            trail.gameObject.SetActive(progress > 0);
            trail.SetPositionAndRotation((cutStart.position + tip) * 0.5f + guide.up * 0.003f, guide.rotation);
            trail.localScale = new Vector3(0.012f, 0.003f, guide.localScale.z * progress);
        }

        // 이미 자른 경계까지만 나누고, 남은 영역은 한 덩어리로 유지한다.
        public void CompleteCut(int completed, int columns, int rows)
        {
            DrawCut(1, 0);
            if (!pizzaBoard.activeSelf && currentMark < cutMarks.Length)
                cutMarks[currentMark].gameObject.SetActive(false);
            currentMark++;
            slab.SetActive(false);
            int vertical = Mathf.Min(completed, columns - 1);
            int horizontal = completed - vertical;
            int index = 0;
            for (int row = 0; row <= horizontal; row++)
            {
                float top = (float)row / rows;
                float bottom = row == horizontal ? 1f : (float)(row + 1) / rows;
                for (int column = 0; column <= vertical; column++)
                {
                    float left = (float)column / columns;
                    float right = column == vertical ? 1f : (float)(column + 1) / columns;
                    if (index < pieces.Length)
                        ShowPiece(pieces[index++], left, right, top, bottom);
                }
            }

            if (completed == columns + rows - 2)
            {
                knife.gameObject.SetActive(false);
                HideCutGuide();
            }
        }

        private void ShowPiece(Transform piece, float left, float right, float top, float bottom)
        {
            Transform cake = slab.transform;
            Vector3 center = new Vector3((left + right - 1) * 0.5f, 0, (1 - top - bottom) * 0.5f);
            piece.SetPositionAndRotation(cake.TransformPoint(center), cake.rotation);
            Vector3 size = cake.localScale;
            size.x = size.x * (right - left) - 0.009f;
            size.z = size.z * (bottom - top) - 0.009f;
            piece.localScale = size;
            piece.gameObject.SetActive(true);
        }

        private void HideCutGuide()
        {
            cutGuide.SetActive(false);
            cutStart.gameObject.SetActive(false);
            cutEnd.gameObject.SetActive(false);
        }
    }
}
