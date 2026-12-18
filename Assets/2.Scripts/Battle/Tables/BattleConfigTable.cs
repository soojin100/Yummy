using System;
using RainbowBridge;

public sealed class BattleConfigTable : TableBase<BattleConfigTable.Row>
{
    [Serializable]
    public sealed class Row
    {
        public int ID;
        public int MinimumDamage;
        public float EnemyAttackInterval;
        public float InitialWeaknessDiscoveryRate;
        public float AdvantageDiscoveryRate;
        public float ResistanceDiscoveryRate;
        public float ReceivedAttackDiscoveryRate;
        public float FirstWeaknessChainRate;
        public float WeaknessChainRate;
        public float MaxWeaknessChainRate;
    }

    protected override string RelativePath => "BattleConfigTable";
    protected override int GetID(Row row) => row.ID;
}
