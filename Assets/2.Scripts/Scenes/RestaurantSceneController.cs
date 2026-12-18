using UnityEngine;
using UnityEngine.UI;

namespace RainbowBridge
{
    public sealed class RestaurantSceneController : MonoBehaviour
    {
        [SerializeField] Canvas _uiCanvas;
        [SerializeField] RestaurantHUDView _hud;
        Text _goldText;
        Text _repText;

        void Start()
        {
            BuildUI();
            BindHUD();
            SubscribeEvents();
            RefreshHUD();
        }

        void OnDestroy()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnGoldChanged -= OnGoldChanged;
            }
        }

        void SubscribeEvents()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnGoldChanged += OnGoldChanged;
            }
            if (RestaurantManager.Instance != null)
                RestaurantManager.Instance.OnReputationChanged += OnRepChanged;
        }

        void BuildUI()
        {
            if (_hud != null)
            {
                UIHelper.EnsureEventSystem();
                return;
            }
            var canvas = _uiCanvas != null ? _uiCanvas : UIHelper.CreateCanvas("RestaurantCanvas").GetComponent<Canvas>();
            UIHelper.EnsureEventSystem();

            var bg = UIHelper.Panel(canvas.transform, "BG", UIColor.BG);
            UIHelper.Stretch(bg.GetComponent<RectTransform>());
            bg.GetComponent<Image>().color = new Color(UIColor.BG.r, UIColor.BG.g, UIColor.BG.b, 0f);

            BuildTopHUD(canvas.transform);
            BuildGameArea(canvas.transform);
            BuildBottomNav(canvas.transform);
        }

        void BindHUD()
        {
            if (_hud == null) return;
            _hud.RecipeButton?.onClick.AddListener(() => SceneCtrlManager.Instance.StartLoadScene(SceneName.CookingScene));
            _hud.MergeButton?.onClick.AddListener(() => SceneCtrlManager.Instance.StartLoadScene(SceneName.MergeScene));
            _hud.BattleButton?.onClick.AddListener(() => SceneCtrlManager.Instance.StartLoadScene(SceneName.BattleScene));
        }

        void BuildTopHUD(Transform parent)
        {
            var hud = UIHelper.Panel(parent, "TopHUD", UIColor.NavBar);
            UIHelper.SetRect(hud.GetComponent<RectTransform>(), 0f, 0.91f, 1f, 1f);
            var layout = UIHelper.HLayout(hud.transform, "ResourcePills", 8f, new RectOffset(10, 10, 8, 8));
            UIHelper.Stretch(layout.GetComponent<RectTransform>());

            _goldText = CreateResourcePill(layout.transform, "골드", "0 G", UIColor.Primary);

            _repText = CreateResourcePill(layout.transform, "평판", "0", UIColor.Accent);

            var spacer = UIHelper.Spacer(layout.transform, 0f);
            spacer.GetComponent<LayoutElement>().flexibleWidth = 1f;
            UIHelper.Button(layout.transform, "⋯", () => { }, UIColor.Card, UIColor.TextDark, 24, 42f);
        }

        Text CreateResourcePill(Transform parent, string title, string value, Color color)
        {
            var pill = UIHelper.RoundedCard(parent, title, UIColor.Card, color);
            var layout = UIHelper.VLayout(pill.transform, "Content", 0f, new RectOffset(10, 10, 2, 2));
            UIHelper.Stretch(layout.GetComponent<RectTransform>());
            UIHelper.Label(layout.transform, title, 10, UIColor.TextSub, TextAnchor.MiddleLeft, 14f);
            var valueText = UIHelper.Label(layout.transform, value, 16, UIColor.TextDark, TextAnchor.MiddleLeft, 22f);
            var element = pill.GetComponent<LayoutElement>() ?? pill.AddComponent<LayoutElement>();
            element.preferredWidth = 118f;
            element.minWidth = 100f;
            element.preferredHeight = 48f;
            return valueText;
        }

        void BuildGameArea(Transform parent)
        {
            var area = new GameObject("WorldOverlay", typeof(RectTransform));
            area.transform.SetParent(parent, false);
            UIHelper.SetRect(area.GetComponent<RectTransform>(), 0f, 0.09f, 1f, 0.93f);
        }

        void BuildBottomNav(Transform parent)
        {
            var nav = UIHelper.Panel(parent, "BottomNav", UIColor.NavBar);
            UIHelper.SetRect(nav.GetComponent<RectTransform>(), 0f, 0f, 1f, 0.10f);
            var layout = UIHelper.HLayout(nav.transform, "SceneNavigation", 5f, new RectOffset(8, 8, 6, 6));
            UIHelper.Stretch(layout.GetComponent<RectTransform>());

            UIHelper.NavButton(layout.transform, "가게", () => { }, true);
            UIHelper.NavButton(layout.transform, "레시피", () =>
                SceneCtrlManager.Instance.StartLoadScene(SceneName.CookingScene));
            UIHelper.NavButton(layout.transform, "머지", () =>
                SceneCtrlManager.Instance.StartLoadScene(SceneName.MergeScene));
            UIHelper.NavButton(layout.transform, "전투", () =>
                SceneCtrlManager.Instance.StartLoadScene(SceneName.BattleScene));
            UIHelper.NavButton(layout.transform, "더보기", () => { });
        }

        void RefreshHUD()
        {
            var gm = GameManager.Instance;
            var rm = RestaurantManager.Instance;
            if (_hud != null)
            {
                _hud.SetGold(gm?.Gold ?? 0);
                _hud.SetReputation(rm?.Reputation ?? 0);
                return;
            }
            if (_goldText != null) _goldText.text = $"{gm?.Gold ?? 0} G";
            if (_repText != null) _repText.text = $"평판 {rm?.Reputation ?? 0}";
        }

        void OnGoldChanged(int gold)
        {
            if (_hud != null) _hud.SetGold(gold);
            if (_goldText != null) _goldText.text = $"{gold} G";
        }

        void OnRepChanged(int rep)
        {
            if (_hud != null) _hud.SetReputation(rep);
            if (_repText != null) _repText.text = $"평판 {rep}";
        }

        void AppendLog(string msg) { }
    }
}
