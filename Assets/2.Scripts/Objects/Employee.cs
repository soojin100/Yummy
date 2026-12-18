using System;
using UnityEngine;

namespace RainbowBridge
{
    [Serializable]
    public class Employee
    {
        private static int s_NextId = 1;

        public int id;
        public string displayName;
        public Species species;
        public EvolvedSpecies evolvedForm;
        public EmployeeRole role;
        public Personality personality;
        public Element element;

        public int level;
        public int exp;
        public int rank;
        public int starGrade;

        [Range(0, 100)] public int stress;
        [Range(0, 100)] public int favorability;

        public int cooking;
        public int serving;
        public int combat;
        public int cleaning;

        public int hp;
        public int maxHp;
        public int sp;
        public int maxSp;
        public int attack;
        public int defense;
        public int agility;

        public Employee(SpeciesData data)
        {
            id = s_NextId++;
            species = data.species;
            displayName = data.displayName + "#" + id;
            evolvedForm = EvolvedSpecies.None;
            role = EmployeeRole.Rest;
            personality = (Personality)UnityEngine.Random.Range(0, Enum.GetValues(typeof(Personality)).Length);
            element = (Element)UnityEngine.Random.Range(0, Enum.GetValues(typeof(Element)).Length);

            level = 1;
            exp = 0;
            rank = 1;
            starGrade = UnityEngine.Random.Range(1, 4);

            stress = 0;
            favorability = 50;

            cooking = Mathf.Max(1, data.baseCooking + UnityEngine.Random.Range(-2, 3));
            serving = Mathf.Max(1, data.baseServing + UnityEngine.Random.Range(-2, 3));
            combat = Mathf.Max(1, data.baseCombat + UnityEngine.Random.Range(-2, 3));
            cleaning = Mathf.Max(1, data.baseCleaning + UnityEngine.Random.Range(-2, 3));

            maxHp = 50 + UnityEngine.Random.Range(0, 21) + combat * 2;
            hp = maxHp;
            maxSp = 10 + starGrade;
            sp = maxSp;
            attack = 8 + combat + UnityEngine.Random.Range(-1, 3);
            defense = 4 + UnityEngine.Random.Range(0, 4);
            agility = 5 + UnityEngine.Random.Range(1, 9);
        }

        public int ExpToNextLevel => level * 20;

        public void GainExp(int amount)
        {
            exp += amount;
            while (exp >= ExpToNextLevel)
            {
                exp -= ExpToNextLevel;
                LevelUp();
            }
        }

        public void AddStress(int amount)
        {
            stress = Mathf.Clamp(stress + amount, 0, 100);
        }

        public void ReduceStress(int amount)
        {
            stress = Mathf.Clamp(stress - amount, 0, 100);
        }

        public float GetEfficiency()
        {
            int talentForRole = role switch
            {
                EmployeeRole.Cook => cooking,
                EmployeeRole.Server => serving,
                EmployeeRole.Cleaner => cleaning,
                EmployeeRole.Cashier => Mathf.Max(serving, cooking),
                EmployeeRole.Guard => combat,
                EmployeeRole.Rest => 0,
                _ => 0
            };

            float stressPenalty = 1f - stress / 200f;
            return talentForRole * stressPenalty;
        }

        private void LevelUp()
        {
            level++;
            maxHp += 5;
            hp = maxHp;
            maxSp += (level % 5 == 0) ? 1 : 0;
            sp = maxSp;
            attack += 1;
            defense += (level % 2 == 0) ? 1 : 0;
            agility += (level % 3 == 0) ? 1 : 0;

            if (level % 5 == 0)
            {
                cooking += 1;
                serving += 1;
                combat += 1;
                cleaning += 1;
            }
        }

        public bool CanEvolve(SpeciesData data)
        {
            if (evolvedForm == EvolvedSpecies.None)
                return data.evolvesTo != EvolvedSpecies.None && level >= data.evolveLevel;

            if (data.evolvesTo2 != EvolvedSpecies.None && evolvedForm == data.evolvesTo)
                return level >= data.evolveLevel2;

            return false;
        }

        public void Evolve(SpeciesData data)
        {
            if (evolvedForm == EvolvedSpecies.None && data.evolvesTo != EvolvedSpecies.None && level >= data.evolveLevel)
            {
                evolvedForm = data.evolvesTo;
                displayName = data.evolvedDisplayName + "#" + id;
                ApplyStatMultiplier(data.evolvedStatMultiplier);
            }
            else if (data.evolvesTo2 != EvolvedSpecies.None && evolvedForm == data.evolvesTo && level >= data.evolveLevel2)
            {
                evolvedForm = data.evolvesTo2;
                displayName = data.evolved2DisplayName + "#" + id;
                ApplyStatMultiplier(data.evolved2StatMultiplier / data.evolvedStatMultiplier);
            }
        }

        private void ApplyStatMultiplier(float mult)
        {
            cooking = Mathf.RoundToInt(cooking * mult);
            serving = Mathf.RoundToInt(serving * mult);
            combat = Mathf.RoundToInt(combat * mult);
            cleaning = Mathf.RoundToInt(cleaning * mult);
            maxHp = Mathf.RoundToInt(maxHp * mult);
            hp = maxHp;
            attack = Mathf.RoundToInt(attack * mult);
            defense = Mathf.RoundToInt(defense * mult);
        }
    }
}
