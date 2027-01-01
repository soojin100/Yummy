using UnityEngine;

namespace Oisiku
{
    /// <summary>
    /// Applies the device safe area to an authored content root only.
    /// The Canvas itself is deliberately left full-screen so background art is not cropped.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SafeAreaFitter : MonoBehaviour
    {
        RectTransform target;
        RectTransform canvasRect;
        Rect lastSafeArea;
        Vector2Int lastScreenSize;

        void Awake()
        {
            target = transform as RectTransform;
            var canvas = GetComponentInParent<Canvas>();
            canvasRect = canvas ? canvas.transform as RectTransform : null;
            Apply();
        }

        void OnEnable() => Apply();

        void Update()
        {
            if (lastSafeArea != Screen.safeArea ||
                lastScreenSize.x != Screen.width || lastScreenSize.y != Screen.height)
                Apply();
        }

        void Apply()
        {
            if (!target || !canvasRect || Screen.width <= 0 || Screen.height <= 0) return;
            var safe = Screen.safeArea;
            lastSafeArea = safe;
            lastScreenSize = new Vector2Int(Screen.width, Screen.height);
            var min = new Vector2(safe.xMin / Screen.width, safe.yMin / Screen.height);
            var max = new Vector2(safe.xMax / Screen.width, safe.yMax / Screen.height);
            target.anchorMin = min;
            target.anchorMax = max;
            target.offsetMin = Vector2.zero;
            target.offsetMax = Vector2.zero;
        }
    }
}
