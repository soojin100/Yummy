using System.Collections.Generic;

public sealed class BattleKnowledgeController
{
    public sealed class Entry
    {
        public AttributeType Innate { get; internal set; }
        public AttributeType Weakness { get; internal set; }
        public AttributeType Resistance { get; internal set; }
    }

    private readonly Dictionary<int, Entry> _known = new();
    private readonly BattleConfigTable.Row _config;

    public BattleKnowledgeController(BattleConfigTable.Row config, AttributeTable attributes,
        IReadOnlyList<EnemyBase> enemies)
    {
        _config = config;
        foreach (var enemy in enemies)
        {
            int id = enemy.Data.EnemyID;
            if (_known.ContainsKey(id)) continue;
            var entry = new Entry();
            _known.Add(id, entry);
            if (BattleCalculator.Roll(config.InitialWeaknessDiscoveryRate))
                entry.Weakness = attributes.Weakness(enemy.Data.Attribute);
        }
    }

    public Entry Find(EnemyBase enemy) =>
        _known.TryGetValue(enemy.Data.EnemyID, out var entry) ? entry : null;

    public void Clear() => _known.Clear();

    public bool Observe(EnemyBase enemy, AttributeType attack, Affinity affinity, bool incoming)
    {
        if (affinity == Affinity.Neutral) return false;
        var entry = Find(enemy);
        if (incoming)
        {
            if (entry.Innate != AttributeType.None || !BattleCalculator.Roll(_config.ReceivedAttackDiscoveryRate))
                return false;
            entry.Innate = attack;
        }
        else if (affinity == Affinity.Weak)
        {
            if (entry.Weakness != AttributeType.None || !BattleCalculator.Roll(_config.AdvantageDiscoveryRate))
                return false;
            entry.Weakness = attack;
        }
        else
        {
            if (entry.Resistance != AttributeType.None || !BattleCalculator.Roll(_config.ResistanceDiscoveryRate))
                return false;
            entry.Resistance = attack;
        }
        return true;
    }
}
