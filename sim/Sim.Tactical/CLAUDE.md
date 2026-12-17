# Sim.Tactical

Règles générales : [CLAUDE.md racine](../../CLAUDE.md) ; architecture : chapitre 3 de la [roadmap](../../docs/design/roadmap.md).

## Rôle
- Monde RTS : soldats, véhicules, balistique, vision, suppression, appuis, objectifs ; 20 ticks par seconde.

## Dépendances
- Autorisées : Core.Math, Core.Data, Core.Sim ; aucune référence Unity (`noEngineReferences: true`) ni vers une couche supérieure.

## Conventions
- Espace de noms racine : `Sim.Tactical` ; interdits du `CLAUDE.md` racine (float, double, System.Random, horloge, dictionnaire non trié…).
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
  provisoires (le vrai coût est `Navigation/NavGrid`, T-S3-03 ; F3 pas encore rebranché) ; `OverlayScene` copie la
  carte générée, ne la modifie jamais.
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
- Armes et tir (`Combat/`) : `WeaponDefinition` (T-S4-01 ; T-S4-07 : `deploy_s`, `aim_factor`, `concealment` = `Visibility.SetConcealment`) ; `CombatRules` (`units/combat.json`) ; `FireControl` (T-S4-03 : menace, visée, cadence,
  flux `tir`, effets après les tirs, commande 8) ; `CoverPoints` (T-S4-04) ; `Morale` (T-S4-05, `units/morale.json` : suppression, cloué = couché,
  panique et rupture = `Retreat`, reddition) ; `Casualties` (T-S4-06, `units/wounds.json` : légère × 0,7, grave immobile (`Wounded`) qui saigne,
  `role.medic` soigne, stabilisé qui rampe hors de combat, évacué au point de son camp = récupérable) ; `Grenades` (T-S4-07 : arc, souffle 1 − d/R aux deux camps, sans couverture) ; `SquadReadout` (T-S4-08, vue : majorité, force, camp perdant ; ni hash ni snapshot, comme `FireControl.LastImpactOf`) ; banc de duel (T-S4-09) : `DuelScenario` / `DuelSide` (`units/duels.json`), `DuelBench` (un duel par graine, sans commande), `DuelResult`, `DuelSummary`.
- Véhicules (`Vehicles/`) : `VehicleDefinition`, `ShellDefinition` (T-S5-01) ; géométrie (T-S5-02) : `VehicleGeometry` (`vehicles/vehicle_geometry.json`, une boîte par composant et par poste, ordre de la définition), `VehiclePose` (coque horizontale), `VehicleHitTest` (`ArmorHit` : face, normale pente incluse ; `InternalHits` triés), `VehicleGrid` (`Clear`, `Add`, `Build`, `Raycast` ; cellule sans effet sur le résultat) : un tir contre plusieurs véhicules passe toujours par la grille ; balistique (T-S5-03) : `Ballistics.ResolveShot` (pur, `vehicles/ballistics.json`, U puis composants sur le flux `tir`, golden `tests/golden/penetration_cases.json`) ; dégâts (T-S5-04) : `VehicleDamage` (`vehicles/damage.json` : `ApplyShot` après `ResolveShot`, mêmes tirages sur le flux `tir` ; composants, équipiers `CrewStatus`, feu, explosion sans réaction en chaîne, abandon, réparation, attelage, capture ; `Step` par indice croissant) ; mouvement (T-S5-05) : `VehicleMovement` (`vehicles/mobility.json`, `MobilityRules` ; indices partagés avec `VehicleDamage`, `Place` après `Add` ; cinématique : pivot des chenillés, rayon minimal des roues avec dégagement à hystérésis contre l'orbite sans fin, accélération selon puissance/masse remorque comprise, carburant au km, embourbement sur le flux `mouvement`, sondes avant qui écrasent les décors puis `RecomputeDirty`, remorqué au bout de la barre ; `Step` : masses remorquées, véhicules libres puis attelés par indice croissant) ; tourelle et tir (T-S5-06) : `VehicleGunnery` (`vehicles/gunnery.json`, `GunneryRules` ; `Arm` après `Place` ; rotation bornée et arc d'affût, élévation dans ses limites, visée selon l'entraînement remise à zéro hors pointage, rechargement selon chargeur dédié, changement d'obus en parallèle ; coup : deux tirages de dispersion puis grille, `ResolveShot`, `ApplyShot` sur le flux `tir` ; `PoseOf` = pose de mouvement + tourelle ; `Step` après `VehicleMovement.Step` : poses et grille, puis canons armés par indice croissant ; `LastShotOf` = vue, ni hash ni snapshot) ; antichar d'infanterie et mines (T-S5-07) : `AntiTankDefinition` (`weapons/anti_tank.json`, chaque entrée renvoie à un obus de `shells.json`), `InfantryAntiTank` (équipes posées par l'appelant, portée, visée, rechargement ; coup comme un canon : `DispersedEnd`, grille, `ResolveShot`, `ApplyShot`), `Minefield` (segment vertical depuis la charge contre la grille, plancher seulement, une fois, plus petit indice ; `ResolveShot` puis `ApplyShot`) ; `Step` après `VehicleGunnery.Step` : équipes puis mines, flux `tir`) ; IA subordonnée (T-S5-08) : `VehicleAI` (`vehicles/vehicle_ai.json`, `VehicleAIRules` ; ordres par `MoveTo`/`Halt`, jamais au mouvement directement ; `Step` avant `VehicleMovement.Step` : coups reçus, puis menace, cible, obus à hystérésis et manœuvre `VehicleManeuver` par indice croissant, sans tirage ; marche arrière `SetReverse` et pivot `Face` de `VehicleMovement`) ; aide visuelle (T-S5-09) : `Ballistics.EstimatePenetrationChance` (pure, sans tirage : probabilité exacte sur U, mêmes `Margin` et `Ricochets` que `Penetrate`) et `Debug/ArmorThicknessStyle` (`render/armor_view.json` : couleurs par épaisseur nominale, jauge, démo) ; banc de duel (T-S5-10) : `VehicleDuelScenario` (`vehicles/vehicle_duels.json`, matrice de distances), `VehicleDuel` (un duel tick par tick : `VehicleAI`, `VehicleMovement`, `VehicleGunnery`, `VehicleDamage`, flux `mouvement` et `tir` ; fin quand un camp ne peut plus tirer du canon principal, nul au plafond), `VehicleDuelBench` (`Start` pour la démo, `Run`, `RunMany`), `VehicleDuelResult`, `VehicleDuelSummary`. Équipage d'un véhicule (T-S6-03) : `VehicleDuelSimulation` (`ISimulation` autour d'un `VehicleDuel` : replay, snapshot, hash ; sans commande = duel du banc tick pour tick) ; `VehicleControl` (commandes 16 prendre, 17 relâcher, 18 `VehicleInput` : gisement, élévation, gâchette, obus, gaz, direction ; un véhicule par joueur, entrée collante, relâché quand il n'est plus servi ; `Push` avant les systèmes : `VehicleAI.SetDirect`, `VehicleGunnery.SetManual`, `SelectShell`, pilote par point visé devant (`SetDestination` / `SetReverse` / `Stop`) ; état dérivé ni hashé ni sauvé, hash et snapshot : véhicules tenus seulement) ; `GunSightRules` (`vehicles/gun_sight.json` : vitesses initiales par ligne de dotation, pesanteur, tracé, estimation, grossissements, repères, pilote) ; coup du tireur en contrôle direct = parabole dans le vide en segments contre la grille (les coups de l'IA restent en ligne droite) ; `EstimateRange` et `MuzzleOf` en lecture seule pour la lunette.
- Vision (`Vision/`, T-S4-02) : `Visibility` (jauge par paire de camps opposés, ligne de vue œil à œil en entiers par `GridTraversal`, maintien), `FogOfWar` (grille grossière, un camp par mise à jour), `data/base/units/visibility.json`.
- Format de carte (`MapGen/TacticalMapFile`, T-S2-08) : `.tmap` = `TMAP`, longueur, en-tête JSON, bloc binaire
  little-endian (disposition sur la classe). Toute modification de la disposition ou de `GeneratedMap` impose une
  nouvelle `FormatVersion` ; tout changement du générateur change le golden `tests/golden/map_hashes.json` (à expliquer).
- Navigation (`Navigation/`, sous-espace `Sim.Tactical.Navigation`, T-S3-03) : `NavGrid` (coût par cellule tiré de
  `MovementRules`, 0 = infranchissable, la pente ralentit sans bloquer), `GridSearch` (A* octile), `ClusterGraph` (32×32),
  `PathFinder` (abstrait, raffinement, lissage), `FlowField`, `Navigator` (file et suivi). Règles dans
  `data/base/units/navigation.json`. Tout travail se compte en unités déterministes (jamais en temps) ; `Advance(budget)`
  ne dépasse jamais le budget et le résultat ne dépend pas du découpage : un snapshot garde le nombre d'unités faites et
  rejoue la recherche au chargement. Carte modifiée : `NavGrid.Rebuild()` puis nouveau `ClusterGraph`. Test coûteux :
  `NAV_PAIRS` (1 000 paires par profil). Débloquer (T-S3-08) : au seuil `stuck_ticks`, nouveau chemin suivi en mode strict.
- Formations (`Units/SquadFormations`, `FormationRules`, `FormationShape`, T-S3-04) : règles dans
  `data/base/units/formations.json`. Chef = soldat vivant de plus petit indice de l'escouade ; les autres vont à leur
  emplacement (`SlotOffset`, repère local X à droite, Y devant) ; plafond de vitesse du chef posé à chaque tick par
  `SoldierMovement.SetSpeedLimit` (état dérivé, ni hash ni snapshot). Valeurs de `FormationShape` stables.
- Ordres (`Units/SoldierOrders`, `OrderRules`, `OrderKind`, `InfantryCommands`, T-S3-05) : règles dans
  `data/base/units/orders.json`. Commande = type (1 déplacement, D = 0 marche, 1 course, 2 Sneak ; 3 Hold ; 4 Face ;
  5 Garrison ; 6 Retreat ; 7 Follow ; 2 = formation ; 8 = mode de tir) + drapeau `QueuedFlag` (Maj). Ordre courant et file de capacité fixe
  par soldat ; garnison = emplacements le long des murs des maisons du générateur (rectangles `GeneratedMap.Houses`).
  Valeurs de `OrderKind` stables.
- Contrôle direct (`Units/DirectControl`, `DirectInput`, `DirectButtons`, `DirectControlRules`, T-S6-01) : commandes 9 prendre, 10 relâcher, 11 entrée (`units/direct_control.json` : cône de visée) ; un soldat par joueur, entrée collante, relâché à la mort ; retrait de l'IA par état dérivé : `SoldierMovement.SetDirect` (ni hash ni snapshot, reposé par `DirectControl.Push`), `SoldierOrders` gèle puis `Resume`, `FireControl.Direct` (cible dans le cône, tir gâchette tenue, rechargement sur demande), `Morale.Direct` (réflexes couchés suspendus en visée) ; hash : soldats tenus seulement (rien de tenu = hash inchangé). T-S6-02 : `FireControl.ReadDirectAim` (lecture seule : P_touche du prochain coup, cible, visée, rechargement) pour le réticule ; `GaitOf` rend l'allure directe.
- Ordres avancés (`Combat/FireOrders`, `FireOrderRules`, T-S6-06) : `units/fire_orders.json` ; commandes 12 arc (D = demi-angle, 0 efface), 13 tir au sol (D = 0 arrête), 14 embuscade (B = distance brute), 15 mise à couvert (appliquée par `InfantrySimulation` : point de couverture réservé puis `Sneak`) ; `FireControl.Orders` : filtre de `Candidate` (arc, embuscade non déclenchée), tir au sol par `Fire` vers un point (P = 0, suppression seule), couverture de garnison dans `ShotChance` ; ignorés sous contrôle direct ; hash : soldats qui ont un ordre avancé seulement. Aides de lisibilité (T-S6-07, lecture seule, ni hash ni snapshot) : `FireControl.PreviewHitChance` (P_touche du tir, 0 sans arme, sans ligne de vue, sur un mort ou un ami) ; `Visibility.HasLineOfSight(point, posture, point, posture)` (même calcul entier que la paire de soldats). Jauge, mémoire des ennemis et aperçu de ligne de vue : `unity/…/Infantry/Core`.
- Ordre des systèmes par tick (à compléter à chaque système) : −1) contrôle direct (si règles) : `DirectControl.ReleaseDead`, commandes 9 à 11 (relâché : `SoldierOrders.Resume`), `Push` ; 0) `SoldierOrders.Accept` puis regroupement des déplacements immédiats, `SoldierOrders.Step` (fin des ordres, suivi, ordre suivant de la file, par indice croissant) ;
  1) `Navigator.Step` (si la simulation a des règles de navigation) : file de requêtes sous budget, puis suivi des
  chemins par indice croissant ;
  2) `SquadFormations.Step` (si la simulation a des règles de formation) : chefs, sens de marche et forme effective, puis
  emplacements par indice croissant, puis plafond de vitesse des chefs ; 3) `SoldierMovement.Step` : avance de chaque soldat
  vivant par indice croissant (blessé `Wounded` immobile), puis séparation (Jacobi, si la cellule est franchissable) ; 4) `Visibility.Step` (si règles de visibilité) : jauges, puis brouillard du camp dont c'est le tour ; 4 bis) `FireOrders.Step` (si règles d'ordres avancés, commandes 12 à 15 avec le « mode de tir ») : embuscades déclenchées (puis l'escouade), fin des réservations de couverture ; 5) `FireControl.Step` (règles de
  combat ; « mode de tir » avant l'étape 0) : `Morale.Step`, `Casualties.Step` (soins, saignement, évacuation), `Grenades.Step` (cadence, explosions), cibles, visée, jet ou tirs par indice croissant (suppression), pertes au moral, effets.
## Pièges connus
- Ordre des systèmes par tick fixe et documenté ; zéro allocation par tick ; budget 8 ms par tick. Boucles chaudes : `Span`, pas `GetX`.
## Tests
- Unitaires et propriétés ; test d'allocation par tick (seuil zéro) ; bancs dans `tests/perf/`.
