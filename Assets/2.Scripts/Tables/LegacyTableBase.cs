using System;
using System.Collections.Generic;
using UnityEngine;

namespace RainbowBridge
{
    public abstract class LegacyTableBase
    {
        private readonly Dictionary<string, Dictionary<string, string>> _sheet = new();
        protected readonly List<string> ColumnNames = new();

        public int RecordCount => _sheet.Count;
        public IEnumerable<string> Keys => _sheet.Keys;

        public abstract bool Load(TextAsset source);

        protected bool LoadPipeText(TextAsset source)
        {
            _sheet.Clear();
            ColumnNames.Clear();
            if (source == null || string.IsNullOrWhiteSpace(source.text)) return false;

            var lines = source.text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            if (lines.Length < 2) return false;
            ColumnNames.AddRange(lines[0].Split('|'));
            for (var i = 1; i < lines.Length; i++) AddRecord(lines[i]);
            return _sheet.Count > 0;
        }

        private void AddRecord(string line)
        {
            var values = line.Split('|');
            if (values.Length != ColumnNames.Count) return;
            var fields = new Dictionary<string, string>();
            for (var i = 0; i < ColumnNames.Count; i++) fields[ColumnNames[i]] = values[i];
            if (!string.IsNullOrWhiteSpace(values[0])) _sheet[values[0]] = fields;
        }

        public string ToS(string key, string column) =>
            _sheet.TryGetValue(key, out var fields) && fields.TryGetValue(column, out var value) ? value : string.Empty;

        public int ToI(string key, string column) => int.TryParse(ToS(key, column), out var value) ? value : 0;
        public float ToF(string key, string column) => float.TryParse(ToS(key, column), out var value) ? value : 0f;
    }
}
