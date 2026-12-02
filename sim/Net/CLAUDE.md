# Net

Squelette (T-S0-02) : à compléter quand l'assembly prend forme. Règles générales :
[CLAUDE.md racine](../../CLAUDE.md) ; architecture : chapitre 3 de la [roadmap](../../docs/design/roadmap.md).

## Rôle
- Lockstep déterministe : échange de commandes, jamais d'états ; session de campagne ; abstraction `ITransport`.

## Dépendances
- Autorisées : Core.Sim (et Core.Math).
- Aucune référence Unity (`noEngineReferences: true`) ; aucune dépendance vers une couche supérieure.

## Conventions
- Espace de noms racine : `Net`.
- Interdits du `CLAUDE.md` racine (float, double, System.Random, horloge, dictionnaire non trié…).
- (à compléter : types principaux, ordre des systèmes, formats)

## Pièges connus
- Délai d'entrée de 2 à 3 ticks ; hash comparé tous les 20 ticks tactiques ; l'implémentation Steam vit dans la présentation.

## Tests
- Transport simulé en mémoire : latence, perte, gigue ; 0 désynchronisation non détectée en 10 000 ticks.
