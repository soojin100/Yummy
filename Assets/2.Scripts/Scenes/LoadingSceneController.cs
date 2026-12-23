using UnityEngine;
using UnityEngine.UI;

namespace RainbowBridge
{
    public sealed class LoadingSceneController : MonoBehaviour
    {
        [SerializeField] Canvas _uiCanvas;

        void Start()
        {
            BuildUI();
            SceneCtrlManager.Instance?.BeginPendingSceneLoad();
        }

        void BuildUI()
        {
            var canvas = _uiCanvas != null ? _uiCanvas : UIHelper.CreateCanvas("LoadingCanvas").GetComponent<Canvas>();
            UIHelper.EnsureEventSystem();
            var existingCanvas = GameObject.Find("Canvas")?.GetComponent<Canvas>();
            if (_uiCanvas == null && existingCanvas != null && GameObject.Find("LoadingBar") != null)
                return;
            if (canvas.transform.Find("Root") != null) return;

            // Full-screen background (reference resolution 1280x720).
            var root = UIHelper.Panel(canvas.transform, "Root", UIColor.BG);
            UIHelper.Stretch(root.GetComponent<RectTransform>());

            // Centered content panel: dark translucent card anchored to screen center
            // so it scales with the CanvasScaler and never lands off-screen.
            var panel = UIHelper.Panel(root.transform, "LoadingPanel", new Color(0f, 0f, 0f, 0.55f));
            CenterRect(panel.GetComponent<RectTransform>(), Vector2.zero, new Vector2(560f, 200f));

            // Loading label, centered in the upper half of the panel.
            var label = UIHelper.Label(panel.transform, "로딩 중...", 32, UIColor.White,
                TextAnchor.MiddleCenter);
            CenterRect(label.GetComponent<RectTransform>(), new Vector2(0f, 40f), new Vector2(480f, 50f));

            // Filled progress bar, centered below the label.
            var bar = UIHelper.ProgressBar(panel.transform, UIColor.Primary, 24f);
            bar.value = 0.35f;
            CenterRect(bar.GetComponent<RectTransform>(), new Vector2(0f, -40f), new Vector2(480f, 24f));
        }

        // Anchors a RectTransform to its parent's center with the given offset and size,
        // so layout is resolution-independent instead of using absolute screen coordinates.
        static void CenterRect(RectTransform rect, Vector2 anchoredPosition, Vector2 size)
        {
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = size;
        }
    }
}
