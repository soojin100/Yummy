using UnityEngine;
using UnityEngine.InputSystem;
using Oisiku;
using System.Linq;
using System.Collections.Generic;
using Row = Oisiku.RiceIngredientTable.Row;
using Recipe = Oisiku.RiceCakeTable.Row;
using Step = Oisiku.SeolgiCooking.Step;

namespace Oisiku.Boxes
{
    // Owns the hand-off between the two scenes. The minigame owns its own step and camera state.
    [DefaultExecutionOrder(-100)]
    [RequireComponent(typeof(BoxInput), typeof(FiveBoxInventory))]
    public sealed partial class StoreKitchen : MonoBehaviour
    {
        public TakeoutCounter counter;
        public SeolgiCooking cooking;
        public RicePantryPanel pantryPanel;
        public Transform[] stations;
        public GameObject carried;
        readonly RicePantry pantry = new();
        readonly string[] stationNames = { "반죽대", "찜기", "절단대", "제분기", "딸기 손질대", "착즙기", "재료 서랍", "오븐", "가스레인지" };
        Recipe[] menu;
        int selected;
        BoxInput input;
        FiveBoxInventory bag;
        SupplyPhone supplies;
        bool viewing;
        internal int MenuCount => menu?.Length ?? 0;
        public Recipe Current => menu != null && menu.Length > 0 ? menu[Mathf.Clamp(selected, 0, menu.Length - 1)] : null;
        public bool Busy => cooking && cooking.Cabinet && (cooking.IsCooking || cooking.Cabinet.IsPicking || viewing);
        internal bool Started => cooking && (cooking.HasBatch || cooking.HasIngredients);
        internal Row[] Ingredients { get; private set; }
        internal Material Carton => supplies ? supplies.carton : null;
        readonly List<IngredientContainer> containers = new();
        readonly Dictionary<int,GameObject> models = new();
        internal RicePantry Pantry => pantry;
        internal static string Product(Recipe recipe) => "rice:" + recipe.ID;
        void Start()
        {
            input = GetComponent<BoxInput>();
            bag = GetComponent<FiveBoxInventory>();
            counter ??= FindFirstObjectByType<TakeoutCounter>();
            cooking ??= FindFirstObjectByType<SeolgiCooking>();
            pantryPanel ??= FindFirstObjectByType<RicePantryPanel>();
            if(stations == null || stations.Length < stationNames.Length)
                System.Array.Resize(ref stations,stationNames.Length);
            EnsureStationFixtures();
            for(int i=0;i<stations.Length;i++)
                if(!stations[i])
                    stations[i]=ShopFixture.Stations.FirstOrDefault(unit =>
                        unit && unit.id==ShopFixture.FirstStation+i)?.worktop;
            if (!counter || !cooking || !cooking.Cabinet || !pantryPanel)
            {
                Debug.LogError("[StoreKitchen] 계산대·조리 컴포넌트·재료 패널 연결이 누락되었습니다.", this);
                enabled = false;
                return;
            }
            if (!counter.pricing || TableManager.Instance == null)
            {
                Debug.LogError("[StoreKitchen] StorePricing 또는 TableManager 연결이 누락되었습니다.", counter);
                enabled = false;
                return;
            }
            supplies = counter.GetComponent<SupplyPhone>() ?? counter.GetComponentInChildren<SupplyPhone>(true);
            if (!supplies)
            {
                Debug.LogError("[StoreKitchen] 계산대의 SupplyPhone 연결이 누락되었습니다.", counter);
                enabled = false;
                return;
            }
            if (!RiceCakeTable.TryLoadMenu(out menu) || menu.Length == 0)
            {
                input.Say("메뉴 로드 실패 · Resources/Tables 확인");
                enabled = false;
                return;
            }
            counter.kitchen = this;
            supplies.kitchen = this;
            counter.pricing.cooking = cooking;
            var ingredientTable = TableManager.Instance.GetTable<RiceIngredientTable>();
            if (ingredientTable == null)
            {
                Debug.LogError("[StoreKitchen] RiceIngredientTable을 불러오지 못했습니다.", this);
                enabled = false;
                return;
            }
            pantryPanel.Initialize(ingredientTable);
            pantryPanel.gameObject.SetActive(false);
            foreach (var recipe in menu)
                counter.pricing.RegisterRecipe(Product(recipe), recipe);
            cooking.ConnectPantry(pantry);
            Ingredients = ingredientTable.Ingredients.OrderBy(row => row.ID).ToArray();
            foreach (var row in Ingredients)
            {
                var model = Resources.Load<GameObject>(row.PrefabPath);
                if (!model || row.PackGrams <= 0 || row.Storage < 0 || row.Storage > 2 ||
                    (row.Storage != 0 && row.SpoilSeconds <= 0))
                    throw new System.InvalidOperationException("재료 설정 확인 " + row.Name);
                models.Add(row.ID,model);
            }
            pantry.Consumed += Consume;
            foreach (var shelf in FindObjectsByType<IngredientContainer>(FindObjectsSortMode.None))
            {
                if(shelf.GetComponent<DisplaySlot>()) continue;
                shelf.Bind(this);
                containers.Add(shelf);
            }
            foreach (var box in FindObjectsByType<CarryBox>(FindObjectsSortMode.None))
                if (box.kind == BoxKind.Ingredient && box.itemId.StartsWith("raw:"))
                {
                    var row = Ingredients.FirstOrDefault(candidate => box.itemId == "raw:" + candidate.ID);
                    if (row != null) Fill(box, row);
                    else Debug.LogWarning($"[StoreKitchen] 등록되지 않은 재료 상자를 건너뜁니다: {box.itemId}", box);
                }
        }

        // 일부 RiceShopScene 조리 모델은 시각 프리팹만 연결하고
        // ShopFixture를 직렬화하지 않은 이전 구성을 포함할 수 있다.
        // 이미 연결된 stations 배열을 기준으로 누락된 컴포넌트만 보정한다.
        void EnsureStationFixtures()
        {
            if (stations == null) return;
            int count = Mathf.Min(stations.Length, stationNames.Length);
            for (int i = 0; i < count; i++)
            {
                var worktop = stations[i];
                if (!worktop) continue;
                var fixture = worktop.GetComponentInParent<ShopFixture>();
                if (!fixture) fixture = worktop.gameObject.AddComponent<ShopFixture>();
                fixture.id = ShopFixture.FirstStation + i;
                if (!fixture.worktop) fixture.worktop = worktop;
                ShopFixture.Stations.Add(fixture);
            }
        }

        // 일부 RiceShopScene 조리 모델은 시각 프리팹만 연결하고
        // ShopFixture를 직렬화하지 않은 이전 구성을 포함할 수 있다.
        // 이미 연결된 stations 배열을 기준으로 누락된 컴포넌트만 보정한다.
        void EnsureStationFixtures()
        {
            if (stations == null) return;
            int count = Mathf.Min(stations.Length, stationNames.Length);
            for (int i = 0; i < count; i++)
            {
                var worktop = stations[i];
                if (!worktop) continue;
                var fixture = worktop.GetComponentInParent<ShopFixture>();
                if (!fixture) fixture = worktop.gameObject.AddComponent<ShopFixture>();
                fixture.id = ShopFixture.FirstStation + i;
                if (!fixture.worktop) fixture.worktop = worktop;
                ShopFixture.Stations.Add(fixture);
            }
        }

        void Lock(bool value)
        {
            input.blocked = input.atCounter = value;
            input.skipClickFrame = Time.frameCount;
        }

        void Update()
        {
            if (!counter || !cooking || !cooking.Cabinet || !pantryPanel || !supplies || !input || !bag) return;
            // 예외나 씬 전환으로 조리 모달이 닫혔는데 입력 잠금만 남으면
            // 이후 E·레이캐스트·포커스 카드가 모두 사라진다. 실제 모달이
            // 활성인 경우에는 유지하고, 아무 모달도 없을 때만 복구한다.
            if (!cooking.Cabinet.IsPicking && !cooking.IsCooking && !viewing &&
                input.blocked && !input.atCounter)
                Lock(false);
            AgeStock();
            if (cooking.Cabinet.IsPicking)
            {
                var keyboard = Keyboard.current;
                var mouse = Mouse.current;
                if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
                {
                    cooking.Cabinet.InterruptPicking();
                    return;
                }
                if (keyboard == null || mouse == null)
                {
                    // 입력 장치가 잠깐 재연결되는 프레임에도 닫힘 보간은
                    // 계속 진행해 카메라가 중간 위치에 멈추지 않게 한다.
                    cooking.Cabinet.TickPicking(Time.deltaTime, Vector2.zero, false, false, false);
                    return;
                }
                // 재료 선택 완료의 E는 TickPicking의 포인터/애니메이션
                // 분기보다 먼저 확정한다. 기존에는 같은 프레임에 E가 들어와도
                // openFraction 또는 remaining 검사에 막혀 아무 반응 없이
                // 소모될 수 있었다.
                bool confirmKey = keyboard.eKey.wasPressedThisFrame ||
                    keyboard.enterKey.wasPressedThisFrame ||
                    keyboard.numpadEnterKey.wasPressedThisFrame ||
                    keyboard.spaceKey.wasPressedThisFrame;
                if (confirmKey)
                {
                    if (cooking.Cabinet.ConfirmSelectionFromHud())
                    {
                        Cursor.lockState = CursorLockMode.Locked;
                        Cursor.visible = false;
                        return;
                    }
                    if (cooking.Cabinet.CanConfirmSelection == false &&
                        cooking.Cabinet.IsPicking)
                        input.Say(cooking.Cabinet.Progress + " · 필요한 재료를 모두 선택하세요");
                }
                cooking.Cabinet.TickPicking(Time.deltaTime,mouse.position.ReadValue(),
                    mouse.leftButton.wasPressedThisFrame,false,
                    false);
                if (!cooking.Cabinet.IsPicking)
                {
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                    Lock(false);
                }
                return;
            }
            if (cooking.IsCooking)
            {
                if (Keyboard.current?.escapeKey.wasPressedThisFrame == true)
                {
                    cooking.CancelCooking();
                    return;
                }
                // ESC 직후 pause/timeScale이 0이어도 카메라 복귀와 CompleteCancel은
                // 진행되어야 입력 잠금(blocked/atCounter)이 남지 않는다.
                float cookingDelta = cooking.IsCameraMoving ? Time.unscaledDeltaTime : Time.deltaTime;
                cooking.Tick(cookingDelta, Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame);
                if (!cooking.IsCooking)
                {
                    FinishStep();
                    Lock(false);
                }
                return;
            }
            var keys = Keyboard.current;
            if (viewing)
            {
                if (keys != null && (keys.cKey.wasPressedThisFrame || keys.escapeKey.wasPressedThisFrame))
                {
                    viewing = false;
                    if (pantryPanel) pantryPanel.gameObject.SetActive(false);
                    Lock(false);
                    return;
                }
                if (keys != null && keys.vKey.wasPressedThisFrame) Cycle();
                if (pantryPanel) pantryPanel.Refresh(pantry, Current, Started, false);
                return;
            }
            cooking.WaitForSteam(Time.deltaTime);
            if (keys == null || input.blocked || input.atCounter || input.CarryingMeal || Time.timeScale == 0) return;
            if (keys.vKey.wasPressedThisFrame) Cycle();
            // E 입력의 소유권은 BoxInput.Interact 하나로 유지한다.
            // 실행 순서가 바뀌거나 Game 뷰 포커스가 한 프레임 늦어져도
            // 주방 컴포넌트가 같은 판정을 한 번 더 전달할 수 있게 한다.
            if (keys.eKey.wasPressedThisFrame && !input.blocked && !input.atCounter)
            {
                if (input.Interact()) return;
            }
            if (keys.cKey.wasPressedThisFrame)
            {
                viewing = true;
                Lock(true);
                if (pantryPanel)
                {
                    pantryPanel.gameObject.SetActive(true);
                    pantryPanel.Refresh(pantry, Current, Started, false);
                }
                return;
            }
            // E 조리 입력은 BoxInput.Interact 하나만 소유한다.
            // 이 컴포넌트는 -100 실행순서라 BoxInput보다 먼저 실행되므로
            // 여기서 다시 레이캐스트하면 이전 프레임 대상과 현재 안내가
            // 달라지고, 조리대에서는 E가 먹지 않는 현상이 생긴다.
        }

        internal void RegisterStorage(Transform cabinet)
        {
            foreach(var slot in cabinet.GetComponentsInChildren<IngredientContainer>())
            {
                slot.Bind(this);
                containers.Add(slot);
            }
        }
        internal void UnregisterStorage(Transform cabinet)
        {
            foreach(var slot in cabinet.GetComponentsInChildren<IngredientContainer>(true))
                containers.Remove(slot);
        }
        internal IEnumerable<IngredientContainer> Containers => containers;
        internal string StationName(int index) => stationNames[index];

        bool trayHidden;

        void LateUpdate()
        {
            if (!cooking || !cooking.Cabinet || !bag || !input) return;
            if (!Busy && cooking.HasIngredients)
            {
                bool hide = bag.Occupied || input.atCounter || input.CarryingMeal;
                if (hide != trayHidden)
                {
                    if (hide) cooking.Cabinet.HideTray();
                    else cooking.Cabinet.ShowTray();
                    trayHidden = hide;
                }
            }
            if (carried) carried.SetActive(!bag.Occupied && !input.CarryingMeal && !input.atCounter);
        }
    }
}
