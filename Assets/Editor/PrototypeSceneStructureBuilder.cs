#if UNITY_EDITOR
using System.IO;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace RainbowBridge.Editor
{
    public static class PrototypeSceneStructureBuilder
    {
        static readonly string[] SceneNames =
        {
            "TitleScene",
            "LoadingScene",
            "RestaurantScene",
            "CookingScene",
            "MergeScene"
        };

        [MenuItem("Prototype/Build Scene Structure")]
        public static void BuildAll()
        {
            foreach (var sceneName in SceneNames)
                BuildScene(sceneName);

            EditorSceneManager.OpenScene("Assets/1.Scenes/RestaurantScene.unity");
            AssetDatabase.SaveAssets();
            Debug.Log("Prototype scene structure built.");
        }

        static void BuildScene(string sceneName)
        {
            var path = $"Assets/1.Scenes/{sceneName}.unity";
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            RemoveGeneratedRoots(scene);

            var contentRoot = CreateChild(null, "Map--------------------------------");
            var spawnRoot = CreateChild(null, "SpawnPoint");
            CreateChild(spawnRoot, "CustomerSpawnPoints");
            CreateChild(spawnRoot, "StaffSpawnPoints");
            CreatePrototypeGeometry(contentRoot, sceneName);

            var managerRoot = CreateChild(null, "Manager--------------------------------");
            if (sceneName == "RestaurantScene")
            {
                var seatManager = CreateChild(managerRoot, "SeatManager").gameObject.AddComponent<SeatManager>();
                var orderManager = CreateChild(managerRoot, "Ordermanager").gameObject.AddComponent<OrderManager>();
                var spawnerObject = CreateChild(managerRoot, "CustomerManager").gameObject;
                var spawner = spawnerObject.AddComponent<CustomerSpawner>();
                var customerActors = CreateChild(managerRoot, "CustomerRuntime");
                var staffActors = CreateChild(managerRoot, "StaffRuntime");
                var view = managerRoot.gameObject.AddComponent<RestaurantWorldView>();
                var serializedSpawner = new SerializedObject(spawner);
                serializedSpawner.FindProperty("_spawnPoint").objectReferenceValue = spawnRoot;
                serializedSpawner.FindProperty("_seatManager").objectReferenceValue = seatManager;
                serializedSpawner.FindProperty("_orderManager").objectReferenceValue = orderManager;
                serializedSpawner.ApplyModifiedPropertiesWithoutUndo();
                var serializedView = new SerializedObject(view);
                serializedView.FindProperty("_customerRoot").objectReferenceValue = customerActors;
                serializedView.FindProperty("_staffRoot").objectReferenceValue = staffActors;
                serializedView.ApplyModifiedPropertiesWithoutUndo();
            }

            var context = managerRoot.gameObject.AddComponent<PrototypeSceneContext>();
            var uiRoot = CreateChild(null, "UIRoot");
            var canvas = CreateUIPrefab(uiRoot, sceneName);
            context.Configure(managerRoot, contentRoot, canvas);

            var controller = CreateController(null, sceneName);
            AssignCanvas(controller, canvas);

            EnsureMainCamera(scene, null);
            EnsureLight(null);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        static void RemoveGeneratedRoots(Scene scene)
        {
            var roots = new List<GameObject>();
            scene.GetRootGameObjects(roots);
            foreach (var root in roots)
            {
                if (root.name == "SceneRoot" || root.name == "WorldRoot" || root.name == "Map--------------------------------" || root.name == "SpawnPoint" || root.name == "Manager--------------------------------" || root.name == "UIRoot" || root.name.EndsWith("Controller"))
                    Object.DestroyImmediate(root);
            }
        }

        static Transform CreateChild(Transform parent, string name)
        {
            var child = new GameObject(name).transform;
            child.SetParent(parent, false);
            return child;
        }

        static Component CreateController(Transform parent, string sceneName)
        {
            var controller = new GameObject($"{sceneName}Controller");
            controller.transform.SetParent(parent, false);
            switch (sceneName)
            {
                case "TitleScene": return controller.AddComponent<TitleSceneController>();
                case "LoadingScene": return controller.AddComponent<LoadingSceneController>();
                case "RestaurantScene": return controller.AddComponent<RestaurantSceneController>();
                case "CookingScene": return controller.AddComponent<CookingSceneController>();
                case "MergeScene": return controller.AddComponent<MergeSceneController>();
                default: return null;
            }
        }

        static void AssignCanvas(Component controller, Canvas canvas)
        {
            if (controller == null) return;
            var serialized = new SerializedObject(controller);
            var property = serialized.FindProperty("_uiCanvas");
            if (property == null) return;
            property.objectReferenceValue = canvas;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        static void EnsureMainCamera(Scene scene, Transform sceneRoot)
        {
            var camera = GameObject.FindWithTag("MainCamera");
            if (camera == null)
            {
                camera = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
                camera.tag = "MainCamera";
            }

            camera.transform.SetParent(sceneRoot, false);
            camera.transform.localPosition = new Vector3(0f, 7f, -10f);
            camera.transform.localRotation = Quaternion.LookRotation(new Vector3(0f, 0f, 2f) - camera.transform.localPosition);
            var component = camera.GetComponent<Camera>();
            component.clearFlags = CameraClearFlags.SolidColor;
            component.backgroundColor = new Color32(245, 230, 210, 255);
            component.fieldOfView = 45f;
            if (scene.name == "RestaurantScene" && camera.GetComponent<RestaurantCameraController>() == null)
                camera.AddComponent<RestaurantCameraController>();
        }

        static void EnsureLight(Transform sceneRoot)
        {
            var lightObject = new GameObject("Lighting");
            lightObject.transform.SetParent(sceneRoot, false);
            var light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1f;
            lightObject.transform.rotation = Quaternion.Euler(45f, -30f, 0f);
        }

        static void CreatePrototypeGeometry(Transform parent, string sceneName)
        {
            switch (sceneName)
            {
                case "RestaurantScene":
                    CreateRestaurantLayoutPrefab(parent);
                    break;
                case "CookingScene":
                    CreatePrimitive(parent, PrimitiveType.Plane, "KitchenFloor", Vector3.zero, new Vector3(1.5f, 1f, 1.5f));
                    CreatePrimitive(parent, PrimitiveType.Cube, "CookingStation", new Vector3(0f, 0.5f, 2f), new Vector3(2.5f, 0.5f, 1f));
                    break;
                case "MergeScene":
                    CreatePrimitive(parent, PrimitiveType.Plane, "MergeFloor", Vector3.zero, new Vector3(1.5f, 1f, 1.5f));
                    CreatePrimitive(parent, PrimitiveType.Cube, "MergeBoard3D", new Vector3(0f, 0.25f, 2f), new Vector3(3f, 0.25f, 3f));
                    break;
            }
        }

        static GameObject CreatePrimitive(Transform parent, PrimitiveType type, string name, Vector3 position, Vector3 scale)
        {
            var obj = GameObject.CreatePrimitive(type);
            obj.name = name;
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = position;
            obj.transform.localScale = scale;
            return obj;
        }

        static void CreateRestaurantLayout(Transform parent)
        {
            CreatePrimitive(parent, PrimitiveType.Plane, "Plane", new Vector3(0f, 0f, 2f), new Vector3(1.5f, 1f, 1.5f));
            CreatePrimitive(parent, PrimitiveType.Cube, "CheckoutCounter", new Vector3(0f, 0.6f, 3.4f), new Vector3(3f, 0.6f, 0.5f));
            CreatePrimitive(parent, PrimitiveType.Cube, "Cashier", new Vector3(1.8f, 1.35f, 3.05f), new Vector3(0.35f, 0.25f, 0.3f));
            CreatePrimitive(parent, PrimitiveType.Cube, "CookingArea", new Vector3(-2.2f, 0.5f, 3f), new Vector3(1f, 0.5f, 0.8f));
            CreatePrimitive(parent, PrimitiveType.Cube, "Cooker", new Vector3(-3.2f, 0.8f, 3f), new Vector3(0.45f, 0.8f, 0.6f));
            CreatePrimitive(parent, PrimitiveType.Cube, "CleaningArea", new Vector3(2.2f, 0.35f, 0.5f), new Vector3(0.8f, 0.35f, 0.6f));
            CreatePrimitive(parent, PrimitiveType.Cube, "Shef", new Vector3(-1.4f, 0.03f, 2.2f), new Vector3(0.5f, 0.03f, 0.5f));
            CreatePrimitive(parent, PrimitiveType.Cube, "Server", new Vector3(0f, 0.03f, 1.8f), new Vector3(0.5f, 0.03f, 0.5f));
            CreatePrimitive(parent, PrimitiveType.Cube, "Cleaner", new Vector3(2.4f, 0.03f, 0.1f), new Vector3(0.5f, 0.03f, 0.5f));
            CreatePrimitive(parent, PrimitiveType.Cube, "QueueLine", new Vector3(0f, 0.03f, -1.4f), new Vector3(2.8f, 0.03f, 0.08f));
            CreatePrimitive(parent, PrimitiveType.Cube, "SpawnPoint", new Vector3(0f, 0.03f, -2.4f), new Vector3(0.08f, 0.03f, 1f));
            CreateTableWithChairs(parent, "DiningTable", new Vector3(-2f, 0.4f, 1.8f));
            CreateTableWithChairs(parent, "DiningTable (1)", new Vector3(-2f, 0.4f, -1.2f));
            CreateTableWithChairs(parent, "DiningTable (2)", new Vector3(2f, 0.4f, 1.8f));
            CreateTableWithChairs(parent, "DiningTable (3)", new Vector3(2f, 0.4f, -1.2f));
            CreateTableWithChairs(parent, "DiningTable (2)", new Vector3(-2f, 0.4f, -1.8f));
            CreateTableWithChairs(parent, "DiningTable (3)", new Vector3(2f, 0.4f, -1.8f));
        }

        static void CreateRestaurantLayoutPrefab(Transform parent)
        {
            var prefabFolder = "Assets/Resources/Prefabs/Restaurant";
            var prefabPath = $"{prefabFolder}/RestaurantLayout.prefab";
            Directory.CreateDirectory(prefabFolder);
            AssetDatabase.Refresh();

            var prefabRoot = new GameObject("RestaurantLayout");
            CreateRestaurantLayout(prefabRoot.transform);
            var prefab = PrefabUtility.SaveAsPrefabAsset(prefabRoot, prefabPath);
            Object.DestroyImmediate(prefabRoot);
            AssetDatabase.SaveAssets();

            var instance = PrefabUtility.InstantiatePrefab(prefab) as GameObject;
            instance.transform.SetParent(parent, false);
        }

        static Canvas CreateUIPrefab(Transform parent, string sceneName)
        {
            var prefabFolder = "Assets/Resources/UIs";
            var prefabPath = $"{prefabFolder}/{sceneName}HUD.prefab";
            Directory.CreateDirectory(prefabFolder);
            AssetDatabase.Refresh();

            var prefabRoot = new GameObject($"{sceneName}HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = prefabRoot.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = prefabRoot.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(500f, 800f);
            scaler.matchWidthOrHeight = 0.5f;
            var safeArea = new GameObject("SafeArea", typeof(RectTransform)).transform;
            safeArea.SetParent(prefabRoot.transform, false);
            var prefab = PrefabUtility.SaveAsPrefabAsset(prefabRoot, prefabPath);
            Object.DestroyImmediate(prefabRoot);
            AssetDatabase.SaveAssets();

            var instance = PrefabUtility.InstantiatePrefab(prefab) as GameObject;
            instance.transform.SetParent(parent, false);
            return instance.GetComponent<Canvas>();
        }

        static void CreateTableWithChairs(Transform parent, string tableName, Vector3 position)
        {
            CreatePrimitive(parent, PrimitiveType.Cylinder, tableName, position, new Vector3(0.8f, 0.4f, 0.8f));
            CreatePrimitive(parent, PrimitiveType.Cube, $"{tableName}_Chair_Left", position + new Vector3(-1.1f, 0.25f, 0f), new Vector3(0.35f, 0.25f, 0.35f));
            CreatePrimitive(parent, PrimitiveType.Cube, $"{tableName}_Chair_Right", position + new Vector3(1.1f, 0.25f, 0f), new Vector3(0.35f, 0.25f, 0.35f));
            CreatePrimitive(parent, PrimitiveType.Cube, $"{tableName}_Chair_Front", position + new Vector3(0f, 0.25f, -1.1f), new Vector3(0.35f, 0.25f, 0.35f));
        }
    }
}
#endif
