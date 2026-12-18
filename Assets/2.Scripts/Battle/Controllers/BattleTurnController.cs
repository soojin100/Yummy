using System.Collections.Generic;

public sealed class BattleTurnController
{
    private readonly HashSet<GuardEmployee> _acted = new();
    private GuardEmployee _bonusActor;
    public BattlePhase Phase { get; private set; }

    public void BeginAllies()
    {
        _acted.Clear();
        _bonusActor = null;
        Phase = BattlePhase.Allies;
    }

    public bool CanAct(GuardEmployee guard)
    {
        return Phase == BattlePhase.Allies && guard != null &&
            (!_bonusActor || _bonusActor == guard) && guard.Stats.Alive && !_acted.Contains(guard);
    }

    public void GrantExtra(GuardEmployee guard) => _bonusActor = guard;

    public void CompleteAction(GuardEmployee guard, IReadOnlyList<GuardEmployee> members)
    {
        _bonusActor = null;
        _acted.Add(guard);
        foreach (var unit in members)
            if (CanAct(unit))
                return;

        Phase = BattlePhase.Enemies;
    }

    public void Finish() => Phase = BattlePhase.Result;
    public void Close() => Phase = BattlePhase.Closed;
}
