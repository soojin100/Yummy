using System.Collections.Generic;
using UnityEngine;

public interface IBattleUnit
{
    BattleStat Stats { get; }
}

public abstract class BattleGroup<T> : MonoBehaviour where T : MonoBehaviour, IBattleUnit
{
    [SerializeField] protected Transform[] _points;
    [SerializeField] private Transform _container;
    private readonly List<T> _members = new();

    public IReadOnlyList<T> Members => _members;
    public T Selected { get; private set; }
    public bool HasSurvivor => _members.Exists(unit => unit.Stats.Alive);

    public void ClearMembers()
    {
        Selected = null;
        foreach (var unit in _members)
            if (unit) Destroy(unit.gameObject);
        _members.Clear();
    }

    protected T SpawnAt(T prefab, Transform point)
    {
        var unit = Instantiate(prefab, point.position, point.rotation, _container ? _container : transform);
        _members.Add(unit);
        return unit;
    }

    public void Select(T unit)
    {
        if (unit == null || (_members.Contains(unit) && unit.Stats.Alive))
            Selected = unit;
    }

    public void RemoveIfDefeated(T unit)
    {
        if (unit.Stats.Alive) return;
        unit.gameObject.SetActive(false);
        if (Selected == unit) Selected = null;
    }

    public T RandomSurvivor()
    {
        T chosen = null;
        int count = 0;
        foreach (var unit in _members)
        {
            if (unit.Stats.Alive && Random.Range(0, ++count) == 0)
                chosen = unit;
        }
        return chosen;
    }
}
