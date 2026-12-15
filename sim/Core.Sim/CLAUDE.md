# Core.Sim

Squelette (T-S0-02) : à compléter quand l'assembly prend forme. Règles générales :
[CLAUDE.md racine](../../CLAUDE.md) ; architecture : chapitre 3 de la [roadmap](../../docs/design/roadmap.md).

## Rôle
- Boucle à pas fixe, file de commandes horodatées au tick, snapshots binaires, replays, checksums.

## Dépendances
- Autorisées : Core.Math.
- Aucune référence Unity (`noEngineReferences: true`) ; aucune dépendance vers une couche supérieure.

## Conventions
- Espace de noms racine : `Core.Sim`.
- Interdits du `CLAUDE.md` racine (float, double, System.Random, horloge, dictionnaire non trié…).
- Boucle (T-S1-05) : `ISimulation` (`CurrentTick`, `Tick(commandes)` joue `CurrentTick` puis l'incrémente, `Hash`,
  `Save`/`Load` sur `Stream`). `Command` : struct de 52 octets, clé (tick, joueur, séquence) unique, `Type` + `A..D` en `long`.
  `CommandQueue` : triée par la clé, doublon et tick déjà joué refusés ; `TakeTick` rend une vue valable jusqu'au prochain `Enqueue`.
- `SimRunner` : `Step`, `RunUntil` (ligne de commande, au plus vite), `Advance(µs, maxTicks)` (Unity : temps écoulé fourni
  par l'appelant en microsecondes entières, accumulateur exact en µs x cadence, retard au-delà du plafond abandonné).
  Aucune horloge lue dans `sim/`. `StartRecording`/`StopRecording` (depuis le tick 0) et `Verify` (premier écart).
- `SimSpeed` (T-S6-04) : vitesse en pourcentage entier (0 = pause, 100 = normale), solo seulement (multijoueur : 100, tout refusé) ;
  ne touche pas la simulation. Une commande donnée en pause est horodatée sur `CurrentTick` et jouée à la reprise.
- `Replay` : `"GSRP"`, format 1, en-tête (version, hash des données, graine, intervalle), tick de fin, commandes, points de
  contrôle (tous les N ticks + fin), little-endian à largeur fixe ; lecture stricte (`InvalidDataException`).
- Snapshots (T-S1-06) : `SnapshotWriter(flux, version)` écrit `"GSRS"`, format du conteneur 1, version de la simulation
  (≥ 1), puis les champs un par un par méthodes typées (`WriteInt64`, `WriteFix`, `WriteString`, `WritePcg32`, `WriteCount`…),
  et `Complete()` ajoute la somme xxHash64 (graine 0) de tous les octets. `SnapshotReader` relit dans le même ordre et
  `ReadEnd()` vérifie somme et fin du flux. Aucune réflexion, aucune sérialisation automatique.
- Migrations : `ISnapshotMigration` (étape v → v + 1, lit l'ancien format et écrit le nouveau) ; `SnapshotMigrator(version
  courante, étapes…)`, `Open(flux)` rend un lecteur à la version courante. Version future ou étape manquante : refusées.

## Pièges connus
- Hash 64 bits par système tous les 100 ticks ; sauvegarder puis charger à tout tick donne le même hash au tick suivant.
- (S1) Format de `Replay` et de `Command` figé : le changer exige d'incrémenter `Replay.FormatVersion` (les vieux replays
  sont alors refusés ; le replay n'a pas de chaîne de migrations, seuls les snapshots en ont une).
- (S1) Changer l'ordre ou le type d'un champ de snapshot exige d'incrémenter la version de la simulation et d'ajouter
  l'étape `ISnapshotMigration` correspondante. Une migration doit lire tous les champs source (sinon `Open` lève).
- (S1) `ReadCount(taille)` borne le nombre par la taille restante du flux (s'il est positionnable) : passer la taille
  minimale d'un élément, sinon un fichier hostile fait allouer un tableau géant.
- (S1) `ISimulation.Tick` doit faire avancer `CurrentTick` d'exactement 1, sinon `SimRunner.Step` lève.

## Tests
- Golden dans `tests/golden/` (graine + commandes → chaîne de hashs) ; jamais modifiés sans explication.
