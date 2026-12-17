using UnityEngine;
using UnityEngine.SceneManagement;

namespace RainbowBridge
{
    public static class PrototypeBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void CreatePrototypeRoot()
        {
            var root = new GameObject("PrototypeRoot");
            Object.DontDestroyOnLoad(root);
            root.AddComponent<PrototypeSystemsBootstrap>();
        }
    }

    public sealed class PrototypeSystemsBootstrap : MonoBehaviour
    {
        private void OnEnable()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void Start()
        {
            InitializeForScene(SceneManager.GetActiveScene());
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            InitializeForScene(scene);
        }

        private static void InitializeForScene(Scene scene)
        {
            var prototypeUi = Object.FindFirstObjectByType<PrototypeUIController>();
            if (scene.name == "BattleScene")
            {
                if (prototypeUi != null) prototypeUi.gameObject.SetActive(false);
                return;
            }

            CreateIfMissing<GameManager>("GameManager");
            CreateIfMissing<GameBalanceTable>("GameBalanceTable");
            CreateIfMissing<UIManager>("UIManager");
            CreateIfMissing<EmployeeManager>("EmployeeManager");
            CreateIfMissing<RestaurantManager>("RestaurantManager");
            CreateIfMissing<RecipeTableData>("RecipeTableData");
            CreateIfMissing<CookingManager>("CookingManager");
            CreateIfMissing<MergeManager>("MergeManager");
            if (prototypeUi == null)
                prototypeUi = CreateIfMissing<PrototypeUIController>("PrototypeUI");
            prototypeUi.gameObject.SetActive(true);
            EmployeeManager.Instance?.EnsurePrototypeRoster();
        }

        private static T CreateIfMissing<T>(string objectName) where T : Component
        {
            var existing = Object.FindFirstObjectByType<T>();
            if (existing != null) return existing;

            var gameObject = new GameObject(objectName);
            return gameObject.AddComponent<T>();
        }
    }
}
