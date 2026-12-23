using System;

namespace RainbowBridge
{
    public abstract class Singleton<T> where T : Singleton<T>
    {
        private static readonly Lazy<T> _instance =
            new Lazy<T>(() => (T)Activator.CreateInstance(typeof(T), true));

        public static T Instance => _instance.Value;
    }
}
