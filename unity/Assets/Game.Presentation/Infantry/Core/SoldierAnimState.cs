namespace Game.Presentation.Infantry
{
    /// <summary>
    /// État d'animation d'un soldat (T-S3-07), choisi par <see cref="SoldierAnimator"/> à partir de l'état de simulation.
    /// <see cref="Dying"/> (chute) mène à <see cref="Dead"/>, définitif.
    /// </summary>
    public enum SoldierAnimState : byte
    {
        Idle = 0,
        Walk = 1,
        Run = 2,
        CrouchIdle = 3,
        CrouchMove = 4,
        ProneIdle = 5,
        Crawl = 6,
        Aim = 7,
        Fire = 8,
        Reload = 9,
        Wounded = 10,
        Dying = 11,
        Dead = 12,
    }
}
