using UnityEngine;

public static class BattleCalculator
{
    // MVP 임시 공식
    public static int Damage(EmployeeStat attacker, EmployeeStat target, int minimum)
    {
        return Mathf.Max(minimum, attacker.ATK - target.DEF);
    }
}
