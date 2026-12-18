public sealed class GuardEmployee : EmployeeBase, IBattleUnit
{
    public BattleStat Stats { get; private set; }
    public AttributeType Attribute { get; private set; }
    public SkillTable.Row[] Skills { get; private set; }
    public string Label { get; private set; }

    public void Bind(EmployeeData data, EmployeeTable.Row row)
    {
        Initialize(data);
        Attribute = row.Attribute;
        var tables = TableManager.Instance;
        Skills = tables.GetTable<EmployeeSkillTable>().Resolve(row.Type, tables.GetTable<SkillTable>());
        Stats = new BattleStat(row.Stats);
        Label = string.IsNullOrEmpty(data.Name) ? row.Name : data.Name;
    }
}
