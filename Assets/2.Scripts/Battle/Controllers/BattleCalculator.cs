using UnityEngine;

public static class BattleCalculator
{
    public static int Damage(BattleStat attacker, BattleStat target, int minimum, float power, float rate)
    {
        return Mathf.Max(minimum, Mathf.RoundToInt((attacker.Base.ATK - target.Defense) * power * rate));
    }

    public static bool Roll(float chance) => chance >= 1f || (chance > 0 && Random.value < chance);
}
