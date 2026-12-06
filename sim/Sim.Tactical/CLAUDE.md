# Sim.Tactical

Squelette (T-S0-02) : à compléter quand l'assembly prend forme. Règles générales :
[CLAUDE.md racine](../../CLAUDE.md) ; architecture : chapitre 3 de la [roadmap](../../docs/design/roadmap.md).

## Rôle
- Monde RTS : soldats, véhicules, balistique, vision, suppression, appuis, objectifs ; 20 ticks par seconde.

## Dépendances
- Autorisées : Core.Math, Core.Data, Core.Sim.
- Aucune référence Unity (`noEngineReferences: true`) ; aucune dépendance vers une couche supérieure.

## Conventions
- Espace de noms racine : `Sim.Tactical`.
- Interdits du `CLAUDE.md` racine (float, double, System.Random, horloge, dictionnaire non trié…).
- Carte (`Map/`, sous-espace `Sim.Tactical.Map`) : `TacticalMap` (T-S2-01), un tableau plat par calque, indexé
  `y * Width + x`, cellule de 1 m ; `height` en centimètres (`int`), `GroundType` et `BlockerFlags` sur un octet,
  humidité sur un octet. Côtés de 512 à 1 024. Valeurs de `GroundType` stables (format `.tmap`) : ajouter à la fin.
- Boucles chaudes : passer par les `Span` (`Heights`, `Grounds`…), pas par `GetX`/`SetX` qui vérifient les bornes.
- (à compléter : ordre des systèmes, formats)

## Pièges connus
- Ordre des systèmes par tick fixe et documenté ; zéro allocation par tick ; budget 8 ms par tick.

## Tests
- Unitaires et propriétés ; test d'allocation par tick (seuil zéro) ; bancs dans `tests/perf/`.
