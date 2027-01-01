using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.InputSystem.UI;

namespace Oisiku
{
    public class SceneCtrlManager : TSingleton<SceneCtrlManager>
    {
        SceneName _currentScene;
        SceneName _pendingScene;
        bool _hasPendingScene;
        bool _isLoading;
        SceneName _failedScene;
        bool _hasFailedScene;
        UILoadingWnd _uiLoadingWnd;

        float _loadElapsed;
        const float _minLoadTime = 1.5f;

        protected override void Awake()
        {
            base.Awake();
            DontDestroyOnLoad(gameObject);
        }

        public void StartLoadScene(SceneName target)
        {
            if (_isLoading)
            {
                if (target != SceneName.LoadingScene)
                {
                    _pendingScene = target;
                    _hasPendingScene = true;
                }
                return;
            }

            _isLoading = true;
            if (target == SceneName.LoadingScene)
            {
                StartCoroutine(LoadScene(target));
                return;
            }

            _pendingScene = target;
            _hasPendingScene = true;
            StartCoroutine(LoadScene(SceneName.LoadingScene));
        }

        public void BeginPendingSceneLoad()
        {
            if (!_hasPendingScene) return;
            _hasPendingScene = false;
            _isLoading = true;
            StartCoroutine(LoadScene(_pendingScene));
        }

        public void RetryLastLoad()
        {
            if (!_hasFailedScene) return;
            var target = _failedScene;
            _hasFailedScene = false;
            StartLoadScene(target);
        }

        IEnumerator LoadScene(SceneName target)
        {
            _loadElapsed = 0f;

            if (_uiLoadingWnd == null)
            {
                var prefab = Resources.Load(DefineHelper.ResourceUIPrefabPath + "LoadingWindow") as GameObject;
                if (prefab != null)
                {
                    var go = Instantiate(prefab, transform);
                    _uiLoadingWnd = go.GetComponent<UILoadingWnd>();
                }
            }

            if (_uiLoadingWnd != null)
                _uiLoadingWnd.OpenWnd();

            yield return new WaitForSeconds(0.5f);

            AsyncOperation aOper;
            try
            {
                aOper = SceneManager.LoadSceneAsync(target.ToString());
            }
            catch (System.Exception exception)
            {
                Debug.LogError($"[SceneCtrlManager] '{target}' 씬 로드 예외: {exception.Message}");
                aOper = null;
            }
            if (aOper == null)
            {
                Debug.LogErrorFormat("[SceneCtrlManager] '{0}' 씬을 로드할 수 없습니다.", target);
                if (_uiLoadingWnd != null)
                    _uiLoadingWnd.CloseWnd();
                _hasPendingScene = false;
                _isLoading = false;
                _failedScene = target;
                _hasFailedScene = true;
                yield break;
            }

            while (!aOper.isDone)
            {
                _loadElapsed += Time.deltaTime;
                float rate = Mathf.Clamp01(_loadElapsed / _minLoadTime);
                if (_uiLoadingWnd != null)
                    _uiLoadingWnd.SetLoadingRate(rate);
                yield return null;
            }

            if (_uiLoadingWnd != null)
                _uiLoadingWnd.SetLoadingRate(1f);

            _currentScene = target;

            ConfigureSceneUI();

            yield return new WaitForSeconds(0.3f);

            if (_uiLoadingWnd != null)
                _uiLoadingWnd.CloseWnd();

            if (target == SceneName.LoadingScene && _hasPendingScene)
            {
                var next = _pendingScene;
                _hasPendingScene = false;
                StartCoroutine(LoadScene(next));
                yield break;
            }

            _isLoading = false;
        }

        // Scene-authored canvases remain the source of truth. This only fills runtime
        // camera/safe-area gaps and never replaces or deletes a UI prefab instance.
        static void ConfigureSceneUI()
        {
            var mainCamera = Camera.main;
            foreach (var canvas in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!canvas) continue;
                if (canvas.renderMode == RenderMode.WorldSpace && !canvas.worldCamera && mainCamera)
                    canvas.worldCamera = mainCamera;
                if (canvas.renderMode == RenderMode.ScreenSpaceOverlay && canvas.name == "RiceShopCanvas")
                {
                    var content = canvas.transform.Find("StoreUI") as RectTransform;
                    // StoreUI is an authored World Space Canvas. Applying screen-pixel
                    // safe-area anchors to that canvas would shrink the entire tablet.
                    // SafeAreaFitter is reserved for a nested screen-space content root.
                    var nestedCanvas = content ? content.GetComponent<Canvas>() : null;
                    if (content && (!nestedCanvas || nestedCanvas.renderMode != RenderMode.WorldSpace) &&
                        !content.GetComponent<SafeAreaFitter>())
                        content.gameObject.AddComponent<SafeAreaFitter>();
                }
            }

            var eventSystem = Object.FindFirstObjectByType<EventSystem>();
            if (eventSystem && !eventSystem.GetComponent<BaseInputModule>())
                Debug.LogWarning("[SceneCtrlManager] RiceShop EventSystem has no input module.", eventSystem);
            var uiInput = eventSystem ? eventSystem.GetComponent<InputSystemUIInputModule>() : null;
            if (uiInput && (uiInput.actionsAsset == null || uiInput.submit.action == null || uiInput.cancel.action == null))
                uiInput.AssignDefaultActions();
        }
    }
}
