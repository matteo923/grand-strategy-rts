// T-S6-02 : tests d'acceptation de la caméra à la troisième personne, écrits depuis la roadmap (S6) avant le code : caméra épaule,
// réticule qui montre le cône de dispersion réel de la simulation ; test du sprint concerné : bascule de vue sous 200 ms. Logique
// pure (sans UnityEngine), comme la caméra RTS : réglages lus dans data/base/camera/shoulder_camera.json.
using System;
using Core.Data;
using Game.Presentation.Cameras;
using NUnit.Framework;

namespace Tests.Unit
{
    [TestFixture]
    public class ShoulderCameraTests
    {
        private static string Text => NavigationTests.RepoFile("data", "base", "camera", "shoulder_camera.json");

        private static ShoulderCameraSettings Settings(string? text = null) =>
            ShoulderCameraSettings.Load(new StrictJsonReader().Parse(text ?? Text, "shoulder_camera.json"), ShoulderCameraSettings.DefaultId);

        [Test]
        public void Settings_FromData_SwitchUnder200ms()
        {
            ShoulderCameraSettings s = Settings();
            Assert.That(s.BlendSeconds, Is.GreaterThan(0f).And.LessThanOrEqualTo(0.2f), "bascule de vue sous 200 ms");
            Assert.That(s.EyeHeight(0), Is.GreaterThan(s.EyeHeight(1)), "debout plus haut qu'accroupi");
            Assert.That(s.EyeHeight(1), Is.GreaterThan(s.EyeHeight(2)), "accroupi plus haut que couché");
            Assert.That(s.AimFov, Is.LessThan(s.Fov), "la visée resserre le champ");
            Assert.That(s.ReticleTargetHalfWidth, Is.GreaterThan(0f));
            Assert.Throws<JsonDataException>(() => Settings(Text.Replace("\"blend_s\": ", "\"blend_s\": 1")), "bascule trop lente refusée");
            Assert.Throws<JsonDataException>(() => Settings(Text.Replace("camera.shoulder.default", "autre")));
        }

        [Test]
        public void Pose_BehindRightShoulder_LookingAlongYaw()
        {
            ShoulderCameraSettings s = Settings();
            // Lacet de la simulation : 0 = est, sens trigonométrique ; repère Unity : x est, z nord, cap 0 = nord, sens horaire.
            RtsCameraPose east = ShoulderCameraController.Pose(10f, 2f, 20f, s.EyeHeight(0), 0f, 0f, false, s);
            Assert.That(east.X, Is.EqualTo(10f - s.Distance).Within(1e-4), "derrière, à l'ouest");
            Assert.That(east.Z, Is.EqualTo(20f - s.ShoulderOffset).Within(1e-4), "épaule droite : au sud quand on regarde l'est");
            Assert.That(east.Y, Is.EqualTo(2f + s.EyeHeight(0)).Within(1e-4), "à hauteur des yeux au-dessus du sol");
            Assert.That(east.Yaw, Is.EqualTo(90f).Within(1e-4));
            Assert.That(east.Pitch, Is.EqualTo(0f).Within(1e-4));
            RtsCameraPose north = ShoulderCameraController.Pose(10f, 0f, 20f, s.EyeHeight(0), 90f, 0f, false, s);
            Assert.That(north.Z, Is.EqualTo(20f - s.Distance).Within(1e-4), "derrière, au sud");
            Assert.That(north.X, Is.EqualTo(10f + s.ShoulderOffset).Within(1e-4), "épaule droite : à l'est quand on regarde le nord");
            Assert.That(north.Yaw, Is.EqualTo(0f).Within(1e-4));
            RtsCameraPose up = ShoulderCameraController.Pose(10f, 0f, 20f, s.EyeHeight(0), 0f, 20f, false, s);
            Assert.That(up.Pitch, Is.EqualTo(-20f).Within(1e-4), "site positif : regard vers le haut");
            Assert.That(up.Y, Is.LessThan(east.Y - 2f), "regarder en haut abaisse la caméra derrière la tête");
            RtsCameraPose prone = ShoulderCameraController.Pose(10f, 0f, 20f, s.EyeHeight(2), 0f, 0f, false, s);
            Assert.That(prone.Y, Is.EqualTo(s.EyeHeight(2)).Within(1e-4), "couché : caméra au ras du sol");
        }

        [Test]
        public void Pose_AimingCloserAndNarrower()
        {
            ShoulderCameraSettings s = Settings();
            RtsCameraPose aim = ShoulderCameraController.Pose(0f, 0f, 0f, s.EyeHeight(0), 0f, 0f, true, s);
            Assert.That(aim.X, Is.EqualTo(-s.AimDistance).Within(1e-4));
            Assert.That(aim.Z, Is.EqualTo(-s.AimShoulderOffset).Within(1e-4));
            Assert.That(s.AimDistance, Is.LessThan(s.Distance));
            Assert.That(ShoulderCameraController.Fov(true, s), Is.EqualTo(s.AimFov));
            Assert.That(ShoulderCameraController.Fov(false, s), Is.EqualTo(s.Fov));
        }

        [Test]
        public void Mouse_PitchClampedYawWrapped()
        {
            ShoulderCameraSettings s = Settings();
            Assert.That(ShoulderCameraController.StepPitch(0f, 1e6f, s), Is.EqualTo(s.PitchMax));
            Assert.That(ShoulderCameraController.StepPitch(0f, -1e6f, s), Is.EqualTo(s.PitchMin));
            Assert.That(ShoulderCameraController.StepPitch(0f, 1f, s), Is.EqualTo(s.MouseDegreesPerUnit).Within(1e-4), "souris vers le haut : site croît");
            float yaw = ShoulderCameraController.StepYaw(1f, 1f, s); // souris vers la droite : tourne en sens horaire
            Assert.That(yaw, Is.EqualTo(360f + 1f - s.MouseDegreesPerUnit).Within(1e-3));
            Assert.That(ShoulderCameraController.StepYaw(359f, -1f, s), Is.EqualTo((359f + s.MouseDegreesPerUnit) % 360f).Within(1e-3));
        }

        [Test]
        public void Blend_DoneWithinBlendSeconds_ShortestYaw()
        {
            ShoulderCameraSettings s = Settings();
            var from = new RtsCameraPose(0f, 90f, 0f, 60f, 350f);
            var to = new RtsCameraPose(10f, 2f, 20f, 0f, 10f);
            Assert.That(ShoulderCameraController.BlendFraction(0f, s), Is.Zero);
            Assert.That(ShoulderCameraController.BlendFraction(s.BlendSeconds, s), Is.EqualTo(1f), "fini à la durée de bascule");
            Assert.That(ShoulderCameraController.BlendFraction(0.2f, s), Is.EqualTo(1f), "fini sous 200 ms");
            Assert.That(ShoulderCameraController.BlendFraction(s.BlendSeconds * 0.5f, s), Is.InRange(0.01f, 0.99f));
            RtsCameraPose start = ShoulderCameraController.Blend(from, to, 0f);
            Assert.That(start.Y, Is.EqualTo(90f));
            RtsCameraPose end = ShoulderCameraController.Blend(from, to, 1f);
            Assert.That(end.X, Is.EqualTo(10f));
            Assert.That(end.Z, Is.EqualTo(20f));
            Assert.That(end.Yaw, Is.EqualTo(10f).Within(1e-4));
            RtsCameraPose half = ShoulderCameraController.Blend(from, to, 0.5f);
            Assert.That(half.Yaw, Is.EqualTo(0f).Within(1e-3).Or.EqualTo(360f).Within(1e-3), "par le plus court : 350° → 0° → 10°");
            Assert.That(half.Pitch, Is.EqualTo(30f).Within(1e-4));
        }

        [Test]
        public void Reticle_TargetWidthAtSureHit_WidensAsChanceDrops()
        {
            ShoulderCameraSettings s = Settings();
            const float fov = 60f, screen = 1000f;
            float halfFov = MathF.Tan(fov * 0.5f * MathF.PI / 180f);
            float sure = ShoulderCameraController.ReticleRadiusPx(1f, 50f, fov, screen, s);
            Assert.That(sure, Is.EqualTo(s.ReticleTargetHalfWidth / 50f / halfFov * screen * 0.5f).Within(1e-3),
                "touche sûre : le réticule couvre juste la cible (un coup sur deux tombe dedans à P = 0,5)");
            float half = ShoulderCameraController.ReticleRadiusPx(0.5f, 50f, fov, screen, s);
            Assert.That(half, Is.EqualTo(sure * 2f).Within(1e-3), "rayon ∝ 1 / P_touche");
            Assert.That(ShoulderCameraController.ReticleRadiusPx(0.5f, 100f, fov, screen, s), Is.EqualTo(half * 0.5f).Within(1e-3),
                "même P plus loin : même largeur au but, cône plus étroit");
            Assert.That(float.IsFinite(ShoulderCameraController.ReticleRadiusPx(0f, 0f, fov, screen, s)), Is.True, "P nulle : borné");
            Assert.That(ShoulderCameraController.ConeRadiusPx(5f, fov, screen),
                Is.EqualTo(MathF.Tan(5f * MathF.PI / 180f) / halfFov * screen * 0.5f).Within(1e-3), "cône de choix de la cible");
        }
    }
}
