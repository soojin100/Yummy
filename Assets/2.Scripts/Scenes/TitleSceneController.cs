using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;

namespace RainbowBridge
{
    // 가로형 타이틀 메뉴의 "동작"을 담당한다. 정적 UI(버튼/타이틀)는 에디터 빌더
    // (Tools/Yummy/Build Title Screen)가 씬에 구성한다. 이 컨트롤러는 런타임에
    // 버튼을 찾아 onClick을 연결하고, 언어 전환/설정 패널을 처리한다.
    public sealed class TitleSceneController : MonoBehaviour
    {
        enum Lang { EN, KO }

        static readonly Dictionary<string, (string ko, string en)> Labels = new()
        {
            ["TitleText"] = ("Yummy", "Yummy"),
            ["NewGameButton"] = ("새 게임", "New Game"),
            ["ContinueButton"] = ("이어하기", "Continue"),
            ["SettingsButton"] = ("설정", "Settings"),
            ["LanguageButton"] = ("언어", "Language"),
            ["ExitButton"] = ("나가기", "Exit"),
        };

        Lang _lang;
        Transform _root;
        GameObject _settings;
        Text _volumeText;

        void Start()
        {
            var canvas = GameObject.Find("TitleUICanvas");
            if (canvas == null)
            {
                Debug.LogWarning("[Title] TitleUICanvas가 없습니다. 메뉴 'Tools/Yummy/Build Title Screen'을 먼저 실행하세요.");
                return;
            }
            _root = canvas.transform;
            _lang = (Lang)PlayerPrefs.GetInt("title_lang", 1); // 기본 한글(게임 콘텐츠와 일치)
            AudioListener.volume = PlayerPrefs.GetFloat("master_volume", 1f);

            Bind("NewGameButton", NewGame);
            Bind("ContinueButton", Continue);
            Bind("SettingsButton", ToggleSettings);
            Bind("LanguageButton", ToggleLanguage);
            Bind("ExitButton", Quit);

            // 저장된 게임이 없으면 '이어하기'는 비활성(눌리지 않음) → 정직한 어포던스.
            var cont = FindDeep(_root, "ContinueButton")?.GetComponent<Button>();
            if (cont != null) cont.interactable = PlayerPrefs.GetInt("has_save", 0) == 1;

            ApplyLanguage();
        }

        void NewGame()
        {
            PlayerPrefs.SetInt("has_save", 1);
            SceneCtrlManager.Instance.StartLoadScene(SceneName.RiceShopScene);
        }

        void Continue()
        {
            if (PlayerPrefs.GetInt("has_save", 0) != 1) return;
            SceneCtrlManager.Instance.StartLoadScene(SceneName.RiceShopScene);
        }

        // 클릭을 EventTrigger(PointerClick)로 건다. Button.onClick과 중복 발화를 피하려고
        // onClick은 비우고, 시각 상태(호버/누름/비활성)는 Button(Selectable)이 담당한다.
        void Bind(string name, Action action)
        {
            var t = FindDeep(_root, name);
            if (t == null) return;

            var btn = t.GetComponent<Button>();
            if (btn != null) btn.onClick.RemoveAllListeners();

            var trig = t.GetComponent<EventTrigger>();
            if (trig == null) trig = t.gameObject.AddComponent<EventTrigger>();
            trig.triggers.Clear();

            var entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
            entry.callback.AddListener(_ =>
            {
                // 비활성 버튼은 무시(이어하기 등).
                if (btn != null && !btn.interactable) return;
                action();
            });
            trig.triggers.Add(entry);
        }

        // Transform.Find는 직계 자식만 찾는다. 버튼은 카드 안에 중첩되므로 재귀 탐색.
        static Transform FindDeep(Transform parent, string name)
        {
            if (parent.name == name) return parent;
            for (int i = 0; i < parent.childCount; i++)
            {
                var r = FindDeep(parent.GetChild(i), name);
                if (r != null) return r;
            }
            return null;
        }

        void ToggleLanguage()
        {
            _lang = _lang == Lang.KO ? Lang.EN : Lang.KO;
            PlayerPrefs.SetInt("title_lang", (int)_lang);
            ApplyLanguage();
        }

        void ApplyLanguage()
        {
            foreach (var pair in Labels)
            {
                var t = FindDeep(_root, pair.Key);
                if (t == null) continue;
                var tmp = t.GetComponentInChildren<TMP_Text>(true);
                if (tmp != null) tmp.text = _lang == Lang.KO ? pair.Value.ko : pair.Value.en;
            }
        }

        void ToggleSettings()
        {
            if (_settings == null) _settings = BuildSettings();
            _settings.SetActive(!_settings.activeSelf);
        }

        // 설정 패널은 플레이 시에만 필요하므로 런타임에 구성한다(영문 라벨: 런타임 폰트 안전).
        GameObject BuildSettings()
        {
            var panel = UIHelper.Panel(_root, "SettingsPanel", new Color(0.14f, 0.11f, 0.09f, 0.94f));
            Place(panel.GetComponent<RectTransform>(), Vector2.zero, new Vector2(520f, 320f));

            Place(UIHelper.Label(panel.transform, "Settings", 30, UIColor.White, TextAnchor.MiddleCenter)
                .GetComponent<RectTransform>(), new Vector2(0f, 118f), new Vector2(480f, 50f));

            _volumeText = UIHelper.Label(panel.transform, VolumeLabel(), 22, UIColor.White, TextAnchor.MiddleCenter);
            Place(_volumeText.GetComponent<RectTransform>(), new Vector2(0f, 34f), new Vector2(480f, 40f));

            Place(UIHelper.Button(panel.transform, "−", () => ChangeVolume(-0.1f), UIColor.Card, UIColor.ButtonText, 30, 56f)
                .GetComponent<RectTransform>(), new Vector2(-120f, -26f), new Vector2(90f, 56f));
            Place(UIHelper.Button(panel.transform, "+", () => ChangeVolume(0.1f), UIColor.Card, UIColor.ButtonText, 30, 56f)
                .GetComponent<RectTransform>(), new Vector2(120f, -26f), new Vector2(90f, 56f));

            Place(UIHelper.Button(panel.transform, "Close", () => _settings.SetActive(false), UIColor.Primary, UIColor.ButtonText, 22, 52f)
                .GetComponent<RectTransform>(), new Vector2(0f, -118f), new Vector2(200f, 52f));

            return panel;
        }

        void ChangeVolume(float delta)
        {
            float v = Mathf.Clamp01(AudioListener.volume + delta);
            AudioListener.volume = v;
            PlayerPrefs.SetFloat("master_volume", v);
            if (_volumeText != null) _volumeText.text = VolumeLabel();
        }

        string VolumeLabel() => $"Volume   {Mathf.RoundToInt(AudioListener.volume * 100f)}%";

        static void Place(RectTransform rect, Vector2 anchoredPosition, Vector2 size)
        {
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = size;
        }

        void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
