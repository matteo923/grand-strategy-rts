using System.IO;
using Core.Data;
using Sim.Tactical.MapGen;
using Sim.Tactical.Props;
using UnityEngine;

namespace Game.Presentation.Terrain
{
    /// <summary>
    /// Démo du sprint S2 (T-S2-05) : génère une carte depuis un profil de région et une graine, lit le style du rendu
    /// dans <c>data/</c> et l'affiche par <see cref="TerrainView"/> avec une vue d'ensemble fixe (la caméra RTS est
    /// T-S2-06). Les données sont lues dans le dossier <c>data/</c> du dépôt, à côté du projet Unity : éditeur et
    /// capture en mode batch seulement, le joueur construit n'embarque pas encore les données.
    /// </summary>
    [RequireComponent(typeof(TerrainView))]
    public sealed class TerrainDemo : MonoBehaviour
    {
        // Cadrage de la vue d'ensemble, en fractions du côté de la carte : présentation, pas une valeur de jeu.
        private const float ViewBack = 0.15f;
        private const float ViewHeight = 0.5f;
        private const float ViewTarget = 0.45f;
        private const float FarClip = 3f;

        [SerializeField] private string _profileId = "region_profile.hilly";
        [SerializeField] private long _seed = 1933;

        /// <summary>Carte affichée (après <see cref="Build"/>), partagée avec la bataille de démo (T-S3-07).</summary>
        public GeneratedMap Map { get; private set; }

        /// <summary>Profil et graine de la carte, avant <see cref="Build"/> (la démo tactique les lit dans <c>data/</c>).</summary>
        public void Configure(string profileId, long seed)
        {
            _profileId = profileId;
            _seed = seed;
        }

        private void Start()
        {
            if (!GetComponent<TerrainView>().IsReady)
            {
                Build(Camera.main, false);
            }
        }

        /// <summary>Génère la carte et lance son affichage ; <paramref name="wait"/> : maillages envoyés avant le retour.</summary>
        public void Build(Camera camera, bool wait)
        {
            var reader = new StrictJsonReader();
            DataRegistry<RegionProfile> profiles = RegionProfile.Load(reader, Read("base/map/region_profiles.json", out string p), p);
            TerrainStyle style = TerrainStyle.Load(reader, Read("base/render/terrain_style.json", out string s), s);
            DataRegistry<PropDefinition> props = PropDefinition.Load(reader, Read("base/props/props.json", out string d), d);
            GeneratedMap map = MapGenerator.Generate(profiles[profiles.IndexOf(_profileId)], unchecked((ulong)_seed));
            Map = map;
            if (camera != null)
            {
                Frame(camera, map);
            }
            GetComponent<TerrainView>().Show(map, style, props[props.IndexOf(style.TreePropId)].HeightCm, camera, wait);
            // T-S2-07 : calques de debug F1 à F8 sur la même carte.
            DebugOverlayView overlays = GetComponent<DebugOverlayView>();
            if (overlays == null) // comparaison Unity, pas « ?? » (objets détruits)
            {
                overlays = gameObject.AddComponent<DebugOverlayView>();
            }
            overlays.Bind(map, props, Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "data")));
        }

        private static void Frame(Camera camera, GeneratedMap map)
        {
            int w = map.Map.Width, h = map.Map.Height, side = Mathf.Max(w, h);
            float ground = map.Map.GetHeight(w / 2, h / 2) / 100f;
            camera.transform.position = new Vector3(w * 0.5f, ground + side * ViewHeight, -side * ViewBack);
            camera.transform.LookAt(new Vector3(w * 0.5f, ground, h * ViewTarget));
            camera.farClipPlane = side * FarClip;
        }

        private static string Read(string relative, out string path)
        {
            path = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "data", relative));
            return File.ReadAllText(path);
        }
    }
}
