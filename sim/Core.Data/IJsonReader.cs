namespace Core.Data
{
    /// <summary>
    /// Le seul point d'entrée vers le JSON (T-S1-07, ADR-007) : tout chargement de données passe par cette interface,
    /// dont <see cref="StrictJsonReader"/> est l'unique implémentation de la simulation.
    /// </summary>
    public interface IJsonReader
    {
        /// <summary>
        /// Lit un document JSON strict (RFC 8259, sans BOM, clés uniques) et rend sa racine.
        /// <paramref name="source"/> (chemin du fichier) sert aux messages « fichier:ligne:colonne ».
        /// Lève <see cref="JsonDataException"/> sur tout écart.
        /// </summary>
        JsonValue Parse(string text, string source);
    }
}
