using System;
using System.Collections.Generic;
using UnityEngine;

namespace RainbowBridge
{
    [Serializable]
    public sealed class RecipeProgress
    {
        public string recipeId;
        public bool isUnlocked;
        public int star = 1;
        public int salesCount;
        public int experience;
    }

    public sealed class CookingManager : MonoBehaviour
    {
        public static CookingManager Instance { get; private set; }
        [SerializeField] private List<RecipeProgress> progress = new();
        public IReadOnlyList<RecipeProgress> Progress => progress;
        public event Action<RecipeProgress> OnRecipeChanged;
        public event Action<string> OnLog;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        public RecipeProgress GetOrCreate(string recipeId)
        {
            var result = progress.Find(item => item.recipeId == recipeId);
            if (result != null) return result;
            result = new RecipeProgress
            {
                recipeId = recipeId,
                isUnlocked = recipeId == "pancake" || recipeId == "cookie"
            };
            progress.Add(result);
            return result;
        }

        public bool IsUnlocked(string recipeId) => GetOrCreate(recipeId).isUnlocked;

        public void RecordSale(string recipeId, int quantity)
        {
            if (quantity <= 0) return;
            var row = TableManager.Instance.GetTable<RecipeTable>()?.Get(recipeId);
            if (row == null) return;
            var recipe = GetOrCreate(recipeId);
            if (!recipe.isUnlocked) return;
            recipe.salesCount += quantity;
            recipe.experience += quantity * Mathf.Max(1, row.expPerSale);
            while (recipe.star < row.maxStar &&
                   recipe.experience >= row.RequiredExpForNextStar(recipe.star))
            {
                recipe.star++;
                OnLog?.Invoke($"레시피 성장: {row.displayName} ★{recipe.star}");
            }
            OnRecipeChanged?.Invoke(recipe);
        }

        public float GetSatisfactionMultiplier(string recipeId)
        {
            return 1f + (GetOrCreate(recipeId).star - 1) * 0.08f;
        }

        public float GetRevenueMultiplier(string recipeId)
        {
            return 1f + (GetOrCreate(recipeId).star - 1) * 0.12f;
        }

    }
}
