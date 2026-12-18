using System;
using RainbowBridge;

public sealed class EmployeeTable : TableBase<EmployeeTable.Row>
{
    [Serializable]
    public sealed class Row
    {
        public int CharacterID;
        public string SpeciesId;
        public Species Species;
        public EmployeeType Type;
        public string Name;
        public EmployeeStat Stats;
        public AttributeType Attribute;
    }

    protected override string RelativePath => "EmployeeTable";
    protected override int GetID(Row row) => row.CharacterID;
}
