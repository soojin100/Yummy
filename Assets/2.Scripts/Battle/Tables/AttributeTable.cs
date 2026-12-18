using System;

public enum Affinity { Neutral, Weak, Resist }

public sealed class AttributeTable : TableBase<AttributeTable.Row>
{
    [Serializable]
    public sealed class Row
    {
        public AttributeType Attribute;
        public float Sharp, Squishy, Damp, Fluffy, Hard;

        public float Against(AttributeType target) => target switch
        {
            AttributeType.Sharp => Sharp,
            AttributeType.Squishy => Squishy,
            AttributeType.Damp => Damp,
            AttributeType.Fluffy => Fluffy,
            AttributeType.Hard => Hard,
            _ => 1f
        };
    }

    protected override string RelativePath => "AttributeTable";
    protected override int GetID(Row row) => (int)row.Attribute;

    public float Rate(AttributeType attack, AttributeType target) =>
        attack == AttributeType.None ? 1f : GetData((int)attack).Against(target);

    public static Affinity Classify(float rate) =>
        rate > 1f ? Affinity.Weak : rate < 1f ? Affinity.Resist : Affinity.Neutral;

    public AttributeType Weakness(AttributeType target)
    {
        foreach (var row in Rows)
            if (Classify(row.Against(target)) == Affinity.Weak)
                return row.Attribute;
        return AttributeType.None;
    }
}
