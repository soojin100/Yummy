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
            var root = UIHelper.VLayout(canvas.transform, "Root", 16f, new RectOffset(50, 50, 0, 0));
            UIHelper.Stretch(root.GetComponent<RectTransform>());
            root.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.Unconstrained;
            root.AddComponent<Image>().color = UIColor.BG;

            UIHelper.Spacer(root.transform, 320f);

            UIHelper.Label(root.transform, "로딩 중...", 28, UIColor.TextDark,
                TextAnchor.MiddleCenter, 44f);

            UIHelper.Spacer(root.transform, 12f);

            UIHelper.ProgressBar(root.transform, UIColor.Primary, 16f);
        }
    }
}
