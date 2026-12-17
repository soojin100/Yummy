namespace RainbowBridge
{
    public enum UIName { Main, Cooking, Employees, Battle, Merge, Log }
    public enum TableName { Recipe, Species, Customer, Machine, Battle }

    public static class DefineHelper
    {
        public const int MaxBattleAllies = 3;
        public const int MinBattleEnemies = 4;
        public const int MaxBattleEnemies = 5;
        public const int PrototypeBattleStage = 1;
        public const string DefaultFontResource = "Arial";
        public const string ResourceTablePath = "Tables/";
        public const string ResourceUIPrefabPath = "UIs/";
    }
}
