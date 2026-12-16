namespace Game.Presentation.Infantry
{
    /// <summary>Action d'un bouton de la barre d'ordres (T-S6-05) ; même effet que le raccourci clavier. Valeurs stables.</summary>
    public enum OrderAction : byte
    {
        FireArc = 0,
        Formation = 1,
        Hold = 2,
        Garrison = 3,
        Retreat = 4,
        Follow = 5,
        FireAtWill = 6,
        ReturnFire = 7,
        HoldFire = 8,
        CoverSector = 9,
        GroundFire = 10,
        Ambush = 11,
        TakeCover = 12,
    }
}
