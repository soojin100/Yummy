#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using Oisiku;

namespace Oisiku.Boxes
{
    public static class SimulatorCheck
    {
        [MenuItem("Tools/Oisiku/Check Store Simulator (Play Mode)")]
        static void Run()
        {
            var kitchen = Object.FindFirstObjectByType<StoreKitchen>();
            if (!Application.isPlaying || !kitchen || !kitchen.counter || !kitchen.counter.day ||
                kitchen.counter.day.Phase != DayPhase.Preparation)
            {
                Debug.LogWarning("RiceShopScene에서 플레이 직후 실행하세요.");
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
            Debug.Log("SIM build marker: cleanup-v2");
            if (Time.timeScale <= 0) Time.timeScale = 1;
            if (Mouse.current == null) InputSystem.AddDevice<Mouse>();
            if (Keyboard.current == null) InputSystem.AddDevice<Keyboard>();
            var counter = kitchen.counter;
            var bag = kitchen.GetComponent<FiveBoxInventory>();
            var cooking = kitchen.cooking;
            var input = kitchen.GetComponent<BoxInput>();
            if (!bag || !cooking || !input || !input.view || !counter.GetComponent<SupplyPhone>())
            {
                Debug.LogError("StoreSimulator failed: kitchen references are incomplete.");
                yield break;
            }
            if (Application.isBatchMode)
            {
                var demoWalk = kitchen.GetComponent<DemoWalk>();
                if (demoWalk) demoWalk.enabled = false;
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
            var debugStockField = typeof(StoreKitchen).GetField("fillAllIngredients", BindingFlags.Instance | BindingFlags.NonPublic);
            bool debugStockRefills = debugStockField != null && (bool)debugStockField.GetValue(kitchen);
            if (debugStockRefills)
                Debug.LogWarning("StoreSimulator: fillAllIngredients is active; BOM check expects debug refill semantics.");
            var racks = Object.FindObjectsByType<IngredientContainer>(FindObjectsSortMode.None)
                .Where(r=>r.IsShelf && !r.GetComponent<DisplaySlot>()).ToList();
            Require(racks.Count == 16 && Camera.allCamerasCount == 1, "shelves and camera");
            var crates = Object.FindObjectsByType<CarryBox>(FindObjectsSortMode.None)
                .Where(b => b.ingredients).OrderBy(b => b.ingredients.Item.ID).ToArray();
            Require(kitchen.Ingredients != null && kitchen.Ingredients.Length > 0, "ingredient table");
            if (crates.Length > 0)
            {
                var firstStand=crates[0].Stand;
                Require(firstStand && bag.TryPickUp(crates[0]) && input.Interact() && crates[0].ingredients.Opened,
                    "open held");
                Require(bag.TryPlace(firstStand), "replace test box");
            }
            else
            {
                Debug.LogWarning("StoreSimulator: no authored starter crates; using SupplyPhone fallback.");
            }
            var cabinet = cooking.Cabinet;
            const BindingFlags privateMember = BindingFlags.NonPublic | BindingFlags.Instance;
            var models = (System.Array)typeof(IngredientCabinet).GetField("ingredients",privateMember).GetValue(cabinet);
            var transfer = typeof(IngredientCabinet).GetMethod("BeginTransfer",privateMember);
            for (int index = 0; index < kitchen.MenuCount; index++)
            {
                var recipe = kitchen.Current;
                Debug.Log($"SIM menu start: index={index}, recipe={recipe.ID}");
                foreach(var item in recipe.GramsPerTray)
                {
                    var row = kitchen.Ingredients.First(r=>r.ID==item.Key);
                    if(kitchen.Pantry.GetGrams(row.ID)>=item.Value) continue;
                    Debug.Log($"SIM refill start: recipe={recipe.ID}, ingredient={row.ID}, pantry={kitchen.Pantry.GetGrams(row.ID)}, required={item.Value}");
                    var bin = racks.FirstOrDefault(r=>r.Item==row && r.Count<8) ??
                        racks.First(r=>r.Count==0 && r.storage==IngredientContainer.Needs(row));
                    var raw = crates.FirstOrDefault(b=>b.ingredients.Item.ID==row.ID && b.ingredients.Grams+kitchen.Pantry.GetGrams(row.ID)>=item.Value);
                    if(!raw) raw=phone.CreateCrate("Check",Vector3.up*8,Color.white,false);
                    var stock = raw.ingredients ? raw.ingredients : kitchen.Fill(raw,row);
                    if(!stock.Opened) Require(!bin.Transfer(stock,false),"sealed");
                    stock.Open();
                    Require(stock.Count>0 && bin.Transfer(stock,false) && bin.Transfer(stock,true),"move and recover");
                    int transferAttempts = 0;
                    while(stock.Count>0 && kitchen.Pantry.GetGrams(row.ID)<item.Value)
                    {
                        Require(++transferAttempts <= 32, $"refill progress {recipe.ID}:{row.ID}");
                        if(bin.Count==8) bin=racks.First(r=>r.Count==0 && r.storage==IngredientContainer.Needs(row));
                        Require(bin.Transfer(stock,false),"stock ingredient");
                    }
                    Debug.Log($"SIM refill done: recipe={recipe.ID}, ingredient={row.ID}, pantry={kitchen.Pantry.GetGrams(row.ID)}, attempts={transferAttempts}");
                    int safe=bin.Grams;
                    bin.Age(3600);
                    Require(bin.Grams==safe,"safe storage");
                }
                Require(recipe.GramsPerTray.All(p=>kitchen.Pantry.GetGrams(p.Key)>=p.Value),"prepared stock "+recipe.ID);
                var before = recipe.GramsPerTray.ToDictionary(pair=>pair.Key,pair=>kitchen.Pantry.GetGrams(pair.Key));
                Require(kitchen.Work(6), "open cabinet");
                Require(!kitchen.Work(6), "duplicate cabinet open");
                cabinet.TickPicking(1,Vector2.zero,false,false,false);
                foreach(var item in recipe.GramsPerTray)
                {
                    var model = models.Cast<object>().First(o=>(int)o.GetType().GetField("id").GetValue(o)==item.Key);
                    transfer.Invoke(cabinet,new object[]{model,false});
                    cabinet.TickPicking(1,Vector2.zero,false,false,false);
                }
                cabinet.TickPicking(1,Vector2.zero,false,false,true);
                yield return new WaitForSecondsRealtime(.7f);
                Require(!cabinet.IsPicking && cooking.HasIngredients, "tray confirmed");
                foreach (var step in recipe.Steps)
                {
                    Debug.Log($"SIM step start: recipe={recipe.ID}, step={step}");
                    cooking.WaitForSteam(recipe.SteamTime + 1);
                    if(StoreKitchen.Station(step)==2)
                    {
                        var emptyStand = Object.FindFirstObjectByType<TrayRack>()?.GetComponentsInChildren<BoxStand>()
                            .FirstOrDefault(s=>s.Occupant && s.Occupant.Quantity==0);
                        if (!emptyStand)
                        {
                            var emptyLevel = Object.FindObjectsByType<TrayRack>(FindObjectsSortMode.None)
                                .Where(r=>!r.mobile && r.Levels != null).SelectMany(r=>r.Levels)
                                .FirstOrDefault(level=>level && !level.Occupant && !level.reservedBy);
                            Require(emptyLevel && emptyLevel.TryPlace(kitchen.EmptyTray(emptyLevel.transform.position)),
                                $"seed slice tray {recipe.ID}:{step}");
                            emptyStand = emptyLevel.GetComponent<BoxStand>();
                        }
                        Require(emptyStand && emptyStand.Occupant && bag.TryPickUp(emptyStand.Occupant),
                            $"pick slice tray {recipe.ID}:{step}");
                    }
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
                    for (int settle = 0; settle < 16 && cooking.IsCooking; ++settle)
                        cooking.Tick(20, false);
                    Require(!cooking.IsCooking, "camera exit");
                    kitchen.FinishStep();
                    Debug.Log($"SIM step done: recipe={recipe.ID}, step={step}");
                }
                foreach (var item in recipe.GramsPerTray)
                {
                    int bomExpected = debugStockRefills ? before[item.Key] : before[item.Key] - item.Value;
                    int actual = kitchen.Pantry.GetGrams(item.Key);
                    Debug.Log($"StoreSimulator BOM {item.Key}: before={before[item.Key]}, required={item.Value}, actual={actual}, expected={bomExpected}");
                    if (actual != bomExpected)
                        Debug.LogError($"StoreSimulator BOM mismatch {item.Key}: before={before[item.Key]}, required={item.Value}, actual={actual}");
                    Require(actual == bomExpected, "single deduction");
                }
                var product = bag.Held;
                Require(product && product.Quantity == recipe.ProductionCount && product.grade == BoxGrade.A &&
                    product.itemId == StoreKitchen.Product(recipe), "production " + recipe.ID);
                var shelf = counter.shelfRoot.GetComponentsInChildren<DisplaySlot>().First(s => s.storage == product.storage && s.Count == 0);
                shelf.pricing = counter.pricing;
                var tray = product.tray;
                int enabledPieces = tray == null ? 0 : Enumerable.Range(0, tray.Capacity).Count(i => tray[i] && tray[i].enabled);
                Debug.Log($"StoreSimulator tray state: quantity={product.Quantity}, capacity={(tray == null ? 0 : tray.Capacity)}, enabled={enabledPieces}");
                int producedPieces = Mathf.Max(0, recipe.ProductionCount);
                bool fullTray = tray != null && tray.Capacity >= producedPieces &&
                    Enumerable.Range(0, producedPieces).All(i => tray[i] && tray[i].enabled);
                if (!fullTray)
                    Debug.LogError($"StoreSimulator full tray mismatch: item={product.itemId}, quantity={product.Quantity}, capacity={(tray == null ? 0 : tray.Capacity)}, enabled={enabledPieces}");
                Require(fullTray, "full tray");
                int lastPieceIndex = producedPieces - 1;
                var home = tray[lastPieceIndex].transform.localPosition;
                int pieceCount = recipe.ID == 1001 ? 8 : 4;
                for (int i = 0; i < pieceCount; ++i) Require(shelf.MoveOne(product, false), "stock");
                Require(!tray[lastPieceIndex].enabled && shelf.pieces[0].GetComponent<CakeFlight>().enabled, "outbound");
                var outboundFlight = shelf.pieces[0].GetComponent<CakeFlight>();
                float flightDeadline = Time.realtimeSinceStartup + 1f;
                while (outboundFlight && outboundFlight.enabled && Time.realtimeSinceStartup < flightDeadline)
                    yield return null;
                Require(outboundFlight && !outboundFlight.enabled, "shelf landing");
                if (recipe.ID != 1001)
                {
                    for (int i = 0; i < pieceCount; ++i) Require(shelf.MoveOne(product, true), "recover");
                    Require(tray[lastPieceIndex].enabled && tray[lastPieceIndex].GetComponent<CakeFlight>().enabled, "inbound");
                    var inboundFlight = tray[lastPieceIndex].GetComponent<CakeFlight>();
                    flightDeadline = Time.realtimeSinceStartup + 1f;
                    while (inboundFlight && inboundFlight.enabled && Time.realtimeSinceStartup < flightDeadline)
                        yield return null;
                    Require(inboundFlight && !inboundFlight.enabled, "tray landing flight");
                    Require(tray[lastPieceIndex].transform.localPosition == home && product.Quantity == recipe.ProductionCount, "tray landing");
                }
                product.TryRemove(product.Quantity);
                if (product) product.DisposeBox();
                yield return null;
                Debug.Log($"SIM cleanup product: recipe={recipe.ID}, destroyed={!product}");
                kitchen.Cycle();
                Debug.Log("SIM menu OK " + recipe.ID);
                yield return null;
            }
            phone.delay=0;
            var ordered=kitchen.Ingredients.Single(i=>i.ID==4);
            var tablet=counter.GetComponent<PriceTablet>();
            typeof(PriceTablet).GetField("tab",privateMember).SetValue(tablet,1);
            typeof(PriceTablet).GetField("shown",privateMember).SetValue(tablet,true);
            yield return null;
            var orderButtons=kitchen.GetComponent<BoxBarUI>().canvas.GetComponentsInChildren<UnityEngine.UI.Button>()
                .Where(b=>b.name.StartsWith("Ingredient")).ToArray();
            if (orderButtons.Length != 12)
                Debug.LogWarning($"StoreSimulator: authored ingredient buttons={orderButtons.Length}; using BoxBarUI input bridge");
            var boxUi=kitchen.GetComponent<BoxBarUI>();
            var clickedField=typeof(BoxBarUI).GetField("clicked",privateMember);
            Require(clickedField != null,"order input bridge");
            int orderedButtonIndex = System.Array.FindIndex(kitchen.Ingredients,
                i => i != null && i.ID == ordered.ID);
            int secondOrderButtonIndex = System.Array.FindIndex(kitchen.Ingredients,
                i => i != null && i.ID == 10);
            Require(orderedButtonIndex >= 0 && secondOrderButtonIndex >= 0,
                "ingredient order button mapping");
            foreach(int i in new[]{orderedButtonIndex,secondOrderButtonIndex})
            {
                clickedField.SetValue(boxUi,"Ingredient"+i);
                yield return null;
                clickedField.SetValue(boxUi,"MatNow");
                yield return null;
                Debug.Log($"StoreSimulator order click: button={i}, selectedId={kitchen.Ingredients[i].ID}, " +
                    $"queued={phone.Queued}, purchases={counter.day.Purchases}, note={phone.DeliveryNote}");
                yield return null;
            }
            tablet.HideForPlacement();
            CarryBox delivered = null;
            float deliveryUntil = Time.time + 5f;
            while (!delivered && Time.time < deliveryUntil)
            {
                delivered = Object.FindObjectsByType<CarryBox>(FindObjectsSortMode.None)
                    .FirstOrDefault(b=>b.ingredients && b.ingredients.Item != null &&
                        b.ingredients.Item.ID == ordered.ID && !b.ingredients.Opened);
                if (!delivered) yield return null;
            }
            string deliveryBoxes = string.Join(",", Object.FindObjectsByType<CarryBox>(FindObjectsSortMode.None)
                .Where(b=>b.ingredients && b.ingredients.Item != null)
                .Select(b=>$"id={b.ingredients.Item.ID}:grams={b.ingredients.Grams}:opened={b.ingredients.Opened}"));
            Debug.Log($"StoreSimulator delivery result: targetId={ordered.ID}, queued={phone.Queued}, " +
                $"purchases={counter.day.Purchases}, boxes=[{deliveryBoxes}]");
            Require(delivered, "delivery arrival");
            Require(phone.Queued==1 && delivered.Quantity==8 && counter.day.Purchases==44000,"order snapshot");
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
                    counter.Use(input);
                    Require(!counter.Serving, "cannot pay before packing");
                    piece.Pack();
                    packed++;
                }
                else if (packed == 4)
                {
                    counter.Use(input);
                    yield return null;
                    Require(counter.Serving, "open checkout");
                    var changeField=typeof(TakeoutCounter).GetField("change",privateMember);
                    var payMethod=typeof(TakeoutCounter).GetMethod("Pay",privateMember);
                    Require(changeField != null && payMethod != null,"checkout payment bridge");
                    changeField.SetValue(counter,0);
                    payMethod.Invoke(counter,null);
                    Require(counter.Sales == 0 && counter.Serving, "reject wrong change");
                    changeField.SetValue(counter,600);
                    payMethod.Invoke(counter,null);
                }
                yield return null;
            }
            Debug.Log($"StoreSimulator sale result: packed={packed}, sales={counter.Sales}, " +
                $"revenue={counter.Revenue}, soldCost={counter.day.SoldCost}, purchases={counter.day.Purchases}");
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
            clickedField.SetValue(boxUi,"NextDay");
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
            Require(counter.returns.position.y < .05f, "floor return");
            foreach (var crate in Object.FindObjectsByType<CarryBox>(FindObjectsSortMode.None))
                if (crate.ingredients && crate != delivered) crate.DisposeBox();
            var stands = Object.FindObjectsByType<BoxStand>(FindObjectsSortMode.None).Where(s=>!s.rack && !s.below && !s.Occupant).ToArray();
            var chosen = kitchen.Current;
            Debug.Log($"StoreSimulator staff stands: candidates={stands.Length}, required={chosen.GramsPerTray.Count}");
            int rackIndex = 0;
            var expected = chosen.GramsPerTray.ToDictionary(p=>p.Key,
                p=>debugStockRefills ? kitchen.Pantry.GetGrams(p.Key) : kitchen.Pantry.GetGrams(p.Key)-p.Value);
            foreach (var pair in chosen.GramsPerTray)
            {
                var row = kitchen.Ingredients.Single(i=>i.ID==pair.Key);
                var box = phone.CreateCrate(row.Name,Vector3.zero,Color.white,false);
                kitchen.Fill(box,row);
                Require(stands[rackIndex++].TryPlace(box), "staff ingredient stand");
                 Debug.Log($"SIM staff setup: ingredient stand placed id={row.ID}, index={rackIndex}");
            }
             Debug.Log("SIM staff setup: ingredient stands complete");
            var emptyTrayLevel = Object.FindObjectsByType<TrayRack>(FindObjectsSortMode.None)
                .Where(r=>!r.mobile && r.Levels != null)
                .SelectMany(r=>r.Levels)
                .FirstOrDefault(level=>level && level.anchor && !level.Occupant && !level.reservedBy);
            Require(emptyTrayLevel && emptyTrayLevel.TryPlace(kitchen.EmptyTray(emptyTrayLevel.transform.position)),
                "staff empty tray seed");
             Debug.Log($"SIM staff setup: empty tray seeded anchor={emptyTrayLevel.anchor}");
            var deliveryStorage = IngredientContainer.Needs(ordered);
            int coldStored = racks.Where(r=>r.Item != null && r.Item.ID==ordered.ID &&
                r.storage==deliveryStorage).Sum(r=>r.Grams);
            int shipment = delivered.ingredients.Grams;
            var staff = counter.GetComponent<ShopStaff>();
            Require(staff.Hire() && staff.Assign(0,StaffRole.Cashier) &&
                    staff.Hire() && staff.Assign(1,StaffRole.Server) &&
                    staff.Hire() && staff.Assign(2,StaffRole.Chef), "hire staff");
             Debug.Log($"SIM staff setup: hire/assign complete count={staff.Count}");
            typeof(PriceTablet).GetField("tab",privateMember).SetValue(tablet,4);
            typeof(PriceTablet).GetField("shown",privateMember).SetValue(tablet,true);
             Debug.Log("SIM staff setup: tablet tab=4 shown=true");
            yield return null;
            clickedField.SetValue(boxUi,"Job24");
             Debug.Log("SIM staff setup: Job24 invoked");
            yield return null;
            yield return null;
            tablet.HideForPlacement();
             Debug.Log("SIM staff setup: tablet hidden");
            yield return null;
            counter.Use(input);
             Debug.Log("SIM staff setup: counter.Use complete");
             Debug.Log("SIM staff setup: entering pack/pay wait");
             until = Time.unscaledTime + 90;
            bool carrying = false, packing = false;
            while (Time.time < until && (counter.Sales == 0 || counter.basketRack.GetComponentsInChildren<CarryBox>().Length < 3))
            {
                foreach (var worker in Object.FindObjectsByType<StoreWorker>(FindObjectsSortMode.None))
                {
                    var held = worker.GetComponent<FiveBoxInventory>().Held;
                    carrying |= held && held.kind == BoxKind.Basket;
                }
                int remaining = Object.FindObjectsByType<CheckoutPiece>(FindObjectsSortMode.None)
                    .Count(p=>p.GetComponent<Collider>().enabled);
                packing |= remaining > 0 && remaining < 4;
                yield return null;
            }
            Require(packing && counter.Sales == 1 && counter.Revenue == 10400, "staff pack and pay");
             int returnedBaskets = counter.returns.GetComponentsInChildren<CarryBox>(true).Length;
             Debug.Log($"SIM staff basket result: carrying={carrying}, returnedBaskets={returnedBaskets}, rackBaskets={counter.basketRack.GetComponentsInChildren<CarryBox>(true).Length}");
             Require(carrying && returnedBaskets == 0 &&
                counter.basketRack.GetComponentsInChildren<CarryBox>().Length == 3, "staff basket return");
            until = Time.unscaledTime + 180;
            var sales = counter.shelfRoot.GetComponentsInChildren<DisplaySlot>();
            bool stocked = false;
            var expectedProduct = StoreKitchen.Product(chosen);
            for (int window = 0; window < 36 && !stocked; window++)
            {
                for (int tick = 0; tick < 25 && !stocked; tick++)
                {
                    stocked = sales.Any(s=>s.Count == 24 && s.ItemId == expectedProduct && s.Grade == BoxGrade.A);
                    if (stocked)
                        Debug.Log($"SIM staff stocked: product={expectedProduct}, count=24, grade=A, " +
                            $"elapsed={Mathf.RoundToInt(180f - (until-Time.unscaledTime))}s");
                    if (!stocked) yield return new WaitForSecondsRealtime(.2f);
                }
                if (!stocked)
                    Debug.Log($"SIM staff wait: elapsed={Mathf.RoundToInt(180f - (until-Time.unscaledTime))}s, " +
                        $"timeScale={Time.timeScale}, workers={Object.FindObjectsByType<StoreWorker>(FindObjectsSortMode.None).Length}, " +
                        $"stocked={sales.Any(s=>s.Count==24)}");
            }
            foreach (var worker in Object.FindObjectsByType<StoreWorker>(FindObjectsSortMode.None))
                Debug.Log("SIM worker "+worker.Status+" "+worker.transform.position);
             Debug.Log($"SIM stock result: recipe={chosen.ID}, product={StoreKitchen.Product(chosen)}, " +
                 $"sales={string.Join(";", sales.Select(s=>$"{s.name}:item={s.ItemId}:count={s.Count}:grade={s.Grade}"))}");
            Require(stocked,
                "staff cook and stock selected tray");
            Require(expected.All(p=>kitchen.Pantry.GetGrams(p.Key)==p.Value), "staff single BOM");
            int deliveryStored = racks.Where(r=>r.Item != null && r.Item.ID==ordered.ID &&
                r.storage==deliveryStorage).Sum(r=>r.Grams);
            // Chef stocking and server ingredient delivery are independent jobs.
            // Wait for the bounded delivery window instead of sampling the storage
            // on the same frame that the tray is stocked.
            var coldDeliveryUntil = Time.unscaledTime + 30f;
            while (deliveryStored < coldStored + shipment && Time.unscaledTime < coldDeliveryUntil)
            {
                yield return null;
                deliveryStored = racks.Where(r=>r.Item != null && r.Item.ID==ordered.ID &&
                    r.storage==deliveryStorage).Sum(r=>r.Grams);
            }
            Debug.Log($"SIM cold delivery result: item={ordered.ID}, storage={deliveryStorage}, shipment={shipment}, " +
                $"expectedShipment={7*ordered.PackGrams}, before={coldStored}, after={deliveryStored}, expectedAfter={coldStored+shipment}");
            // The cold-delivery worker consumes the shipment box when it stores
            // the ingredients, so the original CarryBox reference is no longer a
            // valid post-condition. Validate the durable storage result instead.
            Require(shipment == 7*ordered.PackGrams && deliveryStored == coldStored + shipment,
                "staff cold delivery");
            Debug.Log("SIM PASS");
        }
    }
}
#endif
