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
        internal int MenuCount => menu.Length;
        public Recipe Current => menu[selected];
        public bool Busy => cooking.IsCooking || cooking.Cabinet.IsPicking || viewing;
        internal bool Started => cooking.HasBatch || cooking.HasIngredients;
        internal Row[] Ingredients { get; private set; }
        internal Material Carton => supplies.carton;
        readonly List<IngredientContainer> containers = new();
        readonly Dictionary<int,GameObject> models = new();
        internal RicePantry Pantry => pantry;
        internal static string Product(Recipe recipe) => "rice:" + recipe.ID;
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
            counter.pricing.cooking = cooking;
            pantryPanel.Initialize(TableManager.Instance.GetTable<RiceIngredientTable>());
            pantryPanel.gameObject.SetActive(false);
            foreach (var recipe in menu)
                counter.pricing.RegisterRecipe(Product(recipe), recipe);
            cooking.ConnectPantry(pantry);
            Ingredients = TableManager.Instance.GetTable<RiceIngredientTable>().Ingredients.OrderBy(row => row.ID).ToArray();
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
                    Fill(box,Ingredients.First(row => box.itemId == "raw:"+row.ID));
        }

        void Lock(bool value)
        {
            input.blocked = input.atCounter = value;
            input.skipClickFrame = Time.frameCount;
        }

        void Update()
        {
            AgeStock();
            if (cooking.Cabinet.IsPicking)
            {
                var keyboard = Keyboard.current;
                var mouse = Mouse.current;
                if (keyboard == null || mouse == null) return;
                if (keyboard.escapeKey.wasPressedThisFrame)
                {
                    cooking.Cabinet.InterruptPicking();
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                    Lock(false);
                    return;
                }
                cooking.Cabinet.TickPicking(Time.deltaTime,mouse.position.ReadValue(),
                    mouse.leftButton.wasPressedThisFrame,false,
                    keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame);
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
                    Lock(false);
                    return;
                }
                cooking.Tick(Time.deltaTime, Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame);
                if (!cooking.IsCooking) FinishStep();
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
            if (keys.eKey.wasPressedThisFrame && !input.Pushing && (!bag.Held || ReadyTray) && !input.TargetsCrateOrCart())
            {
                int station = Focus();
                if (station >= 0) Work(station);
            }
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
            carried.SetActive(!bag.Occupied && !input.CarryingMeal && !input.atCounter);
        }
    }
}
