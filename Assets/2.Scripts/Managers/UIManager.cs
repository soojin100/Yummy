using System;
using System.Collections.Generic;
using UnityEngine;

namespace RainbowBridge
{
    public sealed class UIManager : TSingleton<UIManager>
    {
        private readonly Dictionary<UIName, GameObject> _windows = new();
        public event Action<UIName> OnWindowChanged;

        public void Register(UIName name, GameObject window)
        {
            if (window != null) _windows[name] = window;
        }

        public void Open(UIName name)
        {
            foreach (var pair in _windows) pair.Value.SetActive(pair.Key == name);
            OnWindowChanged?.Invoke(name);
        }

        public void CloseAll()
        {
            foreach (var window in _windows.Values) window.SetActive(false);
        }

        public GameObject Get(UIName name) =>
            _windows.TryGetValue(name, out var window) ? window : null;
    }
}
