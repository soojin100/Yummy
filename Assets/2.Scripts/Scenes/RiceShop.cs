using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;

namespace RainbowBridge
{
    // 떡집의 입력, 주문과 진열을 연결한다. 단계별 조리와 채점은 SeolgiCooking에서 처리한다.
    public sealed class RiceShop : MonoBehaviour
    {
        // Inspector의 spots와 upgrades 배열은 아래 순서를 사용한다.
        private enum Station
        {
            Steamer, Display, Checkout, Chiller, Freezer, Basin, Cutting, Mill, Blender, Prep, Cabinet, Oven
        }

        private enum Upgrade
        {
            Mill, Juicer, Table, Chairs, Chiller, Freezer, Employee, AutoSteamer
        }

        private enum Incident { None, Flour, Tea, Box }

        [Header("생산과 상호작용")]
        [SerializeField, Min(0.1f)] private float holdSeconds = 0.7f;
        [SerializeField, Min(1)] private float autoSeconds = 35f;
        [SerializeField] private SeolgiCooking cooking;

        // 추가: 마트에서 구매가 확정되면 Pantry.AddGrams(재료ID, 중량)를 호출한다.
        public RicePantry Pantry { get; } = new();
        [SerializeField, Range(1, 3)] private int chefStars = 1;
        [SerializeField] private RicePantryPanel pantryPanel;
        private bool pantryOpen;
        private string autoShortage;
        private float retryDelay;

        [Header("매장 설비")]
        [SerializeField] private Transform[] spots;
        [SerializeField] private GameObject[] upgrades;

        [Header("플레이어와 손님")]
        [SerializeField] private CharacterController body;
        [SerializeField] private Camera eye;
        [SerializeField] private Transform guest;
        [SerializeField] private Transform pickup;
        [SerializeField] private Transform seat;
        [SerializeField] private ShopUI ui;

        // 설기 설정은 TableManager에서 한 번 읽고 설비를 구매할 때만 목록을 갱신한다.
        private RiceCakeTable.Row[] catalog;
        private readonly List<RiceCakeTable.Row> availableMenus = new();
        private int diningMenuCount;

        private static readonly string[] grades = { "D", "C", "B", "A", "S" };
        private static readonly string[] fixtures =
        {
            "찜기", "일반 진열대", "계산대", "냉장 진열대", "냉동 진열대",
            "다라이", "자르기 작업대", "분쇄기", "과즙기", "딸기 손질대", "재료 서랍장", "오븐"
        };

        private readonly string[] goods =
        {
            "분쇄기", "과즙기", "테이블", "의자 두 개",
            "냉장 진열대", "냉동 진열대", "직원 고용  ·  자동 진열", "자동 시루  ·  직원 필요"
        };

        private static readonly int[] price = { 120, 180, 100, 80, 150, 220, 240, 300 };
        private readonly bool[] bought = new bool[price.Length];

        private sealed class Tray
        {
            public RiceCakeTable.Row Menu;
            public int Grade;
            public int BoxesLeft;
        }

        // 진열대별로 먼저 올린 판부터 판매한다.
        private static readonly int[] shelfIds = { (int)Station.Display, (int)Station.Chiller, (int)Station.Freezer };
        private static readonly int[] capacity = { 1, 2, 3 };
        private readonly List<Tray>[] stock = { new(), new(), new() };
        private readonly List<GameObject>[] pieces = { new(), new(), new() };
        private Tray heldTray;

        private int cash;
        private int salesCount;
        private RiceCakeTable.Row selectedMenu;
        private RiceCakeTable.Row orderedMenu;
        private bool isDiningIn;
        private float nextOrderDelay;
        private float productionTime;
        private Incident incident;
        private GameObject incidentModel;

        private int focusedStation = -1;
        private float pitch;
        private float holdTime;
        private bool expansionOpen;
        private bool cursorReleased;
        private string notice;
        private float noticeTime;
        private Color[] normalLabels;

        private bool Owns(Upgrade upgrade) => bought[(int)upgrade];
        private bool IsStationActive(int index) => spots[index].gameObject.activeInHierarchy;
        private bool DineInUnlocked => diningMenuCount >= 2 && Owns(Upgrade.Table) && Owns(Upgrade.Chairs);
        private SeolgiCooking.Step NextStep => cooking.NextStep(selectedMenu);

        private Station RequiredStation => NextStep switch
        {
            SeolgiCooking.Step.GrindMugwort => Station.Mill,
            SeolgiCooking.Step.RemoveStems => Station.Prep,
            SeolgiCooking.Step.BlendStrawberries => Station.Blender,
            SeolgiCooking.Step.MixFlour => Station.Basin,
            SeolgiCooking.Step.Bake => Station.Oven,
            SeolgiCooking.Step.Slice => Station.Cutting,
            _ => Station.Steamer
        };

        private string WorkName => NextStep switch
        {
            SeolgiCooking.Step.GrindMugwort => "쑥 갈기",
            SeolgiCooking.Step.RemoveStems => "꼭지 따기",
            SeolgiCooking.Step.BlendStrawberries => "딸기 갈기",
            SeolgiCooking.Step.MixFlour => selectedMenu.IsLayered ? "삼색 반죽 만들기" : "가루 섞기",
            SeolgiCooking.Step.FillSteamer => selectedMenu.IsLayered ? "반죽 세 층 쌓기" : "나눠 담기",
            SeolgiCooking.Step.StackSugar => "각설탕 쌓기",
            SeolgiCooking.Step.TopPizza => "피자 토핑",
            SeolgiCooking.Step.Bake => "오븐에 굽기",
            _ => "자르기"
        };

        // 추가: 서랍장에서 한 판분을 꺼낸 시점부터 메뉴와 배합을 고정한다.
        private bool BatchStarted => cooking.HasBatch || cooking.HasIngredients;
        private string NextWork => !BatchStarted
            ? "뒤쪽 재료 서랍장   ·   E 꾹 눌러 재료 고르기"
            : cooking.IsSteaming
            ? $"찌는 중  {cooking.SecondsLeft}초   →   {fixtures[(int)RequiredStation]}"
            : $"{fixtures[(int)RequiredStation]}   ·   {WorkName}";

        private void Start()
        {
            if (GameManager.Instance) GameManager.Instance.gameObject.SetActive(false);
            if (!RiceCakeTable.TryLoadMenu(out catalog))
            {
                enabled = false;
                return;
            }

            pantryPanel.Initialize(TableManager.Instance.GetTable<RiceIngredientTable>());
            cooking.ConnectPantry(Pantry);
            ConfigureMachineLabel(Upgrade.Mill, RiceCakeTable.Machine.Mill);
            ConfigureMachineLabel(Upgrade.Juicer, RiceCakeTable.Machine.Juicer);
            RefreshAvailableMenus();
            selectedMenu = availableMenus[0];
            orderedMenu = selectedMenu;
            normalLabels = System.Array.ConvertAll(ui.labels, image => image.color);
            pitch = Mathf.DeltaAngle(0, eye.transform.localEulerAngles.x);

            foreach (var item in upgrades) item.SetActive(false);
            SetCursorLocked(true);
        }

        private void OnDisable()
        {
            if (cooking && cooking.Cabinet) cooking.Cabinet.InterruptPicking();
            SetCursorLocked(false);
        }

        private void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
            cursorReleased = !locked;
            holdTime = 0f;
        }

        private void ShowNotice(string text)
        {
            notice = text;
            noticeTime = 2.8f;
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            Mouse mouse = Mouse.current;
            if (keyboard == null || mouse == null || !eye) return;
            // 추가: 서랍장이 닫힐 때까지 시점 이동, 메뉴 변경, 자동 생산 입력을 분리한다.
            if (cooking.Cabinet.IsPicking)
            {
                cooking.Cabinet.TickPicking(Time.deltaTime, mouse.position.ReadValue(),
                    mouse.leftButton.wasPressedThisFrame, keyboard.escapeKey.wasPressedThisFrame,
                    keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame);
                if (!cooking.Cabinet.IsPicking)
                {
                    SetCursorLocked(true);
                    holdTime = -1f;
                    if (cooking.HasIngredients) ShowNotice($"{selectedMenu.Name} 재료 준비 완료   →   {NextWork}");
                }
                return;
            }
            if (HandleCursor(keyboard, mouse)) return;

            float deltaTime = Time.deltaTime;
            noticeTime -= deltaTime;
            if (HandleExpansionMenu(keyboard)) return;

            cooking.WaitForSteam(deltaTime);
            TickStore(deltaTime);

            // 줌인부터 시점 복귀까지 조리 시스템이 카메라와 마우스 입력을 맡는다.
            if (cooking.IsCooking)
            {
                UpdateCooking(deltaTime, mouse.leftButton.wasPressedThisFrame);
                return;
            }

            if (!BatchStarted && heldTray == null && keyboard.qKey.wasPressedThisFrame)
                selectedMenu = availableMenus[(availableMenus.IndexOf(selectedMenu) + 1) % availableMenus.Count];

            // 추가: 재료 창에서는 메뉴만 바꾸고 이동과 작업대 입력은 받지 않는다.
            if (keyboard.iKey.wasPressedThisFrame)
            {
                pantryOpen = !pantryOpen;
                holdTime = 0f;
            }
            if (pantryOpen) return;

            MovePlayer(keyboard, mouse, deltaTime);
            UpdateInteraction(keyboard.eKey.isPressed, deltaTime);
        }

        private bool HandleCursor(Keyboard keyboard, Mouse mouse)
        {
            if (keyboard.escapeKey.wasPressedThisFrame)
            {
                if (pantryOpen) pantryOpen = false;
                else if (expansionOpen) expansionOpen = false;
                else
                {
                    SetCursorLocked(cursorReleased);
                    if (!cursorReleased && cooking.SelectingIngredient) cooking.EnableIngredientCursor();
                }
                return true;
            }

            if (!cursorReleased && cooking.SelectingIngredient) return false;
            if (!cursorReleased && Cursor.lockState == CursorLockMode.Locked) return false;
            if (mouse.leftButton.wasPressedThisFrame)
            {
                SetCursorLocked(true);
                if (cooking.SelectingIngredient) cooking.EnableIngredientCursor();
            }
            return true;
        }

        private bool HandleExpansionMenu(Keyboard keyboard)
        {
            if (!cooking.IsCooking && keyboard.bKey.wasPressedThisFrame)
            {
                pantryOpen = false;
                expansionOpen = !expansionOpen;
                holdTime = 0f;
                return true;
            }

            if (!expansionOpen) return false;
            for (int index = 0; index < goods.Length; index++)
            {
                Key shortcut = (Key)((int)Key.Digit1 + index);
                if (keyboard[shortcut].wasPressedThisFrame) Buy((Upgrade)index);
            }
            return true;
        }

        private void UpdateCooking(float deltaTime, bool clicked)
        {
            cooking.Tick(deltaTime, clicked);
            if (cooking.IsCooking || cooking.HasBatch) return;

            heldTray = CreateTray(selectedMenu, cooking.Grade);
            ShowNotice($"{selectedMenu.Name}   {grades[heldTray.Grade]}급   {selectedMenu.ProductionCount}개 완성");
        }

        private void MovePlayer(Keyboard keyboard, Mouse mouse, float deltaTime)
        {
            Vector2 look = mouse.delta.ReadValue() * 0.12f;
            body.transform.Rotate(0f, look.x, 0f);
            pitch = Mathf.Clamp(pitch - look.y, -70f, 75f);
            eye.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);

            float horizontal = (keyboard.dKey.isPressed ? 1 : 0) - (keyboard.aKey.isPressed ? 1 : 0);
            float forward = (keyboard.wKey.isPressed ? 1 : 0) - (keyboard.sKey.isPressed ? 1 : 0);
            Vector3 input = new Vector3(horizontal, 0f, forward).normalized;
            Vector3 velocity = body.transform.TransformDirection(input) * 3.6f;
            body.Move((velocity + Vector3.down) * deltaTime);
        }

        private int FindFocusedStation()
        {
            int target = -1;
            float bestAlignment = 0.87f;
            for (int index = 0; index < spots.Length; index++)
            {
                if (!IsStationActive(index)) continue;
                Vector3 offset = spots[index].position - eye.transform.position;
                float reach = IsWorkStation(index) ? 1.6f : 2.65f;
                if (offset.sqrMagnitude >= reach * reach) continue;

                float alignment = Vector3.Dot(eye.transform.forward, offset.normalized);
                if (alignment <= bestAlignment) continue;

                bestAlignment = alignment;
                target = index;
            }
            return target;
        }

        private void UpdateInteraction(bool pressed, float deltaTime)
        {
            int target = FindFocusedStation();
            if (focusedStation != target || !pressed) holdTime = 0f;
            focusedStation = target;

            // 같은 설비에서 E를 계속 누르고 있어도 한 번만 실행한다.
            if (focusedStation < 0 || !pressed || holdTime < 0f) return;
            holdTime += deltaTime;
            if (holdTime < holdSeconds) return;

            holdTime = -1f;
            UseStation();
        }

        private void ConfigureMachineLabel(Upgrade upgrade, RiceCakeTable.Machine machine)
        {
            var names = new List<string>();
            foreach (var recipe in catalog)
            {
                if (recipe.MachineType == machine) names.Add(recipe.Name);
            }
            if (names.Count > 0)
                goods[(int)upgrade] += "  ·  " + string.Join(", ", names) + " 추가";
        }

        private void RefreshAvailableMenus()
        {
            availableMenus.Clear();
            diningMenuCount = 0;

            foreach (var recipe in catalog)
            {
                bool unlocked = recipe.MachineType switch
                {
                    RiceCakeTable.Machine.None => true,
                    RiceCakeTable.Machine.Mill => Owns(Upgrade.Mill),
                    RiceCakeTable.Machine.Juicer => Owns(Upgrade.Juicer),
                    _ => false
                };

                if (!unlocked) continue;
                availableMenus.Add(recipe);
                if (recipe.CountsForDining) diningMenuCount++;
            }
        }

        private static bool IsWorkStation(int index) =>
            index == (int)Station.Steamer || index >= (int)Station.Basin;

        private void UseStation()
        {
            if (IsWorkStation(focusedStation))
            {
                if (heldTray != null)
                {
                    ShowNotice("들고 있는 떡을 먼저 진열하세요");
                    return;
                }
                if (focusedStation == (int)Station.Cabinet)
                {
                    if (BatchStarted)
                    {
                        ShowNotice(NextWork);
                        return;
                    }

                    if (!cooking.Cabinet.TryOpen(selectedMenu, out string error))
                        ShowNotice(error);
                    else
                    {
                        noticeTime = 0f;
                        cooking.EnableIngredientCursor();
                    }
                    return;
                }

                if (!BatchStarted || cooking.IsSteaming || focusedStation != (int)RequiredStation)
                {
                    ShowNotice(NextWork);
                    return;
                }

                cooking.BeginWork(selectedMenu);
                return;
            }

            if (focusedStation == (int)Station.Checkout)
            {
                Sell();
                return;
            }

            if (heldTray == null)
            {
                ShowNotice(NextWork);
                return;
            }

            int shelf = System.Array.IndexOf(shelfIds, focusedStation);
            if (shelf < 0 || !TryDisplayTray(heldTray, shelf))
            {
                ShowNotice("진열대가 가득 찼어요");
                return;
            }
            FinishDisplay();
        }

        private void FinishDisplay()
        {
            heldTray = null;
            cooking.ClearHands();
        }

        private static Tray CreateTray(RiceCakeTable.Row recipe, int grade)
        {
            return new Tray { Menu = recipe, Grade = grade, BoxesLeft = recipe.BoxesPerTray };
        }

        private bool TryDisplayTray(Tray tray, int preferredShelf = -1, bool automatic = false)
        {
            for (int shelf = 0; shelf < stock.Length; shelf++)
            {
                if (preferredShelf >= 0 && shelf != preferredShelf) continue;
                if (!IsStationActive(shelfIds[shelf]) || stock[shelf].Count >= capacity[shelf]) continue;

                // 추가: 진열할 자리가 없을 때는 자동 생산 재료도 보존한다.
                if (automatic && !Pantry.TryConsumeTray(tray.Menu, out autoShortage)) return false;
                stock[shelf].Add(tray);
                RefreshShelf(shelf);
                return true;
            }
            return false;
        }

        private void TickStore(float deltaTime)
        {
            if (nextOrderDelay > 0f)
            {
                nextOrderDelay -= deltaTime;
                if (nextOrderDelay <= 0f) ReceiveOrder();
            }

            if (!Owns(Upgrade.Employee)) return;
            if (heldTray != null && TryDisplayTray(heldTray)) FinishDisplay();
            if (!Owns(Upgrade.AutoSteamer)) return;

            productionTime = Mathf.Min(autoSeconds, productionTime + deltaTime);
            if (productionTime < autoSeconds) return;

            // 진열대가 가득 차면 생산 시간을 유지하고 빈 자리가 날 때 다시 시도한다.
            retryDelay -= deltaTime;
            if (retryDelay > 0f) return;

            int maxGrade = chefStars >= 3 ? 4 : 3;
            Tray batch = CreateTray(orderedMenu, Random.Range(1, maxGrade + 1));
            if (TryDisplayTray(batch, automatic: true))
                productionTime = 0f;
            else
                retryDelay = 0.5f;
        }

        private void ReceiveOrder()
        {
            guest.gameObject.SetActive(true);
            orderedMenu = availableMenus[salesCount % availableMenus.Count];
            isDiningIn = DineInUnlocked && orderedMenu.CountsForDining && salesCount % 2 == 0;
            guest.SetParent(isDiningIn ? seat : pickup, false);
        }

        private void Sell()
        {
            if (incident != Incident.None)
            {
                Destroy(incidentModel);
                incident = Incident.None;
                ShowNotice("정리 완료");
                return;
            }
            if (nextOrderDelay > 0f) return;

            for (int shelf = 0; shelf < stock.Length; shelf++)
            {
                Tray tray = stock[shelf].Find(item => item.Menu == orderedMenu);
                if (tray == null) continue;

                tray.BoxesLeft--;
                if (tray.BoxesLeft == 0) stock[shelf].Remove(tray);
                RefreshShelf(shelf);
                CompleteSale(tray.Grade);
                return;
            }

            OfferAlternative();
        }

        private void CompleteSale(int grade)
        {
            int basePrice = orderedMenu.PriceForGrade(grade);
            int income = basePrice * orderedMenu.PiecesPerBox;
            cash += income;
            salesCount++;
            ShowNotice($"{orderedMenu.Name}  {grades[grade]}급 판매    +{income} 냥");

            guest.gameObject.SetActive(false);
            nextOrderDelay = 2f;
            if (salesCount % 9 == 0) StartIncident();
        }

        private void StartIncident()
        {
            incident = (Incident)((salesCount / 9 - 1) % 3 + 1);
            Color tint = incident switch
            {
                Incident.Flour => new Color32(255, 244, 211, 255),
                Incident.Tea => new Color32(46, 112, 98, 255),
                _ => new Color32(224, 162, 91, 255)
            };
            PrimitiveType shape = incident == Incident.Box ? PrimitiveType.Cube : PrimitiveType.Sphere;
            incidentModel = CreateModel(spots[(int)Station.Checkout], new Vector3(-0.46f, 0.08f, 0f),
                new Vector3(0.45f, 0.09f, 0.42f), tint, shape);
        }

        private void OfferAlternative()
        {
            foreach (var shelf in stock)
            {
                var alternative = shelf.Find(tray => !isDiningIn || tray.Menu.CountsForDining);
                if (alternative == null) continue;
                orderedMenu = alternative.Menu;
                ShowNotice($"손님이 진열된 {orderedMenu.Name}로 주문을 바꿨어요");
                return;
            }
            ShowNotice($"{orderedMenu.Name}를 진열해 주세요");
        }

        private void Buy(Upgrade upgrade)
        {
            if (Owns(upgrade)) return;
            if (upgrade == Upgrade.Juicer && !Owns(Upgrade.Mill))
            {
                ShowNotice("분쇄기를 먼저 구입하세요");
                return;
            }
            if (upgrade == Upgrade.AutoSteamer && !Owns(Upgrade.Employee))
            {
                ShowNotice("자동 시루를 관리할 직원이 필요해요");
                return;
            }

            int index = (int)upgrade;
            if (cash < price[index])
            {
                ShowNotice("판매 수익이 더 필요해요");
                return;
            }

            cash -= price[index];
            bought[index] = true;
            upgrades[index].SetActive(true);
            RefreshAvailableMenus();
            ShowNotice($"{goods[index]} 구입 완료");
        }

        private static GameObject CreateModel(Transform parent, Vector3 position, Vector3 size,
            Color tint, PrimitiveType type = PrimitiveType.Cube)
        {
            var model = GameObject.CreatePrimitive(type);
            model.transform.SetParent(parent, false);
            model.transform.localPosition = position;
            model.transform.localScale = size;
            model.GetComponent<Collider>().enabled = false;

            var properties = new MaterialPropertyBlock();
            properties.SetColor("_BaseColor", tint);
            properties.SetColor("_Color", tint);
            model.GetComponent<Renderer>().SetPropertyBlock(properties);
            return model;
        }

        private void RefreshShelf(int shelf)
        {
            foreach (var model in pieces[shelf]) Destroy(model);
            pieces[shelf].Clear();

            Transform display = spots[shelfIds[shelf]];
            for (int layer = 0; layer < stock[shelf].Count; layer++)
            {
                Tray tray = stock[shelf][layer];
                int count = tray.BoxesLeft * tray.Menu.PiecesPerBox;
                int shelfRows = Mathf.Max(6, Mathf.CeilToInt(tray.Menu.ProductionCount / 4f));
                float spacing = 1.38f / shelfRows;
                Vector3 size = new Vector3(0.21f, 0.14f, spacing * 0.83f);
                for (int index = 0; index < count; index++)
                {
                    float x = -0.39f + (index % 4) * 0.26f;
                    float y = 0.13f + layer * 0.16f;
                    float z = -0.695f + (index / 4 + 0.5f) * spacing;
                    var piece = CreateModel(display, new Vector3(x, y, z), size, tray.Menu.Tint);
                    if (tray.Menu.IsLayered) cooking.ApplyLayers(piece.GetComponent<Renderer>(), tray.Menu);
                    pieces[shelf].Add(piece);
                }
            }
        }

        private string NextActionHint()
        {
            if (heldTray != null) return $"{heldTray.Menu.Name} {grades[heldTray.Grade]}급 한 판   →   진열대에 놓기";
            if (BatchStarted) return $"{selectedMenu.Name}   →   {NextWork}";
            if (incident != Incident.None) return "계산대에서 잠깐 정리해 주세요";

            foreach (var shelf in stock)
            {
                if (shelf.Count > 0) return "계산대에서 주문 처리   ·   다른 맛은 대체 제안 가능";
            }
            return $"{NextWork}   ·   Q 메뉴 변경";
        }

        // 추가: 씬의 Canvas를 참조한다. 고정 안내문과 스타일은 각 UI 오브젝트에서 편집한다.
        [System.Serializable]
        private sealed class ShopUI
        {
            public RectTransform canvas;
            public GameObject explore, expansion, toast, resume;
            public TextMeshProUGUI sales, selection, orderInfo, production, guide, action, balance, message;
            public RectTransform progress;
            public Image[] labels, rows;
            public TextMeshProUGUI[] labelTexts, rowTexts;
            public Color highlight = new Color32(46,112,98,255);
            public float labelHeight = .85f;
        }

        private static void Show(GameObject panel, bool visible)
        {
            if (panel.activeSelf != visible) panel.SetActive(visible);
        }

        private void LateUpdate()
        {
            if (cooking.Cabinet.IsPicking)
            {
                Show(ui.explore, false);
                Show(ui.toast, false);
                Show(ui.resume, false);
                return;
            }
            UpdateStoreHud();
            Show(ui.explore, !pantryOpen && !expansionOpen && !cooking.IsCooking);
            Show(pantryPanel.gameObject, pantryOpen);
            if (pantryOpen) pantryPanel.Refresh(Pantry, selectedMenu, BatchStarted, heldTray != null);
            Show(ui.expansion, expansionOpen);
            Show(ui.toast, noticeTime > 0f);
            Show(ui.resume, cursorReleased || (!cooking.SelectingIngredient && Cursor.lockState != CursorLockMode.Locked));
            if (noticeTime > 0f) ui.message.text = notice;

            if (expansionOpen) UpdateExpansionPanel();
            else if (!pantryOpen && !cooking.IsCooking) UpdateInteractionPanel();
        }

        private void UpdateStoreHud()
        {
            string serviceMode = DineInUnlocked && selectedMenu.CountsForDining ? "포장 + 매장" : "포장 전용";
            string orderType = isDiningIn ? "매장" : "포장";
            // 위계: 작은 상호 · 큰 숫자(보유금) · 작은 보조정보
            ui.sales.text =
                $"<size=56%>Yummy</size>   <b><size=150%>{cash}</size></b><size=60%> 냥</size>" +
                $"    <size=72%><alpha=#BB>· 판매 {salesCount}건</size>";
            ui.selection.text = $"선택  {selectedMenu.Name}   ·   {serviceMode}";
            ui.orderInfo.text = nextOrderDelay > 0f
                ? "다음 손님 오는 중"
                : $"{orderType} 주문    {orderedMenu.Name} {orderedMenu.PiecesPerBox}개";

            if (Owns(Upgrade.AutoSteamer))
                ui.production.text = autoShortage ?? $"자동 생산 {productionTime:0} / {autoSeconds:0}초";
            else if (Owns(Upgrade.Employee))
                ui.production.text = "직원 근무 중 · 자동 진열";
            else
                ui.production.text = "수동 생산   ·   최고 S급";
        }

        private void UpdateExpansionPanel()
        {
            ui.balance.text = $"가게 확장      {cash} 냥";
            for (int index = 0; index < goods.Length; index++)
            {
                if (bought[index]) ui.rows[index].color = ui.highlight;
                string cost = bought[index] ? "완료" : $"{price[index]} 냥";
                ui.rowTexts[index].text = $"{index + 1}     {goods[index]}      {cost}";
            }
        }

        private void UpdateInteractionPanel()
        {
            UpdateLabels();
            ui.guide.text = NextActionHint();
            ui.action.text = InteractionPrompt();

            float progress = Mathf.Clamp01(holdTime / holdSeconds);
            RectTransform bar = ui.progress;
            if (!Mathf.Approximately(bar.anchorMin.x, 0f))
                bar.anchorMin = new Vector2(0f, bar.anchorMin.y);
            if (!Mathf.Approximately(bar.anchorMax.x, progress))
                bar.anchorMax = new Vector2(progress, bar.anchorMax.y);
        }

        private string InteractionPrompt()
        {
            if (focusedStation < 0) return "설비에 가까이 가서 바라보세요";
            if (IsWorkStation(focusedStation))
            {
                if (heldTray != null) return "완성한 떡을 먼저 진열하세요";
                if (focusedStation == (int)Station.Cabinet && !BatchStarted)
                    return $"E 꾹   ·   {selectedMenu.Name} 재료 고르기";
                if (!BatchStarted || cooking.IsSteaming || focusedStation != (int)RequiredStation) return NextWork;
                return "E 꾹   ·   " + WorkName;
            }
            if (focusedStation != (int)Station.Checkout) return "E 꾹   ·   한 판 진열";
            return incident switch
            {
                Incident.Flour => "E 꾹   ·   흩어진 가루 쓸기",
                Incident.Tea => "E 꾹   ·   쏟은 차 닦기",
                Incident.Box => "E 꾹   ·   넘어진 상자 치우기",
                _ => "E 꾹   ·   주문 처리"
            };
        }

        private void UpdateLabels()
        {
            for (int index = 0; index < spots.Length; index++)
            {
                Image panel = ui.labels[index];
                var parent = (RectTransform)panel.transform.parent;
                Vector3 world = spots[index].TransformPoint(Vector3.up * ui.labelHeight);
                Vector3 screen = eye.WorldToScreenPoint(world);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screen, null, out var position);

                bool visible = IsStationActive(index) && screen.z > 0f && parent.rect.Contains(position);
                Show(panel.gameObject, visible);
                if (!visible) continue;

                panel.rectTransform.localPosition = position;
                panel.color = index == focusedStation ? ui.highlight : normalLabels[index];
                ui.labelTexts[index].text = StationLabel(index);
            }
        }

        private string StationLabel(int index)
        {
            int shelf = System.Array.IndexOf(shelfIds, index);
            if (shelf < 0) return fixtures[index];

            int count = 0;
            foreach (Tray tray in stock[shelf]) count += tray.BoxesLeft * tray.Menu.PiecesPerBox;
            return $"{fixtures[index]}  {count}개";
        }
    }
}
