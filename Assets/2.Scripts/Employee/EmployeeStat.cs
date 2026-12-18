using System;

[Serializable]
public sealed class EmployeeStat
{
    public int MaxHP;
    public int MaxSP;
    public int ATK;
    public int DEF;

    public bool IsValid => MaxHP > 0 && MaxSP >= 0 && ATK >= 0 && DEF >= 0;
}
