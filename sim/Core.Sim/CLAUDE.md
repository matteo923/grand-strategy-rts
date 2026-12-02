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
- `Replay` : `"GSRP"`, format 1, en-tête (version, hash des données, graine, intervalle), tick de fin, commandes, points de
  contrôle (tous les N ticks + fin), little-endian à largeur fixe ; lecture stricte (`InvalidDataException`).

## Pièges connus
- Hash 64 bits par système tous les 100 ticks ; sauvegarder puis charger à tout tick donne le même hash au tick suivant.
- (S1) Format de `Replay` et de `Command` figé : le changer exige d'incrémenter `Replay.FormatVersion` (les vieux replays
  sont alors refusés, pas de migration avant T-S1-06).
- (S1) `ISimulation.Tick` doit faire avancer `CurrentTick` d'exactement 1, sinon `SimRunner.Step` lève.

## Tests
- Golden dans `tests/golden/` (graine + commandes → chaîne de hashs) ; jamais modifiés sans explication.
