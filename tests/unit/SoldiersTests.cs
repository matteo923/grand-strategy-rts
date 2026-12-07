// T-S3-01 : tests d'acceptation des entités soldats, écrits depuis la spécification du ticket : tableaux `Soldiers`
// (position, vitesse, orientation, posture, état, escouade, rôle, points de vie) ; chaque soldat porte un uid stable et
// l'uid de l'unité stratégique d'origine. Valeurs de test arbitraires (aucune valeur de jeu).
using System;
using System.IO;
using Core.Math;
using Core.Sim;
using NUnit.Framework;
using Sim.Tactical.Units;

namespace Tests.Unit
{
    [TestFixture]
    public class SoldiersTests
    {
        private static FVec2 At(int x, int y) => new FVec2((Fix)x, (Fix)y);

        private static Soldiers Four()
        {
            var s = new Soldiers(8);
            s.Add(1001, 0, 2, At(10, 20), Fix.Zero, 100);
            s.Add(1001, 0, 0, At(11, 20), Fix.HalfPi, 100);
            s.Add(1002, 1, 1, At(30, 40), Fix.Pi, 80);
            s.Add(1002, 1, 0, At(31, 40), Fix.Zero, 80);
            return s;
        }

        [Test]
        public void Add_Soldat_ChampsInitiaux()
        {
            var s = new Soldiers(4);
            int i = s.Add(77, 3, 2, At(5, 6), Fix.HalfPi, 120);
            Assert.That(i, Is.EqualTo(0));
            Assert.That(s.Count, Is.EqualTo(1));
            Assert.That(s.Capacity, Is.EqualTo(4));
            Assert.That(s.OriginUnitUidOf(i), Is.EqualTo(77L));
            Assert.That(s.SquadOf(i), Is.EqualTo(3));
            Assert.That(s.RoleOf(i), Is.EqualTo(2));
            Assert.That(s.PositionOf(i), Is.EqualTo(At(5, 6)));
            Assert.That(s.VelocityOf(i), Is.EqualTo(FVec2.Zero));
            Assert.That(s.FacingOf(i), Is.EqualTo(Fix.HalfPi));
            Assert.That(s.PostureOf(i), Is.EqualTo(Posture.Standing));
            Assert.That(s.StateOf(i), Is.EqualTo(SoldierState.Idle));
            Assert.That(s.HitPointsOf(i), Is.EqualTo(120));
            Assert.That(s.IsDead(i), Is.False);
        }

        [Test]
        public void Enumerations_ValeursDuTicket_StablesEtDansLOrdre()
        {
            Assert.That(Enum.GetNames(typeof(Posture)), Is.EqualTo(new[] { "Standing", "Crouched", "Prone" }));
            Assert.That((byte)Posture.Prone, Is.EqualTo(2));
            Assert.That(Enum.GetNames(typeof(SoldierState)), Is.EqualTo(
                new[] { "Idle", "Moving", "Aiming", "Firing", "Reloading", "Wounded", "Dead" }));
            Assert.That((byte)SoldierState.Dead, Is.EqualTo(6));
        }

        [Test]
        public void Uid_UniqueCroissantNonNul_IndependantDeLOrdreDesChamps()
        {
            Soldiers s = Four();
            for (int i = 0; i < s.Count; i++)
            {
                Assert.That(s.UidOf(i), Is.GreaterThan(0));
                Assert.That(s.IndexOf(s.UidOf(i)), Is.EqualTo(i));
                if (i > 0)
                {
                    Assert.That(s.UidOf(i), Is.GreaterThan(s.UidOf(i - 1)));
                }
            }
            Assert.That(s.IndexOf(0), Is.EqualTo(-1));
            Assert.That(s.IndexOf(999), Is.EqualTo(-1));
        }

        [Test]
        public void Uid_StableApresMortEtModifications()
        {
            Soldiers s = Four();
            int uid = s.UidOf(2);
            s.ApplyDamage(1, 1000);
            s.SetPosition(2, At(1, 1));
            s.SetState(2, SoldierState.Moving);
            s.Add(1003, 2, 0, At(0, 0), Fix.Zero, 50);
            Assert.That(s.UidOf(2), Is.EqualTo(uid));
            Assert.That(s.IndexOf(uid), Is.EqualTo(2));
            Assert.That(s.UidOf(4), Is.GreaterThan(s.UidOf(3)));
        }

        [Test]
        public void Uid_JamaisReutilise_ApresRechargement()
        {
            Soldiers s = Four();
            Soldiers copy = RoundTrip(s);
            int next = copy.Add(1, 0, 0, At(0, 0), Fix.Zero, 1);
            Assert.That(copy.UidOf(next), Is.GreaterThan(s.UidOf(3)));
            int same = s.Add(1, 0, 0, At(0, 0), Fix.Zero, 1);
            Assert.That(copy.UidOf(next), Is.EqualTo(s.UidOf(same)));
        }

        [Test]
        public void Setters_ModifientLeSeulSoldatVise()
        {
            Soldiers s = Four();
            s.SetPosition(1, At(7, 8));
            s.SetVelocity(1, At(1, -1));
            s.SetFacing(1, Fix.Pi);
            s.SetPosture(1, Posture.Prone);
            s.SetState(1, SoldierState.Reloading);
            Assert.That(s.PositionOf(1), Is.EqualTo(At(7, 8)));
            Assert.That(s.VelocityOf(1), Is.EqualTo(At(1, -1)));
            Assert.That(s.FacingOf(1), Is.EqualTo(Fix.Pi));
            Assert.That(s.PostureOf(1), Is.EqualTo(Posture.Prone));
            Assert.That(s.StateOf(1), Is.EqualTo(SoldierState.Reloading));
            Assert.That(s.PositionOf(0), Is.EqualTo(At(10, 20)));
            Assert.That(s.PostureOf(0), Is.EqualTo(Posture.Standing));
            Assert.That(s.StateOf(0), Is.EqualTo(SoldierState.Idle));
        }

        [Test]
        public void Spans_VuesDesTableaux_LectureEtEcriture()
        {
            Soldiers s = Four();
            Assert.That(s.Positions.Length, Is.EqualTo(4));
            Assert.That(s.Velocities.Length, Is.EqualTo(4));
            s.Positions[3] = At(2, 3);
            s.Velocities[3] = At(0, 1);
            Assert.That(s.PositionOf(3), Is.EqualTo(At(2, 3)));
            Assert.That(s.VelocityOf(3), Is.EqualTo(At(0, 1)));
        }

        [Test]
        public void ApplyDamage_BorneAZero_MortAuDernierPoint()
        {
            Soldiers s = Four();
            Assert.That(s.ApplyDamage(0, 30), Is.False);
            Assert.That(s.HitPointsOf(0), Is.EqualTo(70));
            Assert.That(s.ApplyDamage(0, 500), Is.True);
            Assert.That(s.HitPointsOf(0), Is.Zero);
            Assert.That(s.IsDead(0), Is.True);
            Assert.That(s.StateOf(0), Is.EqualTo(SoldierState.Dead));
            Assert.That(s.ApplyDamage(0, 5), Is.False);
            Assert.Throws<ArgumentOutOfRangeException>(() => s.ApplyDamage(1, -1));
        }

        [Test]
        public void SetState_MortDefinitif()
        {
            Soldiers s = Four();
            s.ApplyDamage(2, 80);
            Assert.Throws<InvalidOperationException>(() => s.SetState(2, SoldierState.Idle));
            Assert.That(s.StateOf(2), Is.EqualTo(SoldierState.Dead));
        }

        [Test]
        public void Refus_ArgumentsInvalides()
        {
            var s = new Soldiers(1);
            Assert.Throws<ArgumentOutOfRangeException>(() => new Soldiers(-1));
            Assert.Throws<ArgumentOutOfRangeException>(() => s.Add(1, 0, 0, At(0, 0), Fix.TwoPi, 10));
            Assert.Throws<ArgumentOutOfRangeException>(() => s.Add(1, 0, 0, At(0, 0), Fix.Zero, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => s.Add(1, -1, 0, At(0, 0), Fix.Zero, 10));
            Assert.Throws<ArgumentOutOfRangeException>(() => s.Add(1, 0, -1, At(0, 0), Fix.Zero, 10));
            Assert.Throws<ArgumentOutOfRangeException>(() => s.Add(-1, 0, 0, At(0, 0), Fix.Zero, 10));
            Assert.That(s.Count, Is.Zero);
            s.Add(1, 0, 0, At(0, 0), Fix.Zero, 10);
            Assert.Throws<InvalidOperationException>(() => s.Add(1, 0, 0, At(0, 0), Fix.Zero, 10));
            Assert.Throws<ArgumentOutOfRangeException>(() => s.PositionOf(1));
            Assert.Throws<ArgumentOutOfRangeException>(() => s.SetFacing(0, -Fix.One));
            Assert.Throws<ArgumentOutOfRangeException>(() => s.SetPosture(0, (Posture)3));
            Assert.Throws<ArgumentOutOfRangeException>(() => s.SetState(0, (SoldierState)7));
        }

        [Test]
        public void Hash_MemeEtatMemeHash_ChampModifieHashDifferent()
        {
            Assert.That(Hash(Four()), Is.EqualTo(Hash(Four())));
            Soldiers s = Four();
            s.SetPosture(3, Posture.Crouched);
            Assert.That(Hash(s), Is.Not.EqualTo(Hash(Four())));
            s = Four();
            s.SetVelocity(0, At(0, 1));
            Assert.That(Hash(s), Is.Not.EqualTo(Hash(Four())));
            s = Four();
            s.Add(1, 0, 0, At(0, 0), Fix.Zero, 1);
            Assert.That(Hash(s), Is.Not.EqualTo(Hash(Four())));
        }

        [Test]
        public void Snapshot_AllerRetour_EtatIdentique()
        {
            Soldiers s = Four();
            s.SetVelocity(1, At(1, 2));
            s.SetPosture(2, Posture.Prone);
            s.ApplyDamage(3, 80);
            Soldiers copy = RoundTrip(s);
            Assert.That(copy.Capacity, Is.EqualTo(s.Capacity));
            Assert.That(copy.Count, Is.EqualTo(s.Count));
            Assert.That(Hash(copy), Is.EqualTo(Hash(s)));
            Assert.That(copy.UidOf(2), Is.EqualTo(s.UidOf(2)));
            Assert.That(copy.OriginUnitUidOf(2), Is.EqualTo(1002L));
            Assert.That(copy.StateOf(3), Is.EqualTo(SoldierState.Dead));
        }

        [TestCase(4, 1, 5)]
        [TestCase(-1, 1, 0)]
        [TestCase(4, 0, 0)]
        public void Snapshot_Corrompu_Refuse(int capacity, int nextUid, int count)
        {
            var ms = new MemoryStream();
            var w = new SnapshotWriter(ms, 1);
            w.WriteInt32(capacity);
            w.WriteInt32(nextUid);
            w.WriteCount(count);
            for (int i = 0; i < 64; i++)
            {
                w.WriteInt64(1);
            }
            w.Complete();
            ms.Position = 0;
            Assert.Throws<InvalidDataException>(() => Soldiers.Load(new SnapshotReader(ms)));
        }

        [Test]
        public void Trois_Cents_Soldats_SansAllocationApresConstruction()
        {
            var s = new Soldiers(300);
            var hasher = new StateHasher();
            s.Add(1, 0, 0, At(0, 0), Fix.Zero, 10);
            s.WriteHash(hasher);
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 1; i < 300; i++)
            {
                s.Add(i, i / 10, i % 3, At(i, i), Fix.Zero, 10);
            }
            for (int i = 0; i < 300; i++)
            {
                s.Positions[i] = s.Positions[i] + s.Velocities[i];
                s.SetState(i, SoldierState.Moving);
                s.SetFacing(i, Fix.Pi);
            }
            s.WriteHash(hasher);
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
        }

        private static ulong Hash(Soldiers s)
        {
            var h = new StateHasher();
            s.WriteHash(h);
            return h.Digest();
        }

        private static Soldiers RoundTrip(Soldiers s)
        {
            var ms = new MemoryStream();
            var w = new SnapshotWriter(ms, 1);
            s.Save(w);
            w.Complete();
            ms.Position = 0;
            var r = new SnapshotReader(ms);
            Soldiers copy = Soldiers.Load(r);
            r.ReadEnd();
            return copy;
        }
    }
}
