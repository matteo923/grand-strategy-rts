# Sim.Bridge

Squelette (T-S0-02) : à compléter quand l'assembly prend forme. Règles générales :
[CLAUDE.md racine](../../CLAUDE.md) ; architecture : chapitre 3 de la [roadmap](../../docs/design/roadmap.md).

## Rôle
- `BattleContext` (carte → RTS), `BattleReport` (RTS → carte), ratio d'échelle, auto-résolution.

## Dépendances
- Autorisées : Sim.Tactical, Sim.Strategic (et Core.*).
- Aucune référence Unity (`noEngineReferences: true`) ; aucune dépendance vers une couche supérieure.

## Conventions
- Espace de noms racine : `Sim.Bridge`.
- Interdits du `CLAUDE.md` racine (float, double, System.Random, horloge, dictionnaire non trié…).
- (à compléter : types principaux, ordre des systèmes, formats)

## Pièges connus
- Un rapport s'applique une seule fois (idempotence) ; arrondi stochastique des pertes avec reste fractionnaire conservé par unité.

## Tests
- Propriétés : idempotence d'`ApplyReport`, conservation des pertes ; simulations de masse dans `tests/masse/`.
