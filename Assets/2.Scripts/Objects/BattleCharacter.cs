using System.Collections.Generic;

namespace RainbowBridge
{
    [System.Serializable]
    public class BattleSkill
    {
        public string skillName;
        public int spCost;
        public float damageMultiplier = 1f;
        public bool isMultiTarget;
        public Element skillElement;
        public bool useCharacterElement = true;

        public BattleSkill() { }

        public BattleSkill(string name, int cost, float mult, bool multi, Element elem, bool useCharElem)
        {
            skillName = name;
            spCost = cost;
            damageMultiplier = mult;
            isMultiTarget = multi;
            skillElement = elem;
            useCharacterElement = useCharElem;
        }
    }

    [System.Serializable]
    public class BattleCharacter
    {
        public string characterName;
        public bool isAlly;
        public bool isGuard;

        public Element element;
        public Element weakness;
        public Element resistance;

        public int currentHp;
        public int maxHp;
        public int currentSp;
        public int maxSp;
        public int attack;
        public int defense;
        public int agility;
        public int talentCombat;

        public bool alive = true;
        public bool extraTurnUsedThisTurn;

        public List<BattleSkill> skills = new List<BattleSkill>();

        public int listIndex;

        public void TakeDamage(int damage)
        {
            currentHp -= damage;
            if (currentHp <= 0)
            {
                currentHp = 0;
                alive = false;
            }
        }

        public void Heal(int amount)
        {
            if (!alive) return;
            currentHp = System.Math.Min(currentHp + amount, maxHp);
        }

        public void RegenerateSp()
        {
            if (!alive) return;
            currentSp = System.Math.Min(currentSp + 1, maxSp);
        }

        public void ResetTurnFlags()
        {
            extraTurnUsedThisTurn = false;
        }

        public bool CanUseSkill(int skillIndex)
        {
            if (skillIndex < 0 || skillIndex >= skills.Count) return false;
            return currentSp >= skills[skillIndex].spCost;
        }

        public Element GetAttackElement(BattleSkill skill)
        {
            return skill.useCharacterElement ? element : skill.skillElement;
        }

        public static BattleCharacter FromEmployee(string name, bool guard, Element elem,
            int hp, int sp, int atk, int def, int agi, int talent, List<BattleSkill> skillList)
        {
            return new BattleCharacter
            {
                characterName = name,
                isAlly = true,
                isGuard = guard,
                element = elem,
                weakness = ElementHelper.GetWeakness(elem),
                resistance = ElementHelper.GetResistance(elem),
                currentHp = hp,
                maxHp = hp,
                currentSp = sp,
                maxSp = sp,
                attack = atk,
                defense = def,
                agility = agi,
                talentCombat = talent,
                alive = true,
                skills = skillList ?? new List<BattleSkill>()
            };
        }
    }
}
