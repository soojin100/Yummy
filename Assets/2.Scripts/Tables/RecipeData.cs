using UnityEngine;
using System;

namespace RainbowBridge
{
    [CreateAssetMenu(fileName = "NewRecipe", menuName = "RainbowBridge/Recipe Data")]
    public class RecipeData : ScriptableObject
    {
        public string recipeName;
        public int sellPrice;
        public int cookTime;
        public int tier;
        public IngredientRequirement[] ingredients;
        public bool unlockedByDefault;
    }

    [Serializable]
    public struct IngredientRequirement
    {
        public IngredientType ingredient;
        public int quantity;
    }

    public enum IngredientType
    {
        Flour, Sugar, Salt, Egg,
        Butter, Milk, Cream, Chocolate,
        Vanilla, Honey, Cheese, Truffle
    }

    public enum MaterialType
    {
        Iron, Wood, Crystal, GoldOre
    }
}
