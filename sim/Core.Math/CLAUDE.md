# Core.Math

Squelette (T-S0-02) : à compléter quand l'assembly prend forme. Règles générales :
[CLAUDE.md racine](../../CLAUDE.md) ; architecture : chapitre 3 de la [roadmap](../../docs/design/roadmap.md).

## Rôle
- Point fixe `Fix` (Q32.32 dans un `long`), vecteurs, géométrie, RNG PCG32, hachage, tables trigonométriques.

## Dépendances
- Autorisées : aucune.
- Aucune référence Unity (`noEngineReferences: true`) ; aucune dépendance vers une couche supérieure.

## Conventions
- Espace de noms racine : `Core.Math`.
- Interdits du `CLAUDE.md` racine (float, double, System.Random, horloge, dictionnaire non trié…).
- (à compléter : types principaux, ordre des systèmes, formats)

## Pièges connus
- Multiplication et division de `Fix` : protéger contre le dépassement ; sinus, cosinus, racines par tables ou algorithmes entiers.

## Tests
- Unitaires NUnit dans `tests/unit/` ; propriétés FsCheck (associativité, bornes, aller-retour) dans `tests/property/`.
