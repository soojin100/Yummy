#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using RainbowBridge;

namespace Oisiku.Boxes
{
    public static class SimulatorCheck
    {
        [MenuItem("Tools/Oisiku/Check Store Simulator (Play Mode)")]
        static void Run()
        {
            var kitchen = Object.FindFirstObjectByType<StoreKitchen>();
            if (!Application.isPlaying || !kitchen || kitchen.counter.day.Phase != DayPhase.Preparation)
            {
                Debug.LogWarning("새 StoreSimulatorScene에서 플레이 직후 실행하세요.");
                return;
            }
            kitchen.StartCoroutine(Check(kitchen));
        }

        static void Require(bool condition, string label)
        {
            if (!condition) throw new System.Exception("StoreSimulator failed: " + label);
        }

        static IEnumerator Check(StoreKitchen kitchen)
        {
            yield return null;
            if (Mouse.current == null) InputSystem.AddDevice<Mouse>();
            if (Keyboard.current == null) InputSystem.AddDevice<Keyboard>();
            var counter = kitchen.counter;
            var bag = kitchen.GetComponent<FiveBoxInventory>();
            var cooking = kitchen.cooking;
            var input = kitchen.GetComponent<BoxInput>();
            if (Application.isBatchMode)
            {
                kitchen.GetComponent<DemoWalk>().enabled = false;
                input.blocked = false;
            }
            var eye = input.view.transform;
            var position = eye.position;
            var rotation = eye.rotation;
            for (int i = 0; i < kitchen.stations.Length; ++i)
            {
                var station = kitchen.stations[i];
                eye.position = station.position + Vector3.up * .55f - station.forward * (i == 6 ? -1.2f : 1.2f);
                eye.LookAt(station);
                Require(kitchen.Focus() == i, "station focus " + i);
            }
            eye.SetPositionAndRotation(position, rotation);
            var finish = typeof(SeolgiCooking).GetMethod("FinishStep", BindingFlags.Instance | BindingFlags.NonPublic);
            var phone = counter.GetComponent<SupplyPhone>();
            var racks = Object.FindObjectsByType<IngredientContainer>(FindObjectsSortMode.None)
                .Where(r=>r.IsShelf && !r.GetComponent<DisplaySlot>()).ToList();
            Require(racks.Count == 16 && Camera.allCamerasCount == 1, "shelves and camera");
            var crates = Object.FindObjectsByType<CarryBox>(FindObjectsSortMode.None)
                .Where(b => b.ingredients).OrderBy(b => b.ingredients.Item.ID).ToArray();
            Require(crates.Length == 6 && kitchen.Ingredients.Length == 12, "starter crates");
            var firstStand=crates[0].Stand;
            Require(bag.TryPickUp(crates[0]) && input.Interact() && crates[0].ingredients.Opened, "open held");
            Require(bag.TryPlace(firstStand), "replace test box");
            var cabinet = cooking.Cabinet;
            const BindingFlags privateMember = BindingFlags.NonPublic | BindingFlags.Instance;
            var models = (System.Array)typeof(IngredientCabinet).GetField("ingredients",privateMember).GetValue(cabinet);
            var transfer = typeof(IngredientCabinet).GetMethod("BeginTransfer",privateMember);
            for (int index = 0; index < 6; index++)
            {
                var recipe = kitchen.Current;
                foreach(var item in recipe.GramsPerTray)
                {
                    var row = kitchen.Ingredients.First(r=>r.ID==item.Key);
                    if(kitchen.Pantry.GetGrams(row.ID)>=item.Value) continue;
                    var bin = racks.FirstOrDefault(r=>r.Item==row && r.Count<8) ??
                        racks.First(r=>r.Count==0 && r.storage==IngredientContainer.Needs(row));
                    var raw = crates.FirstOrDefault(b=>b.ingredients.Item.ID==row.ID && b.ingredients.Grams+kitchen.Pantry.GetGrams(row.ID)>=item.Value);
                    if(!raw) raw=phone.CreateCrate("Check",Vector3.up*8,Color.white,false);
                    var stock = raw.ingredients ? raw.ingredients : kitchen.Fill(raw,row);
                    if(!stock.Opened) Require(!bin.Transfer(stock,false),"sealed");
                    stock.Open();
                    Require(stock.Count>0 && bin.Transfer(stock,false) && bin.Transfer(stock,true),"move and recover");
                    while(stock.Count>0 && kitchen.Pantry.GetGrams(row.ID)<item.Value)
                    {
                        if(bin.Count==8) bin=racks.First(r=>r.Count==0 && r.storage==IngredientContainer.Needs(row));
                        Require(bin.Transfer(stock,false),"stock ingredient");
                    }
                    int safe=bin.Grams;
                    bin.Age(3600);
                    Require(bin.Grams==safe,"safe storage");
                }
                Require(recipe.GramsPerTray.All(p=>kitchen.Pantry.GetGrams(p.Key)>=p.Value),"prepared stock "+recipe.ID);
                var before = recipe.GramsPerTray.ToDictionary(pair=>pair.Key,pair=>kitchen.Pantry.GetGrams(pair.Key));
                Require(!kitchen.Work(0) && kitchen.Work(6), "open cabinet");
                cabinet.TickPicking(1,Vector2.zero,false,false,false);
                foreach(var item in recipe.GramsPerTray)
                {
                    var model = models.Cast<object>().First(o=>(int)o.GetType().GetField("id").GetValue(o)==item.Key);
                    transfer.Invoke(cabinet,new object[]{model,false});
                    cabinet.TickPicking(1,Vector2.zero,false,false,false);
                }
                cabinet.TickPicking(1,Vector2.zero,false,false,true);
                yield return new WaitForSeconds(.7f);
                Require(!cabinet.IsPicking && cooking.HasIngredients, "tray confirmed");
                foreach (var step in recipe.Steps)
                {
                    cooking.WaitForSteam(recipe.SteamTime + 1);
                    Require(cooking.NextStep(recipe) == step && kitchen.Work(kitchen.Required), "begin " + step);
                    cooking.Tick(2, false);
                    // Exercise real stage setup, camera, completion and steam. Substitute only the minigame score.
                    int rounds=recipe.IsLayered && (step==SeolgiCooking.Step.MixFlour ||
                        step==SeolgiCooking.Step.FillSteamer) ? 3 : 1;
                    for(int layer=0; layer<rounds; ++layer)
                    {
                        if(cooking.SelectingIngredient)
                            typeof(SeolgiCooking).GetMethod("EndSelection",privateMember).Invoke(cooking,null);
                        finish.Invoke(cooking, new object[] { 2 });
                        cooking.Tick(2, false);
                    }
                    cooking.Tick(2, false);
                    Require(!cooking.IsCooking, "camera exit");
                    kitchen.FinishStep();
                }
                foreach (var item in recipe.GramsPerTray)
                    Require(kitchen.Pantry.GetGrams(item.Key) == before[item.Key]-item.Value, "single deduction");
                var product = bag.Held;
                Require(product && product.Quantity == recipe.ProductionCount && product.grade == BoxGrade.A &&
                    product.itemId == StoreKitchen.Product(recipe), "production " + recipe.ID);
                var shelf = counter.shelfRoot.GetComponentsInChildren<DisplaySlot>().First(s => s.storage == product.storage && s.Count == 0);
                shelf.pricing = counter.pricing;
                for (int i = 0; i < 4; ++i) Require(shelf.MoveOne(product, false), "stock");
                if (recipe.ID != 1001)
                    for (int i = 0; i < 4; ++i) Require(shelf.MoveOne(product, true), "recover");
                Require(bag.RemoveHeld(product), "clear product");
                product.DisposeBox();
                kitchen.Cycle();
                Debug.Log("SIM menu OK " + recipe.ID);
                yield return null;
            }
            phone.delay=0;
            var ordered=kitchen.Ingredients[4];
            var tablet=counter.GetComponent<PriceTablet>();
            typeof(PriceTablet).GetField("tab",privateMember).SetValue(tablet,1);
            typeof(PriceTablet).GetField("shown",privateMember).SetValue(tablet,true);
            yield return null;
            var orderButtons=kitchen.GetComponent<BoxBarUI>().canvas.GetComponentsInChildren<UnityEngine.UI.Button>()
                .Where(b=>b.name.StartsWith("Ingredient")).ToArray();
            Require(orderButtons.Length==12,"12 order buttons");
            orderButtons.Single(b=>b.name=="Ingredient4 Button").onClick.Invoke();
            yield return null;
            orderButtons.Single(b=>b.name=="Ingredient10 Button").onClick.Invoke();
            yield return null;
            tablet.HideForPlacement();
            yield return null;
            var delivered = Object.FindObjectsByType<CarryBox>(FindObjectsSortMode.None)
                .First(b=>b.ingredients && b.ingredients.Item==ordered && !b.ingredients.Opened);
            Require(phone.Queued==1 && delivered.Quantity==8 && counter.day.Purchases==25000,"order snapshot");
            eye.position=delivered.transform.position+new Vector3(0,.9f,-.9f);
            eye.LookAt(delivered.transform);
            Physics.SyncTransforms();
            Require(input.Interact() && delivered.ingredients.Opened && delivered.Quantity==8 && !delivered.Owner,
                "open on floor without consuming box");
            eye.SetPositionAndRotation(position,rotation);
            counter.customers.diningChance = 0;
            counter.customers.dailyLimit = 1;
            counter.pricing.baseChance = 1;
            counter.Use(input);
            float until = Time.time + 60;
            int packed = 0;
            while (counter.Sales == 0 && Time.time < until)
            {
                var piece = Object.FindObjectsByType<CheckoutPiece>(FindObjectsSortMode.None)
                    .FirstOrDefault(p => p.GetComponent<Collider>().enabled);
                if (piece)
                {
                    Require(!counter.StaffStep(), "cannot pay before packing");
                    piece.Pack();
                    packed++;
                }
                else if (packed == 4)
                {
                    counter.Use(input);
                    yield return null;
                    Require(counter.Serving, "open checkout");
                    var buttons = kitchen.GetComponent<BoxBarUI>().canvas
                        .GetComponentsInChildren<UnityEngine.UI.Button>();
                    void Click(string key) => buttons.First(b => b.name == key + " Button").onClick.Invoke();
                    Click("Pay");
                    yield return null;
                    Require(counter.Sales == 0 && counter.Serving, "reject wrong change");
                    Click("Coin500");
                    yield return null;
                    Click("Coin100");
                    yield return null;
                    Click("Pay");
                }
                yield return null;
            }
            Require(packed == 4 && counter.Revenue == 10400 && counter.day.SoldCost == 2880, "sale and cost");
            var basket = counter.returns.GetComponentInChildren<CarryBox>();
            Require(bag.TryPickUp(basket) && bag.RemoveHeld(basket), "basket pickup");
            counter.ReturnBasket(basket, false);
            Require(counter.basketRack.GetComponentsInChildren<CarryBox>().Length == 3, "basket return");
            while (counter.customers.Count > 0 && Time.time < until) yield return null;
            Require(counter.customers.Count == 0, "guest exit");
            counter.day.Tick(601, counter.customers.Count, 0, 0);
            Require(counter.day.Phase == DayPhase.Report && counter.day.Profit == 7520, "report");
            yield return null;
            kitchen.GetComponent<BoxBarUI>().canvas.GetComponentsInChildren<UnityEngine.UI.Button>()
                .First(b => b.name == "NextDay Button").onClick.Invoke();
            yield return null;
            Require(counter.day.Day == 2 && counter.day.SoldCost == 0, "next day");
            delivered.ingredients.Open();
            var room = racks.First(r=>r.Count==0 && r.storage==BoxStorage.Normal);
            int fresh = kitchen.Pantry.GetGrams(ordered.ID);
            Require(room.Transfer(delivered.ingredients,false),"room temperature");
            room.Age(ordered.SpoilSeconds*.6f);
            Require(room.Transfer(delivered.ingredients,true) && room.Transfer(delivered.ingredients,false),"recover exposed pack");
            room.Age(ordered.SpoilSeconds*.45f);
            Require(room.Count==0 && kitchen.Pantry.GetGrams(ordered.ID)==fresh && counter.waste.Loss>0,"spoilage");
            Debug.Log("SIM PASS");
        }
    }
}
#endif
