# ADR-007 : lecteur JSON maison strict et JSON Schema 2020-12

- Statut : accepté
- Date : 2026-12-03
- Ticket : T-S1-07 (décision laissée par l'[ADR-004](004-donnees-json-avec-schema.md))

## Contexte
Toutes les valeurs de jeu sont des fichiers JSON (ADR-004). Le lecteur doit être déterministe,
convertir les décimaux en `Fix` sans jamais passer par `double` ([ADR-002](002-point-fixe-q32-32.md)),
refuser les clés dupliquées, situer chaque erreur en `fichier:ligne:colonne` et compiler à
l'identique dans Unity 6 (netstandard2.1, package `sim/`) et hors éditeur. Candidats examinés :
- `System.Text.Json` : absent du profil d'Unity (DLL et dépendances à embarquer dans le package),
  sans numéro de ligne par valeur, doublons de clés acceptés ;
- `Newtonsoft.Json` (paquet Unity) : nombres convertis en `double`/`decimal` par la bibliothèque,
  doublons tolérés par défaut, conflit de version possible avec d'autres paquets Unity ;
- lecteur maison : quelques centaines de lignes, aucune dépendance, contrôle total.

## Décision
- Un seul lecteur JSON, maison : `StrictJsonReader`, derrière l'interface `IJsonReader`
  (`Core.Data`) ; aucun paquet NuGet dans `sim/` (règle déjà testée par `MontageTests`).
- JSON strict (RFC 8259) : pas de BOM, de commentaire, de virgule finale, de NaN ni de zéro de tête ;
  clés uniques ; imbrication bornée (128 niveaux).
- Arbre immuable `JsonValue` : membres dans l'ordre du fichier, recherche par dichotomie ordinale
  (aucun dictionnaire), emplacement (ligne, colonne) sur chaque valeur.
- Nombres gardés en texte ; `AsInt`/`AsLong` exigent un entier écrit sans `.` ni exposant ; `AsFix`
  arrondit au plus proche (moitié loin de zéro) par un algorithme entier sur les chiffres décimaux.
- Erreurs : `JsonDataException` « fichier:ligne:colonne: explication ».
- Schémas : JSON Schema 2020-12 ; le validateur de T-S1-08 en implémente un sous-ensemble documenté.

## Conséquences
- Changer de bibliothèque ne touche qu'une classe : tout le code dépend de `IJsonReader`.
- Le lecteur maison est à maintenir et à tester nous-mêmes (cas stricts, propriétés FsCheck, fuzz
  nocturne prévu par `sim/Core.Data/CLAUDE.md`).
- Vitesse non mesurée : banc de chargement à ajouter avec T-S1-13 ; cache binaire possible (ADR-004).
- L'outil Python `tools/validate-data.py` reste en place jusqu'au verbe `validate-data` (T-S1-08).
