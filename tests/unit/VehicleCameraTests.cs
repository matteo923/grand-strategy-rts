// T-S6-03 : tests d'acceptation des vues de véhicule (présentation, sans UnityEngine), écrits depuis la roadmap (S6) : lunette avec
// grossissements ×3 et ×6, repères de chute, vue pilote, vue commandant ; bascule de vue sous 200 ms (test du sprint).
using Core.Data;
using Game.Presentation.Cameras;
using NUnit.Framework;

namespace Tests.Unit
{
    [TestFixture]
    public class VehicleCameraTests
    {
        private static VehicleCameraSettings Settings() => VehicleCameraSettings.Load(
            new StrictJsonReader().Parse(NavigationTests.RepoFile("data", "base", "camera", "vehicle_camera.json"), "vehicle_camera.json"),
            VehicleCameraSettings.DefaultId);

        [Test]
        public void Sight_FovNarrowsWithMagnification_MouseFiner()
        {
            VehicleCameraSettings s = Settings();
            Assert.That(VehicleCameraController.SightFov(6f, s), Is.EqualTo(VehicleCameraController.SightFov(3f, s) / 2f).Within(1e-4));
            Assert.That(VehicleCameraController.SightMouseDegrees(6f, s), Is.LessThan(VehicleCameraController.SightMouseDegrees(3f, s)));
            Assert.That(VehicleCameraController.NextMagnification(0, 2), Is.EqualTo(1));
            Assert.That(VehicleCameraController.NextMagnification(1, 2), Is.EqualTo(0), "×6 puis ×3 en boucle");
        }

        [Test]
        public void DropMarks_LowerAtLongerRange_TwiceAsFarAtDoubleMagnification()
        {
            VehicleCameraSettings s = Settings();
            float fov3 = VehicleCameraController.SightFov(3f, s), fov6 = VehicleCameraController.SightFov(6f, s);
            float near = VehicleCameraController.DropMarkPx(0.0045f, fov3, 1080f), far = VehicleCameraController.DropMarkPx(0.009f, fov3, 1080f);
            Assert.That(near, Is.GreaterThan(0f));
            Assert.That(far, Is.EqualTo(near * 2f).Within(0.05f), "chute angulaire double : repère deux fois plus bas");
            Assert.That(VehicleCameraController.DropMarkPx(0.009f, fov6, 1080f), Is.EqualTo(far * 2f).Within(0.5f), "×6 : écart doublé");
        }

        [Test]
        public void Gunner_LooksAlongTheGunFromBehindTheMuzzle()
        {
            VehicleCameraSettings s = Settings();
            RtsCameraPose p = VehicleCameraController.GunnerPose(100f, 2f, 50f, 0f, 0f, s);
            Assert.That(p.X, Is.EqualTo(100f - s.GunnerBack).Within(1e-4), "en retrait de la bouche (canon à l'est)");
            Assert.That(p.Y, Is.EqualTo(2f + s.GunnerUp).Within(1e-4));
            Assert.That(p.Yaw, Is.EqualTo(90f).Within(1e-4), "cap de la vue : est");
            RtsCameraPose up = VehicleCameraController.GunnerPose(100f, 2f, 50f, 90f, 5f, s);
            Assert.That(up.Yaw, Is.EqualTo(0f).Within(1e-4), "canon au nord");
            Assert.That(up.Pitch, Is.EqualTo(-5f).Within(1e-4), "canon élevé : regard au-dessus de l'horizon");
        }

        [Test]
        public void Driver_LookBoundedToTheVisionSlit_Commander_FreeLookFromAbove()
        {
            VehicleCameraSettings s = Settings();
            RtsCameraPose d = VehicleCameraController.DriverPose(0f, 0f, 0f, 0f, 120f, 0f, s);
            Assert.That(d.X, Is.EqualTo(s.DriverForward).Within(1e-4), "pilote à l'avant");
            Assert.That(d.Yaw, Is.EqualTo(90f - s.DriverLook).Within(1e-4), "regard borné à la fente de vision");
            RtsCameraPose c = VehicleCameraController.CommanderPose(0f, 0f, 0f, 0f, 180f, 10f, s);
            Assert.That(c.Y, Is.EqualTo(s.CommanderHeight).Within(1e-4));
            Assert.That(c.Yaw, Is.EqualTo(270f).Within(1e-4), "commandant : regard libre vers l'arrière");
            Assert.That(c.Y, Is.GreaterThan(d.Y), "commandant plus haut que le pilote");
        }
    }
}
