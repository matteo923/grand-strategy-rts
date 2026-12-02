# ADR-003 : multijoueur en lockstep déterministe

- Statut : accepté
- Date : 2026-12-02
- Ticket : T-S0-08 (implémentation : S34, S35)

## Contexte
Une bataille tactique compte des centaines d'entités et une campagne des milliers d'objets :
synchroniser l'état par le réseau coûterait trop de bande passante. Les replays, l'auto-résolution
et les sauvegardes demandent déjà une simulation déterministe pilotée par des commandes
([ADR-002](002-point-fixe-q32-32.md)). Le public visé est la coopération et le jeu entre amis.

## Décision
- Un seul modèle réseau : lockstep déterministe. Les clients échangent des commandes, jamais
  des états.
- Toute action du joueur ou de l'IA est une commande sérialisable, horodatée au tick.
  Replay = graine + liste de commandes ; c'est le même format que l'entrée du lockstep.
- Délai d'entrée de quelques ticks en tactique pour masquer la latence (2 à 3 par défaut,
  adaptatif à partir de S34) ; les valeurs vivent dans `data/`, pas dans le code.
- Détection de désynchronisation : hash 64 bits de l'état par système, comparé tous les 20 ticks
  tactiques et chaque jour stratégique ; en cas d'écart, dump et replay exportés des deux côtés.
- Campagne : l'hôte séquence les commandes ; reconnexion par snapshot puis rattrapage.
  Une bataille ouvre une sous-session lockstep pour les joueurs engagés.
- Le transport est derrière l'interface `ITransport` (assembly `Net`, qui ne dépend que de
  `Core.Sim`) ; l'implémentation Steam vit dans la présentation.

## Conséquences
- Le moindre non-déterminisme (flottant, ordre d'un dictionnaire, horloge) devient un bug
  multijoueur : les interdits du `CLAUDE.md` et le hash tous les 100 ticks sont non négociables.
- Chaque client simule tout l'état : une révélation de carte par un logiciel tiers est possible.
  On ne promet pas de mode classé ; coopératif et entre amis seulement.
- Le joueur le plus lent impose son rythme : délai adaptatif, pause sur retard, IA de remplacement.
- Les tests réseau utilisent un transport simulé en mémoire (latence, gigue, perte).
