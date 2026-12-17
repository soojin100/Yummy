namespace RainbowBridge
{
    public enum Species
    {
        Hamster, Cat, Dog, Ferret, Otter, RedPanda, SugarGlider,
        Rabbit, Frog, Kiwi, BabyPig, Monkey, BetaFish
    }

    public enum EvolvedSpecies
    {
        None,
        AustralianRabbit, // 한국 토끼 → 호주 토끼
        Ostrich,   // Kiwi →
        Boar,      // BabyPig →
        Chimpanzee,// Monkey →
        Gorilla    // Chimpanzee →
    }

    public enum EmployeeRole
    {
        Cook, Server, Cleaner, Cashier, Guard, Rest
    }

    public enum Element
    {
        Fire, Water, Earth, Wind, Lightning
    }

    public enum Personality
    {
        Diligent,   // 성실
        Easygoing,  // 느긋
        Active,     // 활발
        Timid,      // 소심
        Meticulous, // 꼼꼼
        Bold,       // 대범
        Sensitive,  // 예민
        Optimistic  // 낙천
    }

    public enum DayPhase
    {
        Morning, Wave1, Wave2, Wave3, Evening, Night
    }

    public enum BattleState
    {
        Idle, InProgress, Victory, Defeat
    }

    public static class ElementHelper
    {
        public static Element GetWeakness(Element elem)
        {
            return elem switch
            {
                Element.Fire => Element.Water,
                Element.Water => Element.Lightning,
                Element.Earth => Element.Wind,
                Element.Wind => Element.Fire,
                Element.Lightning => Element.Earth,
                _ => Element.Fire
            };
        }

        public static Element GetResistance(Element elem)
        {
            return elem switch
            {
                Element.Fire => Element.Earth,
                Element.Water => Element.Fire,
                Element.Earth => Element.Lightning,
                Element.Wind => Element.Water,
                Element.Lightning => Element.Wind,
                _ => Element.Fire
            };
        }
    }
}
