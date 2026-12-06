using UnityEngine;

namespace Christmas.Core
{
    public enum Team : byte
    {
        None = 0,
        Red = 1,
        Blue = 2,
        Green = 3,
    }

    public static class TeamExtensions
    {
        public static readonly Color RedColor = new(0.92f, 0.22f, 0.24f);
        public static readonly Color BlueColor = new(0.2f, 0.48f, 1f);
        public static readonly Color GreenColor = new(0.2f, 0.78f, 0.36f);
        public static readonly Team[] SnowTeams = { Team.Red, Team.Blue, Team.Green };

        public static Color ToColor(this Team team) => team switch
        {
            Team.Red => RedColor,
            Team.Blue => BlueColor,
            Team.Green => GreenColor,
            _ => Color.gray,
        };

        static readonly LocalizedText RedName = new("Мышиное королевство", "Тышқан патшалығы", "Mouse Kingdom");
        static readonly LocalizedText BlueName = new("Гвардия Щелкунчика", "Жаңғақшақ гвардиясы", "Nutcracker Guard");
        static readonly LocalizedText GreenName = new("Лесная дружина", "Орман жасағы", "Forest Squad");
        static readonly LocalizedText NoneName = new("Без команды", "Командасыз", "No team");

        public static string DisplayName(this Team team) => team switch
        {
            Team.Red => RedName.ToString(),
            Team.Blue => BlueName.ToString(),
            Team.Green => GreenName.ToString(),
            _ => NoneName.ToString(),
        };

        public static Team Opponent(this Team team) => team switch
        {
            Team.Red => Team.Blue,
            Team.Blue => Team.Red,
            Team.Green => Team.Red,
            _ => Team.None,
        };

        public static int SnowIndex(this Team team) => team switch
        {
            Team.Red => 0,
            Team.Blue => 1,
            Team.Green => 2,
            _ => -1,
        };
    }
}
