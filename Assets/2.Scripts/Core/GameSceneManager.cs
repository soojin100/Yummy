
using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections;

public class GameSceneManager : MonoBehaviour
{
    public static GameSceneManager Instance;

    private string targetScene;
    private AsyncOperation loadingOperation;

    [Header("Loading Test")]
    [SerializeField] private bool useLoadingDelay = true;
    [SerializeField] private float minimumLoadingTime = 5f;

    public float LoadingProgress { get; private set; }

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    public void LoadScene(string sceneName)
    {
        targetScene = sceneName;
        LoadingProgress = 0f;

        SceneManager.LoadScene("LoadingScene");
    }

    public void LoadTargetScene()
    {
        StartCoroutine(LoadSceneAsync());
    }

    private IEnumerator LoadSceneAsync()
    {
        float startTime = Time.realtimeSinceStartup;

        loadingOperation =
            SceneManager.LoadSceneAsync(targetScene);

        loadingOperation.allowSceneActivation = false;

        while (loadingOperation.progress < 0.9f)
        {
            float actualProgress =
                loadingOperation.progress / 0.9f;

            LoadingProgress = actualProgress;

            yield return null;
        }

        // 실제 로딩이 끝나도 테스트 시간까지 기다림
        while (useLoadingDelay &&
               Time.realtimeSinceStartup - startTime < minimumLoadingTime)
        {
            LoadingProgress = 1f;
            yield return null;
        }

        LoadingProgress = 1f;

        loadingOperation.allowSceneActivation = true;
    }
}
