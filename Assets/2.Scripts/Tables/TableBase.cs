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
        private Dictionary<int, TRow> _rows = new Dictionary<int, TRow>();

        protected abstract string RelativePath { get; }
        protected abstract int GetID(TRow row);

        protected IEnumerable<TRow> Rows => _rows.Values;

        public TRow GetData(int id)
        {
            if (_rows.TryGetValue(id, out TRow row))
                return row;

            Debug.LogError($"[{RelativePath}] ID {id} 데이터를 찾을 수 없습니다.");
            return null;
        }

        internal sealed override bool Load()
        {
            if (!JsonTableLoader.TryLoad(RelativePath, out TRow[] rows))
                return false;

            var next = new Dictionary<int, TRow>(rows.Length);
            for (int i = 0; i < rows.Length; i++)
            {
                TRow row = rows[i];
                if (row == null)
                {
                    Debug.LogError($"[{RelativePath}] Rows[{i}] 데이터가 없습니다.");
                    return false;
                }

                int id = GetID(row);
                if (!next.TryAdd(id, row))
                {
                    Debug.LogError($"[{RelativePath}] Rows[{i}] 중복 ID {id}");
                    return false;
                }
            }

            _rows = next;
            return true;
        }
    }
}
