using System;

namespace RainbowBridge
{
    public sealed class GameBalanceTable : TableBase<GameBalanceTable.Row>
    {
        [Serializable]
        public sealed class Row
        {
            public string key;
            public float value;
        }

        protected override string RelativePath => "BalanceTable";
        protected override string GetKey(Row row) => row.key;

        public int GetInt(string key, int fallback = 0) =>
            GetData(key) is Row row ? (int)row.value : fallback;

        public float GetFloat(string key, float fallback = 0f) =>
            GetData(key) is Row row ? row.value : fallback;
    }
}
