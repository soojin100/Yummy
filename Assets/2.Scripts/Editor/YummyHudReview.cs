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
using RainbowBridge;
using Object = UnityEngine.Object;

namespace Oisiku.Boxes.EditorTools
{
    // Targeted authoring repair and reproducible Play-only HUD review.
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
                var cards = dishes.Cast<Transform>().Where(t => t.gameObject.activeSelf).ToArray();
                if (cards.Length != 3) throw new Exception("Expected three visible order cards, got " + cards.Length);
                int[] expected = {3,4,7};
                for (int i=0;i<cards.Length;i++)
                {
                    var icons = cards[i].GetComponentsInChildren<Image>().Where(im => im.name.StartsWith("Ing")).ToArray();
                    if (icons.Length != expected[i] || icons.Any(im => !im.sprite || !im.enabled)) throw new Exception("Ingredient icon binding/count mismatch.");
                    if (!cards[i].Find("DishIcon").GetComponent<Image>().sprite) throw new Exception("Menu sprite missing.");
                    var currency = (RectTransform)root.Find("Yummy Currency");
                    if (ScreenRect((RectTransform)cards[i]).Overlaps(ScreenRect(currency))) throw new Exception("Order overlaps currency.");
                }
                foreach(var text in root.GetComponentsInChildren<Text>(true))
                    if ((text.name=="Currency" || text.name=="KeyCapText") && !text.font) throw new Exception("HUD font is missing.");
                // Confirm ingredient clicks reach tracking, not only the card's blank background.
                var ingredient = cards[0].GetComponentsInChildren<Image>().First(im => im.name.StartsWith("Ing"));
                ExecuteEvents.Execute(ingredient.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerClickHandler);
                if ((int)typeof(BoxBarUI).GetField("trackedId", Private).GetValue(reviewHud) != 1001)
                    throw new Exception("Ingredient click did not track recipe.");
                Directory.CreateDirectory("Library/HudReview");
                File.WriteAllText("Library/HudReview/result.txt", "PASS: three queue orders; menu sprites; inherited ingredients 3/4/7; money/key fonts; wallet separation; ingredient click tracking.\n");
                ScreenCapture.CaptureScreenshot(Path.GetFullPath("Library/HudReview/orders.png"));
                Debug.Log("[HUD REVIEW] PASS: live queue/ingredients/fonts/layout/click tracking. Screenshot: Library/HudReview/orders.png");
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
