using UnityEngine;
using UnityEngine.UI;

namespace RainbowBridge
{
    public sealed class TitleSceneController : MonoBehaviour
    {
        [SerializeField] Canvas _uiCanvas;

        void Start() => BuildUI();

        void BuildUI()
        {
            var canvas = _uiCanvas != null ? _uiCanvas : UIHelper.CreateCanvas("TitleCanvas").GetComponent<Canvas>();
            UIHelper.EnsureEventSystem();
            var guestButton = GameObject.Find("GuestButton")?.GetComponent<Button>();
            var touchButton = GameObject.Find("FullScreenTouchButton")?.GetComponent<Button>();
            var startButton = guestButton != null ? guestButton : touchButton;
            if (startButton != null)
            {
                startButton.onClick.RemoveAllListeners();
                startButton.onClick.AddListener(() =>
                    SceneCtrlManager.Instance.StartLoadScene(SceneName.RestaurantScene));
                return;
            }
            if (canvas.transform.Find("BG") != null) return;

            var bg = UIHelper.Panel(canvas.transform, "BG", UIColor.BG);
            UIHelper.Stretch(bg.GetComponent<RectTransform>());

            var center = UIHelper.VLayout(canvas.transform, "Center", 12f, new RectOffset(60, 60, 0, 0));
            UIHelper.SetRect(center.GetComponent<RectTransform>(), 0f, 0.25f, 1f, 0.65f);
            center.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.Unconstrained;

            UIHelper.Label(center.transform, "YUMMY", 48, UIColor.TextDark,
                TextAnchor.MiddleCenter, 60f);

            UIHelper.Label(center.transform, "Rainbow Bridge Restaurant", 16, UIColor.TextSub,
                TextAnchor.MiddleCenter, 28f);

            UIHelper.Spacer(center.transform, 40f);

            UIHelper.Button(center.transform, "게임 시작", () =>
                SceneCtrlManager.Instance.StartLoadScene(SceneName.RestaurantScene),
                UIColor.Primary, UIColor.ButtonText, 22, 56f);
        }
    }
}
