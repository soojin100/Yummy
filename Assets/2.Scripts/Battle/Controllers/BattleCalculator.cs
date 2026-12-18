using UnityEngine;

public static class BattleCalculator
{
    public static int Damage(EmployeeStat attacker, EmployeeStat target, int minimum)
    {
        return Mathf.Max(minimum, attacker.ATK - target.DEF);
    }
}
