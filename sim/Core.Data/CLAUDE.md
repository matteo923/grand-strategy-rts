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
- (à compléter : types principaux, ordre des systèmes, formats)

## Pièges connus
- Aucun flottant au parsing : lire les nombres en `Fix` ou en entiers ; ordre de chargement stable.

## Tests
- Validation de schéma et des références croisées : 0 erreur ; fuzz de fichiers corrompus (nocturne).
