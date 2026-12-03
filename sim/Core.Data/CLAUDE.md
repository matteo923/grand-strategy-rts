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
- Validation (T-S1-08) : `DataValidator.Validate` sur un dossier `schemas/`, `base/<domaine>/<nom>.json`, `loc/<langue>/` ;
  rend toutes les erreurs triées, jamais la première seule. Schémas : sous-ensemble de JSON Schema 2020-12 listé dans
  `SchemaValidator` + `x-ref` (référence croisée) et `x-loc` (clé de localisation) ; un mot-clé hors liste est refusé.
  Ajouter un mot-clé = l'implémenter, le tester dans `DataValidatorTests`, puis l'ajouter à `SchemaValidator.Keywords`.
- Couches de mods (T-S1-09) : `DataLayers.Apply(base, mod)` fusionne par identifiant ; méta-clé `"$op"` de l'entrée du mod
  (absente = ajout d'un identifiant nouveau, `replace` = entrée entière, `merge` = fusion profonde des objets, tableaux et
  scalaires remplacés, `remove` = `id` + `$op` seuls) ; `$op` interdit plus bas ; résultat trié, sans `$op`, empilable.
  `DataValidator` superpose `mods/<id>/<domaine>/<nom>.json` à `base/<domaine>/<nom>.json` (mods en ordre ordinal) et
  valide le résultat. Entier stable d'un identifiant = son rang ordinal dans `DataRegistry` après fusion.
- Localisation (T-S1-10) : `data/loc/<langue>/<nom>.json`, objets imbriqués aplatis en clés à points (`ui.menu.quit`),
  segments de la forme des identifiants. `LocalizationTable.Load` (une langue, clés triées, dichotomie, `MissingKeys`) ;
  `Localizer.Get` : langue choisie → `en` (`Localizer.FallbackLanguage`) → la clé elle-même, sans allocation.
  `DataValidator` exige `loc/en/` et chaque clé anglaise (et `x-loc`) dans toutes les langues. Aucun texte en dur.

## Pièges connus
- Aucun flottant au parsing : lire les nombres en `Fix` ou en entiers ; ordre de chargement stable.
- (S1) Tri d'identifiants : toujours `string.CompareOrdinal`, départagé par indice (`StrictJsonReader.SortedIndices`) ;
  jamais `string.Compare` (culture) ni `List.Sort` seul (instable).
- (S1) Récursion du lecteur bornée par `StrictJsonReader.MaxDepth` : sans elle, un fichier malveillant fait tomber le
  processus (débordement de pile, impossible à rattraper).

## Tests
- Validation de schéma et des références croisées : 0 erreur ; fuzz de fichiers corrompus (nocturne).
