// 추가: 탐사 맵에서만 보이는 레스토랑 복귀 버튼. 기존 씬 전환과 공용 UI를 사용한다.
using RainbowBridge;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class ExplorationReturnUI : MonoBehaviour
{
    private RectTransform _button;
    private Font _font;
    private bool _leaving;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Listen()
    {
        SceneManager.sceneLoaded -= Attach;
        SceneManager.sceneLoaded += Attach;
    }

    private static void Attach(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != SceneName.BattleScene.ToString()) return;
        foreach (var root in scene.GetRootGameObjects())
        {
            var map = root.GetComponentInChildren<TemporaryEncounterMap>(true);
            if (!map) continue;
            if (!map.GetComponent<ExplorationReturnUI>())
                map.gameObject.AddComponent<ExplorationReturnUI>();
            return;
        }
    }

    private void Start()
    {
        // MapRoot가 비활성화되면 전투 중 버튼과 입력도 함께 사라진다.
        var canvas = UIHelper.CreateCanvas("ExplorationCanvas");
        canvas.transform.SetParent(transform, false);
        var obj = UIHelper.Button(canvas.transform, "‹  레스토랑", ReturnToRestaurant,
            UIColor.Card, UIColor.TextDark, 18);
        _button = (RectTransform)obj.transform;
        _button.pivot = new Vector2(0, 1);
        _button.sizeDelta = new Vector2(148, 50);
        var text = obj.GetComponentInChildren<Text>();
        _font = Font.CreateDynamicFontFromOSFont(
            new[] { "Malgun Gothic", "Apple SD Gothic Neo", "Noto Sans CJK KR", "Noto Sans KR" }, 18);
        if (_font) text.font = _font;
        obj.GetComponent<Button>().targetGraphic = obj.GetComponent<Image>();
        UpdatePosition();
    }

    private void LateUpdate() => UpdatePosition();

    private void UpdatePosition()
    {
        var area = Screen.safeArea;
        var anchor = new Vector2(area.xMin / Screen.width, area.yMax / Screen.height);
        if (_button.anchorMin == anchor && _button.anchorMax == anchor) return;
        _button.anchorMin = _button.anchorMax = anchor;
        _button.anchoredPosition = new Vector2(14, -14);
    }

    private void ReturnToRestaurant()
    {
        if (_leaving || !isActiveAndEnabled) return;
        _leaving = true;
        _button.GetComponent<Button>().interactable = false;
        SceneCtrlManager.Instance.StartLoadScene(SceneName.RestaurantScene);
    }

    private void OnDestroy()
    {
        if (_font) Destroy(_font);
    }
}
