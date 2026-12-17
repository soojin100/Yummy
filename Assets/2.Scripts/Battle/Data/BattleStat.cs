using UnityEngine;

public sealed class BattleStat
{
    public EmployeeStat Base { get; }
    public int HP { get; private set; }
    public int SP { get; }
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
