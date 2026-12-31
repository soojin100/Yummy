using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace RainbowBridge
{
    // 추가: 기존 씬 컨트롤러가 메뉴를 만든 직후 폐기된 기능의 버튼만 제거한다.
    [DefaultExecutionOrder(1000)]
    public sealed class SceneMenuCleanup : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != nameof(SceneName.RestaurantScene) &&
                scene.name != nameof(SceneName.MergeScene)) return;

            var cleanup = new GameObject(nameof(SceneMenuCleanup));
            SceneManager.MoveGameObjectToScene(cleanup, scene);
            cleanup.AddComponent<SceneMenuCleanup>();
        }

        private void Start()
        {
            var scene = gameObject.scene;
            bool restaurant = scene.name == nameof(SceneName.RestaurantScene);
            foreach (var root in scene.GetRootGameObjects())
            {
                if (restaurant)
                {
                    foreach (var hud in root.GetComponentsInChildren<RestaurantHUDView>(true))
                    {
                        RemoveButton(hud.RecipeButton);
                        RemoveButton(hud.MergeButton);
                        RemoveButton(hud.BattleButton);
                    }
                }

                foreach (var button in root.GetComponentsInChildren<Button>(true))
                {
                    var parent = button.transform.parent;
                    if (!parent) continue;
                    if (restaurant && parent.name == "SceneNavigation" &&
                        (button.name == "머지" || button.name == "전투" || button.name == "레시피"))
                        RemoveButton(button);
                    else if (!restaurant && parent.name == "AL" && button.name == "전투 보상")
                        RemoveButton(button);
                }
            }
            Destroy(gameObject);
        }

        private static void RemoveButton(Button button)
        {
            if (!button) return;
            button.gameObject.SetActive(false);
            Destroy(button.gameObject);
        }
    }
}
