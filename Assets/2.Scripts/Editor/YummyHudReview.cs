using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Oisiku;
using Object = UnityEngine.Object;

namespace Oisiku.Boxes.EditorTools
{
    // Targeted authoring repair and reproducible Play-only HUD review.
    // Review fixtures, cursor release and screenshots are test-only. No scene or asset is saved by review.
    // Does not rebuild the canvas or change authored geometry.
    public static class YummyHudReview
    {
        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        const string FontPath = "Assets/TextMesh Pro/Fonts/NanumGothic-Regular.ttf";

        [MenuItem("Tools/Yummy/Repair HUD Font References")]
        public static void RepairFonts()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play before repairing scene references.");
            var hud = Object.FindFirstObjectByType<BoxBarUI>();
            if (!hud || !hud.canvas) throw new InvalidOperationException("Active BoxBarUI/canvas not found.");
            var fallback = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
            if (!fallback) throw new InvalidOperationException("Bundled Korean font is missing.");
            var counter = Object.FindFirstObjectByType<TakeoutCounter>();
            Undo.RecordObject(hud, "Repair missing HUD font");
            if (!hud.font) hud.font = fallback;
            if (counter && !counter.font) { Undo.RecordObject(counter, "Repair missing counter font"); counter.font = hud.font; EditorUtility.SetDirty(counter); }
            foreach (var text in hud.canvas.GetComponentsInChildren<Text>(true))
            {
                if (!text.font)
                {
                    Undo.RecordObject(text, "Repair missing text font");
                    text.font = hud.font;
                    EditorUtility.SetDirty(text);
                }
                if (text.name != "Currency") continue;
                Undo.RecordObject(text, "Fit currency text");
                text.resizeTextForBestFit = true;
                text.resizeTextMinSize = 18;
                text.resizeTextMaxSize = text.fontSize;
                text.horizontalOverflow = HorizontalWrapMode.Wrap;
                if (counter && counter.day) text.text = counter.day.Balance.ToString("N0") + "냥";
                EditorUtility.SetDirty(text);
            }
            EditorUtility.SetDirty(hud);
            EditorSceneManager.MarkSceneDirty(hud.gameObject.scene);
            EditorSceneManager.SaveScene(hud.gameObject.scene);
            Debug.Log("[HUD REVIEW] Missing font references repaired without rebuilding authored HUD.");
        }

        static double due;
        static BoxBarUI reviewHud;
        static List<CustomerController> queue;
        static readonly List<GameObject> fixtures = new();

        [MenuItem("Tools/Yummy/Review Three Orders (Play Only)")]
        public static void ReviewOrders()
        {
            if (!EditorApplication.isPlaying) throw new InvalidOperationException("Enter Play first.");
            reviewHud = Object.FindFirstObjectByType<BoxBarUI>();
            var counter = Object.FindFirstObjectByType<TakeoutCounter>();
            queue = (List<CustomerController>)typeof(TakeoutCounter).GetField("line", Private).GetValue(counter);
            if (queue.Count != 0) throw new InvalidOperationException("Review requires an empty live queue; existing orders are preserved.");
            var recipes = TableManager.Instance.GetTable<RiceCakeTable>();
            foreach (int id in new[] {1001, 1003, 1006})
            {
                var row = recipes.GetData(id);
                if (row == null || row.GramsPerTray == null) throw new InvalidOperationException("Recipe/BOM missing: " + id);
                foreach (var pair in row.GramsPerTray)
                {
                    var item = TableManager.Instance.GetTable<RiceIngredientTable>().GetData(pair.Key);
                    if (!Resources.Load<Sprite>(item.Icon)) throw new InvalidOperationException("Ingredient sprite missing: " + pair.Key);
                }
                var obj = new GameObject("HUD review fixture " + id);
                obj.SetActive(false); fixtures.Add(obj);
                var slot = obj.AddComponent<DisplaySlot>();
                slot.pricing = counter.pricing;
                typeof(DisplaySlot).GetField("itemId", Private).SetValue(slot, "rice:" + id);
                typeof(DisplaySlot).GetField("productName", Private).SetValue(slot, row.Name);
                typeof(DisplaySlot).GetField("grade", Private).SetValue(slot, BoxGrade.C);
                var ticket = (DisplaySlot.Ticket)Activator.CreateInstance(typeof(DisplaySlot.Ticket), Private,
                    null, new object[] { slot, row.PiecesPerBox }, null);
                var guest = obj.AddComponent<CustomerController>();
                typeof(CustomerController).GetProperty("Order").SetValue(guest, ticket);
                typeof(CustomerController).GetProperty("State").SetValue(guest, VisitState.Waiting);
                typeof(CustomerController).GetField("queueIndex", Private).SetValue(guest, queue.Count);
                queue.Add(guest);
            }
            due = EditorApplication.timeSinceStartup + 2;
            // Use the same cursor/input release as Escape so Game-view UI can receive physical clicks.
            var walk = Object.FindFirstObjectByType<DemoWalk>();
            if (walk) typeof(DemoWalk).GetMethod("Lock", Private).Invoke(walk, new object[] { false });
            EditorApplication.update += ValidateReview;
            Debug.Log("[HUD REVIEW] Three temporary orders staged in the live queue. Stop Play to discard fixtures.");
        }

        static void ValidateReview()
        {
            if (EditorApplication.timeSinceStartup < due) return;
            EditorApplication.update -= ValidateReview;
            try
            {
                if (!EditorApplication.isPlaying || !reviewHud) throw new Exception("Play ended before validation.");
                var root = reviewHud.canvas.transform;
                var dishes = root.Find("Yummy Dishes");
                var content = dishes.Find("Order Content");
                if (!content) throw new Exception("Order Content missing.");
                var cards = content.Cast<Transform>().Where(t => t && t.gameObject.activeInHierarchy &&
                    t.name.StartsWith("Dish ")).OrderBy(t => ((RectTransform)t).anchoredPosition.x).ToArray();
                if (cards.Length != 3) throw new Exception("Expected three visible order cards, got " + cards.Length);
                int[] expected = {3,4,7};
                int[] recipeIds = {1001,1003,1006};
                var viewport = ScreenRect((RectTransform)dishes);
                var currency = ScreenRect((RectTransform)root.Find("Yummy Currency"));
                if (viewport.Overlaps(currency)) throw new Exception("Order viewport overlaps currency.");
                float previousRight = float.NegativeInfinity;
                for (int i=0;i<cards.Length;i++)
                {
                    var icons = cards[i].GetComponentsInChildren<Image>().Where(im => im.name.StartsWith("Ing")).ToArray();
                    if (icons.Length != expected[i] || icons.Any(im => !im.sprite || !im.enabled)) throw new Exception("Ingredient icon binding/count mismatch.");
                    var dish = cards[i].Find("DishIcon").GetComponent<Image>();
                    if (!dish.sprite) throw new Exception("Menu sprite missing.");
                    var cardRect = ScreenRect((RectTransform)cards[i]);
                    if (cardRect.xMin < previousRight - 0.5f) throw new Exception("Cards overlap horizontally.");
                    previousRight = cardRect.xMax;
                    var quantities = cards[i].GetComponentsInChildren<Text>().Where(t => t.name == "Quantity").ToArray();
                    if (quantities.Length != icons.Length) throw new Exception("Quantity count mismatch.");
                    var recipe = TableManager.Instance.GetTable<RiceCakeTable>().GetData(recipeIds[i]);
                    float previousY = float.PositiveInfinity;
                    foreach (var icon in icons.OrderByDescending(im => ScreenRect(im.rectTransform).center.y))
                    {
                        var ir = ScreenRect(icon.rectTransform);
                        if (ir.xMin <= ScreenRect(dish.rectTransform).xMax || ir.center.y >= previousY)
                            throw new Exception("Ingredients must form a vertical column right of the dish.");
                        previousY = ir.center.y;
                        var qty = quantities.SingleOrDefault(t => Mathf.Abs(ScreenRect(t.rectTransform).center.y - ir.center.y) < 1f);
                        if (!qty || !qty.font || ScreenRect(qty.rectTransform).xMin < ir.xMax - 0.5f)
                            throw new Exception("Quantity missing or misaligned.");
                        if (!int.TryParse(icon.name.Substring(3), out int id) || !recipe.GramsPerTray.TryGetValue(id, out int grams))
                            throw new Exception("Ingredient not in recipe.");
                        int pack = TableManager.Instance.GetTable<RiceIngredientTable>().GetData(id).PackGrams;
                        // A tray consumes exact grams from pantry. The HUD expresses that as a reduced pack fraction.
                        string value = qty.text.EndsWith("팩") ? qty.text.Substring(0, qty.text.Length-1) : "";
                        var parts = value.Split('/');
                        if (pack <= 0 || parts.Length > 2 || !long.TryParse(parts[0], out long numerator))
                            throw new Exception("Invalid pack quantity: " + qty.text);
                        long denominator = 1;
                        if (parts.Length == 2 && (!long.TryParse(parts[1], out denominator) || denominator <= 0))
                            throw new Exception("Invalid pack fraction.");
                        if (numerator * pack != (long)grams * denominator)
                            throw new Exception("Pack quantity differs from pantry consumption: " + id);
                    }
                    // Compare only the part rendered inside the scroll viewport.
                    var clipped = Rect.MinMaxRect(Mathf.Max(cardRect.xMin, viewport.xMin), Mathf.Max(cardRect.yMin, viewport.yMin),
                        Mathf.Min(cardRect.xMax, viewport.xMax), Mathf.Min(cardRect.yMax, viewport.yMax));
                    if (clipped.width > 0 && clipped.height > 0 && clipped.Overlaps(currency))
                        throw new Exception("Visible card overlaps currency.");
                }
                foreach(var text in root.GetComponentsInChildren<Text>(true))
                    if ((text.name=="Currency" || text.name=="KeyCapText") && !text.font) throw new Exception("HUD font is missing.");
                Directory.CreateDirectory("Library/HudReview");
                string stamp = DateTime.UtcNow.ToString("yyyyMMddTHHmmssfffZ");
                string screenshot = Path.GetFullPath("Library/HudReview/orders-" + stamp + ".png");
                ScreenCapture.CaptureScreenshot(screenshot);
                File.WriteAllText("Library/HudReview/result.txt", "PASS " + stamp + ": layout and exact pack fractions. Physical clicks require manual verification. Screenshot requested: " + screenshot + "\n");
                Debug.Log("[HUD REVIEW] PASS: layout and pack fractions. Physical click unverified. Screenshot requested: " + screenshot);
            }
            catch(Exception ex)
            {
                Directory.CreateDirectory("Library/HudReview");
                File.WriteAllText("Library/HudReview/result.txt", "FAIL: " + ex);
                Debug.LogException(ex);
            }
        }

        static Rect ScreenRect(RectTransform t)
        {
            var corners=new Vector3[4]; t.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x,corners[0].y,corners[2].x,corners[2].y);
        }
    }
}
