using UnityEngine;

public sealed class EnemyBase : MonoBehaviour, IBattleUnit
{
    public EnemyTable.Row Data { get; private set; }
    public BattleStat Stats { get; private set; }

    public void Bind(EnemyTable.Row row)
    {
        Data = row;
        Stats = new BattleStat(row.Stats);
    }
}
