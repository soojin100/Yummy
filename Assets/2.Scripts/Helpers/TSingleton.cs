using UnityEngine;

namespace RainbowBridge
{
    public abstract class TSingleton<T> : MonoBehaviour where T : MonoBehaviour
    {
        static volatile T _inst;
        static readonly object _lock = new object();

        public static T Instance
        {
            get
            {
                if (_inst == null)
                {
                    lock (_lock)
                    {
                        _inst = Object.FindFirstObjectByType<T>();
                        if (_inst == null)
                        {
                            var go = new GameObject(typeof(T).Name);
                            _inst = go.AddComponent<T>();
                        }
                    }
                }
                return _inst;
            }
        }

        protected virtual void Awake()
        {
            if (_inst != null && _inst != this)
            {
                Destroy(gameObject);
                return;
            }
            _inst = this as T;
            Init();
        }

        protected virtual void Init() { }
    }
}
