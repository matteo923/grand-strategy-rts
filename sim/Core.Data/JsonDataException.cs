using System;

namespace Core.Data
{
    /// <summary>
    /// Erreur de données localisée : JSON mal formé, valeur du mauvais type ou hors bornes, identifiant invalide.
    /// Message de la forme « fichier:ligne:colonne: explication » (lignes et colonnes comptées à partir de 1,
    /// colonnes en unités UTF-16).
    /// </summary>
    public sealed class JsonDataException : Exception
    {
        public JsonDataException(string source, int line, int column, string detail)
            : base($"{source}:{line}:{column}: {detail}")
        {
            Source = source;
            Line = line;
            Column = column;
            Detail = detail;
        }

        /// <summary>Fichier (ou nom de source) fautif.</summary>
        public new string Source { get; }

        public int Line { get; }

        public int Column { get; }

        /// <summary>Explication seule, sans l'emplacement.</summary>
        public string Detail { get; }
    }
}
