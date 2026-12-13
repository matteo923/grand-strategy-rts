// T-S5-01 : tests d'acceptation des données de véhicules, écrits depuis la spécification du ticket et la roadmap (S5) :
// schéma vehicle (masse, moteur, vitesses, épaisseur et pente par face de coque et de tourelle, composants, postes
// d'équipage, armes et munitions) ; six véhicules d'essai (char léger, char moyen, canon antichar tracté, camion,
// semi-chenillé, voiture blindée). Obus : pénétration à 0° aux distances 100, 500, 1 000, 1 500 et 2 000 m ; charge
// creuse constante avec la distance ; explosif sans table (pénétration tirée du calibre). Règle de données historiques :
// chiffres de blindage, de pénétration et de masse renvoyés à docs/historical/ avec une certitude.
// Les documents jouets ci-dessous ne sont pas des données de jeu.
using System;
using System.IO;
using System.Linq;
using Core.Data;
using Core.Math;
using NUnit.Framework;
using Sim.Tactical.Combat;
using Sim.Tactical.Vehicles;

namespace Tests.Unit
{
    [TestFixture]
    public class VehicleDataTests
    {
        private static readonly int[] RoadmapRanges = { 100, 500, 1000, 1500, 2000 };

        private static string Root()
        {
            var dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "CLAUDE.md")))
            {
                dir = dir.Parent;
            }
            Assert.That(dir, Is.Not.Null, "racine du dépôt introuvable");
            return dir!.FullName;
        }

        private static string RepoFile(params string[] parts) => File.ReadAllText(Path.Combine(Root(), Path.Combine(parts)));

        private static VehicleDefinition[] Vehicles()
        {
            DataRegistry<VehicleDefinition> r = VehicleDefinition.Load(new StrictJsonReader(), RepoFile("data", "base", "vehicles", "vehicles.json"), "vehicles.json");
            return Enumerable.Range(0, r.Count).Select(i => r[i]).ToArray();
        }

        private static DataRegistry<ShellDefinition> Shells() =>
            ShellDefinition.Load(new StrictJsonReader(), RepoFile("data", "base", "weapons", "shells.json"), "shells.json");

        private static double D(Fix f) => f.Raw / 4294967296.0;

        private const string Face = "{\"thickness_mm\": 10, \"slope_deg\": 0, \"material\": \"rolled\"}";
        private const string Hull = "{\"front\": " + Face + ", \"side\": " + Face + ", \"rear\": " + Face + ", \"top\": " + Face + ", \"bottom\": " + Face + "}";
        private const string Turret = "{\"front\": " + Face + ", \"side\": " + Face + ", \"rear\": " + Face + ", \"top\": " + Face + "}";
        private const string Gun = "{\"mount\": \"turret\", \"designation\": \"canon jouet\", \"ammo\": [{\"shell\": \"shell.test.ap\", \"rounds\": 10}]}";

        private static string ToyVehicle(string armor = "{\"hull\": " + Hull + ", \"turret\": " + Turret + "}", string weapons = "[" + Gun + "]",
            string mobility = "tracked", string engine = ", \"engine\": {\"designation\": \"moteur jouet\", \"power_hp\": 100}") =>
            "{\"entries\": [{\"id\": \"vehicle.test.tank\", \"name\": \"vehicle.test.tank.name\", \"class\": \"light_tank\","
            + " \"mobility\": \"" + mobility + "\", \"mass_t\": 10" + engine + ", \"speed_kmh\": {\"road\": 40, \"offroad\": 20},"
            + " \"armor\": " + armor + ", \"components\": [{\"kind\": \"engine\", \"part\": \"hull\"}],"
            + " \"crew\": [{\"roles\": [\"commander\", \"gunner\"], \"part\": \"turret\"}, {\"roles\": [\"driver\"], \"part\": \"hull\"}],"
            + " \"weapons\": " + weapons + ", \"certainty\": \"incertain\", \"sources\": []}]}";

        private static VehicleDefinition LoadVehicle(string text) => VehicleDefinition.Load(new StrictJsonReader(), text, "toy.json")[0];

        private static string ToyShell(string kind, string penetration) =>
            "{\"entries\": [{\"id\": \"shell.test.ap\", \"designation\": \"obus jouet\", \"kind\": \"" + kind + "\", \"caliber_mm\": 75"
            + penetration + ", \"certainty\": \"incertain\", \"sources\": []}]}";

        private const string Table = ", \"penetration\": [{\"range_m\": 100, \"mm\": 90}, {\"range_m\": 500, \"mm\": 80}, {\"range_m\": 1000, \"mm\": 70},"
            + " {\"range_m\": 1500, \"mm\": 60}, {\"range_m\": 2000, \"mm\": 50}]";

        private static ShellDefinition LoadShell(string text) => ShellDefinition.Load(new StrictJsonReader(), text, "toy.json")[0];

        [Test]
        public void Shipped_SixVehiculesDEssai_UnParClasseDemandee()
        {
            VehicleDefinition[] v = Vehicles();
            Assert.That(v.Length, Is.EqualTo(6));
            VehicleClass[] expected =
            {
                VehicleClass.LightTank, VehicleClass.MediumTank, VehicleClass.AntiTankGun, VehicleClass.Truck,
                VehicleClass.HalfTrack, VehicleClass.ArmoredCar,
            };
            Assert.That(v.Select(x => x.Class), Is.EquivalentTo(expected));
            Assert.That(v.Single(x => x.Class == VehicleClass.AntiTankGun).Mobility, Is.EqualTo(Mobility.Towed), "canon antichar tracté");
            Assert.That(v.Single(x => x.Class == VehicleClass.HalfTrack).Mobility, Is.EqualTo(Mobility.HalfTracked));
            Assert.That(v.Single(x => x.Class == VehicleClass.ArmoredCar).Mobility, Is.EqualTo(Mobility.Wheeled));
        }

        [Test]
        public void Shipped_ChaqueVehicule_MasseMoteurEtVitessesCoherents()
        {
            foreach (VehicleDefinition v in Vehicles())
            {
                Assert.That(v.Id, Does.Match(@"^vehicle\.[a-z]{3}\.[a-z0-9_]+$"), v.Id);
                Assert.That(v.NameKey, Is.EqualTo(v.Id + ".name"));
                Assert.That(D(v.MassTonnes), Is.GreaterThan(0).And.LessThan(100), v.Id);
                Assert.That(v.HasEngine, Is.EqualTo(v.Mobility != Mobility.Towed), $"{v.Id} : moteur sauf pour un canon tracté");
                if (v.HasEngine)
                {
                    Assert.That(v.EngineDesignation, Is.Not.Empty, v.Id);
                    Assert.That(D(v.EnginePowerHp), Is.GreaterThan(0), v.Id);
                }
                Assert.That(D(v.OffroadSpeedKmh), Is.GreaterThan(0), v.Id);
                Assert.That(v.OffroadSpeedKmh, Is.LessThanOrEqualTo(v.RoadSpeedKmh), $"{v.Id} : plus vite hors route que sur route");
            }
        }

        [Test]
        public void Shipped_Blindage_ToutesLesFacesDeCoqueEtDeTourelle()
        {
            foreach (VehicleDefinition v in Vehicles())
            {
                foreach (ArmorSide side in Enum.GetValues(typeof(ArmorSide)))
                {
                    CheckFace(v, VehiclePart.Hull, side);
                    if (v.HasTurret && side != ArmorSide.Bottom)
                    {
                        CheckFace(v, VehiclePart.Turret, side);
                    }
                }
            }
            VehicleDefinition[] all = Vehicles();
            Assert.That(all.Where(v => v.Class == VehicleClass.LightTank || v.Class == VehicleClass.MediumTank).All(v => v.HasTurret), "chars à tourelle");
            Assert.That(all.Single(v => v.Class == VehicleClass.Truck).Armor(VehiclePart.Hull, ArmorSide.Front).ThicknessMm, Is.EqualTo(Fix.Zero), "camion non blindé");
            VehicleDefinition medium = all.Single(v => v.Class == VehicleClass.MediumTank);
            VehicleDefinition light = all.Single(v => v.Class == VehicleClass.LightTank);
            Assert.That(medium.Armor(VehiclePart.Hull, ArmorSide.Side).ThicknessMm, Is.LessThan(medium.Armor(VehiclePart.Hull, ArmorSide.Front).ThicknessMm), "flanc plus mince que l'avant");
            Assert.That(medium.MassTonnes, Is.GreaterThan(light.MassTonnes));
        }

        private static void CheckFace(VehicleDefinition v, VehiclePart part, ArmorSide side)
        {
            ArmorFace f = v.Armor(part, side);
            Assert.That(D(f.ThicknessMm), Is.InRange(0, 300), $"{v.Id} {part} {side}");
            Assert.That(D(f.SlopeDeg), Is.GreaterThanOrEqualTo(0).And.LessThan(90), $"{v.Id} {part} {side}");
        }

        [Test]
        public void Shipped_EquipageEtComposants_SelonLaClasse()
        {
            foreach (VehicleDefinition v in Vehicles())
            {
                CrewRole all = v.Crew.Aggregate((CrewRole)0, (a, s) => a | s.Roles);
                Assert.That(v.Crew.Count, Is.GreaterThanOrEqualTo(1), v.Id);
                Assert.That(v.HasEngine ? all.HasFlag(CrewRole.Driver) : !all.HasFlag(CrewRole.Driver), $"{v.Id} : pilote si et seulement si moteur");
                bool gun = v.Weapons.Any(w => w.IsGun);
                if (gun)
                {
                    Assert.That(all.HasFlag(CrewRole.Gunner) && all.HasFlag(CrewRole.Commander), $"{v.Id} : canon servi par un tireur et un chef");
                    Assert.That(v.Components.Any(c => c.Kind == ComponentKind.MainGun), v.Id);
                    Assert.That(v.Components.Any(c => c.Kind == ComponentKind.AmmoRack), v.Id);
                }
                Assert.That(v.Components.Any(c => c.Kind == ComponentKind.Engine), Is.EqualTo(v.HasEngine), v.Id);
                Assert.That(v.Components.Any(c => c.Kind == ComponentKind.FuelTank), Is.EqualTo(v.HasEngine), v.Id);
                Assert.That(v.Components.Any(c => c.Kind == ComponentKind.Tracks), Is.EqualTo(v.Mobility == Mobility.Tracked || v.Mobility == Mobility.HalfTracked), v.Id);
                Assert.That(v.Components.Any(c => c.Kind == ComponentKind.Wheels), Is.EqualTo(v.Mobility != Mobility.Tracked), v.Id);
                Assert.That(v.Components.All(c => v.HasTurret || c.Part == VehiclePart.Hull), $"{v.Id} : composant en tourelle sans tourelle");
                Assert.That(v.Crew.All(s => v.HasTurret || s.Part == VehiclePart.Hull), $"{v.Id} : poste en tourelle sans tourelle");
            }
            Assert.That(Vehicles().Single(v => v.Class == VehicleClass.MediumTank).Crew.Count, Is.EqualTo(5), "char moyen à cinq postes");
        }

        [Test]
        public void Shipped_ArmesEtMunitions_RenvoientAuxCatalogues()
        {
            DataRegistry<ShellDefinition> shells = Shells();
            DataRegistry<WeaponDefinition> weapons = WeaponDefinition.Load(new StrictJsonReader(), RepoFile("data", "base", "weapons", "weapons.json"), "weapons.json");
            foreach (VehicleDefinition v in Vehicles())
            {
                foreach (VehicleWeapon w in v.Weapons)
                {
                    if (w.IsGun)
                    {
                        Assert.That(w.AmmoCount, Is.GreaterThanOrEqualTo(1), v.Id);
                        int caliber = -1;
                        for (int i = 0; i < w.AmmoCount; i++)
                        {
                            Assert.That(shells.TryGetIndex(w.AmmoShell(i), out int s), $"{v.Id} : obus {w.AmmoShell(i)} inconnu");
                            Assert.That(w.AmmoRounds(i), Is.GreaterThan(0), v.Id);
                            int c = (int)shells[s].CaliberMm;
                            Assert.That(caliber < 0 || caliber == c, $"{v.Id} : obus de calibres différents sur un même canon");
                            caliber = c;
                        }
                    }
                    else
                    {
                        Assert.That(weapons.TryGetIndex(w.WeaponId, out _), $"{v.Id} : arme {w.WeaponId} inconnue");
                        Assert.That(w.Rounds, Is.GreaterThan(0), v.Id);
                    }
                }
            }
            foreach (VehicleClass armed in new[] { VehicleClass.LightTank, VehicleClass.MediumTank, VehicleClass.AntiTankGun, VehicleClass.ArmoredCar })
            {
                VehicleDefinition v = Vehicles().Single(x => x.Class == armed);
                VehicleWeapon main = v.Weapons.Single(w => w.IsGun);
                Assert.That(Enumerable.Range(0, main.AmmoCount).Any(i => shells[shells.IndexOf(main.AmmoShell(i))].Kind == ShellKind.ArmorPiercing), $"{v.Id} : perforant");
            }
            Assert.That(Vehicles().Single(x => x.Class == VehicleClass.Truck).Weapons, Is.Empty);
        }

        [Test]
        public void Shipped_Obus_TablesAuxDistancesDeLaRoadmap()
        {
            DataRegistry<ShellDefinition> shells = Shells();
            for (int i = 0; i < shells.Count; i++)
            {
                ShellDefinition s = shells[i];
                Assert.That(s.Id, Does.Match(@"^shell\.[a-z]{3}\.[a-z0-9_]+$"));
                Assert.That(D(s.CaliberMm), Is.GreaterThan(0), s.Id);
                if (s.Kind == ShellKind.HighExplosive)
                {
                    Assert.That(s.PenetrationPointCount, Is.Zero, $"{s.Id} : explosif sans table");
                    continue;
                }
                Assert.That(Enumerable.Range(0, s.PenetrationPointCount).Select(k => (int)s.PenetrationRange(k)), Is.EqualTo(RoadmapRanges), s.Id);
                for (int k = 1; k < s.PenetrationPointCount; k++)
                {
                    if (s.Kind == ShellKind.HollowCharge)
                    {
                        Assert.That(s.PenetrationMm(k), Is.EqualTo(s.PenetrationMm(0)), $"{s.Id} : charge creuse constante");
                    }
                    else
                    {
                        Assert.That(s.PenetrationMm(k), Is.LessThan(s.PenetrationMm(k - 1)), $"{s.Id} : pénétration décroissante");
                    }
                }
            }
        }

        [Test]
        public void Shipped_ChiffresHistoriques_SourcesDansDocsHistoricalAvecCertitude()
        {
            string table = RepoFile("docs", "historical", "vehicules.md");
            Assert.That(table, Does.Contain("| Certitude |"), "colonne de certitude");
            foreach (string kind in new[] { "vehicles/vehicles", "weapons/shells" })
            {
                JsonValue doc = new StrictJsonReader().Parse(RepoFile(("data/base/" + kind + ".json").Split('/')), kind);
                JsonValue entries = doc.Get("entries");
                for (int i = 0; i < entries.Count; i++)
                {
                    string id = entries[i].Get("id").AsString();
                    Assert.That(entries[i].Get("certainty").AsString(), Is.AnyOf("certain", "probable", "incertain"), id);
                    JsonValue sources = entries[i].Get("sources");
                    Assert.That(Enumerable.Range(0, sources.Count).Any(k => sources[k].AsString().StartsWith("docs/historical/vehicules.md", StringComparison.Ordinal)), $"{id} : renvoi vers docs/historical/");
                    Assert.That(table, Does.Contain("`" + id + "`"), $"{id} absent de la table historique");
                }
            }
        }

        [Test]
        public void Load_JouetComplet_LuSansErreur()
        {
            VehicleDefinition v = LoadVehicle(ToyVehicle());
            Assert.That(v.HasTurret);
            Assert.That(v.Armor(VehiclePart.Turret, ArmorSide.Front).Material, Is.EqualTo(ArmorMaterial.Rolled));
            Assert.That(v.Crew[0].Roles, Is.EqualTo(CrewRole.Commander | CrewRole.Gunner));
            Assert.That(v.Weapons[0].AmmoShell(0), Is.EqualTo("shell.test.ap"));
            Assert.That(LoadShell(ToyShell("armor_piercing", Table)).PenetrationMm(2), Is.EqualTo((Fix)70));
        }

        [TestCase("{\"hull\": " + Hull + ", \"turret\": {\"front\": " + Face + "}}", TestName = "Load_TourelleIncomplete_Refusee")]
        [TestCase("{\"hull\": {\"front\": " + Face + "}}", TestName = "Load_CoqueIncomplete_Refusee")]
        [TestCase("{\"hull\": " + Hull + ", \"turret\": {\"front\": " + Face + ", \"side\": " + Face + ", \"rear\": " + Face + ", \"top\": " + Face + ", \"bottom\": " + Face + "}}", TestName = "Load_PlancherDeTourelle_Refuse")]
        [TestCase("{\"hull\": " + Hull + ", \"turret\": " + Turret + ", \"cupola\": " + Turret + "}", TestName = "Load_PartieInconnue_Refusee")]
        public void Load_BlindageMalForme_Refuse(string armor)
        {
            Assert.Throws<JsonDataException>(() => LoadVehicle(ToyVehicle(armor)));
        }

        [Test]
        public void Load_PenteDe90Degres_Refusee()
        {
            string bad = "{\"hull\": " + Hull.Replace("\"slope_deg\": 0", "\"slope_deg\": 90") + ", \"turret\": " + Turret + "}";
            Assert.Throws<JsonDataException>(() => LoadVehicle(ToyVehicle(bad)));
        }

        [Test]
        public void Load_ArmeAmbigueOuIncomplete_Refusee()
        {
            const string both = "[{\"mount\": \"coaxial\", \"weapon\": \"weapon.ger.mg34\", \"rounds\": 100, \"designation\": \"x\", \"ammo\": []}]";
            const string none = "[{\"mount\": \"coaxial\"}]";
            const string noAmmo = "[{\"mount\": \"turret\", \"designation\": \"canon\", \"ammo\": []}]";
            Assert.Throws<JsonDataException>(() => LoadVehicle(ToyVehicle(weapons: both)));
            Assert.Throws<JsonDataException>(() => LoadVehicle(ToyVehicle(weapons: none)));
            Assert.Throws<JsonDataException>(() => LoadVehicle(ToyVehicle(weapons: noAmmo)));
        }

        [Test]
        public void Load_MoteurEtMobilite_Coherents()
        {
            Assert.Throws<JsonDataException>(() => LoadVehicle(ToyVehicle(engine: "")), "véhicule motorisé sans moteur");
            Assert.Throws<JsonDataException>(() => LoadVehicle(ToyVehicle(mobility: "towed")), "canon tracté avec moteur");
            Assert.That(LoadVehicle(ToyVehicle(mobility: "towed", engine: "")).HasEngine, Is.False);
        }

        [Test]
        public void LoadShell_TablesSelonLeType()
        {
            Assert.Throws<JsonDataException>(() => LoadShell(ToyShell("armor_piercing", "")), "perforant sans table");
            Assert.Throws<JsonDataException>(() => LoadShell(ToyShell("high_explosive", Table)), "explosif avec table");
            Assert.Throws<JsonDataException>(() => LoadShell(ToyShell("hollow_charge", Table)), "charge creuse qui varie avec la distance");
            Assert.Throws<JsonDataException>(() => LoadShell(ToyShell("armor_piercing", Table.Replace("\"range_m\": 500", "\"range_m\": 50").Replace("\"range_m\": 100,", "\"range_m\": 600,"))), "distances non croissantes");
            Assert.Throws<JsonDataException>(() => LoadShell(ToyShell("armor_piercing", Table.Replace("\"mm\": 70", "\"mm\": 85"))), "pénétration qui remonte");
            Assert.That(LoadShell(ToyShell("high_explosive", "")).PenetrationPointCount, Is.Zero);
        }
    }
}
