using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Oisiku.Boxes;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Oisiku.EditorTools
{
    public static class YummyAllInOneCleanup
    {
        const string Menu = "Tools/Yummy/Run All Cleanup & Repair";
        const string ScenePath = "Assets/1.Scenes/RiceShopScene.unity";
        const string ScriptRoot = "Assets/2.Scripts";
        const string LegacyRoot = ScriptRoot + "/Legacy";
        const string PrefabFolder = "Assets/Prefabs/UI";

        static readonly (string file, string targetFolder)[] LegacyMoves =
        {
            ("GameManager.cs", LegacyRoot + "/Restaurant"),
            ("RestaurantManager.cs", LegacyRoot + "/Restaurant"),
            ("CookingManager.cs", LegacyRoot + "/Restaurant"),
            ("CustomerSpawner.cs", LegacyRoot + "/Restaurant"),
            ("OrderManager.cs", LegacyRoot + "/Restaurant"),
            ("SeatManager.cs", LegacyRoot + "/Restaurant"),
            ("SeatPoint.cs", LegacyRoot + "/Restaurant"),
            ("RestaurantWorldView.cs", LegacyRoot + "/Restaurant"),

            ("EmployeeManager.cs", LegacyRoot + "/Meta"),
            ("Employee.cs", LegacyRoot + "/Meta"),
            ("MergeManager.cs", LegacyRoot + "/Meta"),
            ("BattleCharacter.cs", LegacyRoot + "/Meta"),
            ("CustomerData.cs", LegacyRoot + "/Meta"),
            ("UIManager.cs", LegacyRoot + "/Meta"),

            ("MachineData.cs", LegacyRoot + "/Models"),
            ("RecipeData.cs", LegacyRoot + "/Models"),
            ("SpeciesData.cs", LegacyRoot + "/Models"),

            ("RecipeTable.cs", LegacyRoot + "/Tables"),

            ("GameBootstrap.cs", LegacyRoot + "/Scenes"),
            ("LoadingSceneController.cs", LegacyRoot + "/Scenes"),
            ("RestaurantCameraController.cs", LegacyRoot + "/Scenes"),
            ("RestaurantSceneController.cs", LegacyRoot + "/Scenes"),
            ("CookingSceneController.cs", LegacyRoot + "/Scenes"),

            ("UIHelper.cs", LegacyRoot + "/UI"),
            ("SceneMenuCleanup.cs", LegacyRoot + "/UI"),
            ("RiceShopHudRestyler.cs", LegacyRoot + "/UI"),
        };

        static readonly string[] StorePrefabNames = { "Inventory", "Payment", "Report", "Tablet" };
        static readonly string[] KitchenPrefabNames = { "Cooking", "Live Rating", "Pantry", "Ingredient Selection", "Stove Guide" };

        static readonly Dictionary<int, string> TagNames = new Dictionary<int, string>
        {
            { 1, "RiceFlour Tag" }, { 2, "Sugar Tag" }, { 3, "Salt Tag" }, { 4, "FrozenMugwort Tag" },
            { 5, "FreshStrawberry Tag" }, { 6, "SugarCube Tag" }, { 7, "TomatoSauce Tag" }, { 8, "Cheese Tag" },
            { 9, "Olive Tag" }, { 10, "Pepperoni Tag" }, { 11, "RedBean Tag" }, { 12, "GlutinousRiceFlour Tag" }
        };

        [MenuItem(Menu)]
        public static void RunAll()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                throw new InvalidOperationException("Edit 모드 및 컴파일 완료 후 실행하세요.");

            int moved = MigrateLegacyAndNames();
            EnsureSharedVisualHelper();

            Scene scene = SceneManager.GetActiveScene();
            if (scene.IsValid() && scene.isLoaded && scene.path == ScenePath && SceneManager.sceneCount == 1)
            {
                UnifyCanvasAndPrefabs(scene);
                RepairIngredientCabinet(scene);
            }
            else
            {
                Debug.LogWarning("[AllInOne] RiceShopScene 단독 오픈 상태가 아니어서 씬 정리는 건너뛰었습니다.");
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[AllInOne] 완료 — 레거시/이름 정리 {moved}건, YummyVisuals 보장, 씬·프리팹·참조 반영 완료.");
        }

        static int MigrateLegacyAndNames()
        {
            string[] folders =
            {
                ScriptRoot + "/Core", ScriptRoot + "/RunningStore/Visuals", PrefabFolder,
                LegacyRoot, LegacyRoot + "/Restaurant", LegacyRoot + "/Meta",
                LegacyRoot + "/Models", LegacyRoot + "/Tables", LegacyRoot + "/Scenes", LegacyRoot + "/UI"
            };
            foreach (var folder in folders)
            {
                if (AssetDatabase.IsValidFolder(folder)) continue;
                AssetDatabase.CreateFolder(Path.GetDirectoryName(folder).Replace("\\", "/"), Path.GetFileName(folder));
            }

            int moved = 0;
            foreach (var (file, targetFolder) in LegacyMoves)
            {
                string src = FindAssetPath(file);
                if (string.IsNullOrEmpty(src)) continue;
                string dest = targetFolder + "/" + file;
                if (!string.Equals(src.Replace("\\", "/"), dest, StringComparison.OrdinalIgnoreCase) &&
                    string.IsNullOrEmpty(AssetDatabase.MoveAsset(src.Replace("\\", "/"), dest)))
                    moved++;
            }

            string objCustomer = FindAssetPath("CustomerController.cs", ScriptRoot + "/Objects");
            if (!string.IsNullOrEmpty(objCustomer) &&
                string.IsNullOrEmpty(AssetDatabase.MoveAsset(objCustomer.Replace("\\", "/"), LegacyRoot + "/Restaurant/CustomerController.cs")))
                moved++;

            string sceneLoader = FindAssetPath("SceneLoader.cs", ScriptRoot);
            if (!string.IsNullOrEmpty(sceneLoader))
            {
                string norm = sceneLoader.Replace("\\", "/");
                if (string.IsNullOrEmpty(AssetDatabase.RenameAsset(norm, "SceneCtrlManager")))
                {
                    string renamed = Path.GetDirectoryName(norm).Replace("\\", "/") + "/SceneCtrlManager.cs";
                    if (string.IsNullOrEmpty(AssetDatabase.MoveAsset(renamed, ScriptRoot + "/Core/SceneCtrlManager.cs")))
                        moved++;
                }
            }

            string customer2 = FindAssetPath("CustomerController_2.cs", ScriptRoot + "/RunningStore");
            if (!string.IsNullOrEmpty(customer2) &&
                string.IsNullOrEmpty(AssetDatabase.RenameAsset(customer2.Replace("\\", "/"), "CustomerController")))
                moved++;

            PatchGuard(LegacyRoot + "/Scenes/GameBootstrap.cs", "YUMMY_ENABLE_LEGACY_BOOTSTRAP", "Init");
            PatchGuard(LegacyRoot + "/UI/SceneMenuCleanup.cs", "YUMMY_ENABLE_LEGACY_CLEANUP", "Register");
            return moved;
        }

        static void EnsureSharedVisualHelper()
        {
            string path = ScriptRoot + "/RunningStore/Visuals/YummyVisuals.cs";
            if (File.Exists(path)) return;
            File.WriteAllText(path,
@"using UnityEngine;

namespace Oisiku.Boxes
{
    public static class YummyVisuals
    {
        static readonly MaterialPropertyBlock Block = new MaterialPropertyBlock();

        public static void ApplyColor(Renderer renderer, Color color)
        {
            if (!renderer) return;
            Block.Clear();
            Block.SetColor(""_BaseColor"", color);
            Block.SetColor(""_Color"", color);
            renderer.SetPropertyBlock(Block);
        }

        public static void ApplyTexture(Renderer renderer, Texture texture)
        {
            if (!renderer || !texture) return;
            Block.Clear();
            Block.SetTexture(""_BaseMap"", texture);
            Block.SetTexture(""_MainTex"", texture);
            Block.SetColor(""_BaseColor"", Color.white);
            Block.SetColor(""_Color"", Color.white);
            renderer.SetPropertyBlock(Block);
        }
    }
}
");
        }

        static void UnifyCanvasAndPrefabs(Scene scene)
        {
            var roots = scene.GetRootGameObjects();
            var riceCanvasGo = FindAnyByName(roots, "RiceShopCanvas");
            if (!riceCanvasGo) return;

            var riceCanvas = riceCanvasGo.GetComponent<Canvas>();
            if (riceCanvas) riceCanvas.sortingOrder = 0;

            var shopCanvasGo = FindAnyByName(roots, "Shop Canvas");
            var storeUi = EnsureSubCanvas(riceCanvasGo.transform, "StoreUI", 0);
            var kitchenUi = EnsureSubCanvas(riceCanvasGo.transform, "KitchenUI", 10);

            var riceChildren = new List<Transform>();
            for (int i = 0; i < riceCanvasGo.transform.childCount; i++)
            {
                var ch = riceCanvasGo.transform.GetChild(i);
                if (ch != storeUi.transform && ch != kitchenUi.transform) riceChildren.Add(ch);
            }
            foreach (var ch in riceChildren) ch.SetParent(kitchenUi.transform, false);

            if (shopCanvasGo)
            {
                var shopChildren = new List<Transform>();
                for (int i = 0; i < shopCanvasGo.transform.childCount; i++)
                    shopChildren.Add(shopCanvasGo.transform.GetChild(i));
                foreach (var ch in shopChildren) ch.SetParent(storeUi.transform, false);
            }

            foreach (var name in StorePrefabNames)
            {
                var t = storeUi.transform.Find(name);
                if (t && !PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject))
                    PrefabUtility.SaveAsPrefabAssetAndConnect(t.gameObject, PrefabFolder + "/" + name + ".prefab", InteractionMode.UserAction);
            }
            foreach (var name in KitchenPrefabNames)
            {
                var t = kitchenUi.transform.Find(name);
                if (t && !PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject))
                    PrefabUtility.SaveAsPrefabAssetAndConnect(t.gameObject, PrefabFolder + "/" + name + ".prefab", InteractionMode.UserAction);
            }

            var boxBar = UnityEngine.Object.FindFirstObjectByType<BoxBarUI>(FindObjectsInactive.Include);
            if (boxBar)
            {
                Undo.RecordObject(boxBar, "Rebind BoxBarUI Canvas");
                boxBar.canvas = storeUi.GetComponent<Canvas>();
                EditorUtility.SetDirty(boxBar);
            }

            if (shopCanvasGo) Undo.DestroyObjectImmediate(shopCanvasGo);
            EditorSceneManager.MarkSceneDirty(scene);
        }

        static void RepairIngredientCabinet(Scene scene)
        {
            var cabinet = UnityEngine.Object.FindFirstObjectByType<IngredientCabinet>(FindObjectsInactive.Include);
            if (!cabinet) return;

            var roots = scene.GetRootGameObjects();
            var rice = FindAnyByName(roots, "RiceShopCanvas");
            if (!rice) return;

            var storeUi = rice.transform.Find("StoreUI");
            var shopCanvas = FindAnyByName(roots, "Shop Canvas");
            GameObject storeHud = storeUi ? storeUi.gameObject : shopCanvas;

            var kitchenUi = rice.transform.Find("KitchenUI");
            Transform kitchenRoot = kitchenUi ? kitchenUi : rice.transform;
            var pickingPanel = kitchenRoot.Find("Ingredient Selection") as RectTransform;
            if (!pickingPanel || !storeHud) return;

            var checklist = pickingPanel.Find("Recipe Checklist")?.GetComponentInChildren<TextMeshProUGUI>(true);
            var instruction = pickingPanel.Find("Selection Guide")?.GetComponentInChildren<TextMeshProUGUI>(true);
            var playerView = Camera.main ? Camera.main : UnityEngine.Object.FindFirstObjectByType<Camera>(FindObjectsInactive.Include);
            var kitchen = UnityEngine.Object.FindFirstObjectByType<StoreKitchen>(FindObjectsInactive.Include);
            var tray = FindAnyByName(roots, "Ingredient Tray")?.transform;
            var basin = FindAnyByName(roots, "Mixing Basin 1")?.transform ?? FindAnyByName(roots, "Mixing Basin")?.transform;

            Undo.RecordObject(cabinet, "Repair Ingredient Cabinet");
            var so = new SerializedObject(cabinet);
            SetIfPresent(so, "tray", tray);
            SetIfPresent(so, "playerView", playerView);
            SetIfPresent(so, "kitchen", kitchen);
            SetIfPresent(so, "pickingPanel", pickingPanel);
            SetIfPresent(so, "storeHud", storeHud);
            SetIfPresent(so, "checklist", checklist);
            SetIfPresent(so, "instruction", instruction);

            if (basin)
            {
                SetIfPresent(so, "bowl", FindDescendant(basin, "04 Mixing bowl"));
                SetIfPresent(so, "flour", FindDescendant(basin, "Flour"));
                var swirl = FindDescendant(basin, "Swirl");
                var spatula = FindDescendant(basin, "Spatula");
                SetIfPresent(so, "swirl", swirl ? swirl.gameObject : null);
                SetIfPresent(so, "spatula", spatula ? spatula.gameObject : null);
                SetIfPresent(so, "portion", FindDescendant(basin, "Ingredient Stream"));
                SetIfPresent(so, "toppingShelf", FindDescendant(basin, "Ingredient ledge"));

                var slotsProp = so.FindProperty("slots");
                if (slotsProp != null)
                {
                    slotsProp.arraySize = 8;
                    for (int i = 0; i < 8; i++)
                        slotsProp.GetArrayElementAtIndex(i).objectReferenceValue = FindDescendant(basin, "Slot " + (i + 1));
                }
            }

            var ingredientsProp = so.FindProperty("ingredients");
            if (ingredientsProp != null)
            {
                for (int i = 0; i < ingredientsProp.arraySize; i++)
                {
                    var elem = ingredientsProp.GetArrayElementAtIndex(i);
                    int id = elem.FindPropertyRelative("id").intValue;
                    if (!TagNames.TryGetValue(id, out string tagName)) continue;
                    var tag = pickingPanel.Find(tagName);
                    var caption = tag ? tag.GetComponentInChildren<TextMeshProUGUI>(true) : null;
                    if (caption) elem.FindPropertyRelative("caption").objectReferenceValue = caption;
                }
            }

            so.ApplyModifiedProperties();
            PrefabUtility.RecordPrefabInstancePropertyModifications(cabinet);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        static GameObject EnsureSubCanvas(Transform parent, string name, int sortingOrder)
        {
            var existing = parent.Find(name);
            GameObject go = existing ? existing.gameObject : new GameObject(name, typeof(RectTransform));
            if (!existing) go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero; rt.localScale = Vector3.one;
            var canvas = go.GetComponent<Canvas>() ?? go.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = sortingOrder;
            if (!go.GetComponent<GraphicRaycaster>()) go.AddComponent<GraphicRaycaster>();
            return go;
        }

        static GameObject FindAnyByName(GameObject[] roots, string name)
        {
            foreach (var r in roots)
                foreach (var t in r.GetComponentsInChildren<Transform>(true))
                    if (t.name == name) return t.gameObject;
            return null;
        }

        static Transform FindDescendant(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }

        static void SetIfPresent(SerializedObject so, string propName, UnityEngine.Object target)
        {
            if (!target) return;
            var prop = so.FindProperty(propName);
            if (prop != null) prop.objectReferenceValue = target;
        }

        static string FindAssetPath(string fileName, string root = ScriptRoot)
        {
            string nameNoExt = Path.GetFileNameWithoutExtension(fileName);
            foreach (var guid in AssetDatabase.FindAssets($"{nameNoExt} t:MonoScript", new[] { root }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (string.Equals(Path.GetFileName(path), fileName, StringComparison.OrdinalIgnoreCase))
                    return path;
            }
            return null;
        }

        static void PatchGuard(string path, string define, string methodName)
        {
            if (!File.Exists(path)) return;
            string text = File.ReadAllText(path);
            if (text.Contains(define)) return;
            text = Regex.Replace(
                text,
                $@"(\[RuntimeInitializeOnLoadMethod\([^\]]+\)\]\s*(?:static|private static|internal static)\s+void\s+{methodName}\s*\([^\)]*\)[\s\S]*?\n        \}})",
                $"#if UNITY_EDITOR && {define}\n        $1\n#endif",
                RegexOptions.Multiline);
            File.WriteAllText(path, text);
        }
    }
}