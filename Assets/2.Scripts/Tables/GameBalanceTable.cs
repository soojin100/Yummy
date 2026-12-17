using System;
using System.Collections.Generic;
using UnityEngine;

namespace RainbowBridge
{
    public sealed class GameBalanceTable : MonoBehaviour
    {
        public static GameBalanceTable Instance { get; private set; }
        private readonly Dictionary<string, string> _values = new();

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            Load(Resources.Load<TextAsset>("Tables/BalanceTable"));
        }

        public int GetInt(string key, int fallback = 0) =>
            int.TryParse(GetString(key), out var value) ? value : fallback;

        public float GetFloat(string key, float fallback = 0f) =>
            float.TryParse(GetString(key), out var value) ? value : fallback;

        private string GetString(string key) =>
            _values.TryGetValue(key, out var value) ? value : string.Empty;

        private void Load(TextAsset source)
        {
            if (source == null) return;
            var lines = source.text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 1; i < lines.Length; i++)
            {
                var values = lines[i].Split('|');
                if (values.Length >= 2 && !string.IsNullOrWhiteSpace(values[0]))
                    _values[values[0].Trim()] = values[1].Trim();
            }
        }
    }
}
