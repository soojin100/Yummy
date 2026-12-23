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
                eye.position = station.position + Vector3.up * .55f - station.forward * 1.2f;
                eye.LookAt(station);
                Require(kitchen.Focus() == i, "station focus " + i);
            }
            eye.SetPositionAndRotation(position, rotation);
            var finish = typeof(SeolgiCooking).GetMethod("FinishStep", BindingFlags.Instance | BindingFlags.NonPublic);
            var kits = Object.FindObjectsByType<CarryBox>(FindObjectsSortMode.None)
                .Where(b => b.kind == BoxKind.Ingredient).OrderBy(b => b.itemId).ToArray();
            Require(kits.Length == 6 && Camera.allCamerasCount == 1, "kits and camera");
            Require(!kitchen.Work(kitchen.Required), "reject shortage");
            foreach (var box in kits)
            {
                Require(bag.TryPickUp(box), "pickup " + box.itemId);
                Require(kitchen.Work(0), "unpack " + box.itemId + " blocked=" + input.blocked);
                var recipe = kitchen.Current;
                Require(StoreKitchen.Kit(recipe) == box.itemId, "menu ID");
                foreach (var item in recipe.GramsPerTray)
                    Require(kitchen.Pantry.GetGrams(item.Key) == item.Value, "BOM");
                Require(!kitchen.Work((kitchen.Required + 1) % 6), "wrong station");
                foreach (var step in recipe.Steps)
                {
                    cooking.WaitForSteam(recipe.SteamTime + 1);
                    Require(cooking.NextStep(recipe) == step && kitchen.Work(kitchen.Required), "begin " + step);
                    cooking.Tick(2, false);
                    // Exercise real stage setup, camera, completion and steam. Substitute only the minigame score.
                    finish.Invoke(cooking, new object[] { 2 });
                    cooking.Tick(2, false);
                    cooking.Tick(2, false);
                    Require(!cooking.IsCooking, "camera exit");
                    kitchen.FinishStep();
                }
                foreach (var item in recipe.GramsPerTray)
                    Require(kitchen.Pantry.GetGrams(item.Key) == 0, "single deduction");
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
                Debug.Log("SIM menu OK " + recipe.ID);
                yield return null;
            }
            var phone = counter.GetComponent<SupplyPhone>();
            phone.delay = 0;
            var ordered = kitchen.Current;
            phone.SendMessage("Order");
            kitchen.Cycle();
            yield return null;
            yield return null;
            Require(counter.day.Purchases == StoreKitchen.Cost(ordered) &&
                Object.FindObjectsByType<CarryBox>(FindObjectsSortMode.None).Any(b => b.itemId == StoreKitchen.Kit(ordered)), "order snapshot");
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
            Debug.Log("SIM PASS");
        }
    }
}
#endif
