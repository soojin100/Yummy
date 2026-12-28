using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace RainbowBridge
{
    public class RestaurantManager : MonoBehaviour
    {
        public static RestaurantManager Instance { get; private set; }

        [Header("손님 데이터")]
        [SerializeField] private CustomerData[] customerTemplates;
        [SerializeField] private RecipeData[] allRecipes;

        [Header("식당 설정")]
        [SerializeField] private int customersPerWave = 3;
        [SerializeField] private int maxWaves = 3;

        public int Reputation { get; private set; }
        public int TodayIncome { get; private set; }
        public int TotalCustomersServed { get; private set; }
        public int MaxWaves => maxWaves;

        private HashSet<string> _unlockedRecipes = new();
        private List<Customer> _activeCustomers = new();

        public event Action<string> OnLog;
        public event Action<int> OnIncomeEarned;
        public event Action<int> OnReputationChanged;
        public event Action<Customer> OnCustomerArrived;
        public event Action<Customer> OnCustomerServed;

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            EnsureFallbackRestaurantData();
        }

        private void EnsureFallbackRestaurantData()
        {
            if (allRecipes == null || allRecipes.Length == 0)
            {
                var pancake = ScriptableObject.CreateInstance<RecipeData>();
                pancake.name = "pancake";
                pancake.recipeName = "팬케이크";
                pancake.sellPrice = 100;
                var cookie = ScriptableObject.CreateInstance<RecipeData>();
                cookie.name = "cookie";
                cookie.recipeName = "쿠키";
                cookie.sellPrice = 80;
                allRecipes = new[] { pancake, cookie };
            }

            if (customerTemplates == null || customerTemplates.Length == 0)
            {
                var customer = ScriptableObject.CreateInstance<CustomerData>();
                customer.customerName = "몬스터 손님";
                customer.patience = 8;
                customer.tipMultiplier = 1f;
                customer.possibleOrders = new[] { "pancake", "cookie" };
                customerTemplates = new[] { customer };
            }
        }

        public bool IsRecipeUnlocked(string recipeId) =>
            _unlockedRecipes.Contains(recipeId) || CookingManager.Instance?.IsUnlocked(recipeId) == true;

        public void UnlockRecipe(string recipeId)
        {
            _unlockedRecipes.Add(recipeId);
            OnLog?.Invoke($"레시피 해금: {recipeId}");
        }

        public HashSet<string> GetUnlockedRecipes() => new(_unlockedRecipes);

        public void ResetDaily()
        {
            TodayIncome = 0;
            _activeCustomers.Clear();
        }

        public void ProcessCustomerWave(int waveNumber)
        {
            if (customerTemplates == null || customerTemplates.Length == 0)
            {
                OnLog?.Invoke("손님 데이터가 없습니다.");
                return;
            }

            var empMgr = EmployeeManager.Instance;
            if (empMgr == null) return;

            var cooks = empMgr.GetByRole(EmployeeRole.Cook);
            var servers = empMgr.GetByRole(EmployeeRole.Server);
            var cashiers = empMgr.GetByRole(EmployeeRole.Cashier);
            var cleaners = empMgr.GetByRole(EmployeeRole.Cleaner);

            int minCustomers = TableManager.Instance.GetTable<GameBalanceTable>()?.GetInt("restaurant.minCustomersPerWave", 2) ?? 2;
            int maxCustomers = TableManager.Instance.GetTable<GameBalanceTable>()?.GetInt("restaurant.maxCustomersPerWave", customersPerWave) ?? customersPerWave;
            int count = Random.Range(minCustomers, maxCustomers + 1);

            for (int i = 0; i < count; i++)
            {
                var template = customerTemplates[Random.Range(0, customerTemplates.Length)];
                if (template.possibleOrders == null || template.possibleOrders.Length == 0) continue;

                string orderId = template.possibleOrders[Random.Range(0, template.possibleOrders.Length)];

                if (!IsRecipeUnlocked(orderId))
                {
                    OnLog?.Invoke($"{template.customerName} 등장 — 메뉴에 {orderId} 없음! 돌아감");
                    continue;
                }

                var recipe = FindRecipe(orderId);
                if (recipe == null) continue;

                var customer = new Customer(template, orderId);
                _activeCustomers.Add(customer);
                OnCustomerArrived?.Invoke(customer);
                float satisfaction = TableManager.Instance.GetTable<GameBalanceTable>()?.GetInt("restaurant.initialSatisfaction", 100) ?? 100;
                satisfaction *= CookingManager.Instance?.GetSatisfactionMultiplier(orderId) ?? 1f;

                if (cooks.Count == 0)
                {
                    OnLog?.Invoke($"{customer.name} 등장 — 요리사 없음! 주문 실패");
                    continue;
                }

                var cook = cooks[Random.Range(0, cooks.Count)];
                float cookBonus = cook.cooking * 2f;
                satisfaction += cookBonus - 10f;
                cook.AddStress(Random.Range(3, 9));
                cook.GainExp(5);

                if (servers.Count > 0)
                {
                    var server = servers[Random.Range(0, servers.Count)];
                    satisfaction += server.serving * 1.5f;
                    server.AddStress(Random.Range(2, 6));
                    server.GainExp(4);
                }
                else
                {
                    satisfaction -= 15f;
                }

                if (cashiers.Count > 0)
                {
                    var cashier = cashiers[Random.Range(0, cashiers.Count)];
                    cashier.AddStress(Random.Range(1, 4));
                    cashier.GainExp(3);
                }

                satisfaction = Mathf.Clamp(satisfaction, 10f, 150f);

                int income = Mathf.RoundToInt(
                    recipe.sellPrice
                    * (satisfaction / 100f)
                    * customer.tipMultiplier
                    * (CookingManager.Instance?.GetRevenueMultiplier(orderId) ?? 1f)
                    * (1f + Reputation / 200f)
                );

                CookingManager.Instance?.RecordSale(orderId, 1);
                OnCustomerServed?.Invoke(customer);
                _activeCustomers.Remove(customer);
                TodayIncome += income;
                TotalCustomersServed++;
                OnIncomeEarned?.Invoke(income);

                int goodSatisfaction = TableManager.Instance.GetTable<GameBalanceTable>()?.GetInt("restaurant.goodSatisfaction", 80) ?? 80;
                int badSatisfaction = TableManager.Instance.GetTable<GameBalanceTable>()?.GetInt("restaurant.badSatisfaction", 50) ?? 50;
                int repChange = satisfaction > goodSatisfaction ? 1 : satisfaction < badSatisfaction ? -1 : 0;
                int reputationMin = TableManager.Instance.GetTable<GameBalanceTable>()?.GetInt("restaurant.reputationMin", 0) ?? 0;
                int reputationMax = TableManager.Instance.GetTable<GameBalanceTable>()?.GetInt("restaurant.reputationMax", 100) ?? 100;
                Reputation = Mathf.Clamp(Reputation + repChange, reputationMin, reputationMax);
                if (repChange != 0) OnReputationChanged?.Invoke(Reputation);

                string quality = satisfaction > 80f ? "좋음" : satisfaction < 50f ? "나쁨" : "보통";
                OnLog?.Invoke($"{customer.name} → {recipe.recipeName} | 만족도 {satisfaction:F0} ({quality}) | +{income}G");
            }

            if (cleaners.Count > 0)
            {
                foreach (var c in cleaners)
                {
                    c.AddStress(Random.Range(2, 5));
                    c.GainExp(3);
                }
            }
        }

        private RecipeData FindRecipe(string id)
        {
            if (allRecipes == null) return null;
            foreach (var r in allRecipes)
            {
                if (r.name == id || r.recipeName == id) return r;
            }
            return null;
        }
    }
}
