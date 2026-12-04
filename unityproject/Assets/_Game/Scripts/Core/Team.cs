namespace Christmas.Core
{
    public enum Team : byte
    {
        None = 0,
        Red = 1,
        Blue = 2,
    }

    public static class TeamExtensions
    {
        public static Team Opponent(this Team team) => team switch
        {
            Team.Red => Team.Blue,
            Team.Blue => Team.Red,
            _ => Team.None,
        };
    }
}
