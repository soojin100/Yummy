using System.Collections.Generic;

public sealed class BattleResult
{
    public EncounterData Encounter { get; }
    public BattleResultType Outcome { get; }
    public Dictionary<int, int> ItemCounts { get; } = new();
    public Dictionary<string, int> EmployeeExp { get; } = new();

    public BattleResult(EncounterData encounter, BattleResultType outcome)
    {
        Encounter = encounter;
        Outcome = outcome;
    }
}
