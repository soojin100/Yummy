namespace RainbowBridge
{
    #region [씬]
    public enum SceneName
    {
        TitleScene,
        LoadingScene,
        RiceShopScene,
        RestaurantScene,
        CookingScene,
        MergeScene,
        BattleScene
    }
    #endregion

    #region [매니저]
    public enum UIName { Main, Cooking, Employees, Battle, Merge, Log }
    public enum TableName { Recipe, Species, Customer, Machine, Battle }
    #endregion

    #region [직원]
    public enum EmployeeType
    {
        None,
        Hamster, Cat, Dog, Rabbit, Ferret, Otter,
        RedPanda, SugarGlider, BettaFish, Frog, Kiwi, Piglet, Monkey
    }

    public enum EmployeeJob
    {
        Unassigned,
        Cook,
        Guard
    }

    public enum Species
    {
        Hamster, Cat, Dog, Ferret, Otter, RedPanda, SugarGlider,
        Rabbit, Frog, Kiwi, BabyPig, Monkey, BetaFish
    }

    public enum EvolvedSpecies
    {
        None,
        AustralianRabbit,
        Ostrich,
        Boar,
        Chimpanzee,
        Gorilla
    }

    public enum EmployeeRole
    {
        Cook, Server, Cleaner, Cashier, Guard, Rest
    }
    #endregion

    #region [게임]
    public enum Element
    {
        Fire, Water, Earth, Wind, Lightning
    }

    public enum Personality
    {
        Diligent, Easygoing, Active, Timid,
        Meticulous, Bold, Sensitive, Optimistic
    }

    public enum DayPhase
    {
        Morning, Wave1, Wave2, Wave3, Evening, Night
    }

    public enum BattleState
    {
        Idle, InProgress, Victory, Defeat
    }
    #endregion

    #region [헬퍼]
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

    public static class DefineHelper
    {
        public const int MaxBattleAllies = 3;
        public const int MinBattleEnemies = 4;
        public const int MaxBattleEnemies = 5;
        public const int PrototypeBattleStage = 1;

        public const string DefaultFontResource = "LegacyRuntime";
        public const string ResourceTablePath = "Tables/";
        public const string ResourceUIPrefabPath = "UIs/";
        public const string ResourcePrefabPath = "Prefabs/";
    }
    #endregion
}
