using UnityEngine;

namespace RainbowBridge
{
    [CreateAssetMenu(fileName = "NewSpecies", menuName = "RainbowBridge/Species Data")]
    public class SpeciesData : ScriptableObject
    {
        public Species species;
        public string displayName;

        [Header("기본 재능치")]
        public int baseCooking = 5;
        public int baseServing = 5;
        public int baseCombat = 5;
        public int baseCleaning = 5;

        [Header("진화")]
        public EvolvedSpecies evolvesTo = EvolvedSpecies.None;
        public int evolveLevel = 20;
        public string evolvedDisplayName;
        public float evolvedStatMultiplier = 1.5f;

        [Header("2차 진화 (원숭이 전용)")]
        public EvolvedSpecies evolvesTo2 = EvolvedSpecies.None;
        public int evolveLevel2 = 40;
        public string evolved2DisplayName;
        public float evolved2StatMultiplier = 1.8f;
    }
}
