using UnityEngine;
using UnityEngine.InputSystem;
using RainbowBridge;
using System.Linq;
using System.Collections.Generic;
using Row = RainbowBridge.RiceIngredientTable.Row;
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

        internal IngredientContainer Fill(CarryBox box, Row row)
        {
            var container = box.gameObject.AddComponent<IngredientContainer>();
            container.Bind(this,box,row);
            containers.Add(container);
            return container;
        }

        internal void TrackPack(IngredientContainer pack)=>containers.Add(pack);

        internal Transform Model(Row row, Transform parent)
        {
            var instance = Instantiate(models[row.ID],parent,false);
            foreach (var collider in instance.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            return instance.transform;
        }

        void Consume(int id, int grams)
        {
            foreach (var shelf in containers)
            {
                if (!shelf || !shelf.IsShelf || shelf.Item?.ID != id) continue;
                grams = shelf.Consume(grams);
                if (grams == 0) return;
            }
            Debug.LogError($"재고 불일치 {id} · {grams}g");
        }

        internal void Spoiled(Row row, int grams)
        {
            int loss = Mathf.RoundToInt(row.PricePerKg * grams / 1000f);
            counter.waste.Spoil(loss);
            input.Say(row.Name+" 변질 · 자동 폐기 · 보관 온도를 확인하세요");
        }

        void AgeStock()
        {
            if (counter.day.Phase == DayPhase.Report) return;
            for (int i = containers.Count - 1; i >= 0; --i)
            {
                if (!containers[i]) containers.RemoveAt(i);
                else containers[i].Age(Time.deltaTime);
            }
        }

        internal Recipe RecipeAt(int index)=>menu[index];
        internal bool SelectRecipe(int index)
        {
            if(Started || Busy || index<0 || index>=menu.Length) return false;
            selected=index;
            return true;
        }

        internal void Cycle()
        {
            if (!Started) selected = (selected + 1) % menu.Length;
        }

        internal int Required => !Started ? 6 : Station(cooking.NextStep(Current));
        internal static int Station(Step step) => step switch
        {
            Step.GrindMugwort => 3,
            Step.RemoveStems => 4,
            Step.BlendStrawberries => 5,
            Step.MixFlour => 0,
            Step.Slice or Step.떡빚기 => 2,
            Step.팥앙금 => 8,
            Step.Bake => 7,
            _ => 1
        };

        ShopFixture focus;
        internal bool Linked(ShopFixture f)=>f.IsKitchen && stations[f.id-ShopFixture.FirstStation]==f.worktop;
        internal bool StationBusy(ShopFixture f)
        {
            if(!Linked(f)) return false;
            int index=f.id-ShopFixture.FirstStation;
            return (index==6 && cooking.Cabinet.IsPicking) || (index==1 && cooking.IsSteaming) ||
                ((Started || cooking.IsCooking) && index==Required);
        }
        internal ShopFixture AimedStation()=>Focus()>=0?focus:null;

        internal int Focus()
        {
            focus=null;
            // Aim at the work surface, including the areas above the cabinet colliders.
            Transform eye = input.view.transform;
            if(Physics.Raycast(eye.position,eye.forward,out var direct,2.45f,input.targetMask,QueryTriggerInteraction.Ignore))
            {
                var unit=direct.collider.GetComponentInParent<ShopFixture>();
                if(unit && unit.IsKitchen){focus=unit;return unit.id-ShopFixture.FirstStation;}
            }
            float best = .68f;
            int result = -1;
            foreach(var unit in ShopFixture.Stations)
            {
                int i=unit.id-ShopFixture.FirstStation;
                var station = unit.worktop;
                if (!station || !station.gameObject.activeInHierarchy) continue;
                Vector3 delta = station.position - eye.position;
                float along = Vector3.Dot(eye.forward, delta);
                if (along <= 0 || delta.magnitude > 2.45f) continue;
                float distance = (delta - eye.forward * along).magnitude;
                if (distance >= best) continue;
                if (Physics.Raycast(eye.position, eye.forward, out var hit, along - .08f, input.targetMask,
                    QueryTriggerInteraction.Ignore) && !hit.transform.IsChildOf(unit.transform)) continue;
                focus=unit;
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
                    return bag.Held.ingredients && bag.Held.ingredients.Opened ? "재료 보관대 · 좌클릭 꾹 적재 / 우클릭 꾹 회수" : "E 상자 열기   ·   I 재고";
                if (Required==2 && !ReadyTray) return next+" · 빈 쟁반을 들고 절단대에서 E";
                int station = Focus();
                string action = station < 0 ? "주방은 시작 위치 뒤편" :
                    stationNames[station] + (station == Required ? "  E 작업" : "");
                return next + "   ·   " + action + (Started ? "" : "   Q 메뉴") + "   I 재고";
            }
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
                cooking.Cabinet.TickPicking(Time.deltaTime,mouse.position.ReadValue(),
                    mouse.leftButton.wasPressedThisFrame,keyboard.escapeKey.wasPressedThisFrame,
                    keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame);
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
                cooking.Tick(Time.deltaTime, Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame);
                if (!cooking.IsCooking) FinishStep();
                return;
            }
            var keys = Keyboard.current;
            if (viewing)
            {
                if (keys != null && keys.qKey.wasPressedThisFrame) Cycle();
                pantryPanel.Refresh(pantry, Current, Started, false);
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
                pantryPanel.Refresh(pantry, Current, Started, false);
                return;
            }
            if (keys.eKey.wasPressedThisFrame && !input.Pushing && (!bag.Held || ReadyTray) && !input.TargetsCrateOrCart())
            {
                int station = Focus();
                if (station >= 0) Work(station);
            }
        }

        bool ReadyTray => bag.Held && bag.Held.tray!=null && bag.Held.Quantity==0 &&
            bag.Held.tray.Capacity>=Current.ProductionCount;

        internal bool Work(int station)
        {
            if (Busy || input.blocked || bag.SelectedFurniture != null) return false;
            if (station==2 && Required==2)
            {
                if (!ReadyTray) { input.Say("빈 쟁반을 들고 절단대에서 작업하세요"); return false; }
            }
            else if (bag.Held) return false;
            if (focus && focus.id==station+ShopFixture.FirstStation && (station==6 && !Started || station==Required && !cooking.IsSteaming))
            {
                if(focus.cook){input.Say("직원이 사용 중입니다");return false;}
                var linked=stations[station].GetComponentInParent<ShopFixture>(true);
                if(linked && linked!=focus) focus.ExchangeWorktop(linked);
            }
            if (station == 6 && !Started)
            {
                if (!cooking.Cabinet.TryOpen(Current,out string error))
                {
                    input.Say(error);
                    return false;
                }
                Lock(true);
                cooking.EnableIngredientCursor();
                return true;
            }
            if (!Started || cooking.IsSteaming || station != Required)
            {
                input.Say(Guide);
                return false;
            }
            Lock(true);
            cooking.BeginWork(Current);
            return true;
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

        internal CarryBox EmptyTray(Vector3 position)
        {
            var tray=Instantiate(FurnitureTable.Data.Rows[11].Model,position,Quaternion.identity).GetComponent<CarryBox>();
            tray.SetContents(Product(Current),Current.Name,BoxKind.Food,BoxStorage.Normal,BoxGrade.B,0);
            tray.tray = new CakeTray(tray,counter.pricing,supplies.carton,24);
            return tray;
        }

        internal void FillTray(Recipe recipe, BoxGrade grade, CarryBox result)
        {
            var storage = recipe.MachineType == RiceCakeTable.Machine.Juicer ?
                BoxStorage.Refrigerated : BoxStorage.Normal;
            result.SetContents(Product(recipe), recipe.Name, BoxKind.Food, storage, grade, recipe.ProductionCount);

        }

        internal void FinishStep()
        {
            Lock(false);
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            if (cooking.HasBatch) return;
            cooking.ClearHands();
            var grade = (BoxGrade)Mathf.Clamp(cooking.Grade, 0, 4);
            var result = bag.Held;
            FillTray(Current, grade, result);
            input.Say(result.Label + (grade == BoxGrade.F ? "  폐기 필요" :
                result.storage == BoxStorage.Refrigerated ? "  냉장 진열" : "  상온 진열"));
        }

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
