using System;
using RainbowBridge;
using System.Linq;

public sealed class EmployeeSkillTable : TableBase<EmployeeSkillTable.Row>
{
    [Serializable]
    public sealed class Row
    {
        public int ID;
        public EmployeeType EmployeeType;
        public int SkillID;
        public int SlotIndex;
    }

    protected override string RelativePath => "EmployeeSkillTable";
    protected override int GetID(Row row) => row.ID;

    public SkillTable.Row[] Resolve(EmployeeType type, SkillTable skills) =>
        Rows.Where(row => row.EmployeeType == type)
            .OrderBy(row => row.SlotIndex)
            .Select(row => skills.GetData(row.SkillID))
            .Where(skill => skill != null).ToArray();
}
