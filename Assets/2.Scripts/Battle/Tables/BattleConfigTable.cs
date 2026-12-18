using System;
using RainbowBridge;

public sealed class BattleConfigTable : TableBase<BattleConfigTable.Row>
{
    [Serializable]
    public sealed class Row
    {
        public int ID;
        public int MinimumDamage;
        public float EnemyAttackInterval;
    }

    protected override string RelativePath => "BattleConfigTable";
    protected override int GetID(Row row) => row.ID;
}
