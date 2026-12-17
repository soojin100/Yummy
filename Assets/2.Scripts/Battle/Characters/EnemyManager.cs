using UnityEngine;

public sealed class EnemyManager : BattleGroup<EnemyBase>
{
    [SerializeField] private EnemyBase _prefab;

    public bool Spawn(int[] ids, EnemyTable table)
    {
        if (!_prefab || ids == null || ids.Length == 0 || ids.Length > _points.Length)
            return false;

        // 후열 좌우, 전열 좌중우 순서. 소수 편성도 중앙을 기준으로 배치한다.
        int[] slots = _points.Length == 5 ? ids.Length switch
        {
            1 => new[] { 3 },
            2 => new[] { 2, 4 },
            3 => new[] { 2, 3, 4 },
            4 => new[] { 0, 1, 2, 4 },
            _ => null
        } : null;
        Transform Point(int index) => _points[slots == null ? index : slots[index]];
        var rows = new EnemyTable.Row[ids.Length];
        for (int i = 0; i < ids.Length; i++)
        {
            rows[i] = table.GetData(ids[i]);
            if (!Point(i) || rows[i]?.Stats?.IsValid != true)
                return false;
        }

        for (int i = 0; i < ids.Length; i++)
        {
            SpawnAt(_prefab, Point(i)).Bind(rows[i]);
        }
        return true;
    }

}
