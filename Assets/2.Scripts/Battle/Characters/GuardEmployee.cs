public sealed class GuardEmployee : EmployeeBase, IBattleUnit
{
    public BattleStat Stats { get; private set; }
    public string Label { get; private set; }

    public void Bind(EmployeeData data, EmployeeTable.Row row)
    {
        Initialize(data);
        Stats = new BattleStat(row.Stats);
        Label = string.IsNullOrEmpty(data.Name) ? row.Name : data.Name;
    }
}
