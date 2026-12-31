using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace RainbowBridge
{
    public class MergeManager : MonoBehaviour
    {
        public static MergeManager Instance { get; private set; }

        [Header("레시피")]
        [SerializeField] private RecipeData[] allRecipes;

        [Header("기계 데이터")]
        [SerializeField] private MachineData[] machineTemplates;

        private Dictionary<IngredientType, int> _ingredients = new();
        private Dictionary<MaterialType, int> _materials = new();
        private List<Machine> _builtMachines = new();

        public event Action<string> OnLog;

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;

            _ingredients[IngredientType.Flour] = 5;
            _ingredients[IngredientType.Sugar] = 3;
            _ingredients[IngredientType.Egg] = 4;
            _ingredients[IngredientType.Milk] = 2;
            _ingredients[IngredientType.Butter] = 1;
        }

        public int GetIngredient(IngredientType type) =>
            _ingredients.TryGetValue(type, out int v) ? v : 0;

        public int GetMaterial(MaterialType type) =>
            _materials.TryGetValue(type, out int v) ? v : 0;

        public void AddIngredient(IngredientType type, int qty)
        {
            _ingredients.TryAdd(type, 0);
            _ingredients[type] += qty;
        }

        public void AddMaterial(MaterialType type, int qty)
        {
            _materials.TryAdd(type, 0);
            _materials[type] += qty;
        }

        public void ProcessBattleRewards(int stageLevel)
        {
            foreach (MaterialType mt in Enum.GetValues(typeof(MaterialType)))
            {
                float dropRate = mt switch
                {
                    MaterialType.Iron => 0.35f,
                    MaterialType.Wood => 0.35f,
                    MaterialType.Crystal => stageLevel >= 3 ? 0.15f : 0f,
                    MaterialType.GoldOre => stageLevel >= 5 ? 0.05f : 0f,
                    _ => 0f
                };

                if (Random.value < dropRate)
                {
                    int qty = Random.Range(1, 3);
                    AddMaterial(mt, qty);
                    OnLog?.Invoke($"전투 보상: {mt} ×{qty}");
                }
            }

            int ingDrops = Random.Range(1, 4);
            var ingTypes = (IngredientType[])Enum.GetValues(typeof(IngredientType));
            for (int i = 0; i < ingDrops; i++)
            {
                var ing = ingTypes[Random.Range(0, ingTypes.Length)];
                AddIngredient(ing, 1);
                OnLog?.Invoke($"전투 보상: {ing} ×1");
            }
        }

        public bool CanUnlockRecipe(RecipeData recipe)
        {
            if (recipe == null) return false;
            var restaurant = RestaurantManager.Instance;
            if (restaurant != null && restaurant.IsRecipeUnlocked(recipe.recipeName))
                return false;

            foreach (var req in recipe.ingredients)
            {
                if (GetIngredient(req.ingredient) < req.quantity) return false;
            }
            return true;
        }

        public bool UnlockRecipe(RecipeData recipe)
        {
            if (!CanUnlockRecipe(recipe)) return false;

            foreach (var req in recipe.ingredients)
            {
                _ingredients[req.ingredient] -= req.quantity;
            }

            RestaurantManager.Instance?.UnlockRecipe(recipe.recipeName);
            OnLog?.Invoke($"레시피 해금: {recipe.recipeName}!");
            return true;
        }

        public bool CanBuildMachine(MachineData data)
        {
            if (data == null) return false;
            foreach (var req in data.materialCost)
            {
                if (GetMaterial(req.material) < req.quantity) return false;
            }
            return true;
        }

        public bool BuildMachine(MachineData data)
        {
            if (!CanBuildMachine(data)) return false;

            foreach (var req in data.materialCost)
            {
                _materials[req.material] -= req.quantity;
            }

            _builtMachines.Add(new Machine
            {
                data = data,
                isActive = false,
                assignedEmployeeIds = new List<int>()
            });

            OnLog?.Invoke($"기계 건설: {data.machineName}!");
            return true;
        }

        public void AssignEmployee(int machineIdx, int employeeId)
        {
            if (machineIdx < 0 || machineIdx >= _builtMachines.Count) return;
            var machine = _builtMachines[machineIdx];
            if (machine.assignedEmployeeIds.Count >= machine.data.animalSlots) return;
            machine.assignedEmployeeIds.Add(employeeId);
            machine.isActive = machine.assignedEmployeeIds.Count > 0;
        }

        public void TickMachines()
        {
            foreach (var machine in _builtMachines)
            {
                if (!machine.isActive || machine.data.producesIngredient == IngredientType.Flour
                    && machine.data.inputIngredients == null) continue;

                if (machine.data.inputIngredients != null)
                {
                    bool canProduce = true;
                    foreach (var req in machine.data.inputIngredients)
                    {
                        if (GetIngredient(req.ingredient) < req.quantity)
                        {
                            canProduce = false;
                            break;
                        }
                    }

                    if (canProduce)
                    {
                        foreach (var req in machine.data.inputIngredients)
                        {
                            _ingredients[req.ingredient] -= req.quantity;
                        }
                        AddIngredient(machine.data.producesIngredient, machine.data.outputPerCycle);
                        OnLog?.Invoke($"{machine.data.machineName} → {machine.data.producesIngredient} ×{machine.data.outputPerCycle}");
                    }
                }
            }
        }

        public List<Machine> GetBuiltMachines() => new(_builtMachines);

        public Dictionary<IngredientType, int> GetIngredients() => new(_ingredients);
        public Dictionary<MaterialType, int> GetMaterials() => new(_materials);
    }

    [Serializable]
    public class Machine
    {
        public MachineData data;
        public bool isActive;
        public List<int> assignedEmployeeIds;
    }
}
