using UnityEngine;

public sealed class BattleStat
{
    public EmployeeStat Base { get; }
    public int HP { get; private set; }
    public int SP { get; private set; }
    private int _defenseRounds;
    private float _defenseBonus;
    public bool Guarding { get; set; }
    public int Defense => Mathf.RoundToInt(Base.DEF * (1f + _defenseBonus) * (Guarding ? 2 : 1));

    public bool Spend(int cost)
    {
        if (cost < 0 || SP < cost) return false;
        SP -= cost;
        return true;
    }

    public void BoostDefense(float bonus, int rounds)
    {
        _defenseBonus = bonus;
        _defenseRounds = rounds;
    }

    public void EndRound()
    {
        Guarding = false;
        if (_defenseRounds > 0 && --_defenseRounds == 0)
            _defenseBonus = 0;
    }
    public bool Alive => HP > 0;

    public BattleStat(EmployeeStat stats)
    {
        Base = stats;
        HP = stats.MaxHP;
        SP = stats.MaxSP;
    }

    public void TakeDamage(int damage)
    {
        HP = Mathf.Max(0, HP - Mathf.Max(0, damage));
    }
}
