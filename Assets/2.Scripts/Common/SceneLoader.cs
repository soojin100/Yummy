using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RainbowBridge
{
    public class SceneCtrlManager : TSingleton<SceneCtrlManager>
    {
        SceneName _currentScene;
        SceneName _pendingScene;
        bool _hasPendingScene;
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
            StartCoroutine(LoadScene(_pendingScene));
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

            var aOper = SceneManager.LoadSceneAsync(target.ToString());
            if (aOper == null)
            {
                Debug.LogErrorFormat("[SceneCtrlManager] '{0}' 씬을 로드할 수 없습니다.", target);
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

            yield return new WaitForSeconds(0.3f);

            if (_uiLoadingWnd != null)
                _uiLoadingWnd.CloseWnd();
        }
    }
}
