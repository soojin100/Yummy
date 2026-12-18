using System;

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

        public int RequiredExpForNextStar(int currentStar) => currentStar switch
        {
            1 => star1Exp,
            2 => star2Exp,
            3 => star3Exp,
            4 => star4Exp,
            _ => 0
        };
    }

    public sealed class RecipeTable : TableBase<RecipeTableRow>
    {
        protected override string RelativePath => "RecipeTable";
        protected override string GetKey(RecipeTableRow row) => row.id;
        public RecipeTableRow Get(string id) => GetData(id);
    }
}
