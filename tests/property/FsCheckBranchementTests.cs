// T-S0-03 : vérifie que FsCheck tourne sous NUnit (dotnet test). Aucune règle de jeu ici.
using NUnit.Framework;

namespace Tests.Property
{
    [TestFixture]
    public class FsCheckBranchementTests
    {
        [FsCheck.NUnit.Property]
        public bool AdditionEntiere_Commutative_PourTousEntiers(long a, long b) => unchecked(a + b) == unchecked(b + a);
    }
}
