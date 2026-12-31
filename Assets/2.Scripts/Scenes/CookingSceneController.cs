using UnityEngine;
using UnityEngine.UI;

namespace RainbowBridge
{
    public sealed class CookingSceneController : MonoBehaviour
    {
        [SerializeField] Canvas _uiCanvas;
        Text _infoText;
        Text _logText;

        void Start()
        {
            BuildUI();
            SubscribeEvents();
            RefreshInfo();
        }

        void OnDestroy()
        {
            if (CookingManager.Instance != null)
                CookingManager.Instance.OnLog -= AppendLog;
        }

        void SubscribeEvents()
        {
            if (CookingManager.Instance != null)
                CookingManager.Instance.OnLog += AppendLog;
        }

        void BuildUI()
        {
            var canvas = _uiCanvas != null ? _uiCanvas : UIHelper.CreateCanvas("CookingCanvas").GetComponent<Canvas>();
            UIHelper.EnsureEventSystem();
            if (canvas.transform.Find("BG") != null) return;

            var bg = UIHelper.Panel(canvas.transform, "BG", UIColor.BG);
            UIHelper.Stretch(bg.GetComponent<RectTransform>());

            var header = UIHelper.Panel(canvas.transform, "Header", UIColor.NavBar);
            UIHelper.SetRect(header.GetComponent<RectTransform>(), 0f, 0.93f, 1f, 1f);
            var headerLayout = UIHelper.HLayout(header.transform, "HL", 8f, new RectOffset(10, 10, 8, 8));
            UIHelper.Stretch(headerLayout.GetComponent<RectTransform>());

            var backBtn = UIHelper.Button(headerLayout.transform, "←", () =>
                SceneCtrlManager.Instance.StartLoadScene(SceneName.RestaurantScene),
                UIColor.CardBorder, UIColor.TextDark, 20, 36f);
            backBtn.GetComponent<LayoutElement>().flexibleWidth = 0;
            backBtn.GetComponent<LayoutElement>().preferredWidth = 48f;

            UIHelper.Label(headerLayout.transform, "요리", 20, UIColor.TextDark,
                TextAnchor.MiddleCenter, 36f);

            var spacer = UIHelper.Spacer(headerLayout.transform, 0f);
            spacer.GetComponent<LayoutElement>().preferredWidth = 48f;
            spacer.GetComponent<LayoutElement>().flexibleWidth = 0;

            var gameArea = UIHelper.Panel(canvas.transform, "GameArea", UIColor.Card);
            UIHelper.SetRect(gameArea.GetComponent<RectTransform>(), 0.03f, 0.40f, 0.97f, 0.92f);
            gameArea.GetComponent<Image>().color = new Color(UIColor.Card.r, UIColor.Card.g, UIColor.Card.b, 0.08f);
            _infoText = UIHelper.Label(gameArea.transform, "요리 준비", 20, UIColor.TextSub,
                TextAnchor.UpperCenter);
            UIHelper.SetRect(_infoText.rectTransform, 0.1f, 0.85f, 0.9f, 1f);

            var actionBar = UIHelper.Panel(canvas.transform, "ActionBar", UIColor.Card);
            UIHelper.SetRect(actionBar.GetComponent<RectTransform>(), 0.03f, 0.30f, 0.97f, 0.39f);
            var actionLayout = UIHelper.HLayout(actionBar.transform, "AL", 8f, new RectOffset(10, 10, 6, 6));
            UIHelper.Stretch(actionLayout.GetComponent<RectTransform>());

            UIHelper.Label(actionLayout.transform, "판매량에 따라 레시피 경험치가 자동으로 쌓입니다", 14,
                UIColor.TextSub, TextAnchor.MiddleCenter, 40f);

            var logPanel = UIHelper.Panel(canvas.transform, "LogPanel", UIColor.NavBar);
            UIHelper.SetRect(logPanel.GetComponent<RectTransform>(), 0.03f, 0.02f, 0.97f, 0.29f);
            var logScroll = UIHelper.ScrollView(logPanel.transform, "LogScroll", Color.clear);
            UIHelper.Stretch(logScroll.GetComponent<RectTransform>());
            _logText = UIHelper.Label(logScroll.content, "", 13, UIColor.TextSub, TextAnchor.UpperLeft);
            _logText.fontStyle = FontStyle.Normal;
        }

        void RefreshInfo()
        {
            if (_infoText == null) return;
            var recipe = CookingManager.Instance?.GetOrCreate("pancake");
            _infoText.text = recipe == null
                ? "요리 데이터 없음"
                : $"팬케이크 레시피 ★{recipe.star} | 판매 {recipe.salesCount}회 | 경험치 {recipe.experience}";
        }

        void AppendLog(string msg)
        {
            if (_logText != null)
                _logText.text = $"• {msg}\n" + _logText.text;
        }
    }
}
