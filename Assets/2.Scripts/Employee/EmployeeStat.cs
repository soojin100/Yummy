using System;

// MVP에서 양 진영이 공유하는 기본 수치 형식
[Serializable]
public sealed class EmployeeStat
{
    public int MaxHP;
    public int MaxSP;
    public int ATK;
    public int DEF;

    public bool IsValid => MaxHP > 0 && MaxSP >= 0 && ATK >= 0 && DEF >= 0;
}
