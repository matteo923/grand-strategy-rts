# Core.Sim

Squelette (T-S0-02) : à compléter quand l'assembly prend forme. Règles générales :
[CLAUDE.md racine](../../CLAUDE.md) ; architecture : chapitre 3 de la [roadmap](../../docs/design/roadmap.md).

## Rôle
- Boucle à pas fixe, file de commandes horodatées au tick, snapshots binaires, replays, checksums.

## Dépendances
- Autorisées : Core.Math.
- Aucune référence Unity (`noEngineReferences: true`) ; aucune dépendance vers une couche supérieure.

## Conventions
- Espace de noms racine : `Core.Sim`.
- Interdits du `CLAUDE.md` racine (float, double, System.Random, horloge, dictionnaire non trié…).
- (à compléter : types principaux, ordre des systèmes, formats)

## Pièges connus
- Hash 64 bits par système tous les 100 ticks ; sauvegarder puis charger à tout tick donne le même hash au tick suivant.

## Tests
- Golden dans `tests/golden/` (graine + commandes → chaîne de hashs) ; jamais modifiés sans explication.
