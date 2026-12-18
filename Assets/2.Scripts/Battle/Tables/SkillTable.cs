using System;
using RainbowBridge;

public enum SkillTarget { SingleEnemy, AllEnemies, Self }
public enum SkillEffect { Damage, Buff }
public enum SkillBuff { None, DefenseUp }

public sealed class SkillTable : TableBase<SkillTable.Row>
{
    [Serializable]
    public sealed class Row
    {
        public int ID;
        public string Name;
        public AttributeType Attribute;
        public SkillTarget TargetType;
        public SkillEffect EffectType;
        public int SPCost;
        public float PowerRate;
        public int HitCount;
        public SkillBuff BuffType;
        public float BuffValue;
        public int BuffDuration;
    }

    protected override string RelativePath => "SkillTable";
    protected override int GetID(Row row) => row.ID;
}
