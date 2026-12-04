namespace Christmas.Heroes
{
    public enum HeroId : byte
    {
        Nutcracker,
        MouseKing,
        SnowMaiden,
        DedMoroz,
        ChristmasTree,
        Snowman,
    }

    public enum HeroRole : byte
    {
        Damage,
        Tank,
        Support,
    }

    public enum FireMode : byte
    {
        Hitscan,
        Projectile,
        Lobbed,
        Beam,
    }

    public enum StatusEffect : byte
    {
        None,
        Slow,
        Stun,
        Poison,
    }

    public enum AbilitySlot : byte
    {
        Ability1,
        Ability2,
        Ultimate,
    }
}
