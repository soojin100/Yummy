
using UnityEngine;

public class GameStateManager : MonoBehaviour
{
    public static GameStateManager Instance { get; private set; }

    public bool IsGameRunning { get; private set; }

    public float GameTime { get; private set; }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    private void Start()
    {
        IsGameRunning = true;
        Debug.Log("Game 시작!");
    }

    private void Update()
    {
        if (!IsGameRunning)
            return;

        GameTime += Time.deltaTime;
    }

    public void PauseGame()
    {
        IsGameRunning = false;
    }

    public void ResumeGame()
    {
        IsGameRunning = true;
    }
}
