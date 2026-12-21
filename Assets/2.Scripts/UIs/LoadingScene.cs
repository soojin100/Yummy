
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;

public class LoadingScene : MonoBehaviour
{
    [Header("Loading UI")]
    [SerializeField] private Slider loadingSlider;
    [SerializeField] private TMP_Text loadingText;
    [SerializeField] private TMP_Text loadingProgressText;

    [Header("Message Settings")]
    [SerializeField] private float messageChangeInterval = 2.5f;
    [SerializeField] private float dotChangeInterval = 0.6f;

    private string[] loadingMessages =
    {
        "가게 준비 중",
        "청소 중",
        "직원 준비 중",
        "재료 준비 중",
        "테이블 정리 중",
        "인테리어 확인 중",
        "주방 점검 중",
        "손님 맞이 준비 중"
    };

    private string currentMessage;
    private int dotCount = 0;

    private void Start()
    {
        loadingSlider.value = 0f;
        loadingProgressText.text = "0%";

        currentMessage = loadingMessages[0];

        StartCoroutine(ChangeMessage());
        StartCoroutine(AnimateDots());

        GameSceneManager.Instance.LoadTargetScene();
    }

    private void Update()
    {
        float progress =
            GameSceneManager.Instance.LoadingProgress;

        loadingSlider.value = progress;

        loadingProgressText.text =
            Mathf.RoundToInt(progress * 100f) + "%";
    }

    // 랜덤 문구 변경
    private IEnumerator ChangeMessage()
    {
        while (true)
        {
            int index = Random.Range(
                0,
                loadingMessages.Length
            );

            currentMessage = loadingMessages[index];

            dotCount = 0;

            yield return new WaitForSecondsRealtime(
                messageChangeInterval
            );
        }
    }

    // 점 애니메이션
    private IEnumerator AnimateDots()
    {
        while (true)
        {
            loadingText.text =
                currentMessage + new string('.', dotCount);

            dotCount = (dotCount + 1) % 4;

            yield return new WaitForSecondsRealtime(
                dotChangeInterval
            );
        }
    }
}
