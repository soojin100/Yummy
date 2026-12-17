public sealed class BattleActionController
{
    private readonly int _minimumDamage;

    public BattleActionController(int minimumDamage)
    {
        _minimumDamage = minimumDamage;
    }

    public bool Attack(BattleStat attacker, BattleStat target)
    {
        if (!attacker.Alive || !target.Alive)
            return false;

        target.TakeDamage(BattleCalculator.Damage(attacker.Base, target.Base, _minimumDamage));
        return true;
    }
}
