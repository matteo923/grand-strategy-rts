// T-S2-06 : tests d'acceptation de la caméra RTS, écrits depuis le ticket (déplacement au clavier et au bord
// d'écran, zoom, rotation, limites ; la caméra n'influence jamais la simulation). Les flottants sont permis ici :
// la caméra appartient à la présentation, jamais à la simulation.
using System.IO;
using System.Linq;
using Core.Data;
using Game.Presentation.Cameras;
using NUnit.Framework;

namespace Tests.Unit
{
    [TestFixture]
    public class RtsCameraControllerTests
    {
        private const float Dt = 0.1f;
        private const float Eps = 1e-3f;

        // Réglages de test, indépendants du fichier de données (testé à part).
        private static RtsCameraSettings Settings() => new RtsCameraSettings
        {
            PanSpeedNear = 10f,
            PanSpeedFar = 50f,
            EdgeScrollPixels = 8,
            ZoomMin = 20f,
            ZoomMax = 220f,
            ZoomStart = 120f,
            ZoomStep = 0.1f,
            PitchNear = 40f,
            PitchFar = 65f,
            RotateSpeed = 90f,
            RotateDragPerPixel = 0.25f,
            MapExtent = 512f,
        };

        private static readonly RtsCameraBounds Map = new RtsCameraBounds(0f, 0f, 512f, 512f);

        private static RtsCameraState At(float x, float z, float distance = 20f, float yaw = 0f) =>
            new RtsCameraState(x, z, distance, yaw);

        private static RtsCameraInput Idle() => new RtsCameraInput { ScreenWidth = 1920, ScreenHeight = 1080, MouseX = 960, MouseY = 540, MouseInWindow = true, EdgeScroll = true };

        private static string Racine()
        {
            var dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "CLAUDE.md"))) dir = dir.Parent;
            Assert.That(dir, Is.Not.Null, "racine du dépôt introuvable");
            return dir!.FullName;
        }

        private static RtsCameraState Step(RtsCameraState s, RtsCameraInput i) => RtsCameraController.Step(s, i, Settings(), Map, Dt);

        [Test]
        public void Step_ClavierAvantCapNord_AvanceSurZ()
        {
            var input = Idle();
            input.MoveZ = 1f;
            var s = Step(At(100f, 100f), input);
            Assert.That(s.FocusX, Is.EqualTo(100f).Within(Eps));
            Assert.That(s.FocusZ, Is.EqualTo(100f + 10f * Dt).Within(Eps), "vitesse proche au zoom minimal");
        }

        [Test]
        public void Step_ClavierAvantCapEst_AvanceSurX()
        {
            var input = Idle();
            input.MoveZ = 1f;
            var s = Step(At(100f, 100f, yaw: 90f), input);
            Assert.That(s.FocusX, Is.EqualTo(100f + 10f * Dt).Within(Eps));
            Assert.That(s.FocusZ, Is.EqualTo(100f).Within(Eps));
        }

        [Test]
        public void Step_DiagonaleClavier_VitesseNonAugmentee()
        {
            var input = Idle();
            input.MoveX = 1f;
            input.MoveZ = 1f;
            var s = Step(At(100f, 100f), input);
            float dx = s.FocusX - 100f, dz = s.FocusZ - 100f;
            Assert.That(System.MathF.Sqrt(dx * dx + dz * dz), Is.EqualTo(10f * Dt).Within(Eps));
        }

        [Test]
        public void Step_ZoomMaximal_VitesseLointaine()
        {
            var input = Idle();
            input.MoveX = 1f;
            var s = Step(At(100f, 100f, distance: 220f), input);
            Assert.That(s.FocusX, Is.EqualTo(100f + 50f * Dt).Within(Eps));
        }

        [Test]
        public void Step_SourisBordGauche_DefileVersLaGauche()
        {
            var input = Idle();
            input.MouseX = 2;
            var s = Step(At(100f, 100f), input);
            Assert.That(s.FocusX, Is.LessThan(100f));
            Assert.That(s.FocusZ, Is.EqualTo(100f).Within(Eps));
        }

        [Test]
        public void Step_SourisBordHaut_DefileVersLAvant()
        {
            var input = Idle();
            input.MouseY = 1079; // origine en bas à gauche, comme Unity
            var s = Step(At(100f, 100f), input);
            Assert.That(s.FocusZ, Is.GreaterThan(100f));
        }

        [Test]
        public void Step_SourisAuCentreHorsFenetreOuBordDesactive_Immobile()
        {
            var centre = Step(At(100f, 100f), Idle());
            var dehors = Idle();
            dehors.MouseX = 0;
            dehors.MouseInWindow = false;
            var desactive = Idle();
            desactive.MouseX = 0;
            desactive.EdgeScroll = false;
            foreach (var s in new[] { centre, Step(At(100f, 100f), dehors), Step(At(100f, 100f), desactive) })
            {
                Assert.That(s.FocusX, Is.EqualTo(100f).Within(Eps));
                Assert.That(s.FocusZ, Is.EqualTo(100f).Within(Eps));
            }
        }

        [Test]
        public void Step_MoletteAvant_RapprocheDUnPas()
        {
            var input = Idle();
            input.Zoom = 1f;
            var s = Step(At(100f, 100f, distance: 100f), input);
            Assert.That(s.Distance, Is.EqualTo(90f).Within(Eps));
            input.Zoom = -1f;
            Assert.That(Step(At(100f, 100f, distance: 100f), input).Distance, Is.EqualTo(110f).Within(Eps));
        }

        [Test]
        public void Step_Zoom_BorneEntreMinEtMax()
        {
            var input = Idle();
            input.Zoom = 50f;
            Assert.That(Step(At(100f, 100f, distance: 100f), input).Distance, Is.EqualTo(20f).Within(Eps));
            input.Zoom = -50f;
            Assert.That(Step(At(100f, 100f, distance: 100f), input).Distance, Is.EqualTo(220f).Within(Eps));
        }

        [Test]
        public void Step_RotationClavierEtSouris_TourneEtResteDans0_360()
        {
            var input = Idle();
            input.Rotate = 1f;
            Assert.That(Step(At(100f, 100f, yaw: 355f), input).Yaw, Is.EqualTo(4f).Within(Eps));
            input.Rotate = 0f;
            input.RotateDragPixels = -40f;
            Assert.That(Step(At(100f, 100f, yaw: 5f), input).Yaw, Is.EqualTo(355f).Within(Eps));
        }

        [Test]
        public void Step_DeplacementHorsCarte_FocusBorneAuxLimites()
        {
            var input = Idle();
            input.MoveX = -1f;
            input.MoveZ = -1f;
            var s = RtsCameraController.Step(At(0.1f, 0.1f, distance: 220f), input, Settings(), Map, 10f);
            Assert.That(s.FocusX, Is.EqualTo(0f).Within(Eps));
            Assert.That(s.FocusZ, Is.EqualTo(0f).Within(Eps));
            input.MoveX = 1f;
            input.MoveZ = 1f;
            s = RtsCameraController.Step(At(511f, 511f, distance: 220f), input, Settings(), Map, 10f);
            Assert.That(s.FocusX, Is.EqualTo(512f).Within(Eps));
            Assert.That(s.FocusZ, Is.EqualTo(512f).Within(Eps));
        }

        [Test]
        public void Initial_CentreDeLaCarteZoomDeDepart()
        {
            var s = RtsCameraController.Initial(Settings(), Map);
            Assert.That(s.FocusX, Is.EqualTo(256f).Within(Eps));
            Assert.That(s.FocusZ, Is.EqualTo(256f).Within(Eps));
            Assert.That(s.Distance, Is.EqualTo(120f).Within(Eps));
            Assert.That(s.Yaw, Is.EqualTo(0f).Within(Eps));
        }

        [Test]
        public void Pose_InclinaisonSuitLeZoom_PositionDerriereLeFocus()
        {
            var near = RtsCameraController.Pose(At(100f, 100f, distance: 20f), Settings());
            var far = RtsCameraController.Pose(At(100f, 100f, distance: 220f), Settings());
            Assert.That(near.Pitch, Is.EqualTo(40f).Within(Eps));
            Assert.That(far.Pitch, Is.EqualTo(65f).Within(Eps));
            Assert.That(near.Y, Is.EqualTo(20f * System.MathF.Sin(40f * System.MathF.PI / 180f)).Within(Eps));
            Assert.That(near.X, Is.EqualTo(100f).Within(Eps), "cap nord : caméra au sud du focus");
            Assert.That(near.Z, Is.LessThan(100f));
            float d2 = (near.X - 100f) * (near.X - 100f) + near.Y * near.Y + (near.Z - 100f) * (near.Z - 100f);
            Assert.That(System.MathF.Sqrt(d2), Is.EqualTo(20f).Within(Eps));
        }

        [Test]
        public void Step_MemesEntrees_MemeResultat_EtatDeDepartIntact()
        {
            var input = Idle();
            input.MoveX = 0.3f;
            input.Zoom = 1f;
            input.Rotate = -1f;
            var depart = At(100f, 100f, distance: 100f, yaw: 30f);
            var a = Step(depart, input);
            var b = Step(depart, input);
            Assert.That(a, Is.EqualTo(b));
            Assert.That(depart, Is.EqualTo(At(100f, 100f, distance: 100f, yaw: 30f)));
        }

        // Données : les réglages viennent de data/base/camera/rts_camera.json (aucune valeur dans le code).
        [Test]
        public void Load_FichierDeDonnees_ReglagesCoherents()
        {
            string path = Path.Combine(Racine(), "data", "base", "camera", "rts_camera.json");
            var doc = new StrictJsonReader().Parse(File.ReadAllText(path), path);
            var s = RtsCameraSettings.Load(doc, RtsCameraSettings.DefaultId);
            Assert.That(s.ZoomMin, Is.GreaterThan(0f));
            Assert.That(s.ZoomMin, Is.LessThan(s.ZoomMax));
            Assert.That(s.ZoomStart, Is.InRange(s.ZoomMin, s.ZoomMax));
            Assert.That(s.ZoomStep, Is.GreaterThan(0f).And.LessThan(1f));
            Assert.That(s.PanSpeedNear, Is.GreaterThan(0f).And.LessThanOrEqualTo(s.PanSpeedFar));
            Assert.That(s.PitchNear, Is.InRange(1f, 89f));
            Assert.That(s.PitchFar, Is.InRange(1f, 89f));
            Assert.That(s.EdgeScrollPixels, Is.GreaterThan(0));
            Assert.That(s.RotateSpeed, Is.GreaterThan(0f));
            Assert.That(s.MapExtent, Is.GreaterThan(0f));
        }

        [Test]
        public void Load_IdentifiantInconnu_ErreurAvecFichierEtLigne()
        {
            var doc = new StrictJsonReader().Parse("{\"entries\": []}", "x.json");
            var e = Assert.Throws<JsonDataException>(() => RtsCameraSettings.Load(doc, "camera.rts.absente"));
            Assert.That(e!.Message, Does.StartWith("x.json:1:"));
        }

        // La caméra n'influence jamais la simulation : son assembly Unity ne référence que les données et les maths
        // (lecture), jamais Core.Sim, Sim.*, AI.*, Net ni Mod.API ; aucune source de la caméra ne les nomme.
        [Test]
        public void Isolement_AsmdefEtSources_AucuneDependanceVersLaSimulation()
        {
            string dir = Path.Combine(Racine(), "unity", "Assets", "Game.Presentation", "Cameras");
            string asmdefPath = Path.Combine(dir, "Game.Presentation.Cameras.asmdef");
            var asmdef = new StrictJsonReader().Parse(File.ReadAllText(asmdefPath), asmdefPath);
            var refs = Enumerable.Range(0, asmdef.Get("references").Count).Select(i => asmdef.Get("references")[i].AsString()).ToArray();
            Assert.That(refs, Is.SubsetOf(new[] { "Core.Math", "Core.Data" }));
            string[] interdits = { "Core.Sim", "Sim.Tactical", "Sim.Strategic", "Sim.Bridge", "AI.", "Net.", "Mod.API", "CommandQueue", "ISimulation" };
            foreach (var f in Directory.GetFiles(dir, "*.cs"))
            {
                string texte = File.ReadAllText(f);
                foreach (var mot in interdits) Assert.That(texte, Does.Not.Contain(mot), f + " nomme " + mot);
            }
        }
    }
}
