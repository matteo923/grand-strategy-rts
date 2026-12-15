namespace Game.Presentation.Infantry
{
    /// <summary>Genre d'un événement du fil (T-S6-05), vu du camp du joueur. Valeurs stables.</summary>
    public enum TacticalEventKind : byte
    {
        Contact = 0,
        EnemyKilled = 1,
        SoldierKilled = 2,
        SoldierWounded = 3,
        SquadPinned = 4,
        SquadBroken = 5,
    }
}
