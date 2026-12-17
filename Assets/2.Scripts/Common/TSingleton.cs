using System;

public abstract class TSingleton<T> where T : TSingleton<T>
{
    private static readonly Lazy<T> _instance =
        new Lazy<T>(() => (T)Activator.CreateInstance(typeof(T), true));

    public static T Instance => _instance.Value;
}
