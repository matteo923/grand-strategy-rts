# AI.Strategic

Squelette (T-S0-02) : à compléter quand l'assembly prend forme. Règles générales :
[CLAUDE.md racine](../../CLAUDE.md) ; architecture : chapitre 3 de la [roadmap](../../docs/design/roadmap.md).

## Rôle
- IA nationale et plans de théâtre.

## Dépendances
- Autorisées : Sim.Strategic, Sim.Bridge (et Core.*).
- Aucune référence Unity (`noEngineReferences: true`) ; aucune dépendance vers une couche supérieure.

## Conventions
- Espace de noms racine : `AI.Strategic`.
- Interdits du `CLAUDE.md` racine (float, double, System.Random, horloge, dictionnaire non trié…).
- (à compléter : types principaux, ordre des systèmes, formats)

## Pièges connus
- L'IA passe par des commandes, comme le joueur ; flux PCG32 dédié `ia` ; poids de décision dans `data/`.

## Tests
- Simulations longues IA contre IA de 1933 à 1945 (nocturne).
