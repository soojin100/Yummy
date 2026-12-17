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
        public bool starTestReady;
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
            result = new RecipeProgress { recipeId = recipeId };
            progress.Add(result);
            return result;
        }

        public bool IsUnlocked(string recipeId) => GetOrCreate(recipeId).isUnlocked;

        public bool CompleteCookingTest(string recipeId, int score)
        {
            var row = RecipeTableData.Instance?.Get(recipeId);
            if (row == null || score < row.testScore) return false;
            var recipe = GetOrCreate(recipeId);
            recipe.isUnlocked = true;
            OnRecipeChanged?.Invoke(recipe);
            OnLog?.Invoke($"요리 테스트 통과: {row.displayName}");
            return true;
        }

        public void RecordSale(string recipeId, int quantity)
        {
            if (quantity <= 0) return;
            var row = RecipeTableData.Instance?.Get(recipeId);
            if (row == null) return;
            var recipe = GetOrCreate(recipeId);
            if (!recipe.isUnlocked) return;
            recipe.salesCount += quantity;
            recipe.experience += quantity * Mathf.Max(1, row.expPerSale);
            recipe.starTestReady = recipe.star < row.maxStar &&
                recipe.experience >= row.RequiredExpForNextStar(recipe.star);
            OnRecipeChanged?.Invoke(recipe);
        }

        public bool CanStartStarTest(string recipeId)
        {
            var row = RecipeTableData.Instance?.Get(recipeId);
            var recipe = GetOrCreate(recipeId);
            return row != null && recipe.isUnlocked && recipe.star < row.maxStar &&
                   recipe.experience >= row.RequiredExpForNextStar(recipe.star);
        }

        public bool CompleteStarTest(string recipeId, int score)
        {
            var row = RecipeTableData.Instance?.Get(recipeId);
            var recipe = GetOrCreate(recipeId);
            if (!CanStartStarTest(recipeId) || row == null || score < row.testScore) return false;
            recipe.experience -= row.RequiredExpForNextStar(recipe.star);
            recipe.star++;
            recipe.starTestReady = false;
            OnRecipeChanged?.Invoke(recipe);
            OnLog?.Invoke($"성급 테스트 통과: {row.displayName} ★{recipe.star}");
            return true;
        }
    }
}
