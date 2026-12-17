using System;
using System.Collections.Generic;
using UnityEngine;

namespace RainbowBridge
{
    [Serializable]
    public sealed class RecipeTableRow
    {
        public string id;
        public string displayName;
        public int sellPrice;
        public int testScore;
        public int maxStar;
        public int expPerSale;
        public int star1Exp;
        public int star2Exp;
        public int star3Exp;
        public int star4Exp;
        public int star5Exp;

        public int RequiredExpForNextStar(int currentStar)
        {
            return currentStar switch
            {
                1 => star1Exp,
                2 => star2Exp,
                3 => star3Exp,
                4 => star4Exp,
                _ => 0
            };
        }
    }

    public sealed class RecipeTableData : MonoBehaviour
    {
        public static RecipeTableData Instance { get; private set; }
        [SerializeField] private TextAsset csvOverride;
        private readonly Dictionary<string, RecipeTableRow> _rows = new();
        private RecipeTable _table;

        public IReadOnlyDictionary<string, RecipeTableRow> Rows => _rows;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            _table = new RecipeTable();
            var source = csvOverride != null ? csvOverride : Resources.Load<TextAsset>("Tables/RecipeTable");
            Load(source);
        }

        public RecipeTableRow Get(string recipeId) =>
            _rows.TryGetValue(recipeId, out var row) ? row : null;

        private void Load(TextAsset source)
        {
            _rows.Clear();
            if (_table == null || !_table.Load(source)) return;
            foreach (var key in _table.Keys) _rows[key] = _table.ToRecipe(key);
        }
    }
}
