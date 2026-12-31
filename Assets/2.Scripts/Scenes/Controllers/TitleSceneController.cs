using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;

namespace Oisiku
{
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
        Font _fallbackFont;

        void Start()
        {
            var canvas = GameObject.Find("TitleUICanvas");
            if (canvas == null)
            {
                Debug.LogWarning("[Title] TitleUICanvas가 없습니다. 메뉴 'Tools/Yummy/Build Title Screen'을 먼저 실행하세요.");
                return;
            }
            _root = canvas.transform;
            _lang = (Lang)PlayerPrefs.GetInt("title_lang", 1);
            AudioListener.volume = PlayerPrefs.GetFloat("master_volume", 1f);

            Bind("NewGameButton", NewGame);
            Bind("ContinueButton", Continue);
            Bind("SettingsButton", ToggleSettings);
            Bind("LanguageButton", ToggleLanguage);
            Bind("ExitButton", Quit);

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
                if (btn != null && !btn.interactable) return;
                action();
            });
            trig.triggers.Add(entry);
        }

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

        Font GetFont()
        {
            if (_fallbackFont == null)
                _fallbackFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return _fallbackFont;
        }

        GameObject BuildSettings()
        {
            var panel = new GameObject("SettingsPanel", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(_root, false);
            panel.GetComponent<Image>().color = new Color(0.14f, 0.11f, 0.09f, 0.94f);
            Place(panel.GetComponent<RectTransform>(), Vector2.zero, new Vector2(520f, 320f));

            var title = MakeLabel(panel.transform, "Settings", 30, new Color32(255, 252, 245, 255));
            Place(title.rectTransform, new Vector2(0f, 118f), new Vector2(480f, 50f));

            _volumeText = MakeLabel(panel.transform, VolumeLabel(), 22, new Color32(255, 252, 245, 255));
            Place(_volumeText.rectTransform, new Vector2(0f, 34f), new Vector2(480f, 40f));

            var minus = MakeButton(panel.transform, "−", () => ChangeVolume(-0.1f),
                new Color32(255, 248, 235, 255), new Color32(74, 55, 40, 255), 30);
            Place(minus.GetComponent<RectTransform>(), new Vector2(-120f, -26f), new Vector2(90f, 56f));

            var plus = MakeButton(panel.transform, "+", () => ChangeVolume(0.1f),
                new Color32(255, 248, 235, 255), new Color32(74, 55, 40, 255), 30);
            Place(plus.GetComponent<RectTransform>(), new Vector2(120f, -26f), new Vector2(90f, 56f));

            var close = MakeButton(panel.transform, "Close", () => _settings.SetActive(false),
                new Color32(245, 197, 67, 255), new Color32(74, 55, 40, 255), 22);
            Place(close.GetComponent<RectTransform>(), new Vector2(0f, -118f), new Vector2(200f, 52f));

            return panel;
        }

        Text MakeLabel(Transform parent, string text, int size, Color color)
        {
            var go = new GameObject("Label", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.text = text;
            t.font = GetFont();
            t.fontSize = size;
            t.color = color;
            t.alignment = TextAnchor.MiddleCenter;
            t.fontStyle = FontStyle.Bold;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        GameObject MakeButton(Transform parent, string label, Action onClick, Color bg, Color textColor, int fontSize)
        {
            var go = new GameObject(label, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            go.GetComponent<Image>().color = bg;

            var btn = go.GetComponent<Button>();
            btn.onClick.AddListener(() => onClick?.Invoke());
            var colors = btn.colors;
            colors.pressedColor = new Color(0.85f, 0.85f, 0.85f);
            colors.highlightedColor = new Color(1f, 1f, 1f, 0.9f);
            btn.colors = colors;

            var textGo = new GameObject("Label", typeof(RectTransform), typeof(Text));
            textGo.transform.SetParent(go.transform, false);
            var t = textGo.GetComponent<Text>();
            t.text = label;
            t.font = GetFont();
            t.fontSize = fontSize;
            t.color = textColor;
            t.alignment = TextAnchor.MiddleCenter;
            t.fontStyle = FontStyle.Bold;

            var rt = textGo.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return go;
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