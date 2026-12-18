using System;
using RainbowBridge;

public sealed class EnemyTable : TableBase<EnemyTable.Row>
{
    [Serializable]
    public sealed class Row
    {
        public int EnemyID;
        public string Name;
        public EmployeeStat Stats;
        public AttributeType Attribute;
    }

    protected override string RelativePath => "EnemyTable";
    protected override int GetID(Row row) => row.EnemyID;
}
