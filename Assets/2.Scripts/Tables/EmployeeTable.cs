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
        // 추가: 공용 Name과 전투 화면의 한글 표시 이름을 분리한다.
        public string DisplayName;
        public EmployeeStat Stats;
        public AttributeType Attribute;
    }

    protected override string RelativePath => "EmployeeTable";
    protected override int GetID(Row row) => row.CharacterID;
}
