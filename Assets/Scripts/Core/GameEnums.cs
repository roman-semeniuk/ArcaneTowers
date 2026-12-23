namespace ArcaneTowers.Core
{
    public enum Team
    {
        Player,
        Enemy
    }

    public enum Lane
    {
        Left,
        Right
    }

    public enum CardType
    {
        Troop,
        Spell
    }

    public enum SpellKind
    {
        DamageAoE,
        HealAoE
    }

    public enum MatchState
    {
        WaitingToStart,
        Playing,
        Finished
    }

    public enum MatchResult
    {
        Victory,
        Defeat,
        Draw
    }

    public enum AIDifficulty
    {
        Easy,
        Smart
    }

    public enum UnitRole
    {
        Light,
        Melee,
        Tank
    }
}
