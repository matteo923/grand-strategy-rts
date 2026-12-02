# Mod.API

Squelette (T-S0-02) : à compléter quand l'assembly prend forme. Règles générales :
[CLAUDE.md racine](../../CLAUDE.md) ; architecture : chapitre 3 de la [roadmap](../../docs/design/roadmap.md).

## Rôle
- Chargeur de mods, sandbox de données, documentation générée ; fusion par identifiant `replace | merge | remove`.

## Dépendances
- Autorisées : Core.Data (et Core.Math).
- Aucune référence Unity (`noEngineReferences: true`) ; aucune dépendance vers une couche supérieure.

## Conventions
- Espace de noms racine : `Mod.API`.
- Interdits du `CLAUDE.md` racine (float, double, System.Random, horloge, dictionnaire non trié…).
- (à compléter : types principaux, ordre des systèmes, formats)

## Pièges connus
- Ordre de superposition des mods stable et explicite ; un mod ne fournit que des données, jamais de code.

## Tests
- Intégration : superposition de mods ; fuzz de mods corrompus.
