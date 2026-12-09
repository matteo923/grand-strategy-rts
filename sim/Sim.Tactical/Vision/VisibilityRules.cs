using System;
using Core.Data;
using Core.Math;
using Sim.Tactical.Props;
using Sim.Tactical.Units;

namespace Sim.Tactical.Vision
{
    /// <summary>
    /// Règles de visibilité et de brouillard (T-S4-02), lues dans <c>data/base/units/visibility.json</c> (schéma
    /// <c>data/schemas/visibility.schema.json</c>) : hauteurs d'œil par posture, vitesse de repérage par distance
    /// (interpolée, nulle au dernier point = portée maximale), multiplicateurs de couverture, de mouvement, de tir et de
    /// météo, maintien de la visibilité, baisse d'une jauge sans vue, grille et portée du brouillard. Immuable.
    /// </summary>
    public sealed class VisibilityRules
    {
        private static readonly string[] Keys =
        {
            "update_ticks", "eye_height_m", "spot_rate", "cover", "target_moving", "target_firing", "observer_moving",
            "weather", "visible_hold_s", "gauge_decay_per_s", "fog_cell_m", "fog_radius_m", "fog_update_ticks", "certainty",
            "sources",
        };

        private static readonly Fix MaxFactor = (Fix)10;

        private readonly Fix[] _eye;
        private readonly Fix[] _ranges;
        private readonly Fix[] _rates;
        private readonly Fix[] _cover;
        private readonly string[] _weatherIds;
        private readonly Fix[] _weather;

        private VisibilityRules(JsonValue root)
        {
            for (int i = 0; i < root.Count; i++)
            {
                if (Array.IndexOf(Keys, root.NameAt(i)) < 0)
                {
                    throw root.ValueAt(i).Error($"clé « {root.NameAt(i)} » inconnue");
                }
            }
            UpdateTicks = Integer(root, "update_ticks", 1, 20);
            JsonValue eye = root.Get("eye_height_m");
            _eye = new[]
            {
                Number(eye, "standing", Fix.FromRatio(1, 10), (Fix)3), Number(eye, "crouched", Fix.FromRatio(1, 10), (Fix)3),
                Number(eye, "prone", Fix.FromRatio(1, 10), (Fix)3),
            };
            JsonValue curve = root.Get("spot_rate");
            if (curve.Count < 2)
            {
                throw curve.Error("au moins deux points attendus");
            }
            _ranges = new Fix[curve.Count];
            _rates = new Fix[curve.Count];
            for (int i = 0; i < curve.Count; i++)
            {
                JsonValue range = curve[i].Get("range_m");
                _ranges[i] = Number(curve[i], "range_m", Fix.Zero, (Fix)2000);
                if (i == 0 ? _ranges[0] != Fix.Zero : _ranges[i] <= _ranges[i - 1])
                {
                    throw range.Error("distances attendues croissantes strictement, la première à 0 m");
                }
                _rates[i] = Number(curve[i], "per_s", Fix.Zero, (Fix)100);
            }
            if (_rates[_rates.Length - 1] != Fix.Zero)
            {
                throw curve[curve.Count - 1].Error("le dernier point (portée maximale) doit avoir une vitesse nulle");
            }
            JsonValue cover = root.Get("cover");
            _cover = new[] { Number(cover, "none", Fix.Zero, MaxFactor), Number(cover, "light", Fix.Zero, MaxFactor), Number(cover, "heavy", Fix.Zero, MaxFactor) };
            TargetMoving = Number(root, "target_moving", Fix.Zero, MaxFactor);
            TargetFiring = Number(root, "target_firing", Fix.Zero, MaxFactor);
            ObserverMoving = Number(root, "observer_moving", Fix.Zero, MaxFactor);
            JsonValue weather = root.Get("weather");
            if (weather.Count == 0)
            {
                throw weather.Error("au moins une météo attendue");
            }
            _weatherIds = new string[weather.Count];
            _weather = new Fix[weather.Count];
            for (int i = 0; i < weather.Count; i++)
            {
                _weatherIds[i] = weather[i].Get("id").AsString();
                _weather[i] = Number(weather[i], "factor", Fix.Zero, MaxFactor);
            }
            HoldTicks = (int)(Number(root, "visible_hold_s", Fix.Zero, (Fix)60) * (Fix)SoldierMovement.TicksPerSecond);
            GaugeDecay = Number(root, "gauge_decay_per_s", Fix.Zero, MaxFactor);
            FogCellSize = Integer(root, "fog_cell_m", 1, 8);
            FogRadius = Integer(root, "fog_radius_m", 2, 1000);
            FogUpdateTicks = Integer(root, "fog_update_ticks", 1, 100);
        }

        /// <summary>Jauges et lignes de vue recalculées tous les <see cref="UpdateTicks"/> ticks.</summary>
        public int UpdateTicks { get; }

        /// <summary>Distance au-delà de laquelle la vitesse de repérage est nulle, en m.</summary>
        public Fix MaxRange => _ranges[_ranges.Length - 1];

        public Fix TargetMoving { get; }

        public Fix TargetFiring { get; }

        public Fix ObserverMoving { get; }

        public int WeatherCount => _weather.Length;

        /// <summary>Durée de visibilité après la perte de la ligne de vue, en ticks.</summary>
        public int HoldTicks { get; }

        /// <summary>Baisse par seconde d'une jauge non pleine sans ligne de vue.</summary>
        public Fix GaugeDecay { get; }

        /// <summary>Côté d'une cellule du brouillard, en m (cellules de la carte).</summary>
        public int FogCellSize { get; }

        /// <summary>Portée de la vue dans le brouillard, en m.</summary>
        public int FogRadius { get; }

        public int FogUpdateTicks { get; }

        /// <summary>Hauteur de l'œil (et du point visé) au-dessus du sol, en m.</summary>
        public Fix EyeHeight(Posture posture) => _eye[(int)posture];

        public Fix CoverFactor(CoverLevel cover) => _cover[(int)cover];

        public Fix WeatherFactor(int weather) => _weather[weather];

        /// <summary>Rang de la météo d'identifiant <paramref name="id"/>, ou −1.</summary>
        public int WeatherIndexOf(string id) => Array.IndexOf(_weatherIds, id);

        /// <summary>Vitesse de repérage (jauge par seconde) à <paramref name="distanceM"/>, interpolée ; nulle au-delà de la portée.</summary>
        public Fix SpotRate(Fix distanceM)
        {
            for (int i = 1; i < _ranges.Length; i++)
            {
                if (distanceM <= _ranges[i])
                {
                    Fix t = (distanceM - _ranges[i - 1]) / (_ranges[i] - _ranges[i - 1]);
                    return _rates[i - 1] + ((_rates[i] - _rates[i - 1]) * Fix.Max(Fix.Zero, t));
                }
            }
            return Fix.Zero;
        }

        /// <summary>Vitesse de repérage avec tous les multiplicateurs (cible : couverture, mouvement, tir ; observateur ; météo).</summary>
        public Fix Rate(Fix distanceM, CoverLevel cover, bool targetMoving, bool targetFiring, bool observerMoving, int weather)
        {
            Fix rate = SpotRate(distanceM) * _cover[(int)cover] * _weather[weather];
            if (targetMoving)
            {
                rate *= TargetMoving;
            }
            if (targetFiring)
            {
                rate *= TargetFiring;
            }
            if (observerMoving)
            {
                rate *= ObserverMoving;
            }
            return rate;
        }

        public static VisibilityRules Load(IJsonReader reader, string text, string source)
        {
            if (reader == null)
            {
                throw new ArgumentNullException(nameof(reader));
            }
            return new VisibilityRules(reader.Parse(text, source));
        }

        private static Fix Number(JsonValue parent, string key, Fix min, Fix max)
        {
            JsonValue node = parent.Get(key);
            Fix value = node.AsFix();
            if (value < min || value > max)
            {
                throw node.Error($"« {key} » vaut {value}, attendu entre {min} et {max}");
            }
            return value;
        }

        private static int Integer(JsonValue parent, string key, int min, int max)
        {
            JsonValue node = parent.Get(key);
            int value = node.AsInt();
            if (value < min || value > max)
            {
                throw node.Error($"{key} : entier entre {min} et {max} attendu");
            }
            return value;
        }
    }
}
