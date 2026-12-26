using System;
using System.Collections.Generic;

namespace RainbowBridge
{
    // 추가: 마트와 주방은 재료 ID를 공유하고, 재고 수량은 g으로 주고받는다.
    public sealed class RiceIngredientTable : TableBase<RiceIngredientTable.Row>
    {
        [Serializable]
        public sealed class Row
        {
            public int ID;
            public string Name;
            // 추가: 화면 표시명과 Resources의 영문 프리팹 이름을 분리한다.
            public string PrefabName;
            public string PrefabPath => $"Ingredients/{PrefabName}";
            public int PricePerKg;
            // 0 ambient, 1 refrigerated, 2 frozen. Exposure is cumulative across moves.
            public int Storage;
            public int PackGrams = 100;
            public float SpoilSeconds;
        }

        protected override string RelativePath => "RiceIngredientTable";
        protected override int GetID(Row row) => row.ID;
        public IEnumerable<Row> Ingredients => Rows;
    }
}
