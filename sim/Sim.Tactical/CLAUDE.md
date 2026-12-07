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
- Décors et bâtiments (`Props/`, sous-espace `Sim.Tactical.Props`, T-S2-02) : types immuables `PropDefinition` et
  `BuildingDefinition` lus par `DataRegistry` (`data/base/props/`) ; instances en tableaux de capacité fixe dans
  `PropLayer` et `BuildingLayer` (type = rang dans le registre, position `FVec2` en m, orientation `Fix` en rad dans
  [0, 2π), points de vie par décor ou par segment). Couverture, hauteur et drapeaux : sur le type, jamais copiés.
  Valeurs de `CoverLevel` et `SegmentKind` stables.
- Générateur (`MapGen/`, sous-espace `Sim.Tactical.MapGen`, T-S2-03) : `MapGenerator.Generate(RegionProfile, seed)`,
  profils dans `data/base/map/region_profiles.json`. Entiers seulement (bruit à hachage `ValueNoise`, jamais de
  flottant), tirages sur le flux PCG32 `carte`, ordre des étapes fixe (documenté sur `MapGenerator`) : changer un tirage
  ou l'ordre change toutes les cartes. Sorties hors carte (bois, arbres, maisons, points) en indices de cellule.
- Calques dérivés (`Map/DerivedLayers`, T-S2-04) : pente (%), couverture, obstacles par cellule, recalculés par zones
  sales de 32×32. Toute modification de hauteur, d'obstacle, de décor ou de bâtiment doit marquer sa zone
  (`MarkCellDirty`, `MarkPropDirty`, `MarkBuildingDirty`) avant `RecomputeDirty()` : rien n'est marqué automatiquement.
- Calques de debug (`Debug/`, sous-espace `Sim.Tactical.Debug`, T-S2-07) : `OverlayRasterizer.Render` écrit un des
  8 calques (`OverlayKind`) en RVB, rangée y = 0 d'abord, sans Unity ; partagé par `export-overlay` et F1 à F8.
  Réglages `data/base/render/debug_overlays.json` (`DebugOverlayStyle`). `Viewshed` et le coût de navigation sont
  provisoires (S3 les remplace) ; `OverlayScene` copie la carte générée, ne la modifie jamais.
- Soldats (`Units/`, sous-espace `Sim.Tactical.Units`, T-S3-01) : `Soldiers`, tableaux parallèles de capacité fixe
  (uid, uid stratégique d'origine, position, vitesse, orientation, `Posture`, `SoldierState`, escouade, rôle, points de vie).
  Uid attribués de 1 en 1, jamais réutilisés ; un mort n'est jamais retiré (indice stable, uid croissants : `IndexOf`
  par dichotomie). Points de vie et rôle fournis par l'appelant (aucune valeur de jeu). `Save`/`Load`, `WriteHash`.
  Valeurs de `Posture` et `SoldierState` stables ; mort définitif.
- Mouvement (`Units/SoldierMovement`, `MovementRules`, `Gait`, T-S3-02) : vitesses (m/s, par posture et allure),
  multiplicateurs de sol, bois dense (masque du générateur), pente forte (seuil franc), rôle lourd et séparation dans
  `data/base/units/movement.json` ; rôles dans `data/base/units/roles.json` (rôle d'un soldat = rang du registre). Vitesse
  = base × sol × bois × pente × rôle, lue à la cellule de départ, divisée par `TicksPerSecond` (20). Une cellule
  infranchissable (multiplicateur de sol nul, obstacle au passage des calques dérivés, hors carte) n'est jamais entrée.
- Boucles chaudes : passer par les `Span` (`Heights`, `Grounds`…), pas par `GetX`/`SetX` qui vérifient les bornes.
- Format de carte (`MapGen/TacticalMapFile`, T-S2-08) : `.tmap` = `TMAP`, longueur, en-tête JSON, bloc binaire
  little-endian (disposition sur la classe). Toute modification de la disposition ou de `GeneratedMap` impose une
  nouvelle `FormatVersion` ; tout changement du générateur change le golden `tests/golden/map_hashes.json` (à expliquer).
- Navigation (`Navigation/`, sous-espace `Sim.Tactical.Navigation`, T-S3-03) : `NavGrid` (poids = ⌈100 / m⌉ du
  multiplicateur de `MovementRules`, 0 = bloqué, pas 70/99, jamais de coin coupé ; régions par cluster 32×32 et leur
  graphe ; `Rebuild()` à appeler après toute modification de carte ou de calques), `Navigator` (file FIFO tranchée,
  budget compté en expansions dans `data/base/units/navigation.json`, jamais en temps réel ; A* octile dans un couloir de
  régions, lissage, champ de flux pour les groupes au-delà du seuil, suivi et « débloquer »).
- Formations (`Units/Formations`, `FormationRules`, `FormationKind`, T-S3-04) : liste ordonnée de soldats, chef = premier
  vivant ; emplacements dans le repère du chef (avant = orientation), espacement de `data/base/units/formations.json`,
  resserrés pour tenir dans la cohésion (12 m), ramenés vers le chef sur une cellule bloquée. Chef réglé sur le plus lent
  par `SoldierMovement.SetSpeedFactor` (0 : il attend un membre à plus de 12 m ; le `Navigator` ne le croit pas bloqué).
  Colonne imposée si la largeur franchissable ≤ seuil sous le chef, devant lui ou sous un membre. Seul le chef a un chemin.
- Ordres (`Units/Orders`, `Order`, `OrderKind`, `OrderRules`, T-S3-05) : un ordre = une `Core.Sim.Command` (type 0x101 à
  0x108, A = uid + bit Maj, B/C arguments, D = 0), décodée strictement par `Order.TryFrom` ; vaut pour la formation du soldat
  (exécutant = chef). Un ordre refusé est compté (`RejectedCount`), jamais d'exception. Valeurs de `OrderKind` stables.
- Ordre des systèmes par tick (à compléter à chaque système) : 0) `Orders.Apply` : commandes du tick ; 1) `Navigator.Step` :
  file de demandes dans le budget, puis suivi de chaque soldat par indice croissant (prochain point de passage donné au mouvement) ; 2) `Formations.Step` : par
  formation croissante, colonne ou non, facteur de vitesse du chef, emplacement de chaque membre ; 2 bis) `Orders.Step` :
  fin des ordres et file, par unité croissante, soldats en garnison arrêtés ; 3) `SoldierMovement.Step` :
  avance de chaque soldat vivant par indice croissant, puis séparation (poussées sommées en Jacobi, appliquées si la cellule
  est franchissable).

## Pièges connus
- Ordre des systèmes par tick fixe et documenté ; zéro allocation par tick ; budget 8 ms par tick.

## Tests
- Unitaires et propriétés ; test d'allocation par tick (seuil zéro) ; bancs dans `tests/perf/`.
