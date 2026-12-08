using Core.Data;
using Game.Presentation.Terrain;

namespace Game.Presentation.Infantry
{
    /// <summary>
    /// Réglages de <c>data/base/render/soldier_animation.json</c> (T-S3-07) : machine d'états d'animation et interpolation
    /// de la vue des soldats. Présentation seulement ; sans <c>UnityEngine</c>, compilé aussi par <c>tests/unit</c>.
    /// Les bornes sont vérifiées par le schéma ; ici, les clés absentes et l'ordre des hauteurs.
    /// </summary>
    public sealed class SoldierAnimationSettings
    {
        private SoldierAnimationSettings(JsonValue root)
        {
            StopGraceSeconds = Number(root, "stop_grace_seconds");
            BlendSeconds = Number(root, "blend_seconds");
            DeathSeconds = Number(root, "death_seconds");
            WalkStrideM = Number(root, "walk_stride_m");
            RunStrideM = Number(root, "run_stride_m");
            CrouchStrideM = Number(root, "crouch_stride_m");
            CrawlStrideM = Number(root, "crawl_stride_m");
            CrouchHeight = Number(root, "crouch_height");
            ProneHeight = Number(root, "prone_height");
            WalkBobM = Number(root, "walk_bob_m");
            RunBobM = Number(root, "run_bob_m");
            RunLeanDeg = Number(root, "run_lean_deg");
            SnapDistanceM = Number(root, "snap_distance_m");
            FacingMarkerM = Number(root, "facing_marker_m");
            JsonValue dead = root.Get("dead_color");
            if (dead.Count != 3)
            {
                throw dead.Error("couleur : trois entiers [r, v, b] attendus");
            }
            DeadColor = new RgbColor((byte)dead[0].AsInt(), (byte)dead[1].AsInt(), (byte)dead[2].AsInt());
            if (BlendSeconds <= 0f || DeathSeconds <= 0f || WalkStrideM <= 0f || RunStrideM <= 0f || CrouchStrideM <= 0f
                || CrawlStrideM <= 0f || SnapDistanceM <= 0f)
            {
                throw root.Error("durées, foulées et distance de téléportation doivent être positives");
            }
            if (!(ProneHeight <= CrouchHeight && CrouchHeight <= 1f && ProneHeight > 0f))
            {
                throw root.Error("hauteurs attendues : 0 < couché ≤ accroupi ≤ 1");
            }
        }

        public float StopGraceSeconds { get; }

        public float BlendSeconds { get; }

        public float DeathSeconds { get; }

        public float WalkStrideM { get; }

        public float RunStrideM { get; }

        public float CrouchStrideM { get; }

        public float CrawlStrideM { get; }

        /// <summary>Hauteur accroupi, fraction de la hauteur debout.</summary>
        public float CrouchHeight { get; }

        /// <summary>Hauteur couché, fraction de la hauteur debout.</summary>
        public float ProneHeight { get; }

        public float WalkBobM { get; }

        public float RunBobM { get; }

        public float RunLeanDeg { get; }

        public float SnapDistanceM { get; }

        public float FacingMarkerM { get; }

        public RgbColor DeadColor { get; }

        public static SoldierAnimationSettings Load(IJsonReader reader, string text, string source) =>
            new SoldierAnimationSettings(reader.Parse(text, source));

        private static float Number(JsonValue root, string key) => root.Get(key).AsFix().Raw / 4294967296f;
    }
}
