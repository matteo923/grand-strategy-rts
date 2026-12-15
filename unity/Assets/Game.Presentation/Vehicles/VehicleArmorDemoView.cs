using System.IO;
using Core.Data;
using Core.Math;
using Game.Presentation.Infantry;
using Game.Presentation.Terrain;
using Sim.Tactical.Debug;
using Sim.Tactical.Vehicles;
using UnityEngine;

namespace Game.Presentation.Vehicles
{
    /// <summary>
    /// Aide visuelle du blindage dans la démo jouable (T-S5-09) : pose les véhicules de <c>data/base/render/armor_view.json</c>
    /// (Panzer IV contre T-70 et canon M-42) autour du centre de la carte, immobiles, en boîtes de coque et de tourelle aux
    /// couleurs de leur camp. F9 : mode d'affichage des épaisseurs (chaque face colorée selon son épaisseur nominale,
    /// <see cref="ArmorThicknessStyle.ColorOf"/>). Au survol d'un véhicule : jauge de chance de percer au-dessus de lui, tracé
    /// depuis le canon ennemi le plus proche et repère sur la face visée, par <see cref="Ballistics.EstimatePenetrationChance(ShellDefinition, FVec3, in ArmorHit, BallisticsRules)"/>
    /// avec le premier obus perforant ou à charge creuse du tireur. Lecture seule : aucune commande, aucun état de simulation
    /// modifié. S'ajoute seul à l'objet qui porte <see cref="SoldierDemoView"/> (aucune scène à recréer).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class VehicleArmorDemoView : MonoBehaviour
    {
        // Présentation, pas des valeurs de jeu.
        private const KeyCode ThicknessKey = KeyCode.F9;
        private const float RayMaxM = 3000f;
        private const int GridCellM = 16;
        private const float LineWidthM = 0.08f;
        private const float MarkerM = 0.35f;
        private static readonly Color CoreColor = new Color(0.18f, 0.18f, 0.18f);

        private ArmorThicknessStyle _style;
        private BallisticsRules _rules;
        private VehicleDefinition[] _defs;
        private VehicleGeometry[] _geos;
        private VehiclePose[] _poses;
        private ShellDefinition[] _shells; // obus de la jauge, null sans canon
        private VehicleGrid _grid;
        private float _mapWidth, _mapHeight;
        private bool _thickness;
        private Mesh _box;
        private Material _material;
        private MaterialPropertyBlock _block;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            SoldierDemoView demo = FindFirstObjectByType<SoldierDemoView>();
            if (demo != null && demo.GetComponent<VehicleArmorDemoView>() == null)
            {
                demo.gameObject.AddComponent<VehicleArmorDemoView>();
            }
        }

        private void Update()
        {
            if (_defs == null && !TryStart())
            {
                return;
            }
            if (Input.GetKeyDown(ThicknessKey))
            {
                _thickness = !_thickness;
            }
            for (int v = 0; v < _defs.Length; v++)
            {
                DrawVehicle(v);
            }
            Camera camera = Camera.main;
            if (camera != null)
            {
                DrawGauge(camera);
            }
        }

        private bool TryStart()
        {
            DebugOverlayView overlays = GetComponent<DebugOverlayView>();
            if (overlays == null || overlays.Scene == null)
            {
                return false; // carte pas encore générée
            }
            Sim.Tactical.Map.TacticalMap map = overlays.Scene.Map;
            string data = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "data"));
            var reader = new StrictJsonReader();
            string Read(params string[] parts) => File.ReadAllText(Path.Combine(data, Path.Combine(parts)));
            _style = ArmorThicknessStyle.Load(reader, Read("base", "render", "armor_view.json"), "armor_view.json");
            _rules = BallisticsRules.Load(reader, Read("base", "vehicles", "ballistics.json"), "ballistics.json");
            DataRegistry<VehicleDefinition> vehicles = VehicleDefinition.Load(reader, Read("base", "vehicles", "vehicles.json"), "vehicles.json");
            DataRegistry<VehicleGeometry> geometries = VehicleGeometry.Load(reader, Read("base", "vehicles", "vehicle_geometry.json"),
                "vehicle_geometry.json", vehicles);
            DataRegistry<ShellDefinition> shells = ShellDefinition.Load(reader, Read("base", "weapons", "shells.json"), "shells.json");

            int n = _style.DemoCount;
            _defs = new VehicleDefinition[n];
            _geos = new VehicleGeometry[n];
            _poses = new VehiclePose[n];
            _shells = new ShellDefinition[n];
            Fix maxRadius = Fix.Zero;
            for (int v = 0; v < n; v++)
            {
                _defs[v] = vehicles[vehicles.IndexOf(_style.DemoVehicle(v))];
                for (int g = 0; g < geometries.Count; g++)
                {
                    if (geometries[g].VehicleId == _defs[v].Id)
                    {
                        _geos[v] = geometries[g];
                    }
                }
                if (_geos[v] == null)
                {
                    throw new InvalidDataException("armor_view.json : pas de géométrie pour " + _defs[v].Id);
                }
                FVec2 at = new FVec2((Fix)(map.Width / 2), (Fix)(map.Height / 2)) + _style.DemoOffset(v);
                int cx = Mathf.Clamp((int)at.X, 0, map.Width - 1), cy = Mathf.Clamp((int)at.Y, 0, map.Height - 1);
                Fix yaw = _style.DemoYawDeg(v) * Fix.Pi / (Fix)180;
                _poses[v] = new VehiclePose(new FVec3(at.X, at.Y, Fix.FromRatio(map.GetHeight(cx, cy), 100)), yaw, Fix.Zero);
                _shells[v] = GaugeShell(_defs[v], shells);
                maxRadius = Fix.Max(maxRadius, _geos[v].BoundingRadius);
            }
            _grid = new VehicleGrid(n, (map.Width / GridCellM) + 1, (map.Height / GridCellM) + 1, (Fix)GridCellM, maxRadius);
            for (int v = 0; v < n; v++)
            {
                _grid.Add(v, new FVec2(_poses[v].Position.X, _poses[v].Position.Y), _geos[v].BoundingRadius);
            }
            _grid.Build();
            _mapWidth = map.Width;
            _mapHeight = map.Height;
            _box = SilhouetteMeshes.Box();
            _material = new Material(Shader.Find("GSR/Flat")) { enableInstancing = true };
            _block = new MaterialPropertyBlock();
            return true;
        }

        // Premier obus perforant ou à charge creuse du premier canon ; null sans canon.
        private static ShellDefinition GaugeShell(VehicleDefinition def, DataRegistry<ShellDefinition> shells)
        {
            for (int w = 0; w < def.Weapons.Count; w++)
            {
                VehicleWeapon weapon = def.Weapons[w];
                for (int a = 0; weapon.IsGun && a < weapon.AmmoCount; a++)
                {
                    ShellDefinition shell = shells[shells.IndexOf(weapon.AmmoShell(a))];
                    if (shell.Kind != ShellKind.HighExplosive)
                    {
                        return shell;
                    }
                }
            }
            return null;
        }

        private void DrawVehicle(int v)
        {
            DrawPart(v, VehiclePart.Hull, VehicleHitTest.HullBox(_geos[v], _poses[v]));
            if (_geos[v].HasTurret)
            {
                DrawPart(v, VehiclePart.Turret, VehicleHitTest.TurretBox(_geos[v], _poses[v]));
            }
        }

        // Boîte entière aux couleurs du camp ; en mode épaisseurs, noyau sombre et une plaque colorée par face visible.
        private void DrawPart(int v, VehiclePart part, in OrientedBox box)
        {
            Vector3 h = ToUnity(box.HalfSize);
            h = new Vector3(Mathf.Abs(h.x), Mathf.Abs(h.y), Mathf.Abs(h.z)); // demi-tailles : (x, hauteur, y)
            Vector3 center = ToUnity(box.Center);
            Quaternion rotation = Quaternion.Euler(0f, -Mathf.Atan2(ToFloat(box.Sin), ToFloat(box.Cos)) * Mathf.Rad2Deg, 0f);
            if (!_thickness)
            {
                DrawSlab(center, rotation, Vector3.zero, h * 2f, ToColor(_style.SideColor(_style.DemoSide(v))));
                return;
            }
            DrawSlab(center, rotation, Vector3.zero, h * 2f, CoreColor);
            float d = ToFloat(_style.FaceDepthM);
            Vector3 front = new Vector3(d, h.y * 2f, h.z * 2f), flank = new Vector3(h.x * 2f, h.y * 2f, d);
            DrawFace(v, part, ArmorSide.Front, center, rotation, new Vector3(h.x + (d / 2f), 0f, 0f), front);
            DrawFace(v, part, ArmorSide.Rear, center, rotation, new Vector3(-h.x - (d / 2f), 0f, 0f), front);
            DrawFace(v, part, ArmorSide.Side, center, rotation, new Vector3(0f, 0f, h.z + (d / 2f)), flank);
            DrawFace(v, part, ArmorSide.Side, center, rotation, new Vector3(0f, 0f, -h.z - (d / 2f)), flank);
            DrawFace(v, part, ArmorSide.Top, center, rotation, new Vector3(0f, h.y + (d / 2f), 0f), new Vector3(h.x * 2f, d, h.z * 2f));
        }

        private void DrawFace(int v, VehiclePart part, ArmorSide side, Vector3 center, Quaternion rotation, Vector3 offset, Vector3 size) =>
            DrawSlab(center, rotation, offset, size, ToColor(_style.ColorOf(_defs[v].Armor(part, side).ThicknessMm)));

        // Boîte de taille size (repère Unity local) centrée en center + rotation × offset.
        private void DrawSlab(Vector3 center, Quaternion rotation, Vector3 offset, Vector3 size, Color color)
        {
            Vector3 c = center + (rotation * offset) - (Vector3.up * (size.y / 2f)); // le maillage a sa base en y = 0
            _block.SetColor("_Color", color);
            Graphics.DrawMesh(_box, Matrix4x4.TRS(c, rotation, size), _material, 0, null, 0, _block);
        }

        // Survol : véhicule sous le curseur (grille de présélection), tireur ennemi le plus proche, face visée, jauge.
        private void DrawGauge(Camera camera)
        {
            Ray ray = camera.ScreenPointToRay(Input.mousePosition);
            if (!ClipToMap(ray, out Vector3 a, out Vector3 b)
                || !_grid.Raycast(ToSim(a), ToSim(b), -1, _defs, _geos, _poses, out int target, out ArmorHit under))
            {
                return;
            }
            int shooter = NearestEnemyGun(target);
            if (shooter < 0)
            {
                return;
            }
            OrientedBox gun = _geos[shooter].HasTurret ? VehicleHitTest.TurretBox(_geos[shooter], _poses[shooter])
                : VehicleHitTest.HullBox(_geos[shooter], _poses[shooter]);
            FVec3 muzzle = gun.Center;
            FVec3 dir = (under.Point - muzzle).Normalized();
            FVec3 beyond = under.Point + (dir * (_geos[target].BoundingRadius * (Fix)2));
            if (!VehicleHitTest.Raycast(_defs[target], _geos[target], _poses[target], muzzle, beyond, out ArmorHit hit))
            {
                return;
            }
            Fix estimate = Ballistics.EstimatePenetrationChance(_shells[shooter], muzzle, hit, _rules);
            float chance = ToFloat(estimate);
            Color color = ToColor(_style.GaugeColor(estimate));
            Vector3 from = ToUnity(muzzle), to = ToUnity(hit.Point), delta = to - from;
            DrawSlab((from + to) * 0.5f, Quaternion.LookRotation(delta), Vector3.zero, new Vector3(LineWidthM, LineWidthM, delta.magnitude), color);
            DrawSlab(to, Quaternion.identity, Vector3.zero, Vector3.one * MarkerM, color);

            OrientedBox hull = VehicleHitTest.HullBox(_geos[target], _poses[target]);
            float top = ToFloat(hull.Center.Z + hull.HalfSize.Z) + (_geos[target].HasTurret ? ToFloat(_geos[target].TurretSize.Z) : 0f);
            Vector3 p = new Vector3(ToFloat(hull.Center.X), top + ToFloat(_style.GaugeLiftM), ToFloat(hull.Center.Y));
            Quaternion facing = camera.transform.rotation;
            float length = ToFloat(_style.GaugeLengthM), height = ToFloat(_style.GaugeHeightM);
            Vector3 right = facing * Vector3.right, toward = facing * Vector3.back * 0.05f;
            DrawSlab(p, facing, Vector3.zero, new Vector3(length, height, 0.04f), ToColor(_style.GaugeEmptyColor));
            if (chance > 0f)
            {
                Vector3 filled = p + toward - (right * (length * (1f - chance) * 0.5f));
                DrawSlab(filled, facing, Vector3.zero, new Vector3(length * chance, height, 0.04f), color);
            }
        }

        private int NearestEnemyGun(int target)
        {
            int best = -1;
            Fix bestDistance = Fix.Zero;
            for (int v = 0; v < _defs.Length; v++)
            {
                if (_shells[v] == null || _style.DemoSide(v) == _style.DemoSide(target))
                {
                    continue;
                }
                Fix distance = FVec3.DistanceSquared(_poses[v].Position, _poses[target].Position);
                if (best < 0 || distance < bestDistance)
                {
                    best = v;
                    bestDistance = distance;
                }
            }
            return best;
        }

        // Morceau du rayon de la caméra au-dessus de la carte (x dans [0, largeur], z dans [0, hauteur]).
        private bool ClipToMap(Ray ray, out Vector3 a, out Vector3 b)
        {
            float t0 = 0f, t1 = RayMaxM;
            if (!Slab(ray.origin.x, ray.direction.x, _mapWidth, ref t0, ref t1) || !Slab(ray.origin.z, ray.direction.z, _mapHeight, ref t0, ref t1))
            {
                a = b = Vector3.zero;
                return false;
            }
            a = ray.GetPoint(t0);
            b = ray.GetPoint(t1);
            return true;
        }

        private static bool Slab(float origin, float direction, float max, ref float t0, ref float t1)
        {
            if (Mathf.Abs(direction) < 1e-6f)
            {
                return origin >= 0f && origin <= max;
            }
            float ta = -origin / direction, tb = (max - origin) / direction;
            t0 = Mathf.Max(t0, Mathf.Min(ta, tb));
            t1 = Mathf.Min(t1, Mathf.Max(ta, tb));
            return t0 < t1;
        }

        // Repères : simulation (x, y, z = hauteur) ↔ Unity (x, z, y = hauteur).
        private static Vector3 ToUnity(FVec3 p) => new Vector3(ToFloat(p.X), ToFloat(p.Z), ToFloat(p.Y));

        private static FVec3 ToSim(Vector3 p) => new FVec3(ToFix(p.x), ToFix(p.z), ToFix(p.y));

        private static float ToFloat(Fix f) => f.Raw / 4294967296f;

        private static Fix ToFix(float f) => Fix.FromRaw((long)(f * 4294967296.0));

        private static Color ToColor(int rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f);
    }
}
