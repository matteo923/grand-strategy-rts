namespace Game.Presentation.Units
{
    /// <summary>
    /// Pose affichée d'un soldat-capsule (T-S3-07) : longueur de la capsule (m), inclinaison depuis la verticale (rad ;
    /// π/2 = couché) et décalage vertical du pas (m, ≥ 0).
    /// </summary>
    public readonly struct SoldierPose
    {
        public readonly float HeightM;
        public readonly float TiltRad;
        public readonly float BobM;

        public SoldierPose(float heightM, float tiltRad, float bobM)
        {
            HeightM = heightM;
            TiltRad = tiltRad;
            BobM = bobM;
        }

        /// <summary>Mélange linéaire de <paramref name="a"/> (t = 0) à <paramref name="b"/> (t = 1).</summary>
        public static SoldierPose Lerp(in SoldierPose a, in SoldierPose b, float t) => new SoldierPose(
            a.HeightM + ((b.HeightM - a.HeightM) * t), a.TiltRad + ((b.TiltRad - a.TiltRad) * t), a.BobM + ((b.BobM - a.BobM) * t));
    }
}
