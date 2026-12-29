using System;
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Oisiku.EditorTools
{
    public static class YummyIngredientCabinetRepair
    {
        const string ScenePath = "Assets/1.Scenes/RiceShopScene.unity";
        const string Menu = "Tools/Yummy/Repair Ingredient Cabinet References";

        static readonly Dictionary<int, string> TagNames = new Dictionary<int, string>
        {
            { 1, "RiceFlour Tag" },
            { 2, "Sugar Tag" },
            { 3, "Salt Tag" },
            { 4, "FrozenMugwort Tag" },
            { 5, "FreshStrawberry Tag" },
            { 6, "SugarCube Tag" },
            { 7, "TomatoSauce Tag" },
            { 8, "Cheese Tag" },
            { 9, "Olive Tag" },
            { 10, "Pepperoni Tag" },
            { 11, "RedBean Tag" },
            { 12, "GlutinousRiceFlour Tag" }
        };

        [MenuItem(Menu)]
        static void Repair()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                throw new InvalidOperationException("Run in edit mode after compilation.");

            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded || scene.path != ScenePath || SceneManager.sceneCount != 1)
                throw new InvalidOperationException("Open only RiceShopScene before running this repair.");

            var cabinet = UnityEngine.Object.FindFirstObjectByType<IngredientCabinet>(FindObjectsInactive.Include);
            if (!cabinet) throw new InvalidOperationException("IngredientCabinet not found in scene.");

            var roots = scene.GetRootGameObjects();
            var riceShopCanvas = FindAnyByName(roots, "RiceShopCanvas");
            if (!riceShopCanvas) throw new InvalidOperationException("RiceShopCanvas not found in scene.");

            var storeUiTransform = riceShopCanvas.Find("StoreUI");
            Transform shopCanvasTransform = FindAnyByName(roots, "Shop Canvas");
            GameObject storeHud = storeUiTransform ? storeUiTransform.gameObject : (shopCanvasTransform ? shopCanvasTransform.gameObject : null);
            if (!storeHud) throw new InvalidOperationException("StoreUI or Shop Canvas not found.");

            var kitchenUiTransform = riceShopCanvas.Find("KitchenUI");
            Transform kitchenRoot = kitchenUiTransform ? kitchenUiTransform : riceShopCanvas;

            var pickingPanel = FindChild(kitchenRoot, "Ingredient Selection") as RectTransform;
            var checklistObj = FindChild(pickingPanel, "Recipe Checklist");
            var instructionObj = FindChild(pickingPanel, "Selection Guide");
            var checklist = checklistObj.GetComponentInChildren<TextMeshProUGUI>(true);
            var instruction = instructionObj.GetComponentInChildren<TextMeshProUGUI>(true);

            var playerView = Camera.main ? Camera.main : UnityEngine.Object.FindFirstObjectByType<Camera>(FindObjectsInactive.Include);
            var kitchen = UnityEngine.Object.FindFirstObjectByType<Oisiku.Boxes.StoreKitchen>(FindObjectsInactive.Include);
            var tray = FindAnyByName(roots, "Ingredient Tray");

            var mixingBasin = FindAnyByName(roots, "Mixing Basin 1");
            if (!mixingBasin) mixingBasin = FindAnyByName(roots, "Mixing Basin");
            if (!mixingBasin) throw new InvalidOperationException("Mixing Basin not found in scene.");

            var bowl = FindDescendant(mixingBasin, "04 Mixing bowl");
            var flour = FindDescendant(mixingBasin, "Flour");
            var swirl = FindDescendant(mixingBasin, "Swirl");
            var spatula = FindDescendant(mixingBasin, "Spatula");
            var portion = FindDescendant(mixingBasin, "Ingredient Stream");
            var toppingShelf = FindDescendant(mixingBasin, "Ingredient ledge");

            Undo.RecordObject(cabinet, "Repair Ingredient Cabinet References");
            var so = new SerializedObject(cabinet);

            SetRef(so, "tray", tray);
            SetRef(so, "playerView", playerView);
            SetRef(so, "kitchen", kitchen);
            SetRef(so, "pickingPanel", pickingPanel);
            SetRef(so, "storeHud", storeHud);
            SetRef(so, "checklist", checklist);
            SetRef(so, "instruction", instruction);
            SetRef(so, "bowl", bowl);
            SetRef(so, "flour", flour);
            SetRef(so, "swirl", swirl ? swirl.gameObject : null);
            SetRef(so, "spatula", spatula ? spatula.gameObject : null);
            SetRef(so, "portion", portion);
            SetRef(so, "toppingShelf", toppingShelf);

            var slotsProp = so.FindProperty("slots");
            slotsProp.arraySize = 8;
            for (int i = 0; i < 8; i++)
            {
                var slot = FindDescendant(mixingBasin, "Slot " + (i + 1));
                slotsProp.GetArrayElementAtIndex(i).objectReferenceValue = slot;
            }

            var ingredientsProp = so.FindProperty("ingredients");
            for (int i = 0; i < ingredientsProp.arraySize; i++)
            {
                var elem = ingredientsProp.GetArrayElementAtIndex(i);
                int id = elem.FindPropertyRelative("id").intValue;
                if (TagNames.TryGetValue(id, out string tagName))
                {
                    var tag = FindChild(pickingPanel, tagName);
                    var caption = tag ? tag.GetComponentInChildren<TextMeshProUGUI>(true) : null;
                    elem.FindPropertyRelative("caption").objectReferenceValue = caption;
                }
            }

            so.ApplyModifiedProperties();
            PrefabUtility.RecordPrefabInstancePropertyModifications(cabinet);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("Scene save failed.");

            Debug.Log("Ingredient Cabinet references repaired and RiceShopScene saved.");
        }

        static Transform FindChild(Transform parent, string name)
        {
            var t = parent ? parent.Find(name) : null;
            if (!t) throw new InvalidOperationException("Child not found: " + name);
            return t;
        }

        static Transform FindAnyByName(GameObject[] roots, string name)
        {
            foreach (var root in roots)
            {
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == name) return t;
                }
            }
            return null;
        }

        static Transform FindDescendant(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == name) return t;
            }
            throw new InvalidOperationException("Descendant not found under " + root.name + ": " + name);
        }

        static void SetRef(SerializedObject so, string propName, UnityEngine.Object target)
        {
            var prop = so.FindProperty(propName);
            if (prop == null) throw new InvalidOperationException("Property not found: " + propName);
            if (!target) throw new InvalidOperationException("Target object missing for: " + propName);
            prop.objectReferenceValue = target;
        }
    }
}