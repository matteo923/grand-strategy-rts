namespace Core.Math
{
    /// <summary>Face d'entrée d'un segment dans une <see cref="OrientedBox"/>, en axes locaux (T-S5-02). Valeurs stables.</summary>
    public enum BoxFace
    {
        PositiveX,
        NegativeX,
        PositiveY,
        NegativeY,
        PositiveZ,
        NegativeZ,

        /// <summary>Le segment part de l'intérieur de la boîte : aucune face franchie à l'entrée.</summary>
        Inside,
    }
}
