// T-S6-02 : tests d'acceptation de la lecture de visée du soldat contrôlé, écrits depuis la roadmap (S6) avant le code :
// « réticule qui montre le cône de dispersion réel de la simulation ». La simulation n'a pas de cône géométrique : un coup touche
// avec la probabilité P_touche de CombatRules (posture, mouvement, couverture et posture de la cible, suppression, vétérance,
// blessure). La lecture doit rendre exactement la probabilité qu'utilisera le prochain coup, sans rien écrire (lecture seule :
// hash inchangé, aucune allocation), avec les comptes à rebours de visée et de rechargement.
using System;
using Core.Data;
using Core.Math;
using Core.Sim;
using NUnit.Framework;
using Sim.Tactical.Combat;
using Sim.Tactical.Map;
using Sim.Tactical.Props;
using Sim.Tactical.Units;

namespace Tests.Unit
{
    [TestFixture]
    public class DirectAimTests
    {
        private const string Kar = "weapon.ger.kar98k";
        private const int East = 0, West = 32768;
        private static readonly Fix Fallback = (Fix)100;

        private static FVec2 Cell(int x, int y) => NavigationTests.Cell(x, y);

        [Test]
        public void Read_NoTargetInCone_ChanceAtFallbackDistanceAgainstStandingUncoveredMan()
        {
            var w = new World();
            int a = w.Add(Cell(100, 100), 0);
            w.Add(Cell(140, 100), 1, FireMode.HoldFire);
            w.Tick(DirectControl.Take(0, 0, 0, w.Uid(a)));
            w.Tick(w.Input(a, 0, 0, West));
            DirectAim aim = w.Sim.Fire!.ReadDirectAim(a, Fallback);
            Assert.That(aim.Target, Is.EqualTo(-1), "personne dans le cône vers l'ouest");
            Assert.That(aim.DistanceM, Is.EqualTo(Fallback));
            Fix expected = w.Sim.Fire.Rules.HitChance(w.Kar98k, Fallback, Posture.Standing, false, Gait.Walk, CoverLevel.None,
                w.Sim.Fire.Rules.TargetPostureFactor(Posture.Standing));
            Assert.That(aim.HitChance, Is.EqualTo(expected));
        }

        [Test]
        public void Read_TargetInCone_SameChanceAsTheNextShot()
        {
            var w = new World();
            int a = w.Add(Cell(100, 100), 0);
            int b = w.Add(Cell(140, 100), 1, FireMode.HoldFire);
            w.Tick(DirectControl.Take(0, 0, 0, w.Uid(a)));
            DirectAim aim = default;
            for (int t = 0; t < 200 && aim.Target != b; t++)
            {
                w.Tick(w.Input(a, 0, 0, East, DirectButtons.Aim)); // le temps que b soit repéré
                aim = w.Sim.Fire!.ReadDirectAim(a, Fallback);
            }
            Assert.That(aim.Target, Is.EqualTo(b));
            Fix distance = (w.Sim.Soldiers.PositionOf(b) - w.Sim.Soldiers.PositionOf(a)).Length;
            Assert.That(aim.DistanceM, Is.EqualTo(distance));
            Fix expected = w.Sim.Fire!.Rules.HitChance(w.Kar98k, distance, Posture.Standing, false, Gait.Walk, CoverLevel.None,
                w.Sim.Fire.Rules.TargetPostureFactor(w.Sim.Soldiers.PostureOf(b)) * w.Sim.Fire.Morale!.AccuracyFactor(a));
            Assert.That(aim.HitChance, Is.EqualTo(expected));
            Assert.That(aim.AimTicksLeft, Is.EqualTo(w.Sim.Fire.AimTicksOf(a)), "nouvelle cible : la visée commence");
            for (int t = 0; t < w.Sim.Fire.AimTicksOf(a) + 1; t++)
            {
                w.Tick(w.Input(a, 0, 0, East, DirectButtons.Aim));
            }
            Assert.That(w.Sim.Fire.ReadDirectAim(a, Fallback).AimTicksLeft, Is.Zero, "visée finie : prêt à tirer");
        }

        [Test]
        public void Read_ConeFollowsShooterState_MovingWorseProneBetter()
        {
            var w = new World();
            int a = w.Add(Cell(100, 100), 0); // seul : distance de repli constante, seul l'état du tireur change
            w.Tick(DirectControl.Take(0, 0, 0, w.Uid(a)));
            w.Tick(w.Input(a, 0, 0, East, DirectButtons.Aim));
            Fix still = w.Sim.Fire!.ReadDirectAim(a, Fallback).HitChance;
            w.Tick(w.Input(a, 0, 1024, East, DirectButtons.Aim));
            Fix walking = w.Sim.Fire.ReadDirectAim(a, Fallback).HitChance;
            w.Tick(w.Input(a, 0, 1024, East, DirectButtons.Aim | DirectButtons.Run));
            Fix running = w.Sim.Fire.ReadDirectAim(a, Fallback).HitChance;
            Assert.That(walking, Is.LessThan(still), "en marche : cône plus large");
            Assert.That(running, Is.LessThan(walking), "en course : plus large encore");
            w.Tick(w.Input(a, 0, 0, East, DirectButtons.Aim, Posture.Prone));
            w.Tick(w.Input(a, 0, 0, East, DirectButtons.Aim, Posture.Prone));
            Assert.That(w.Sim.Fire.ReadDirectAim(a, Fallback).HitChance, Is.GreaterThan(still), "couché : cône plus serré");
        }

        [Test]
        public void Read_ReloadCountdownAndAmmo()
        {
            var w = new World();
            int a = w.Add(Cell(100, 100), 0);
            w.Add(Cell(140, 100), 1, FireMode.HoldFire);
            w.Tick(DirectControl.Take(0, 0, 0, w.Uid(a)));
            for (int t = 0; t < 400 && w.Sim.Fire!.ShotsOf(a) == 0; t++)
            {
                w.Tick(w.Input(a, 0, 0, East, DirectButtons.Fire | DirectButtons.Aim));
            }
            w.Tick(w.Input(a, 0, 0, East, DirectButtons.Reload));
            DirectAim aim = w.Sim.Fire!.ReadDirectAim(a, Fallback);
            Assert.That(aim.ReloadTicksLeft, Is.GreaterThan(0));
            Assert.That(aim.Ammo, Is.EqualTo(w.Sim.Fire.AmmoOf(a)));
        }

        [Test]
        public void Read_IsReadOnly_HashUnchangedAndNoAllocation()
        {
            var w = new World();
            int a = w.Add(Cell(100, 100), 0);
            w.Add(Cell(140, 100), 1, FireMode.HoldFire);
            w.Tick(DirectControl.Take(0, 0, 0, w.Uid(a)));
            w.Tick(w.Input(a, 0, 0, East, DirectButtons.Aim));
            ulong hash = w.Sim.Hash();
            w.Sim.Fire!.ReadDirectAim(a, Fallback);
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int k = 0; k < 100; k++)
            {
                w.Sim.Fire.ReadDirectAim(a, Fallback);
            }
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero, "aucune allocation");
            Assert.That(w.Sim.Hash(), Is.EqualTo(hash), "lecture seule");
        }

        [Test]
        public void Read_UnknownSoldierOrNegativeFallback_Refused_DeadSoldierReadable()
        {
            var w = new World();
            int a = w.Add(Cell(100, 100), 0);
            Assert.Throws<ArgumentOutOfRangeException>(() => w.Sim.Fire!.ReadDirectAim(5, Fallback));
            Assert.Throws<ArgumentOutOfRangeException>(() => w.Sim.Fire!.ReadDirectAim(a, -Fix.One));
            w.Sim.Soldiers.SetState(a, SoldierState.Dead);
            Assert.DoesNotThrow(() => w.Sim.Fire!.ReadDirectAim(a, Fallback), "mort sous le contrôle : la vue lit sans planter");
        }

        private sealed class World
        {
            public World()
            {
                TacticalMap map = NavigationTests.Grass();
                Weapons = FireControlTests.Weapons();
                Sim = new InfantrySimulation(map, new DerivedLayers(map, null, null), Array.Empty<byte>(), NavigationTests.Movement(), 16,
                    orders: OrderTests.Rules(), visibility: VisibilityTests.Rules(), combat: FireControlTests.Rules(), weapons: Weapons,
                    seed: 9, morale: MoraleTests.Rules(), directControl: DirectControlTests.Rules());
            }

            public InfantrySimulation Sim { get; }

            public DataRegistry<WeaponDefinition> Weapons { get; }

            public WeaponDefinition Kar98k => Weapons[Weapons.IndexOf(Kar)];

            public int Uid(int soldier) => Sim.Soldiers.UidOf(soldier);

            public int Add(FVec2 at, int side, FireMode mode = FireMode.FireAtWill)
            {
                int i = Sim.Soldiers.Add(1, side, 0, at, Fix.Zero, 100);
                Sim.Visibility!.SetSide(i, side);
                Sim.Fire!.SetWeapon(i, Weapons.IndexOf(Kar));
                Sim.Fire.SetMode(i, mode, FVec2.Zero);
                return i;
            }

            public Command Input(int soldier, int x, int y, int yaw, DirectButtons buttons = DirectButtons.None,
                Posture posture = Posture.Standing) =>
                new DirectInput(Uid(soldier), x, y, yaw, 0, buttons, posture).ToCommand(Sim.CurrentTick, 0, 9);

            public void Tick(params Command[] commands) => Sim.Tick(commands);
        }
    }
}
