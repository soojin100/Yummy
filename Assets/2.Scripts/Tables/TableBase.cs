using System.Collections.Generic;
using UnityEngine;

namespace RainbowBridge
{
    public abstract class TableBase
    {
        internal abstract bool Load();
    }

    public abstract class TableBase<TRow> : TableBase where TRow : class
    {
        Dictionary<string, TRow> _rows = new();
        protected abstract string RelativePath { get; }
        protected virtual int GetID(TRow row) => 0;
        protected virtual string GetKey(TRow row) => GetID(row).ToString();

        // 추가: 전투 상성, 직원별 스킬 및 등급별 조리 단계 조회용.
        protected IEnumerable<TRow> Rows => _rows.Values;

        public TRow GetData(int id) => GetData(id.ToString());

        public TRow GetData(string id) =>
            id != null && _rows.TryGetValue(id, out var row) ? row : null;

        internal sealed override bool Load()
        {
            if (!JsonTableLoader.TryLoad(RelativePath, out TRow[] rows)) return false;
            var next = new Dictionary<string, TRow>(rows.Length);
            foreach (var row in rows)
            {
                var key = row == null ? null : GetKey(row);
                if (string.IsNullOrWhiteSpace(key) || !next.TryAdd(key, row))
                {
                    Debug.LogError($"[{RelativePath}] 잘못되거나 중복된 ID {key}");
                    return false;
                }
            }
            _rows = next;
            return true;
        }
    }
}
