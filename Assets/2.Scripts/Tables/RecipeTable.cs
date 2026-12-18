using UnityEngine;

namespace RainbowBridge
{
    public sealed class RecipeTable : LegacyTableBase
    {
        public override bool Load(TextAsset source) => LoadPipeText(source);

        public RecipeTableRow ToRecipe(string recipeId)
        {
            if (string.IsNullOrWhiteSpace(ToS(recipeId, "id"))) return null;
            return new RecipeTableRow
            {
                id = ToS(recipeId, "id"),
                displayName = ToS(recipeId, "displayName"),
                sellPrice = ToI(recipeId, "sellPrice"),
                testScore = ToI(recipeId, "testScore"),
                maxStar = ToI(recipeId, "maxStar"),
                expPerSale = ToI(recipeId, "expPerSale"),
                star1Exp = ToI(recipeId, "star1Exp"),
                star2Exp = ToI(recipeId, "star2Exp"),
                star3Exp = ToI(recipeId, "star3Exp"),
                star4Exp = ToI(recipeId, "star4Exp"),
                star5Exp = ToI(recipeId, "star5Exp")
            };
        }
    }
}
