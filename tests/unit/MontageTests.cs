// Tests d'acceptation T-S0-03 : montage C# pur (package Unity local + projets .NET).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Xml.Linq;
using NUnit.Framework;

namespace Tests.Unit
{
    [TestFixture]
    public class MontageTests
    {
        // Dépendances directes, chapitre 3 de la roadmap (tableau « Assemblies »).
        private static readonly Dictionary<string, string[]> Chapitre3 = new()
        {
            ["Core.Math"] = Array.Empty<string>(),
            ["Core.Data"] = new[] { "Core.Math" },
            ["Core.Sim"] = new[] { "Core.Math" },
            ["Sim.Tactical"] = new[] { "Core.Math", "Core.Data", "Core.Sim" },
            ["Sim.Strategic"] = new[] { "Core.Math", "Core.Data", "Core.Sim" },
            ["Sim.Bridge"] = new[] { "Sim.Tactical", "Sim.Strategic" },
            ["AI.Tactical"] = new[] { "Sim.Tactical", "Sim.Strategic", "Sim.Bridge" },
            ["AI.Strategic"] = new[] { "Sim.Tactical", "Sim.Strategic", "Sim.Bridge" },
            ["Net"] = new[] { "Core.Sim" },
            ["Mod.API"] = new[] { "Core.Data" },
        };

        public static IEnumerable<string> Assemblies => Chapitre3.Keys.OrderBy(k => k, StringComparer.Ordinal);

        // Unity ne rend pas les références transitives : asmdef et csproj listent la fermeture complète.
        private static SortedSet<string> Fermeture(string assembly)
        {
            var result = new SortedSet<string>(StringComparer.Ordinal);
            var pile = new Stack<string>(Chapitre3[assembly]);
            while (pile.Count > 0)
            {
                var a = pile.Pop();
                if (result.Add(a)) foreach (var d in Chapitre3[a]) pile.Push(d);
            }
            return result;
        }

        private static string Racine
        {
            get
            {
                var dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
                while (dir != null && !File.Exists(Path.Combine(dir.FullName, "CLAUDE.md"))) dir = dir.Parent;
                Assert.That(dir, Is.Not.Null, "racine du dépôt introuvable");
                return dir!.FullName;
            }
        }

        private static string Chemin(params string[] parts) => Path.Combine(new[] { Racine }.Concat(parts).ToArray());

        [Test]
        public void PackageUnity_Declare_NomVersionEtUnity6()
        {
            var path = Chemin("sim", "package.json");
            Assert.That(File.Exists(path), Is.True, "sim/package.json absent");
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            var root = doc.RootElement;
            Assert.That(root.GetProperty("name").GetString(), Does.Match(@"^com\.[a-z0-9-]+(\.[a-z0-9-]+)+$"));
            Assert.That(root.GetProperty("version").GetString(), Does.Match(@"^\d+\.\d+\.\d+$"));
            Assert.That(root.GetProperty("unity").GetString(), Does.StartWith("6000."));
        }

        [TestCaseSource(nameof(Assemblies))]
        public void Asmdef_ChaqueAssembly_SansMoteurEtDependancesDuChapitre3(string assembly)
        {
            var path = Chemin("sim", assembly, assembly + ".asmdef");
            Assert.That(File.Exists(path), Is.True, path + " absent");
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            var root = doc.RootElement;
            Assert.That(root.GetProperty("name").GetString(), Is.EqualTo(assembly));
            Assert.That(root.GetProperty("rootNamespace").GetString(), Is.EqualTo(assembly));
            Assert.That(root.GetProperty("noEngineReferences").GetBoolean(), Is.True, "noEngineReferences doit valoir true");
            Assert.That(root.GetProperty("overrideReferences").GetBoolean(), Is.False);
            Assert.That(root.GetProperty("allowUnsafeCode").GetBoolean(), Is.False);
            var refs = root.GetProperty("references").EnumerateArray().Select(e => e.GetString()!).ToArray();
            Assert.That(refs, Is.EquivalentTo(Fermeture(assembly)));
        }

        [TestCaseSource(nameof(Assemblies))]
        public void Csproj_ChaqueAssembly_MemesSourcesEtMemesDependancesQueAsmdef(string assembly)
        {
            var path = Chemin("sim", assembly, assembly + ".csproj");
            Assert.That(File.Exists(path), Is.True, path + " absent");
            var xml = XDocument.Load(path);
            // Les sources sont celles du dossier, comme pour l'asmdef : aucune inclusion ni exclusion manuelle.
            Assert.That(xml.Descendants("Compile"), Is.Empty, "aucun élément <Compile> : glob par défaut du dossier");
            Assert.That(xml.Descendants("EnableDefaultCompileItems"), Is.Empty);
            var refs = xml.Descendants("ProjectReference")
                .Select(e => Path.GetFileNameWithoutExtension(e.Attribute("Include")!.Value.Replace('\\', '/')))
                .ToArray();
            Assert.That(refs, Is.EquivalentTo(Fermeture(assembly)));
            Assert.That(xml.Descendants("PackageReference"), Is.Empty, "aucun paquet NuGet dans la simulation");
        }

        [Test]
        public void ReglagesSim_CiblentUnity_NetStandard21CSharp9SansTransitivite()
        {
            var xml = XDocument.Load(Chemin("sim", "Directory.Build.props"));
            string Prop(string name) => xml.Descendants(name).Single().Value;
            Assert.That(Prop("TargetFramework"), Is.EqualTo("netstandard2.1"));
            Assert.That(Prop("LangVersion"), Is.EqualTo("9.0"));
            Assert.That(Prop("DisableTransitiveProjectReferences"), Is.EqualTo("true"));
            Assert.That(Prop("AllowUnsafeBlocks"), Is.EqualTo("false"));
        }

        [Test]
        public void Solution_ContientTousLesProjetsSimEtTests()
        {
            var sln = Chemin("sim", "Sim.sln");
            Assert.That(File.Exists(sln), Is.True, "sim/Sim.sln absent");
            var texte = File.ReadAllText(sln).Replace('\\', '/');
            var projets = Directory.EnumerateFiles(Chemin("sim"), "*.csproj", SearchOption.AllDirectories)
                .Concat(Directory.EnumerateFiles(Chemin("tests"), "*.csproj", SearchOption.AllDirectories))
                .Select(p => Path.GetRelativePath(Chemin("sim"), p).Replace('\\', '/'))
                .ToArray();
            Assert.That(projets.Length, Is.EqualTo(Chapitre3.Count + 2));
            foreach (var p in projets) Assert.That(texte, Does.Contain("\"" + p + "\""), p + " absent de la solution");
        }

        [Test]
        public void ProjetsDeTest_NUnitPartout_FsCheckPourLesProprietes_AucunAutreCadre()
        {
            var fichiers = Directory.EnumerateFiles(Chemin("tests"), "*.*", SearchOption.AllDirectories)
                .Where(f => f.EndsWith(".csproj") || f.EndsWith(".props"))
                .Where(f => !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar));
            foreach (var f in fichiers)
            {
                var t = File.ReadAllText(f);
                Assert.That(t, Does.Not.Contain("xunit").IgnoreCase, f);
                Assert.That(t, Does.Not.Contain("MSTest").IgnoreCase, f);
            }
            Assert.That(File.ReadAllText(Chemin("tests", "Directory.Build.props")), Does.Contain("Include=\"NUnit\""));
            Assert.That(File.ReadAllText(Chemin("tests", "property", "Tests.Property.csproj")), Does.Contain("Include=\"FsCheck.NUnit\""));
        }

        [Test]
        public void SortiesDeBuild_HorsDuPackage_PasDeBinNiObjSousSim()
        {
            var parasites = Directory.EnumerateDirectories(Chemin("sim"), "*", SearchOption.AllDirectories)
                .Where(d => Path.GetFileName(d) is "bin" or "obj")
                .ToArray();
            Assert.That(parasites, Is.Empty, "Unity importerait ces dossiers comme sources du package");
        }

        [TestCaseSource(nameof(Assemblies))]
        public void AssemblyCompilee_ParDotnet_SansReferenceUnity(string assembly)
        {
            var dll = Path.Combine(TestContext.CurrentContext.TestDirectory, assembly + ".dll");
            Assert.That(File.Exists(dll), Is.True, assembly + ".dll non compilée par le projet de test");
            var asm = Assembly.LoadFrom(dll);
            Assert.That(asm.GetName().Name, Is.EqualTo(assembly));
            Assert.That(asm.GetReferencedAssemblies().Select(r => r.Name), Has.None.StartsWith("Unity"));
        }
    }
}
