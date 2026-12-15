# Tools.Headless

Ligne de commande hors Unity (T-S1-08, T-S1-11). Règles générales :
[CLAUDE.md racine](../../CLAUDE.md) ; architecture : chapitre 3 de la [roadmap](../../docs/design/roadmap.md).

## Rôle
- Ligne de commande : `simulate`, `calibrate`, `validate-data`, `bake-map`, `replay`, `hash`, `bench`.
- Faits (S1) : `validate-data [dossier]`, `hash`, `bench`, `replay record|verify <fichier>` ; options `--seed`,
  `--ticks`, `--entities`, `--threads` (T-S1-12 : vitesse seulement, jamais le hash) ; `bench --repeat N` (T-S1-13 :
  N parties, meilleure durée retenue, hash identique exigé) ; `hash --reload-at K` (clôture S1 : snapshot au tick K
  rechargé dans un monde neuf d'une autre graine). T-S2-07 : `export-overlay <calque> <png>` (`ExportOverlay`,
  `PngWriter` en C# pur, sans compression, nord en haut ; `--profile`, `--seed`, `--at X,Y`, `--dirty X,Y`, `--data`).
  T-S2-08 : `bake-map <fichier.tmap>` (`BakeMap` : génère, écrit, relit et vérifie le hash de carte ; `--profile`,
  `--seed`, `--data`).
  T-S4-09 : `simulate duel <scénario>` (`SimulateDuel` sur `Sim.Tactical.Combat.DuelBench`, scénarios de
  `data/base/units/duels.json` ; `--runs` (défaut 100), `--seed`, `--threads` (duels répartis, cumul dans l'ordre des graines :
  même sortie), `--data`).
  T-S5-10 : `simulate vehicle-duel <scénario>` (`SimulateVehicleDuel` sur `Sim.Tactical.Vehicles.VehicleDuelBench`, scénarios de
  `data/base/vehicles/vehicle_duels.json` ; une ligne JSON par distance de la matrice ; `--runs`, `--seed`, `--threads`, `--data`).
  Les autres verbes arrivent avec
  leurs systèmes.

## Dépendances
- Autorisées : toutes les assemblies de simulation.
- Aucune référence Unity (`noEngineReferences: true`) ; aucune dépendance vers une couche supérieure.

## Conventions
- Espace de noms racine : `Tools.Headless`.
- Interdits du `CLAUDE.md` racine (float, double, System.Random, horloge, dictionnaire non trié…).
- `Program` (verbes, options), `JsonOutput` (une ligne JSON par exécution, culture invariante, hash en hexadécimal
  sur 16 chiffres), `ToyWorld` (simulation jouet de S1, version 2 : partitions fixes de 1 024 entités, flux
  `deplacement.k` et `tir.k` par partition, `apparition` ; déplacement et visée en parallèle, dégâts appliqués ensuite
  dans l'ordre des indices).
- Codes de sortie : 0 succès, 1 échec (données invalides, replay divergent ou illisible, erreur JSON `error`), 2 usage.

## Pièges connus
- Sorties en JSON lisibles par une IA ; codes de sortie non nuls en cas d'échec ; aucune horloge réelle dans les résultats
  (sauf `bench`, qui mesure la durée et ne la fait jamais entrer dans la simulation).

## Tests
- `tools/test-headless.sh` (verbes, JSON, codes, replay altéré) et `tools/test-validate-data.sh`, lancés par `tools/check` ;
  l'étape `determinisme` de `tools/check` lance le harnais `tools/determinisme.sh` (test : `tools/test-determinisme.sh`) ;
  l'étape `perf` lance les bancs `tools/perf.py` (scénarios et références dans `tests/perf/`, test : `tools/test-perf.sh`).
- Parallélisme : une étape parallèle n'écrit que dans sa partition et ne tire que sur ses flux ; tout effet sur une autre
  entité passe par un tampon appliqué ensuite dans un ordre fixe. Le nombre de partitions ne dépend jamais des threads.
