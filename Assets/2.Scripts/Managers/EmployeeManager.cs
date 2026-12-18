using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace RainbowBridge
{
    public class EmployeeManager : MonoBehaviour
    {
        public static EmployeeManager Instance { get; private set; }

        [SerializeField] private SpeciesData[] speciesDatabase;

        [SerializeField] private List<Employee> employees = new();

        public IReadOnlyList<Employee> Employees => employees;

        public event Action<Employee> OnEmployeeHired;
        public event Action<Employee> OnEmployeeFired;
        public event Action<Employee> OnEmployeeLevelUp;
        public event Action<Employee> OnEmployeeEvolved;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            EnsureFallbackSpeciesDatabase();
        }

        public void EnsurePrototypeRoster()
        {
            if (employees.Count > 0 || speciesDatabase == null || speciesDatabase.Length == 0) return;
            var roles = new[] { EmployeeRole.Guard, EmployeeRole.Cook, EmployeeRole.Server, EmployeeRole.Cleaner };
            for (int i = 0; i < roles.Length; i++)
            {
                var employee = new Employee(speciesDatabase[i % speciesDatabase.Length]);
                employee.role = roles[i];
                employees.Add(employee);
                OnEmployeeHired?.Invoke(employee);
            }
        }

        private void EnsureFallbackSpeciesDatabase()
        {
            if (speciesDatabase != null && speciesDatabase.Length > 0) return;
            var species = (Species[])Enum.GetValues(typeof(Species));
            speciesDatabase = new SpeciesData[species.Length];
            for (int i = 0; i < species.Length; i++)
            {
                speciesDatabase[i] = ScriptableObject.CreateInstance<SpeciesData>();
                speciesDatabase[i].species = species[i];
                speciesDatabase[i].displayName = species[i].ToString();
                speciesDatabase[i].baseCooking = 5;
                speciesDatabase[i].baseServing = 5;
                speciesDatabase[i].baseCombat = 5;
                speciesDatabase[i].baseCleaning = 5;
            }
            speciesDatabase[(int)Species.Rabbit].evolvesTo = EvolvedSpecies.AustralianRabbit;
            speciesDatabase[(int)Species.Rabbit].evolveLevel = 20;
            speciesDatabase[(int)Species.Kiwi].evolvesTo = EvolvedSpecies.Ostrich;
            speciesDatabase[(int)Species.Kiwi].evolveLevel = 20;
            speciesDatabase[(int)Species.BabyPig].evolvesTo = EvolvedSpecies.Boar;
            speciesDatabase[(int)Species.BabyPig].evolveLevel = 20;
            speciesDatabase[(int)Species.Monkey].evolvesTo = EvolvedSpecies.Chimpanzee;
            speciesDatabase[(int)Species.Monkey].evolvesTo2 = EvolvedSpecies.Gorilla;
            speciesDatabase[(int)Species.Monkey].evolveLevel = 20;
            speciesDatabase[(int)Species.Monkey].evolveLevel2 = 40;
        }

        public int MaxEmployees
        {
            get
            {
                if (employees.Count == 0) return 3;
                float avgLevel = (float)employees.Average(e => e.level);
                if (avgLevel >= 31) return 8;
                if (avgLevel >= 21) return 6;
                if (avgLevel >= 11) return 5;
                return 3;
            }
        }

        public Employee HireRandom(int cost)
        {
            if (employees.Count >= MaxEmployees) return null;

            var gm = GameManager.Instance;
            if (gm == null || gm.Gold < cost) return null;

            gm.SpendGold(cost);

            SpeciesData data = speciesDatabase[UnityEngine.Random.Range(0, speciesDatabase.Length)];
            var emp = new Employee(data);
            employees.Add(emp);
            OnEmployeeHired?.Invoke(emp);
            return emp;
        }

        public bool Fire(int employeeId)
        {
            int idx = employees.FindIndex(e => e.id == employeeId);
            if (idx < 0) return false;
            Employee removed = employees[idx];
            employees.RemoveAt(idx);
            OnEmployeeFired?.Invoke(removed);
            return true;
        }

        public void AssignRole(int employeeId, EmployeeRole role)
        {
            Employee emp = employees.Find(e => e.id == employeeId);
            if (emp != null) emp.role = role;
        }

        public List<Employee> GetByRole(EmployeeRole role)
        {
            return employees.Where(e => e.role == role).ToList();
        }

        public void ProcessEndOfDay()
        {
            foreach (Employee emp in employees)
            {
                int oldLevel = emp.level;

                if (emp.role == EmployeeRole.Rest)
                    emp.ReduceStress(20);
                else
                    emp.ReduceStress(5);

                emp.hp = emp.maxHp;
                emp.sp = emp.maxSp;

                if (emp.level > oldLevel)
                    OnEmployeeLevelUp?.Invoke(emp);

                TryEvolve(emp);
            }
        }

        public void GiveExpToRole(EmployeeRole role, int amount)
        {
            foreach (Employee emp in GetByRole(role))
            {
                int oldLevel = emp.level;
                emp.GainExp(amount);
                if (emp.level > oldLevel)
                    OnEmployeeLevelUp?.Invoke(emp);
            }
        }

        private void TryEvolve(Employee emp)
        {
            SpeciesData data = FindSpeciesData(emp.species);
            if (data == null) return;
            if (!emp.CanEvolve(data)) return;

            emp.Evolve(data);
            OnEmployeeEvolved?.Invoke(emp);
        }

        private SpeciesData FindSpeciesData(Species species)
        {
            foreach (SpeciesData d in speciesDatabase)
            {
                if (d.species == species) return d;
            }
            return null;
        }

        public List<BattleCharacter> GetGuardsForBattle()
        {
            List<Employee> guards = GetByRole(EmployeeRole.Guard);
            var result = new List<BattleCharacter>();

            for (int i = 0; i < Mathf.Min(guards.Count, 3); i++)
            {
                Employee g = guards[i];
                var skills = new List<BattleSkill>
                {
                    new BattleSkill("기본 공격", 0, 1.0f, false, g.element, true),
                    new BattleSkill(g.displayName + " 고유기", 3, 1.8f, false, g.element, false),
                };
                result.Add(BattleCharacter.FromEmployee(
                    g.displayName, true, g.element,
                    g.maxHp, g.maxSp, g.attack, g.defense, g.agility,
                    g.combat, skills
                ));
            }

            return result;
        }

        public void ApplyBattleExp(List<BattleCharacter> survivors, int stage)
        {
            int expReward = stage * 10;
            foreach (BattleCharacter bc in survivors)
            {
                Employee emp = employees.Find(e => bc.characterName != null && bc.characterName.Contains(e.displayName));
                if (emp == null) continue;
                int oldLevel = emp.level;
                emp.GainExp(expReward);
                if (emp.level > oldLevel)
                    OnEmployeeLevelUp?.Invoke(emp);
            }
        }
    }
}
