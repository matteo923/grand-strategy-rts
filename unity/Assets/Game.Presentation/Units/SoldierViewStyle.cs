// T-S3-07 : réglages de la vue des soldats et disposition de la démo, lus dans data/base/render/soldier_view.json (schéma
// data/schemas/soldier_view.schema.json). Aucune valeur par défaut dans le code : un champ absent est une erreur
// « fichier:ligne:colonne ». Flottants pour la présentation ; ce qui part dans la simulation (placement) reste en Fix.
using Core.Data;
using Core.Math;

namespace Game.Presentation.Units
{
    public sealed class SoldierViewStyle
    {
        public const string DefaultId = "render.soldier_view.default";

        /// <summary>Chemin relatif à la racine des données (<c>data/</c>).</summary>
        public const string DataPath = "base/render/soldier_view.json";

        private const double FixOne = 4294967296.0; // 2^32 : Fix est un Q32.32
        private const float CmPerM = 100f;
        private const float DegToRad = 0.017453292f;

        public float RadiusM;
        public float StandingM;
        public float CrouchedM;
        public float WoundedTiltRad;
        public float CrossfadeSeconds;
        public float WalkBobM;
        public float WalkStepsPerSecond;
        public float RunBobM;
        public float RunStepsPerSecond;
        public float CrawlBobM;
        public float CrawlStepsPerSecond;

        /// <summary>Déplacement d'un tick (m) au-delà duquel la vue saute au lieu d'interpoler.</summary>
        public float SnapDistanceM;

        /// <summary>Ticks joués au plus par image (<c>SimRunner.Advance</c>).</summary>
        public int MaxTicksPerFrame;

        public string DemoProfile = "";
        public ulong DemoSeed;
        public int DemoSquads;
        public string[] DemoSquadRoles = System.Array.Empty<string>();
        public Fix DemoSpacing;
        public Fix DemoSquadGap;
        public int DemoHitPoints;

        /// <summary>Lit l'entrée <paramref name="id"/> d'un document <c>{"entries": [...]}</c>.</summary>
        public static SoldierViewStyle Load(JsonValue document, string id)
        {
            JsonValue entries = document.Get("entries");
            for (int i = 0; i < entries.Count; i++)
            {
                JsonValue e = entries[i];
                if (e.Get("id").AsString() != id)
                {
                    continue;
                }

                var s = new SoldierViewStyle
                {
                    RadiusM = e.Get("radius_cm").AsInt() / CmPerM,
                    StandingM = e.Get("standing_cm").AsInt() / CmPerM,
                    CrouchedM = e.Get("crouched_cm").AsInt() / CmPerM,
                    WoundedTiltRad = e.Get("wounded_tilt_deg").AsInt() * DegToRad,
                    CrossfadeSeconds = Number(e, "crossfade_s"),
                    SnapDistanceM = Number(e, "snap_distance_m"),
                    MaxTicksPerFrame = e.Get("max_ticks_per_frame").AsInt(),
                };
                JsonValue bob = e.Get("bob");
                bool walk = false, run = false, crawl = false;
                for (int b = 0; b < bob.Count; b++)
                {
                    JsonValue g = bob[b];
                    float height = g.Get("height_cm").AsInt() / CmPerM;
                    float steps = Number(g, "steps_per_s");
                    switch (g.Get("gait").AsString())
                    {
                        case "walk":
                            (s.WalkBobM, s.WalkStepsPerSecond, walk) = (height, steps, true);
                            break;
                        case "run":
                            (s.RunBobM, s.RunStepsPerSecond, run) = (height, steps, true);
                            break;
                        default:
                            (s.CrawlBobM, s.CrawlStepsPerSecond, crawl) = (height, steps, true);
                            break;
                    }
                }
                if (!walk || !run || !crawl)
                {
                    throw bob.Error("balancement attendu pour walk, run et crawl");
                }

                JsonValue demo = e.Get("demo");
                JsonValue roles = demo.Get("squad_roles");
                s.DemoSquadRoles = new string[roles.Count];
                for (int r = 0; r < roles.Count; r++)
                {
                    s.DemoSquadRoles[r] = roles[r].AsString();
                }
                s.DemoProfile = demo.Get("profile").AsString();
                s.DemoSeed = (ulong)demo.Get("seed").AsLong();
                s.DemoSquads = demo.Get("squads").AsInt();
                s.DemoSpacing = demo.Get("spacing_m").AsFix();
                s.DemoSquadGap = demo.Get("squad_gap_m").AsFix();
                s.DemoHitPoints = demo.Get("hit_points").AsInt();
                return s;
            }

            throw document.Error($"vue des soldats « {id} » absente");
        }

        private static float Number(JsonValue entry, string name) => (float)(entry.Get(name).AsFix().Raw / FixOne);
    }
}
