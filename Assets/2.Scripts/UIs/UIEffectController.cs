using UnityEngine;
using UnityEngine.UI;
using TMPro;

[DisallowMultipleComponent]
public class UIEffectController : MonoBehaviour
{
    [System.Flags]
    public enum EffectType
    {
        None = 0,
        Blink = 1 << 0,
        Shake = 1 << 1,
        Fade = 1 << 2,
        Scale = 1 << 3
    }

    public enum FadeMode
    {
        In,
        Out
    }

    [Header("Effect Selection")]
    [SerializeField]
    private EffectType effects = EffectType.Blink;

    [Header("General Settings")]
    [SerializeField] private bool playOnAwake = false;
    [SerializeField] private bool loop = true;

    // =========================
    // BLINK SETTINGS
    // =========================

    [Header("Blink Settings")]
    [SerializeField] private float blinkSpeed = 2f;

    [SerializeField, Range(0f, 1f)]
    private float blinkMinAlpha = 0.2f;

    [SerializeField, Range(0f, 1f)]
    private float blinkMaxAlpha = 1f;

    // =========================
    // SHAKE SETTINGS
    // =========================

    [Header("Shake Settings")]
    [SerializeField] private float shakeDuration = 0.5f;
    [SerializeField] private float shakeStrengthX = 5f;
    [SerializeField] private float shakeStrengthY = 5f;

    // =========================
    // FADE SETTINGS
    // =========================

    [Header("Fade Settings")]
    [SerializeField] private FadeMode fadeMode = FadeMode.In;
    [SerializeField] private float fadeDuration = 1f;

    // =========================
    // SCALE SETTINGS
    // =========================

    [Header("Scale Settings")]
    [SerializeField] private float scaleDuration = 0.5f;
    [SerializeField] private float minScale = 0.8f;
    [SerializeField] private float maxScale = 1.2f;

    // =========================
    // REFERENCES
    // =========================

    private Graphic graphic;
    private TMP_Text tmpText;
    private RectTransform rectTransform;
    private CanvasGroup canvasGroup;

    private Color originalColor;
    private float originalAlpha;

    private Vector3 originalPosition;
    private Vector3 originalScale;

    private float elapsed;
    private float shakeElapsed;

    private bool isPlaying;

    private EffectType activeEffects;

    // =========================
    // INITIALIZE
    // =========================

    private void Awake()
    {
        graphic = GetComponent<Graphic>();
        tmpText = GetComponent<TMP_Text>();
        rectTransform = GetComponent<RectTransform>();
        canvasGroup = GetComponent<CanvasGroup>();

        if (graphic != null)
            originalColor = graphic.color;
        else if (tmpText != null)
            originalColor = tmpText.color;
        else
            originalColor = Color.white;

        originalAlpha = canvasGroup != null
            ? canvasGroup.alpha
            : originalColor.a;

        if (rectTransform != null)
        {
            originalPosition = rectTransform.anchoredPosition3D;
            originalScale = rectTransform.localScale;
        }
    }

    private void Start()
    {
        if (playOnAwake)
            Play();
    }

    // =========================
    // UPDATE
    // =========================

    private void Update()
    {
        if (!isPlaying)
            return;

        elapsed += Time.deltaTime;

        if (HasEffect(EffectType.Blink))
            UpdateBlink();

        if (HasEffect(EffectType.Shake))
            UpdateShake();

        if (HasEffect(EffectType.Fade))
            UpdateFade();

        if (HasEffect(EffectType.Scale))
            UpdateScale();

        if (!loop && elapsed >= GetMaxDuration())
        {
            Stop();
        }
    }

    // =========================
    // PLAY
    // =========================

    public void Play()
    {
        ResetEffect();

        activeEffects = effects;
        isPlaying = activeEffects != EffectType.None;

        elapsed = 0f;
        shakeElapsed = 0f;
    }

    public void Play(EffectType effect)
    {
        effects = effect;
        Play();
    }

    // =========================
    // STOP
    // =========================

    public void Stop()
    {
        isPlaying = false;
    }

    // =========================
    // RESET
    // =========================

    public void ResetEffect()
    {
        isPlaying = false;

        if (graphic != null)
            graphic.color = originalColor;

        if (tmpText != null)
            tmpText.color = originalColor;

        if (canvasGroup != null)
            canvasGroup.alpha = originalAlpha;

        if (rectTransform != null)
        {
            rectTransform.anchoredPosition3D = originalPosition;
            rectTransform.localScale = originalScale;
        }

        elapsed = 0f;
        shakeElapsed = 0f;
    }

    // =========================
    // BLINK
    // =========================

    private void UpdateBlink()
    {
        float value = Mathf.PingPong(
            elapsed * blinkSpeed, 1f
        );

        float alpha = Mathf.Lerp(
            blinkMinAlpha,
            blinkMaxAlpha,
            value
        );

        SetAlpha(alpha);
    }

    // =========================
    // SHAKE
    // =========================

    private void UpdateShake()
    {
        if (rectTransform == null)
            return;

        if (shakeElapsed >= shakeDuration && loop)
            shakeElapsed = 0f;

        if (!loop && shakeElapsed >= shakeDuration)
        {
            rectTransform.anchoredPosition3D = originalPosition;
            return;
        }

        shakeElapsed += Time.deltaTime;

        float x = Random.Range(
            -shakeStrengthX,
            shakeStrengthX
        );

        float y = Random.Range(
            -shakeStrengthY,
            shakeStrengthY
        );

        float fade = loop
            ? 1f
            : 1f - Mathf.Clamp01(shakeElapsed / Mathf.Max(0.001f, shakeDuration));

        rectTransform.anchoredPosition3D =
            originalPosition + new Vector3(
                x * fade,
                y * fade,
                0f
            );
    }

    // =========================
    // FADE
    // =========================

    private void UpdateFade()
    {
        float duration = Mathf.Max(0.001f, fadeDuration);

        float t = loop
            ? Mathf.PingPong(elapsed / duration, 1f)
            : Mathf.Clamp01(elapsed / duration);

        float alpha;

        if (loop)
        {
            alpha = Mathf.Lerp(
                fadeMode == FadeMode.In ? 0f : originalAlpha,
                fadeMode == FadeMode.In ? originalAlpha : 0f,
                t
            );
        }
        else
        {
            alpha = fadeMode == FadeMode.In
                ? Mathf.Lerp(0f, originalAlpha, t)
                : Mathf.Lerp(originalAlpha, 0f, t);
        }

        SetAlpha(alpha);
    }

    // =========================
    // SCALE
    // =========================

    private void UpdateScale()
    {
        if (rectTransform == null)
            return;

        float duration = Mathf.Max(0.001f, scaleDuration);

        float t = loop
            ? Mathf.PingPong(elapsed / duration, 1f)
            : Mathf.Clamp01(elapsed / duration);

        float scale = Mathf.Lerp(
            minScale,
            maxScale,
            t
        );

        rectTransform.localScale =
            originalScale * scale;
    }

    // =========================
    // HELPER
    // =========================

    private bool HasEffect(EffectType effect)
    {
        return (activeEffects & effect) != 0;
    }

    private void SetAlpha(float alpha)
    {
        if (canvasGroup != null)
        {
            canvasGroup.alpha = alpha;
            return;
        }

        if (graphic != null)
        {
            Color color = graphic.color;
            color.a = alpha;
            graphic.color = color;
            return;
        }

        if (tmpText != null)
        {
            Color color = tmpText.color;
            color.a = alpha;
            tmpText.color = color;
        }
    }

    private float GetMaxDuration()
    {
        float duration = 0f;

        if (HasEffect(EffectType.Shake))
            duration = Mathf.Max(duration, shakeDuration);

        if (HasEffect(EffectType.Fade))
            duration = Mathf.Max(duration, fadeDuration);

        if (HasEffect(EffectType.Scale))
            duration = Mathf.Max(duration, scaleDuration);

        return duration;
    }

    // =========================
    // DISABLE
    // =========================

    private void OnDisable()
    {
        ResetEffect();
    }
}
