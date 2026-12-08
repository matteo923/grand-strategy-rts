// T-S3-06 : tests d'acceptation de la sélection, écrits depuis la spécification du ticket : sélection au cadre,
// double-clic pour le même type (rôle), groupes Ctrl+1 à Ctrl+9 (Ctrl+N enregistre, N rappelle), Maj ajoute à la
// sélection, un mort n'est jamais sélectionné. La logique est dans la présentation, sans Unity (positions à l'écran en
// pixels fournies par l'appelant).
using System;
using Game.Presentation.Infantry;
using NUnit.Framework;

namespace Tests.Unit
{
    [TestFixture]
    public class UnitSelectionTests
    {
        //                               0     1     2     3     4
        private static readonly float[] X = { 10f, 50f, 90f, 300f, 55f };
        private static readonly float[] Y = { 10f, 50f, 90f, 300f, 52f };
        private static readonly bool[] All = { true, true, true, true, true };
        private static readonly int[] Roles = { 7, 3, 7, 7, 3 };

        private static int[] Selected(UnitSelection s)
        {
            var into = new int[s.Capacity];
            return into.AsSpan(0, s.CopySelected(into)).ToArray();
        }

        [Test]
        public void SelectBox_SelectsEligibleUnitsInsideWhateverTheCorners()
        {
            var s = new UnitSelection(5);
            bool[] eligible = { true, true, false, true, true };

            s.SelectBox(100f, 100f, 0f, 0f, X, Y, eligible, add: false);

            Assert.That(Selected(s), Is.EqualTo(new[] { 0, 1, 4 }), "2 n'est pas éligible (mort ou derrière la caméra)");
            Assert.That(s.Count, Is.EqualTo(3));
        }

        [Test]
        public void SelectBox_WithoutAdd_ReplacesAndWithAdd_Extends()
        {
            var s = new UnitSelection(5);
            s.SelectBox(0f, 0f, 20f, 20f, X, Y, All, add: false);

            s.SelectBox(280f, 280f, 320f, 320f, X, Y, All, add: true);
            Assert.That(Selected(s), Is.EqualTo(new[] { 0, 3 }));

            s.SelectBox(40f, 40f, 60f, 60f, X, Y, All, add: false);
            Assert.That(Selected(s), Is.EqualTo(new[] { 1, 4 }));
        }

        [Test]
        public void Pick_ReturnsNearestEligibleWithinRadius()
        {
            bool[] eligible = { true, false, true, true, true };

            Assert.That(UnitSelection.Pick(52f, 51f, 24f, X, Y, All), Is.EqualTo(1));
            Assert.That(UnitSelection.Pick(52f, 51f, 24f, X, Y, eligible), Is.EqualTo(4), "1 inéligible : le suivant");
            Assert.That(UnitSelection.Pick(200f, 200f, 24f, X, Y, All), Is.EqualTo(-1), "rien sous le curseur");
        }

        [Test]
        public void SelectMatching_DoubleClick_SelectsSameTypeAmongEligible()
        {
            var s = new UnitSelection(5);
            bool[] onScreen = { true, true, true, false, true }; // 3 hors de l'écran

            s.SelectMatching(Roles[0], Roles, onScreen, add: false);

            Assert.That(Selected(s), Is.EqualTo(new[] { 0, 2 }), "même rôle, visibles seulement");
            s.SelectMatching(3, Roles, onScreen, add: true);
            Assert.That(Selected(s), Is.EqualTo(new[] { 0, 1, 2, 4 }));
        }

        [Test]
        public void Groups_AssignThenRecall_RestoresSelection()
        {
            var s = new UnitSelection(5);
            s.SelectBox(0f, 0f, 100f, 100f, X, Y, All, add: false); // 0, 1, 2, 4
            s.AssignGroup(1);
            s.SelectBox(280f, 280f, 320f, 320f, X, Y, All, add: false); // 3
            s.AssignGroup(9);

            Assert.That(s.RecallGroup(1, All, add: false), Is.True);
            Assert.That(Selected(s), Is.EqualTo(new[] { 0, 1, 2, 4 }));
            Assert.That(s.RecallGroup(9, All, add: true), Is.True);
            Assert.That(Selected(s), Is.EqualTo(new[] { 0, 1, 2, 3, 4 }));
            Assert.That(s.GroupSize(1), Is.EqualTo(4));
        }

        [Test]
        public void Groups_AreCopies_LaterSelectionDoesNotChangeThem()
        {
            var s = new UnitSelection(5);
            s.SelectBox(0f, 0f, 20f, 20f, X, Y, All, add: false); // 0
            s.AssignGroup(2);
            s.SelectBox(0f, 0f, 400f, 400f, X, Y, All, add: false);

            s.RecallGroup(2, All, add: false);

            Assert.That(Selected(s), Is.EqualTo(new[] { 0 }));
        }

        [Test]
        public void Groups_AssignAgain_ReplacesContent()
        {
            var s = new UnitSelection(5);
            s.SelectBox(0f, 0f, 20f, 20f, X, Y, All, add: false); // 0
            s.AssignGroup(3);
            s.SelectBox(280f, 280f, 320f, 320f, X, Y, All, add: false); // 3
            s.AssignGroup(3);
            s.Clear();

            s.RecallGroup(3, All, add: false);

            Assert.That(Selected(s), Is.EqualTo(new[] { 3 }));
        }

        [Test]
        public void RecallGroup_SkipsDead_AndEmptyGroupLeavesSelectionUntouched()
        {
            var s = new UnitSelection(5);
            s.SelectBox(0f, 0f, 100f, 100f, X, Y, All, add: false); // 0, 1, 2, 4
            s.AssignGroup(4);
            bool[] alive = { false, true, false, true, true };

            Assert.That(s.RecallGroup(4, alive, add: false), Is.True);
            Assert.That(Selected(s), Is.EqualTo(new[] { 1, 4 }));

            Assert.That(s.RecallGroup(5, All, add: false), Is.False, "groupe vide");
            Assert.That(Selected(s), Is.EqualTo(new[] { 1, 4 }));
            bool[] none = new bool[5];
            Assert.That(s.RecallGroup(4, none, add: false), Is.False, "tous morts");
            Assert.That(Selected(s), Is.EqualTo(new[] { 1, 4 }));
        }

        [Test]
        public void Prune_DropsDeadFromSelection()
        {
            var s = new UnitSelection(5);
            s.SelectBox(0f, 0f, 400f, 400f, X, Y, All, add: false);

            s.Prune(new[] { true, false, true, false, true });

            Assert.That(Selected(s), Is.EqualTo(new[] { 0, 2, 4 }));
        }

        [TestCase(0)]
        [TestCase(10)]
        public void Groups_OutsideOneToNine_Throw(int group)
        {
            var s = new UnitSelection(5);

            Assert.Throws<ArgumentOutOfRangeException>(() => s.AssignGroup(group));
            Assert.Throws<ArgumentOutOfRangeException>(() => s.RecallGroup(group, All, add: false));
        }

        [Test]
        public void Spans_ShorterThanCapacity_Throw()
        {
            var s = new UnitSelection(5);

            Assert.Throws<ArgumentException>(() => s.SelectBox(0f, 0f, 1f, 1f, X, Y, new bool[2], add: false));
        }
    }
}
