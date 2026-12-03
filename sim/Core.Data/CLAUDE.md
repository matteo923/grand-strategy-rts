# Core.Data

Squelette (T-S0-02) : à compléter quand l'assembly prend forme. Règles générales :
[CLAUDE.md racine](../../CLAUDE.md) ; architecture : chapitre 3 de la [roadmap](../../docs/design/roadmap.md).

## Rôle
- Schémas, chargeurs JSON et CSV, identifiants stables convertis en entiers triés, couches de mods, localisation.

## Dépendances
- Autorisées : Core.Math.
- Aucune référence Unity (`noEngineReferences: true`) ; aucune dépendance vers une couche supérieure.

## Conventions
- Espace de noms racine : `Core.Data`.
- Interdits du `CLAUDE.md` racine (float, double, System.Random, horloge, dictionnaire non trié…).
- Lecture JSON (T-S1-07, [ADR-007](../../docs/adr/007-lecteur-json.md)) : toujours par `IJsonReader` ; `StrictJsonReader`
  en est la seule implémentation (testé). `JsonValue` immuable : `Kind`, `Source`/`Line`/`Column`, `Get`/`TryGet`
  (dichotomie ordinale), `NameAt`/`ValueAt` (ordre du fichier), `AsInt`/`AsLong` (entier sans `.` ni exposant),
  `AsFix` (arrondi au plus proche, algorithme entier de `DecimalText`). Erreurs : `JsonDataException` « fichier:ligne:colonne ».
- `DataRegistry<T>` (T-S1-07) : documents `{"entries": [{"id": …}]}`, identifiants `[a-z0-9_]` à points triés en ordre
  ordinal (indice = rang, indépendant de l'ordre des fichiers) ; doublon signalé à la seconde occurrence.
- (à compléter : schémas T-S1-08, identifiants et mods T-S1-09, localisation T-S1-10)

## Pièges connus
- Aucun flottant au parsing : lire les nombres en `Fix` ou en entiers ; ordre de chargement stable.
- (S1) Tri d'identifiants : toujours `string.CompareOrdinal`, départagé par indice (`StrictJsonReader.SortedIndices`) ;
  jamais `string.Compare` (culture) ni `List.Sort` seul (instable).
- (S1) Récursion du lecteur bornée par `StrictJsonReader.MaxDepth` : sans elle, un fichier malveillant fait tomber le
  processus (débordement de pile, impossible à rattraper).

## Tests
- Validation de schéma et des références croisées : 0 erreur ; fuzz de fichiers corrompus (nocturne).
