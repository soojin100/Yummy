using System.Collections.Generic;

public sealed class BattleTurnController
{
    private readonly HashSet<GuardEmployee> _acted = new();
    public BattlePhase Phase { get; private set; }

    public void BeginAllies()
    {
        _acted.Clear();
        Phase = BattlePhase.Allies;
    }

    // MVP 임시 규칙: 생존 직원당 한 번
    public bool CanAct(GuardEmployee guard)
    {
        return Phase == BattlePhase.Allies && guard != null &&
            guard.Stats.Alive && !_acted.Contains(guard);
    }

    public void CompleteAction(GuardEmployee guard, IReadOnlyList<GuardEmployee> members)
    {
        _acted.Add(guard);
        foreach (var unit in members)
            if (CanAct(unit))
                return;

        Phase = BattlePhase.Enemies;
    }

    public void Finish() => Phase = BattlePhase.Result;
    public void Close() => Phase = BattlePhase.Closed;
}
