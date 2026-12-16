// T-S6-09 : tests d'acceptation de la bibliothèque d'interface, écrits depuis la roadmap (S6) avant le code : « composants UI
// Toolkit avec jetons de style (couleurs, tailles, espacements), mise à l'échelle de 80 à 150 %, gestion des langues ».
// Les jetons viennent des données (aucune couleur ni taille dans le code), un jeton inconnu est une erreur ; l'échelle reste
// entre 80 et 150 % et convertit une taille de jeton en pixels ; la langue se choisit parmi celles des données (repli anglais),
// et change les textes ; le choix (échelle, langue) se garde d'une session à l'autre. Corps de texte de 14 px au moins à 100 %
// (roadmap, T-S40-03). Les composants Unity eux-mêmes (UI Toolkit) ne sont vérifiables que dans l'éditeur.
using System.IO;
using Core.Data;
using Game.Presentation.UI;
using NUnit.Framework;

namespace Tests.Unit
{
    [TestFixture]
    public class UiLibraryTests
    {
        private static UiTheme RepoTheme() =>
            UiTheme.Load(new StrictJsonReader(), NavigationTests.RepoFile("data", "base", "ui", "ui_theme.json"), "ui_theme.json");

        private static string RepoData()
        {
            var dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "CLAUDE.md")))
            {
                dir = dir.Parent;
            }
            Assert.That(dir, Is.Not.Null, "racine du dépôt introuvable");
            return Path.Combine(dir!.FullName, "data");
        }

        private const string Minimal = "{\"colors\": [{\"id\": \"color.text\", \"rgba\": [1, 2, 3, 255]}],"
            + " \"font_sizes\": [{\"id\": \"font.body\", \"px\": 14}], \"spacings\": [{\"id\": \"space.m\", \"px\": 8}],"
            + " \"sizes\": [{\"id\": \"size.radius\", \"px\": 4}], \"min_font_px\": 14,"
            + " \"scale\": {\"min_percent\": 80, \"max_percent\": 150, \"step_percent\": 10, \"default_percent\": 100},"
            + " \"languages\": [\"en\", \"fr\"], \"certainty\": \"certain\", \"sources\": []}";

        private static UiTheme Theme(string text) => UiTheme.Load(new StrictJsonReader(), text, "theme.json");

        [Test]
        public void Theme_TokensComeFromData()
        {
            UiTheme theme = Theme(Minimal);
            Assert.That(theme.Color("color.text"), Is.EqualTo(new UiColor(1, 2, 3, 255)));
            Assert.That(theme.FontPx("font.body"), Is.EqualTo(14));
            Assert.That(theme.SpacePx("space.m"), Is.EqualTo(8));
            Assert.That(theme.SizePx("size.radius"), Is.EqualTo(4));
        }

        [Test]
        public void Theme_UnknownOrMisfiledTokenIsAnError()
        {
            UiTheme theme = Theme(Minimal);
            Assert.Throws<System.ArgumentException>(() => theme.Color("color.missing"));
            Assert.Throws<System.ArgumentException>(() => theme.FontPx("space.m"));
            Assert.Throws<JsonDataException>(() => Theme(Minimal.Replace("\"id\": \"space.m\"", "\"id\": \"font.m\"")));
            Assert.Throws<JsonDataException>(() => Theme(Minimal.Replace("[{\"id\": \"color.text\", \"rgba\": [1, 2, 3, 255]}]",
                "[{\"id\": \"color.text\", \"rgba\": [1, 2, 3, 255]}, {\"id\": \"color.text\", \"rgba\": [0, 0, 0, 0]}]")));
        }

        [Test]
        public void Theme_FontBelowMinimumIsAnError()
        {
            Assert.Throws<JsonDataException>(() => Theme(Minimal.Replace("\"px\": 14}", "\"px\": 12}")));
        }

        [Test]
        public void RepoTheme_HasEveryFamilyAndReadableText()
        {
            UiTheme theme = RepoTheme();
            Assert.That(theme.MinFontPx, Is.GreaterThanOrEqualTo(14));
            Assert.That(theme.FontPx(UiTokens.FontBody), Is.GreaterThanOrEqualTo(theme.MinFontPx));
            foreach (string id in UiTokens.Colors)
            {
                Assert.DoesNotThrow(() => theme.Color(id), id);
            }
            foreach (string id in UiTokens.Fonts)
            {
                Assert.DoesNotThrow(() => theme.FontPx(id), id);
            }
            foreach (string id in UiTokens.Spacings)
            {
                Assert.DoesNotThrow(() => theme.SpacePx(id), id);
            }
            foreach (string id in UiTokens.Sizes)
            {
                Assert.DoesNotThrow(() => theme.SizePx(id), id);
            }
        }

        [Test]
        public void Scale_From80To150Percent()
        {
            UiScale scale = RepoTheme().Scale;
            Assert.That(scale.MinPercent, Is.EqualTo(80));
            Assert.That(scale.MaxPercent, Is.EqualTo(150));
            Assert.That(scale.DefaultPercent, Is.EqualTo(100));
            Assert.That(scale.Clamp(40), Is.EqualTo(80));
            Assert.That(scale.Clamp(400), Is.EqualTo(150));
            Assert.That(scale.Increase(150), Is.EqualTo(150));
            Assert.That(scale.Decrease(80), Is.EqualTo(80));
            Assert.That(scale.Increase(100), Is.EqualTo(100 + scale.StepPercent));
            Assert.That(scale.Clamp(103), Is.EqualTo(100), "arrondi au pas le plus proche");
        }

        [Test]
        public void Scale_ConvertsTokenPixels()
        {
            Assert.That(UiScale.Px(14, 100), Is.EqualTo(14));
            Assert.That(UiScale.Px(14, 150), Is.EqualTo(21));
            Assert.That(UiScale.Px(14, 80), Is.EqualTo(11)); // 11,2
            Assert.That(UiScale.Px(5, 110), Is.EqualTo(6)); // 5,5 : arrondi au plus proche, moitié vers le haut
        }

        [Test]
        public void Languages_FromSystemWithEnglishFallback()
        {
            UiLanguages languages = RepoTheme().Languages;
            Assert.That(languages.Contains("fr") && languages.Contains("en"), Is.True);
            Assert.That(languages.FromSystem("fr"), Is.EqualTo("fr"));
            Assert.That(languages.FromSystem("de"), Is.EqualTo(Localizer.FallbackLanguage));
            Assert.That(languages.FromSystem(null), Is.EqualTo(Localizer.FallbackLanguage));
            Assert.That(languages.Next("en"), Is.EqualTo("fr"));
            Assert.That(languages.Next("fr"), Is.EqualTo("en"), "retour au début");
            Assert.Throws<JsonDataException>(() => Theme(Minimal.Replace("[\"en\", \"fr\"]", "[\"fr\"]")), "l'anglais est obligatoire");
        }

        [Test]
        public void Localization_SwitchingLanguageChangesTexts()
        {
            string data = RepoData();
            UiTheme theme = RepoTheme();
            for (int i = 0; i < theme.Languages.Count; i++)
            {
                string code = theme.Languages.At(i);
                Assert.That(Directory.Exists(Path.Combine(data, "loc", code)), Is.True, code);
                Localizer text = UiLocalization.Load(new StrictJsonReader(), data, code);
                foreach (string key in UiText.Keys)
                {
                    Assert.That(text.Get(key), Is.Not.EqualTo(key), code + " : " + key);
                }
                Assert.That(text.Get(UiText.LanguageName(code)), Is.Not.EqualTo(UiText.LanguageName(code)), code);
            }
            Assert.That(UiLocalization.Load(new StrictJsonReader(), data, "fr").Get(UiText.Scale),
                Is.Not.EqualTo(UiLocalization.Load(new StrictJsonReader(), data, "en").Get(UiText.Scale)));
        }

        [Test]
        public void Preferences_RoundTripAndRepairBadValues()
        {
            UiTheme theme = RepoTheme();
            UiPreferences fresh = UiPreferences.Default(theme, "fr");
            Assert.That(fresh.ScalePercent, Is.EqualTo(100));
            Assert.That(fresh.Language, Is.EqualTo("fr"));
            var changed = new UiPreferences(130, "en");
            UiPreferences back = UiPreferences.Load(theme, new StrictJsonReader(), changed.ToJson(), "prefs.json", "fr");
            Assert.That(back.ScalePercent, Is.EqualTo(130));
            Assert.That(back.Language, Is.EqualTo("en"));
            Assert.That(back.ToJson(), Is.EqualTo(changed.ToJson()), "écriture déterministe");
            UiPreferences bad = UiPreferences.Load(theme, new StrictJsonReader(),
                "{\"scale_percent\": 400, \"language\": \"xx\"}", "prefs.json", "fr");
            Assert.That(bad.ScalePercent, Is.EqualTo(150));
            Assert.That(bad.Language, Is.EqualTo("fr"), "langue inconnue : celle du système");
            UiPreferences broken = UiPreferences.Load(theme, new StrictJsonReader(), "{pas du json", "prefs.json", "de");
            Assert.That(broken.ScalePercent, Is.EqualTo(100));
            Assert.That(broken.Language, Is.EqualTo("en"));
        }
    }
}
