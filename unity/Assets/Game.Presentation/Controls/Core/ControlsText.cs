namespace Game.Presentation.Controls
{
    /// <summary>Clés de localisation fixes de l'écran de remappage (T-S6-08), <c>data/loc/*/controls.json</c>.</summary>
    public static class ControlsText
    {
        public const string Title = "controls.screen.title";
        public const string PressKey = "controls.screen.press_key";
        public const string Unbound = "controls.screen.unbound";
        public const string Displaced = "controls.screen.displaced";
        public const string Defaults = "controls.screen.defaults";
        public const string Save = "controls.screen.save";
        public const string NextProfile = "controls.screen.next_profile";
        public const string NewProfile = "controls.screen.new_profile";
        public const string Profile = "controls.screen.profile";
        public const string Close = "controls.screen.close";

        /// <summary>Toutes les clés fixes (vérifiées en FR et EN par les tests).</summary>
        public static readonly string[] Keys = { Title, PressKey, Unbound, Displaced, Defaults, Save, NextProfile, NewProfile, Profile, Close };

        /// <summary>Nom affiché d'un contexte d'actions (<c>direct</c>, <c>global</c>, <c>rts</c>).</summary>
        public static string Context(string context) => "controls.context." + context;
    }
}
