# Sim.Strategic

Squelette (T-S0-02) : à compléter quand l'assembly prend forme. Règles générales :
[CLAUDE.md racine](../../CLAUDE.md) ; architecture : chapitre 3 de la [roadmap](../../docs/design/roadmap.md).

## Rôle
- Monde carte : régions, économie, manpower, recherche, politique, diplomatie, armées ; 1 tick = 1 heure de jeu.

## Dépendances
- Autorisées : Core.Math, Core.Data, Core.Sim.
- Aucune référence Unity (`noEngineReferences: true`) ; aucune dépendance vers une couche supérieure.

## Conventions
- Espace de noms racine : `Sim.Strategic`.
- Interdits du `CLAUDE.md` racine (float, double, System.Random, horloge, dictionnaire non trié…).
- (à compléter : types principaux, ordre des systèmes, formats)

## Pièges connus
- Calcul parallèle par état puis application séquentielle dans l'ordre des identifiants ; budget 6 ms par tick horaire.

## Tests
- Propriétés de conservation (ressources, population) ; simulations longues headless (nocturne).
