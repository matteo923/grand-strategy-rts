# Tools.Headless

Squelette (T-S0-02) : à compléter quand l'assembly prend forme. Règles générales :
[CLAUDE.md racine](../../CLAUDE.md) ; architecture : chapitre 3 de la [roadmap](../../docs/design/roadmap.md).

## Rôle
- Ligne de commande : `simulate`, `calibrate`, `validate-data`, `bake-map`, `replay`, `hash`, `bench`.

## Dépendances
- Autorisées : toutes les assemblies de simulation.
- Aucune référence Unity (`noEngineReferences: true`) ; aucune dépendance vers une couche supérieure.

## Conventions
- Espace de noms racine : `Tools.Headless`.
- Interdits du `CLAUDE.md` racine (float, double, System.Random, horloge, dictionnaire non trié…).
- (à compléter : types principaux, ordre des systèmes, formats)

## Pièges connus
- Sorties en JSON lisibles par une IA ; codes de sortie non nuls en cas d'échec ; aucune horloge réelle dans les résultats.

## Tests
- Appelé par `tools/check` et la CI ; tests de fumée des verbes.
