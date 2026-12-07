namespace Game.Presentation.Units
{
    /// <summary>
    /// État d'animation d'un soldat (T-S3-07), déduit de l'état de simulation (<c>SoldierState</c>), de la posture et de
    /// l'allure par <see cref="SoldierAnimator.Classify"/>. Présentation seulement : jamais dans le hash ni le snapshot.
    /// </summary>
    public enum SoldierAnimState : byte
    {
        Idle = 0,
        Walk = 1,
        Run = 2,
        CrouchIdle = 3,
        CrouchWalk = 4,
        ProneIdle = 5,
        Crawl = 6,
        Aim = 7,
        Fire = 8,
        Reload = 9,
        Wounded = 10,
        Dead = 11,
    }
}
