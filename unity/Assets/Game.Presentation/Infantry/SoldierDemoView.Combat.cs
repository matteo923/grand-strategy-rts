using Core.Math;
using Sim.Tactical.Combat;
using Sim.Tactical.Props;
using UnityEngine;

namespace Game.Presentation.Infantry
{
    /// <summary>
    /// Démo jouable, partie tir (T-S4-03) : modes de tir au clavier et traceurs (T-S4-08 : jusqu'au point d'impact, éclairs de bouche, impacts ; icône d'escouade couleur de moral avec suppression et couverture, barre du rapport de force) ; repère de suppression au-dessus des têtes (T-S4-05) ; blessés, médecins et
    /// point d'évacuation (T-S4-06) ; plis de terrain de la couverture directionnelle
    /// (T-S4-04) en talus bas, perpendiculaires à leur normale (voir <see cref="SoldierDemoView"/>).
    /// </summary>
    public sealed partial class SoldierDemoView
    {
        private const int TracerTicks = 2; // présentation : durée d'un traceur
        private const float TracerWidth = 0.08f;
        private const float ChestHeight = 1.2f;
        private static readonly Color TracerColor = new Color(1f, 0.85f, 0.2f, 1f);
        private static readonly Color LightCoverColor = new Color(0.55f, 0.5f, 0.3f, 1f); // présentation : talus léger
        private static readonly Color HeavyCoverColor = new Color(0.4f, 0.3f, 0.15f, 1f); // présentation : talus lourd
        private static readonly Vector3 CoverSize = new Vector3(1.6f, 0.6f, 0.5f); // largeur, hauteur, épaisseur (m)
        private static readonly Color TenseColor = new Color(1f, 0.9f, 0.2f, 1f); // présentation : suppression (T-S4-05)
        private static readonly Color PinnedColor = new Color(1f, 0.5f, 0.1f, 1f);
        private static readonly Color PanicColor = new Color(0.9f, 0.1f, 0.1f, 1f);
        private static readonly Vector3 SuppressionMarker = new Vector3(0.35f, 0.35f, 0.35f);
        private const float MarkerHeight = 2.2f;
        private static readonly Color LightWoundColor = new Color(1f, 0.6f, 0.7f, 1f); // présentation : blessures (T-S4-06)
        private static readonly Color SevereWoundColor = new Color(0.8f, 0f, 0f, 1f);
        private static readonly Color StabilizedColor = new Color(0.2f, 0.8f, 0.3f, 1f);
        private static readonly Color MedicColor = Color.white;
        private static readonly Vector3 WoundMarker = new Vector3(0.9f, 0.08f, 0.9f); // tache au sol
        private static readonly Vector3 MedicArm = new Vector3(0.5f, 0.15f, 0.15f); // croix au-dessus de la tête
        private static readonly Vector3 EvacuationMarker = new Vector3(3f, 0.1f, 3f);
        private static readonly Color GrenadeColor = new Color(0.15f, 0.2f, 0.1f, 1f); // présentation : grenades (T-S4-07)
        private static readonly Color BlastColor = new Color(1f, 0.45f, 0.05f, 1f);
        private static readonly Vector3 GrenadeSize = new Vector3(0.3f, 0.3f, 0.3f);
        private const int BlastTicks = 6; // présentation : durée de l'éclair
        private const float BlastHeight = 0.4f;
        private const float HandHeight = 1.5f;

        // Présentation (T-S4-08) : éclairs de bouche, impacts, icônes d'escouade, barre du rapport de force.
        private const int FlashTicks = 1;
        private const int ImpactTicks = 4;
        private const float MuzzleReach = 0.7f; // m devant la poitrine
        private static readonly Vector3 FlashSize = new Vector3(0.35f, 0.35f, 0.5f);
        private static readonly Color FlashColor = new Color(1f, 0.95f, 0.6f, 1f);
        private static readonly Vector3 ImpactSize = new Vector3(0.3f, 0.3f, 0.3f);
        private static readonly Color HitColor = new Color(0.85f, 0.05f, 0.05f, 1f);
        private static readonly Color DirtColor = new Color(0.45f, 0.35f, 0.2f, 1f);
        private const float IconHeight = 3.2f;
        private const float IconGap = 0.35f;
        private static readonly Vector3 PlateSize = new Vector3(2.4f, 0.35f, 0.12f);
        private static readonly Color PlateBack = new Color(0.1f, 0.1f, 0.1f, 1f);
        private static readonly Color SteadyColor = new Color(0.2f, 0.8f, 0.25f, 1f);
        private static readonly Color ShakenColor = new Color(1f, 0.85f, 0.1f, 1f);
        private static readonly Color BrokenColor = new Color(0.9f, 0.1f, 0.1f, 1f);
        private static readonly Color SurrenderedColor = new Color(0.6f, 0.6f, 0.6f, 1f);
        private static readonly Vector3 SquadSuppressionIcon = new Vector3(0.45f, 0.45f, 0.15f);
        private static readonly Vector3 ShieldIcon = new Vector3(0.4f, 0.55f, 0.15f);
        private static readonly Color LightShieldColor = new Color(0.75f, 0.7f, 0.5f, 1f);
        private static readonly Color Side0Color = new Color(0.2f, 0.45f, 0.95f, 1f);
        private static readonly Color Side1Color = new Color(0.9f, 0.2f, 0.2f, 1f);
        private const float BalanceWidth = 0.4f; // part de la largeur d'écran
        private const float BalanceTopPx = 8f;
        private const float BalanceHeightPx = 10f;

        private CoverPoints _cover;
        private SquadReadout _readout;

        // T-S4-03 : modes de tir des sélectionnés (commandes au tick suivant) ; O = secteur vers le point du sol sous le curseur.
        private void HandleFireModeKeys()
        {
            FireMode mode;
            if (KeyDown(Act.AtWill)) // T-S6-08 : actions reconfigurables
            {
                mode = FireMode.FireAtWill;
            }
            else if (KeyDown(Act.ReturnFire))
            {
                mode = FireMode.ReturnFire;
            }
            else if (KeyDown(Act.HoldFire))
            {
                mode = FireMode.HoldFire;
            }
            else if (KeyDown(Act.Sector))
            {
                mode = FireMode.CoverSector;
            }
            else
            {
                return;
            }
            FVec2 sector = FVec2.Zero;
            Camera camera = Camera.main;
            if (mode == FireMode.CoverSector)
            {
                if (camera == null || !RaycastGround(camera.ScreenPointToRay(Input.mousePosition), out Vector3 hit))
                {
                    return;
                }
                sector = new FVec2(ToFix(hit.x), ToFix(hit.z));
            }
            long tick = _sim.CurrentTick; // T-S6-04 : tick courant
            for (int i = 0; i < _alive.Length; i++)
            {
                if (_selection.IsSelected(i))
                {
                    Send(FireControl.Order(tick, 0, _sequence++, _sim.Soldiers.UidOf(i), mode, sector));
                }
            }
        }

        // T-S4-04 : chaque pli de terrain (niveau courant), large face à sa normale : on voit de quel côté il protège.
        private void DrawCover()
        {
            for (int p = 0; p < _cover.Count; p++)
            {
                CoverLevel level = _cover.LevelOf(p);
                if (_cover.KindOf(p) != CoverKind.Terrain || level == CoverLevel.None)
                {
                    continue;
                }
                FVec2 at = _cover.PositionOf(p), n = _cover.NormalOf(p);
                Vector3 ground = Ground(ToFloat(at.X), ToFloat(at.Y)) + new Vector3(0f, CoverSize.y * 0.5f, 0f);
                Quaternion facing = Quaternion.LookRotation(new Vector3(ToFloat(n.X), 0f, ToFloat(n.Y)));
                DrawBox(Matrix4x4.TRS(ground, facing, new Vector3(CoverSize.x, CoverSize.y, CoverSize.z)),
                    level == CoverLevel.Heavy ? HeavyCoverColor : LightCoverColor);
            }
        }

        // T-S4-05 : un cube au-dessus de la tête des soldats supprimés : jaune tendu, orange cloué (couché), rouge panique.
        private void DrawSuppression(float alpha)
        {
            Morale morale = _sim.Fire.Morale;
            for (int i = 0; morale != null && i < _current.Length; i++)
            {
                SuppressionLevel level = morale.SuppressionLevelOf(i);
                if (level == SuppressionLevel.Calm)
                {
                    continue;
                }
                _view.Sample(i, alpha, out float x, out float y, out float z, out _);
                Color color = level == SuppressionLevel.Tense ? TenseColor : level == SuppressionLevel.Pinned ? PinnedColor : PanicColor;
                DrawBox(Matrix4x4.TRS(new Vector3(x, y + MarkerHeight, z), Quaternion.identity, SuppressionMarker), color);
            }
        }

        // T-S4-06 : tache au sol sous les blessés (rose léger, rouge grave, vert soigné), croix blanche au-dessus des médecins
        // (un trait vert vers le blessé soigné), carré vert à chaque point d'évacuation ; les évacués ne sont plus dessinés à part.
        private void DrawWounds(float alpha)
        {
            Casualties casualties = _sim.Fire.Casualties;
            if (casualties == null)
            {
                return;
            }
            for (int side = 0; side < 2; side++)
            {
                if (casualties.HasEvacuationPoint(side))
                {
                    FVec2 e = casualties.EvacuationPointOf(side);
                    DrawBox(Matrix4x4.TRS(Ground(ToFloat(e.X), ToFloat(e.Y)), Quaternion.identity, EvacuationMarker), StabilizedColor);
                }
            }
            for (int i = 0; i < _current.Length; i++)
            {
                if (_sim.Soldiers.IsDead(i))
                {
                    continue;
                }
                _view.Sample(i, alpha, out float x, out float y, out float z, out _);
                WoundStatus wound = casualties.WoundOf(i);
                if (wound != WoundStatus.None && wound != WoundStatus.Evacuated)
                {
                    Color color = wound == WoundStatus.Light ? LightWoundColor : wound == WoundStatus.Severe ? SevereWoundColor : StabilizedColor;
                    DrawBox(Matrix4x4.TRS(new Vector3(x, y + 0.05f, z), Quaternion.identity, WoundMarker), color);
                }
                if (!casualties.IsMedic(i))
                {
                    continue;
                }
                var head = new Vector3(x, y + MarkerHeight, z);
                DrawBox(Matrix4x4.TRS(head, Quaternion.identity, MedicArm), MedicColor);
                DrawBox(Matrix4x4.TRS(head, Quaternion.Euler(0f, 90f, 0f), MedicArm), MedicColor);
                int patient = casualties.PatientOf(i);
                if (patient >= 0)
                {
                    _view.Sample(patient, alpha, out float px, out float py, out float pz, out _);
                    DrawPath(new Vector3(x, y, z), new Vector3(px, py, pz), StabilizedColor);
                }
            }
        }

        // T-S4-07 : grenade en vol (cube sombre sur son arc, de la main au sol), puis éclair orange au sol de la taille du souffle.
        private void DrawGrenades(float alpha)
        {
            Grenades grenades = _sim.Fire.Grenades;
            long now = _sim.CurrentTick - 1;
            for (int i = 0; i < _current.Length; i++)
            {
                if (grenades.InFlight(i))
                {
                    long launch = grenades.LaunchTickOf(i), land = grenades.LandingTickOf(i);
                    FVec2 a = grenades.OriginOf(i), b = grenades.LandingPointOf(i);
                    float t = Mathf.Clamp01((now - launch + alpha) / Mathf.Max(1f, land - launch));
                    Vector3 p = Vector3.Lerp(Ground(ToFloat(a.X), ToFloat(a.Y)), Ground(ToFloat(b.X), ToFloat(b.Y)), t);
                    float d = ToFloat((b - a).Length);
                    p.y += (HandHeight * (1f - t)) + (d * t * (1f - t));
                    DrawBox(Matrix4x4.TRS(p, Quaternion.identity, GrenadeSize), GrenadeColor);
                }
                long blast = grenades.LastExplosionTickOf(i);
                if (blast >= 0 && now - blast < BlastTicks)
                {
                    FVec2 c = grenades.LastExplosionPointOf(i);
                    float size = 2f * ToFloat(grenades.BlastRadiusOf(i));
                    DrawBox(Matrix4x4.TRS(Ground(ToFloat(c.X), ToFloat(c.Y)), Quaternion.identity, new Vector3(size, BlastHeight, size)), BlastColor);
                }
            }
        }

        // T-S4-03, T-S4-08 : pour chaque coup tiré dans les <see cref="TracerTicks"/> derniers ticks, un trait jaune du canon au
        // point d'impact (sur la cible si touché, à côté sinon) ; éclair de bouche blanc-jaune le tick du coup ; impact au point
        // (rouge sur le corps si touché, motte de terre au sol sinon) pendant <see cref="ImpactTicks"/> ticks.
        private void DrawTracers(float alpha)
        {
            long now = _sim.CurrentTick - 1;
            for (int i = 0; i < _current.Length; i++)
            {
                long shot = _sim.Fire.LastShotTickOf(i);
                if (_sim.Fire.LastShotTargetOf(i) < 0 || shot < 0 || now - shot >= ImpactTicks)
                {
                    continue;
                }
                bool hit = _sim.Fire.LastShotHitOf(i);
                FVec2 at = _sim.Fire.LastImpactOf(i);
                _view.Sample(i, alpha, out float ax, out float ay, out float az, out _);
                Vector3 a = new Vector3(ax, ay + ChestHeight, az), ground = Ground(ToFloat(at.X), ToFloat(at.Y));
                Vector3 b = ground + new Vector3(0f, ChestHeight, 0f);
                Vector3 delta = b - a;
                if (delta.sqrMagnitude < 1e-6f)
                {
                    continue;
                }
                Vector3 muzzle = a + (delta.normalized * MuzzleReach);
                if (now - shot < TracerTicks)
                {
                    var scale = new Vector3(TracerWidth, TracerWidth, delta.magnitude);
                    DrawBox(Matrix4x4.TRS((a + b) * 0.5f, Quaternion.LookRotation(delta), scale), TracerColor);
                }
                if (now - shot < FlashTicks)
                {
                    DrawBox(Matrix4x4.TRS(muzzle, Quaternion.LookRotation(delta), FlashSize), FlashColor);
                }
                DrawBox(Matrix4x4.TRS(hit ? b : ground, Quaternion.identity, ImpactSize), hit ? HitColor : DirtColor);
            }
        }

        // T-S4-08 : au-dessus du chef de chaque escouade, une plaque couleur de moral (vert ferme, jaune ébranlée, rouge rupture,
        // gris rendue) dont la longueur suit la part de combattants ; à gauche un cube de suppression de la majorité (jaune tendue,
        // orange clouée, rouge panique), à droite un bouclier de couverture (clair léger, sombre lourd). Relevé : <see cref="SquadReadout"/>.
        private void DrawSquadIcons(float alpha)
        {
            if (_readout == null)
            {
                int squads = 0;
                for (int i = 0; i < _current.Length; i++)
                {
                    squads = Mathf.Max(squads, _sim.Soldiers.SquadOf(i) + 1);
                }
                _readout = new SquadReadout(_sim.Soldiers, _sim.Visibility, _sim.Fire, squads);
            }
            _readout.Update();
            for (int q = 0; q < _readout.SquadCount; q++)
            {
                int anchor = SquadAnchor(q);
                if (anchor < 0)
                {
                    continue;
                }
                _view.Sample(anchor, alpha, out float x, out float y, out float z, out _);
                Camera camera = Camera.main;
                Quaternion face = camera == null ? Quaternion.identity : Quaternion.LookRotation(Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up) + (Vector3.forward * 1e-4f));
                Vector3 center = new Vector3(x, y + IconHeight, z);
                float share = _readout.TotalOf(q) == 0 ? 0f : (float)_readout.FightingOf(q) / _readout.TotalOf(q);
                DrawBox(Matrix4x4.TRS(center, face, new Vector3(PlateSize.x, PlateSize.y * 0.6f, PlateSize.z * 0.5f)), PlateBack);
                Vector3 left = center - (face * Vector3.right * (PlateSize.x * 0.5f * (1f - share)));
                DrawBox(Matrix4x4.TRS(left, face, new Vector3(PlateSize.x * Mathf.Max(share, 0.02f), PlateSize.y, PlateSize.z)), MoraleColor(_readout.MoraleLevelOf(q)));
                Vector3 side = face * Vector3.right * ((PlateSize.x * 0.5f) + IconGap);
                SuppressionLevel suppression = _readout.SuppressionOf(q);
                if (suppression != SuppressionLevel.Calm)
                {
                    Color color = suppression == SuppressionLevel.Tense ? TenseColor : suppression == SuppressionLevel.Pinned ? PinnedColor : PanicColor;
                    DrawBox(Matrix4x4.TRS(center - side, face, SquadSuppressionIcon), color);
                }
                CoverLevel cover = _readout.CoverOf(q);
                if (cover != CoverLevel.None)
                {
                    DrawBox(Matrix4x4.TRS(center + side, face, ShieldIcon), cover == CoverLevel.Heavy ? HeavyCoverColor : LightShieldColor);
                }
            }
        }

        // Chef vivant de l'escouade, sinon son premier soldat vivant, sinon −1.
        private int SquadAnchor(int squad)
        {
            int chief = _sim.Fire.Morale == null ? -1 : _sim.Fire.Morale.ChiefOf(squad);
            if (chief >= 0 && !_sim.Soldiers.IsDead(chief))
            {
                return chief;
            }
            for (int i = 0; i < _current.Length; i++)
            {
                if (_sim.Soldiers.SquadOf(i) == squad && !_sim.Soldiers.IsDead(i))
                {
                    return i;
                }
            }
            return -1;
        }

        private static Color MoraleColor(MoraleLevel level) =>
            level == MoraleLevel.Steady ? SteadyColor : level == MoraleLevel.Shaken ? ShakenColor : level == MoraleLevel.Broken ? BrokenColor : SurrenderedColor;

        // T-S4-08 : barre du rapport de force en haut de l'écran (camp 0 bleu à gauche, camp 1 rouge à droite), sans texte :
        // force = combattants × moral (<see cref="SquadReadout.SideStrength"/>) ; le camp qui perd voit sa part fondre.
        // Dessinée par GL après le rendu de la caméra principale (le projet n'a pas le module IMGUI).
        private void DrawBalance(Camera camera)
        {
            if (_readout == null || camera != Camera.main)
            {
                return;
            }
            float a = ToFloat(_readout.SideStrength(0)), b = ToFloat(_readout.SideStrength(1));
            float share = a + b <= 0f ? 0.5f : a / (a + b);
            float width = Screen.width * BalanceWidth, left = (Screen.width - width) * 0.5f, split = left + (width * share);
            float top = Screen.height - BalanceTopPx, bottom = top - BalanceHeightPx; // GL : origine en bas à gauche
            _lineMaterial.SetPass(0);
            GL.PushMatrix();
            GL.LoadPixelMatrix();
            GL.Begin(GL.QUADS);
            Quad(left, split, bottom, top, Side0Color);
            Quad(split, left + width, bottom, top, Side1Color);
            GL.End();
            GL.PopMatrix();
        }

        private static void Quad(float x0, float x1, float y0, float y1, Color color)
        {
            GL.Color(color);
            GL.Vertex3(x0, y0, 0f);
            GL.Vertex3(x0, y1, 0f);
            GL.Vertex3(x1, y1, 0f);
            GL.Vertex3(x1, y0, 0f);
        }
    }
}
