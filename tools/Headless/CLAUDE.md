# Tools.Headless

Ligne de commande hors Unity (T-S1-08, T-S1-11). Règles générales :
[CLAUDE.md racine](../../CLAUDE.md) ; architecture : chapitre 3 de la [roadmap](../../docs/design/roadmap.md).

## Rôle
- Ligne de commande : `simulate`, `calibrate`, `validate-data`, `bake-map`, `replay`, `hash`, `bench`.
- Faits (S1) : `validate-data [dossier]`, `hash`, `bench`, `replay record|verify <fichier>` ; options `--seed`,
  `--ticks`, `--entities`. Les autres verbes arrivent avec leurs systèmes.

## Dépendances
- Autorisées : toutes les assemblies de simulation.
- Aucune référence Unity (`noEngineReferences: true`) ; aucune dépendance vers une couche supérieure.

## Conventions
- Espace de noms racine : `Tools.Headless`.
- Interdits du `CLAUDE.md` racine (float, double, System.Random, horloge, dictionnaire non trié…).
- `Program` (verbes, options), `JsonOutput` (une ligne JSON par exécution, culture invariante, hash en hexadécimal
  sur 16 chiffres), `ToyWorld` (simulation jouet de S1 : déplacement puis tir, flux `deplacement` et `tir`).
- Codes de sortie : 0 succès, 1 échec (données invalides, replay divergent ou illisible, erreur JSON `error`), 2 usage.

## Pièges connus
- Sorties en JSON lisibles par une IA ; codes de sortie non nuls en cas d'échec ; aucune horloge réelle dans les résultats
  (sauf `bench`, qui mesure la durée et ne la fait jamais entrer dans la simulation).

## Tests
- `tools/test-headless.sh` (verbes, JSON, codes, replay altéré) et `tools/test-validate-data.sh`, lancés par `tools/check` ;
  l'étape `determinisme` de `tools/check` joue `hash` deux fois et compare.
