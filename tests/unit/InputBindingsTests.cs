// T-S6-08 : tests d'acceptation des raccourcis reconfigurables, écrits depuis la roadmap (S6) avant le code : « système d'actions
// d'entrée avec écran de remappage et sauvegarde des profils (base de l'accessibilité, S40) ». Les actions et leurs touches par
// défaut viennent des données ; un remappage ne laisse jamais deux actions d'un même contexte (ou une action globale et une autre)
// sur la même touche ; les touches réservées de l'écran (annuler, effacer) ne s'assignent pas ; un profil sauvegardé se relit à
// l'identique, tolère une action disparue ou nouvelle des données, et le profil actif est retenu.
using System;
using System.IO;
using Core.Data;
using Game.Presentation.Controls;
using NUnit.Framework;

namespace Tests.Unit
{
    [TestFixture]
    public class InputBindingsTests
    {
        private const string Hold = "action.order.hold";
        private const string Retreat = "action.order.retreat";
        private const string Reload = "action.direct.reload";
        private const string Crouch = "action.direct.crouch";
        private const string Pause = "action.speed.pause";
        private const string Faster = "action.speed.faster";

        internal static InputActionSet Actions() => InputActionSet.Load(new StrictJsonReader(),
            NavigationTests.RepoFile("data", "base", "input", "input_actions.json"), "input_actions.json");

        private static KeyBinding Key(string text)
        {
            Assert.That(KeyBinding.TryParse(text, out KeyBinding b), Is.True, text);
            return b;
        }

        private static string TempDir()
        {
            string dir = Path.Combine(Path.GetTempPath(), "gsr-controls-" + TestContext.CurrentContext.Test.ID);
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, true);
            }
            return dir;
        }

        [Test]
        public void Data_ActionsSortedNamedAndDefaultsWithoutConflict()
        {
            InputActionSet set = Actions();
            Assert.That(set.Count, Is.GreaterThanOrEqualTo(20));
            Assert.That(set.Slots, Is.EqualTo(2));
            for (int i = 1; i < set.Count; i++)
            {
                Assert.That(string.CompareOrdinal(set.IdAt(i - 1), set.IdAt(i)), Is.LessThan(0));
            }
            foreach (string language in new[] { "fr", "en" })
            {
                LocalizationTable table = LocalizationTable.Load(new StrictJsonReader(), language, new[] { "controls.json" },
                    new[] { NavigationTests.RepoFile("data", "loc", language, "controls.json") });
                for (int i = 0; i < set.Count; i++)
                {
                    Assert.That(table.TryGet(set.NameAt(i), out string text) && !string.IsNullOrWhiteSpace(text), Is.True, set.IdAt(i));
                    Assert.That(table.TryGet(ControlsText.Context(set.ContextAt(i)), out _), Is.True, set.ContextAt(i));
                }
                foreach (string key in ControlsText.Keys)
                {
                    Assert.That(table.TryGet(key, out string text) && !string.IsNullOrWhiteSpace(text), Is.True, $"{language} : {key}");
                }
            }
            InputProfile profile = InputProfile.CreateDefault(set, "default");
            Assert.That(profile.Get(set.IndexOf(Pause), 0), Is.EqualTo(Key("Space")));
            Assert.That(profile.Get(set.IndexOf(Faster), 1), Is.EqualTo(Key("PageUp")));
            Assert.That(profile.Get(set.IndexOf("action.order.fire_arc_clear"), 0), Is.EqualTo(Key("Ctrl+V")));
            Assert.That(profile.ConflictCount(), Is.Zero);
            Assert.That(set.IndexOf("action.nope"), Is.EqualTo(-1));
        }

        [Test]
        public void Data_InvalidSetRejected()
        {
            const string head = "{\"slots\": 1, \"cancel_key\": \"Escape\", \"clear_key\": \"Backspace\", \"contexts\": [\"global\", \"rts\"], \"entries\": [";
            const string tail = "], \"certainty\": \"certain\", \"sources\": []}";
            string[] bad =
            {
                "{\"id\": \"action.a\", \"name\": \"n.a\", \"context\": \"rts\", \"keys\": [\"A\", \"B\"]}", // plus de touches que d'emplacements
                "{\"id\": \"action.a\", \"name\": \"n.a\", \"context\": \"rts\", \"keys\": [\"Escape\"]}", // touche réservée
                "{\"id\": \"action.a\", \"name\": \"n.a\", \"context\": \"rts\", \"keys\": [\"Ctrl+\"]}", // touche mal écrite
                "{\"id\": \"action.a\", \"name\": \"n.a\", \"context\": \"rts\", \"keys\": [\"H\"]}, {\"id\": \"action.b\", \"name\": \"n.b\", \"context\": \"global\", \"keys\": [\"H\"]}",
                "{\"id\": \"action.a\", \"name\": \"n.a\", \"context\": \"rts\", \"keys\": []}, {\"id\": \"action.a\", \"name\": \"n.b\", \"context\": \"rts\", \"keys\": []}",
                "{\"id\": \"action.a\", \"name\": \"n.a\", \"context\": \"air\", \"keys\": []}", // contexte inconnu
            };
            foreach (string entries in bad)
            {
                Assert.Throws<JsonDataException>(() => InputActionSet.Load(new StrictJsonReader(), head + entries + tail, "x.json"), entries);
            }
        }

        [Test]
        public void KeyBinding_ParsesAndFormatsCanonically()
        {
            Assert.That(Key("Shift+Ctrl+V").ToString(), Is.EqualTo("Ctrl+Shift+V"));
            Assert.That(Key("Alt+Ctrl+Shift+Mouse0").Modifiers, Is.EqualTo(KeyModifiers.Ctrl | KeyModifiers.Alt | KeyModifiers.Shift));
            Assert.That(Key("F11").Key, Is.EqualTo("F11"));
            Assert.That(Key("F11").Modifiers, Is.EqualTo(KeyModifiers.None));
            Assert.That(Key("LeftShift").ToString(), Is.EqualTo("LeftShift"));
            Assert.That(KeyBinding.None.IsEmpty, Is.True);
            Assert.That(KeyBinding.None.ToString(), Is.EqualTo(""));
            Assert.That(KeyBinding.TryParse("", out KeyBinding empty) && empty.IsEmpty, Is.True);
            foreach (string bad in new[] { "Ctrl+", "+V", "Foo+V", "Ctrl+Ctrl+V", "Page Up", "V+Ctrl", "É" })
            {
                Assert.That(KeyBinding.TryParse(bad, out _), Is.False, bad);
            }
            Assert.That(new KeyBinding("V", KeyModifiers.Ctrl), Is.EqualTo(Key("Ctrl+V")));
            Assert.That(Key("V"), Is.Not.EqualTo(Key("Ctrl+V")));
        }

        [Test]
        public void KeyBinding_PressNeedsExactModifiersHoldToleratesExtras()
        {
            KeyBinding v = Key("V"), clear = Key("Ctrl+V");
            Assert.That(v.Accepts(KeyModifiers.None, exact: true), Is.True);
            Assert.That(v.Accepts(KeyModifiers.Ctrl, exact: true), Is.False); // Ctrl+V n'est pas V
            Assert.That(clear.Accepts(KeyModifiers.Ctrl, exact: true), Is.True);
            Assert.That(clear.Accepts(KeyModifiers.None, exact: true), Is.False);
            Assert.That(Key("W").Accepts(KeyModifiers.Shift, exact: false), Is.True); // avancer en courant
            Assert.That(clear.Accepts(KeyModifiers.Shift, exact: false), Is.False);
            Assert.That(KeyBinding.None.Accepts(KeyModifiers.None, exact: false), Is.False);
        }

        [Test]
        public void Profile_MoreSpecificBindingShadowsTheBareKey()
        {
            InputActionSet set = Actions();
            InputProfile p = InputProfile.CreateDefault(set, "default");
            int arc = set.IndexOf("action.order.fire_arc"), hold = set.IndexOf(Hold);
            Assert.That(p.Shadowed(arc, 0, KeyModifiers.Ctrl), Is.True); // Ctrl+V : effacer, pas poser l'arc
            Assert.That(p.Shadowed(arc, 0, KeyModifiers.None), Is.False);
            Assert.That(p.Shadowed(arc, 0, KeyModifiers.Shift), Is.False); // Maj met l'ordre en file
            Assert.That(p.Shadowed(hold, 0, KeyModifiers.Ctrl), Is.False);
            Assert.That(p.Shadowed(set.IndexOf("action.order.fire_arc_clear"), 0, KeyModifiers.Ctrl), Is.False);
        }

        [Test]
        public void Rebind_SameContextTakesTheKeyFromTheOtherAction()
        {
            InputActionSet set = Actions();
            InputProfile p = InputProfile.CreateDefault(set, "default");
            int hold = set.IndexOf(Hold), retreat = set.IndexOf(Retreat);
            RebindResult r = p.Rebind(hold, 0, Key("R"));
            Assert.That(r.Applied, Is.True);
            Assert.That(r.Displaced, Is.EqualTo(retreat));
            Assert.That(r.DisplacedSlot, Is.EqualTo(0));
            Assert.That(p.Get(hold, 0), Is.EqualTo(Key("R")));
            Assert.That(p.Get(retreat, 0).IsEmpty, Is.True);
            Assert.That(p.Get(set.IndexOf(Reload), 0), Is.EqualTo(Key("R"))); // autre contexte : intact
            Assert.That(p.ConflictCount(), Is.Zero);
        }

        [Test]
        public void Rebind_OtherContextsShareKeysButGlobalConflictsWithAll()
        {
            InputActionSet set = Actions();
            InputProfile p = InputProfile.CreateDefault(set, "default");
            int crouch = set.IndexOf(Crouch), hold = set.IndexOf(Hold), pause = set.IndexOf(Pause);
            Assert.That(p.Rebind(crouch, 0, Key("H")).Displaced, Is.EqualTo(-1)); // contrôle direct et vue RTS
            Assert.That(p.Get(hold, 0), Is.EqualTo(Key("H")));
            RebindResult r = p.Rebind(pause, 1, Key("H")); // global : prend H aux deux
            Assert.That(r.Applied, Is.True);
            Assert.That(r.Displaced, Is.EqualTo(crouch).Or.EqualTo(hold));
            Assert.That(p.Get(hold, 0).IsEmpty && p.Get(crouch, 0).IsEmpty, Is.True);
            Assert.That(p.ConflictCount(), Is.Zero);
            Assert.That(p.Rebind(hold, 0, Key("Space")).Displaced, Is.EqualTo(pause));
            Assert.That(p.Get(pause, 0).IsEmpty, Is.True);
        }

        [Test]
        public void Rebind_ReservedRefusedEmptyClearsSameActionOtherSlotMoved()
        {
            InputActionSet set = Actions();
            InputProfile p = InputProfile.CreateDefault(set, "default");
            int faster = set.IndexOf(Faster);
            Assert.That(p.Rebind(faster, 0, set.CancelKey).Applied, Is.False);
            Assert.That(p.Rebind(faster, 0, set.ClearKey).Applied, Is.False);
            Assert.That(p.Rebind(faster, 0, Key("Shift+Backspace")).Applied, Is.True); // seule la touche nue est réservée
            Assert.That(p.Rebind(faster, 1, KeyBinding.None).Applied, Is.True);
            Assert.That(p.Get(faster, 1).IsEmpty, Is.True);
            RebindResult r = p.Rebind(faster, 1, Key("Shift+Backspace")); // même action, autre emplacement : déplacé
            Assert.That(r.Displaced, Is.EqualTo(faster));
            Assert.That(r.DisplacedSlot, Is.EqualTo(0));
            Assert.That(p.Get(faster, 0).IsEmpty, Is.True);
            Assert.Throws<ArgumentOutOfRangeException>(() => p.Rebind(faster, set.Slots, Key("U")));
            p.ResetAll();
            Assert.That(p.Get(faster, 0), Is.EqualTo(Key("KeypadPlus")));
            Assert.That(p.Get(faster, 1), Is.EqualTo(Key("PageUp")));
        }

        [Test]
        public void Profile_SavedThenReloadedIdentical()
        {
            InputActionSet set = Actions();
            InputProfile p = InputProfile.CreateDefault(set, "gaucher");
            p.Rebind(set.IndexOf("action.direct.forward"), 0, Key("UpArrow"));
            p.Rebind(set.IndexOf(Hold), 1, Key("Alt+Shift+H"));
            p.Rebind(set.IndexOf(Retreat), 0, KeyBinding.None);
            string json = p.ToJson();
            Assert.That(p.ToJson(), Is.EqualTo(json)); // déterministe
            InputProfile back = InputProfile.Load(set, new StrictJsonReader(), json, "gaucher.json");
            Assert.That(back.Name, Is.EqualTo("gaucher"));
            Assert.That(back.ToJson(), Is.EqualTo(json));
            Assert.That(back.Get(set.IndexOf(Retreat), 0).IsEmpty, Is.True);
            Assert.That(back.Get(set.IndexOf(Hold), 1), Is.EqualTo(Key("Alt+Shift+H")));
        }

        [Test]
        public void Profile_ToleratesRemovedAndNewActionsRejectsCorruptFiles()
        {
            InputActionSet set = Actions();
            const string old = "{\"version\": 1, \"name\": \"vieux\", \"bindings\": {\"action.gone\": [\"Q\", \"\"], \"action.order.hold\": [\"N\", \"\"]}}";
            InputProfile p = InputProfile.Load(set, new StrictJsonReader(), old, "vieux.json");
            Assert.That(p.Get(set.IndexOf(Hold), 0), Is.EqualTo(Key("N")));
            Assert.That(p.Get(set.IndexOf(Pause), 0), Is.EqualTo(Key("Space"))); // absente du fichier : défaut
            const string clash = "{\"version\": 1, \"name\": \"x\", \"bindings\": {\"action.order.hold\": [\"R\", \"\"]}}";
            InputProfile q = InputProfile.Load(set, new StrictJsonReader(), clash, "x.json");
            Assert.That(q.Get(set.IndexOf(Retreat), 0).IsEmpty, Is.True); // le fichier l'emporte sur le défaut
            Assert.That(q.ConflictCount(), Is.Zero);
            string[] corrupt =
            {
                "{\"version\": 2, \"name\": \"x\", \"bindings\": {}}",
                "{\"version\": 1, \"name\": \"x\", \"bindings\": {\"action.order.hold\": [\"Ctrl+\", \"\"]}}",
                "{\"version\": 1, \"name\": \"x\", \"bindings\": {\"action.order.hold\": [\"A\", \"B\", \"C\"]}}",
                "{\"version\": 1, \"name\": \"Bad Name\", \"bindings\": {}}",
                "{\"version\": 1, \"name\": \"x\"",
            };
            foreach (string text in corrupt)
            {
                Assert.Throws<JsonDataException>(() => InputProfile.Load(set, new StrictJsonReader(), text, "x.json"), text);
            }
        }

        [Test]
        public void Store_ListsSavesLoadsAndRemembersActiveProfile()
        {
            InputActionSet set = Actions();
            string dir = TempDir();
            var store = new InputProfileStore(dir);
            Assert.That(store.Names(), Is.Empty);
            Assert.That(store.ActiveName, Is.EqualTo(InputProfileStore.DefaultName));
            InputProfile fresh = store.Load(set, new StrictJsonReader(), "zulu"); // absent : défauts
            Assert.That(fresh.ToJson(), Is.EqualTo(InputProfile.CreateDefault(set, "zulu").ToJson()));
            fresh.Rebind(set.IndexOf(Hold), 0, Key("N"));
            store.Save(fresh);
            store.Save(InputProfile.CreateDefault(set, "alpha"));
            Assert.That(store.Names(), Is.EqualTo(new[] { "alpha", "zulu" }));
            store.ActiveName = "zulu";
            var again = new InputProfileStore(dir);
            Assert.That(again.ActiveName, Is.EqualTo("zulu"));
            Assert.That(again.Load(set, new StrictJsonReader(), again.ActiveName).Get(set.IndexOf(Hold), 0), Is.EqualTo(Key("N")));
            Assert.That(InputProfileStore.IsValidName("profil_2-b"), Is.True);
            foreach (string bad in new[] { "", "../x", "Bad", "a b", new string('a', 33) })
            {
                Assert.That(InputProfileStore.IsValidName(bad), Is.False, bad);
            }
            Assert.Throws<ArgumentException>(() => again.ActiveName = "../x");
            Assert.Throws<ArgumentException>(() => InputProfile.CreateDefault(set, "a b"));
            Directory.Delete(dir, true);
        }
    }
}
