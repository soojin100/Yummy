using UnityEngine;

namespace RainbowBridge
{
    [CreateAssetMenu(fileName = "NewMachine", menuName = "RainbowBridge/Machine Data")]
    public class MachineData : ScriptableObject
    {
        public string machineName;
        public int animalSlots = 1;
        public float speedBonus = 1.0f;

        [Header("건설 비용")]
        public MaterialRequirement[] materialCost;

        [Header("생산 (가공 기계용)")]
        public IngredientRequirement[] inputIngredients;
        public IngredientType producesIngredient;
        public int outputPerCycle = 1;

        [Header("조리 가능 레시피 (오븐용)")]
        public string[] availableRecipes;
    }

    [System.Serializable]
    public struct MaterialRequirement
    {
        public MaterialType material;
        public int quantity;
    }
}
