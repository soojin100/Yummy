using System;
using System.Collections.Generic;
using System.Linq;
using Oisiku.Boxes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Oisiku.EditorTools
{
    public static class YummyCanvasHierarchyRepair
    {
        const string ScenePath = "Assets/1.Scenes/RiceShopScene.unity";
        const string PrefabFolder = "Assets/Prefabs/UI";
        const string Menu = "Tools/Yummy/Unify Canvas And Prefab UI Modules";

        static readonly string[] StorePrefabNames =
        {
            "Inventory",
            "Payment",
            "Report",
            "Tablet"
        };

        static readonly string[] KitchenPrefabNames =
        {
            "Cooking",
            "Live Rating",
            "Pantry",
            "Ingredient Selection",
            "Stove Guide"
        };

        [MenuItem(Menu)]
        static void Execute()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                throw new InvalidOperationException("Run in edit mode after compilation.");

            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded || scene.path != ScenePath || SceneManager.sceneCount != 1)
                throw new InvalidOperationException("Open only RiceShopScene before running this tool.");

            EnsureFolder("Assets/Prefabs", "UI");

            var roots = scene.GetRootGameObjects();
            var riceCanvasGo = FindAnyByName(roots, "RiceShopCanvas");
            if (!riceCanvasGo) throw new InvalidOperationException("RiceShopCanvas not found.");
            var riceCanvas = riceCanvasGo.GetComponent<Canvas>();
            if (!riceCanvas) throw new InvalidOperationException("Canvas component missing on RiceShopCanvas.");
            riceCanvas.sortingOrder = 0;

            var shopCanvasGo = FindAnyByName(roots, "Shop Canvas");

            var storeUi = EnsureSubCanvas(riceCanvasGo.transform, "StoreUI", 0);
            var kitchenUi = EnsureSubCanvas(riceCanvasGo.transform, "KitchenUI", 10);

            var riceChildren = new List<Transform>();
            for (int i = 0; i < riceCanvasGo.transform.childCount; i++)
            {
                var child = riceCanvasGo.transform.GetChild(i);
                if (child == storeUi.transform || child == kitchenUi.transform) continue;
                riceChildren.Add(child);
            }
            foreach (var child in riceChildren)
            {
                child.SetParent(kitchenUi.transform, false);
            }

            if (shopCanvasGo)
            {
                var shopChildren = new List<Transform>();
                for (int i = 0; i < shopCanvasGo.transform.childCount; i++)
                    shopChildren.Add(shopCanvasGo.transform.GetChild(i));
                foreach (var child in shopChildren)
                    child.SetParent(storeUi.transform, false);
            }

            foreach (var name in StorePrefabNames)
            {
                var t = storeUi.transform.Find(name);
                if (t) SaveModularPrefab(t.gameObject);
            }

            foreach (var name in KitchenPrefabNames)
            {
                var t = kitchenUi.transform.Find(name);
                if (t) SaveModularPrefab(t.gameObject);
            }

            var boxBar = UnityEngine.Object.FindFirstObjectByType<BoxBarUI>(FindObjectsInactive.Include);
            if (boxBar)
            {
                Undo.RecordObject(boxBar, "Rebind BoxBarUI Canvas");
                boxBar.canvas = storeUi.GetComponent<Canvas>();
                EditorUtility.SetDirty(boxBar);
            }

            var cabinet = UnityEngine.Object.FindFirstObjectByType<IngredientCabinet>(FindObjectsInactive.Include);
            if (cabinet)
            {
                Undo.RecordObject(cabinet, "Rebind IngredientCabinet StoreHud");
                var so = new SerializedObject(cabinet);
                var storeHudProp = so.FindProperty("storeHud");
                if (storeHudProp != null)
                {
                    storeHudProp.objectReferenceValue = storeUi;
                    so.ApplyModifiedProperties();
                    PrefabUtility.RecordPrefabInstancePropertyModifications(cabinet);
                }
            }

            if (shopCanvasGo)
            {
                Undo.DestroyObjectImmediate(shopCanvasGo);
            }

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("Scene save failed.");

            Debug.Log("RiceShopCanvas unified with StoreUI/KitchenUI sub-canvases and modular UI prefabs.");
        }

        static GameObject FindAnyByName(GameObject[] roots, string name)
        {
            foreach (var root in roots)
            {
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == name) return t.gameObject;
                }
            }
            return null;
        }

        static GameObject EnsureSubCanvas(Transform parent, string name, int sortingOrder)
        {
            var existing = parent.Find(name);
            GameObject go = existing ? existing.gameObject : new GameObject(name, typeof(RectTransform));
            if (!existing) go.transform.SetParent(parent, false);

            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            rt.localScale = Vector3.one;

            var canvas = go.GetComponent<Canvas>();
            if (!canvas) canvas = go.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = sortingOrder;

            if (!go.GetComponent<GraphicRaycaster>())
                go.AddComponent<GraphicRaycaster>();

            return go;
        }

        static void SaveModularPrefab(GameObject target)
        {
            if (PrefabUtility.IsAnyPrefabInstanceRoot(target)) return;
            string assetPath = PrefabFolder + "/" + target.name + ".prefab";
            PrefabUtility.SaveAsPrefabAssetAndConnect(target, assetPath, InteractionMode.UserAction);
        }

        static void EnsureFolder(string parent, string folderName)
        {
            string full = parent + "/" + folderName;
            if (!AssetDatabase.IsValidFolder(full))
                AssetDatabase.CreateFolder(parent, folderName);
        }
    }
}