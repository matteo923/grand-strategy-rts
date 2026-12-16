namespace Game.Presentation.Controls
{
    /// <summary>Issue d'un remappage (T-S6-08) : appliqué ou refusé (touche réservée), et l'emplacement auquel la touche a été retirée.</summary>
    public readonly struct RebindResult
    {
        public RebindResult(bool applied, int displaced, int displacedSlot)
        {
            Applied = applied;
            Displaced = displaced;
            DisplacedSlot = displacedSlot;
        }

        public static RebindResult Refused => new RebindResult(false, -1, -1);

        public bool Applied { get; }

        /// <summary>Indice de l'action qui a perdu la touche, -1 si aucune.</summary>
        public int Displaced { get; }

        public int DisplacedSlot { get; }
    }
}
