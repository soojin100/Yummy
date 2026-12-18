using UnityEngine;
using UnityEngine.SceneManagement;

namespace RainbowBridge
{
    public static class GameBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            var root = new GameObject("GameRoot");
            Object.DontDestroyOnLoad(root);
            root.AddComponent<SceneCtrlManager>();
            root.AddComponent<SceneSetup>();

            var managers = new GameObject("Managers");
            Object.DontDestroyOnLoad(managers);
            managers.AddComponent<GameManager>();
            managers.AddComponent<GameBalanceTable>();
            managers.AddComponent<UIManager>();
            managers.AddComponent<EmployeeManager>();
            managers.AddComponent<RestaurantManager>();
            managers.AddComponent<RecipeTableData>();
            managers.AddComponent<CookingManager>();
            managers.AddComponent<MergeManager>();
        }
    }

    public sealed class SceneSetup : MonoBehaviour
    {
        void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;
        void Start() => SetupScene(SceneManager.GetActiveScene());
        void OnDestroy() => SceneManager.sceneLoaded -= OnSceneLoaded;

        void OnSceneLoaded(Scene scene, LoadSceneMode mode) => SetupScene(scene);

        static void SetupScene(Scene scene)
        {
            EmployeeManager.Instance?.EnsurePrototypeRoster();
            if (scene.name == SceneName.RestaurantScene.ToString())
            {
                if (Object.FindFirstObjectByType<RestaurantSceneController>() == null)
                    new GameObject("RestaurantSceneController").AddComponent<RestaurantSceneController>();

                var camera = Camera.main;
                if (camera != null && camera.GetComponent<RestaurantCameraController>() == null)
                    camera.gameObject.AddComponent<RestaurantCameraController>();
            }
            else if (scene.name == SceneName.TitleScene.ToString() &&
                     Object.FindFirstObjectByType<TitleSceneController>() == null)
            {
                new GameObject("TitleSceneController").AddComponent<TitleSceneController>();
            }
            else if (scene.name == SceneName.LoadingScene.ToString() &&
                     Object.FindFirstObjectByType<LoadingSceneController>() == null)
            {
                new GameObject("LoadingSceneController").AddComponent<LoadingSceneController>();
            }
        }
    }
}
