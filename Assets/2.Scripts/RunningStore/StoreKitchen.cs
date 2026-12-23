using UnityEngine;
using UnityEngine.InputSystem;
using RainbowBridge;
using Recipe = RainbowBridge.RiceCakeTable.Row;
using Step = RainbowBridge.SeolgiCooking.Step;

namespace Oisiku.Boxes
{
    // Owns the hand-off between the two scenes. The minigame owns its own step and camera state.
    [DefaultExecutionOrder(-100)]
    [RequireComponent(typeof(BoxInput), typeof(FiveBoxInventory))]
    public sealed class StoreKitchen : MonoBehaviour
    {
        public TakeoutCounter counter;
        public SeolgiCooking cooking;
        public RicePantryPanel pantryPanel;
        public Transform[] stations;
        public GameObject carried;
        readonly RicePantry pantry = new();
        readonly string[] stationNames = { "반죽대", "찜기", "절단대", "제분기", "딸기 손질대", "착즙기" };
        Recipe[] menu;
        int selected;
        BoxInput input;
        FiveBoxInventory bag;
        SupplyPhone supplies;
        bool viewing;
        public Recipe Current => menu[selected];
        public bool Busy => cooking.IsCooking || viewing;
        internal RicePantry Pantry => pantry;
        internal static string Product(Recipe recipe) => "rice:" + recipe.ID;
        internal static string Kit(Recipe recipe) => "kit:" + recipe.ID;
        internal static int Cost(Recipe recipe) => (int)decimal.Ceiling(recipe.TrayCost);

        void Start()
        {
            input = GetComponent<BoxInput>();
            bag = GetComponent<FiveBoxInventory>();
            supplies = counter.GetComponent<SupplyPhone>();
            if (!RiceCakeTable.TryLoadMenu(out menu) || menu.Length == 0)
            {
                input.Say("메뉴 로드 실패 · Resources/Tables 확인");
                enabled = false;
                return;
            }
            counter.kitchen = this;
            supplies.kitchen = this;
            pantryPanel.Initialize(TableManager.Instance.GetTable<RiceIngredientTable>());
            pantryPanel.gameObject.SetActive(false);
            foreach (var recipe in menu)
                counter.pricing.RegisterRecipe(Product(recipe), recipe);
            foreach (var box in FindObjectsByType<CarryBox>(FindObjectsSortMode.None))
                if (box.kind == BoxKind.Ingredient && FindKit(box) is Recipe recipe)
                    box.ingredientCost = Cost(recipe);
        }

        Recipe FindKit(CarryBox box) => System.Array.Find(menu, r => Kit(r) == box.itemId);
        internal void Cycle()
        {
            if (!cooking.HasBatch) selected = (selected + 1) % menu.Length;
        }

        internal int Required => cooking.NextStep(Current) switch
        {
            Step.GrindMugwort => 3,
            Step.RemoveStems => 4,
            Step.BlendStrawberries => 5,
            Step.MixFlour => 0,
            Step.Slice => 2,
            _ => 1
        };

        internal int Focus()
        {
            // Aim at the work surface, including the areas above the cabinet colliders.
            Transform eye = input.view.transform;
            float best = .68f;
            int result = -1;
            for (int i = 0; i < stations.Length; ++i)
            {
                var station = stations[i];
                if (!station || !station.gameObject.activeInHierarchy) continue;
                Vector3 delta = station.position - eye.position;
                float along = Vector3.Dot(eye.forward, delta);
                if (along <= 0 || delta.magnitude > 2.45f) continue;
                float distance = (delta - eye.forward * along).magnitude;
                if (distance >= best) continue;
                if (Physics.Raycast(eye.position, eye.forward, out var hit, along - .08f, input.targetMask,
                    QueryTriggerInteraction.Ignore) && !hit.transform.IsChildOf(station)
                    && !((i == 3 || i == 5) && hit.transform.IsChildOf(station.parent))) continue;
                result = i;
                best = distance;
            }
            return result;
        }

        internal string Guide
        {
            get
            {
                if (cooking.IsSteaming) return $"{Current.Name}  찌는 중 {cooking.SecondsLeft}초";
                string next = $"{Current.Name}  →  {stationNames[Required]}";
                if (bag.Held && bag.Held.kind == BoxKind.Ingredient)
                    return bag.Held.itemName + "   ·   주방 작업대를 보고 E  재료 넣기   ·   I  재고";
                int station = Focus();
                string action = station < 0 ? "주방은 시작 위치 뒤편" :
                    stationNames[station] + (station == Required ? "  E 작업" : "");
                return next + "   ·   " + action + (cooking.HasBatch ? "" : "   Q 메뉴") + "   I 재고";
            }
        }

        void Lock(bool value)
        {
            input.blocked = input.atCounter = value;
            input.skipClickFrame = Time.frameCount;
        }

        void Update()
        {
            if (cooking.IsCooking)
            {
                cooking.Tick(Time.deltaTime, Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame);
                if (!cooking.IsCooking) FinishStep();
                return;
            }
            var keys = Keyboard.current;
            if (viewing)
            {
                if (keys != null && keys.qKey.wasPressedThisFrame) Cycle();
                pantryPanel.Refresh(pantry, Current, cooking.HasBatch, false);
                if (keys != null && (keys.iKey.wasPressedThisFrame || keys.escapeKey.wasPressedThisFrame))
                {
                    viewing = false;
                    pantryPanel.gameObject.SetActive(false);
                    Lock(false);
                }
                return;
            }
            cooking.WaitForSteam(Time.deltaTime);
            if (keys == null || input.blocked || input.atCounter || input.CarryingMeal || Time.timeScale == 0) return;
            if (keys.qKey.wasPressedThisFrame) Cycle();
            if (keys.iKey.wasPressedThisFrame)
            {
                viewing = true;
                Lock(true);
                pantryPanel.gameObject.SetActive(true);
                pantryPanel.Refresh(pantry, Current, cooking.HasBatch, false);
                return;
            }
            if (keys.eKey.wasPressedThisFrame)
            {
                int station = Focus();
                if (station >= 0) Work(station);
            }
        }

        internal bool Work(int station)
        {
            if (Busy || input.blocked || bag.SelectedFurniture != null) return false;
            if (bag.Held)
            {
                var box = bag.Held;
                if (box.kind != BoxKind.Ingredient || FindKit(box) is not Recipe recipe || box.Quantity != 1)
                {
                    input.Say("빈 슬롯을 선택하세요");
                    return false;
                }
                foreach (var item in recipe.GramsPerTray)
                    if (item.Value > int.MaxValue - pantry.GetGrams(item.Key)) return false;
                if (!bag.RemoveHeld(box)) return false;
                foreach (var item in recipe.GramsPerTray) pantry.AddGrams(item.Key, item.Value);
                box.DisposeBox();
                if (!cooking.HasBatch) selected = System.Array.IndexOf(menu, recipe);
                input.Say(recipe.Name + " 재료 입고 완료");
                return true;
            }
            if (cooking.IsSteaming || station != Required)
            {
                input.Say(Guide);
                return false;
            }
            if (!cooking.HasBatch && !pantry.TryConsumeTray(Current, out string shortage))
            {
                input.Say(shortage + "  ·  거치대 재료 상자를 가져오세요");
                return false;
            }
            Lock(true);
            cooking.BeginWork(Current);
            return true;
        }

        internal void FinishStep()
        {
            Lock(false);
            if (cooking.HasBatch) return;
            cooking.ClearHands();
            var recipe = Current;
            var result = supplies.CreateCrate(recipe.Name, input.view.transform.position, recipe.Tint);
            var grade = (BoxGrade)Mathf.Clamp(cooking.Grade, 0, 4);
            var storage = recipe.MachineType == RiceCakeTable.Machine.Juicer ?
                BoxStorage.Refrigerated : BoxStorage.Normal;
            result.SetContents(Product(recipe), recipe.Name, BoxKind.Food, storage, grade, recipe.ProductionCount);
            if (!bag.TryPickUp(result)) result.transform.position = supplies.Point + Vector3.up * .17f;
            input.Say(result.Label + (grade == BoxGrade.F ? "  폐기 필요" :
                storage == BoxStorage.Refrigerated ? "  냉장 진열" : "  상온 진열"));
        }

        void LateUpdate()
        {
            carried.SetActive(!bag.Occupied && !input.CarryingMeal && !input.atCounter);
        }
    }
}
