# Projet : jeu de grande stratégie et RTS tactique 1933-1980

Règles d'équipe pour Opus. 200 lignes au plus : ce qui dépasse va dans `docs/`.
Référence : [roadmap](docs/design/roadmap.md) — chapitre 2 (méthode), chapitre 3
(architecture), chapitre 18 (annexes : ticket, consigne, HANDOFF, définition de terminé).
Au début de chaque session : lire ce fichier, [HANDOFF.md](HANDOFF.md), le brief du sprint
(`docs/sprints/Sxx.md`) et le `CLAUDE.md` de l'assembly touchée.

## Le jeu
- Jeu PC (Windows 64 bits, Steam) qui fusionne grande stratégie et RTS tactique, 1933-1980.
- Carte stratégique : régions, économie, manpower, recherche, politique, diplomatie, armées.
- Quand deux armées se rencontrent, la bataille se joue en RTS tactique (soldats, véhicules,
  couverture, suppression, appuis) ou se résout automatiquement.
- Le pont convertit la situation stratégique en bataille (`BattleContext`) et la bataille
  en pertes et gains stratégiques (`BattleReport`).
- Tout est déterministe : replays, lockstep multijoueur, auto-résolution, sauvegardes.
- Tout est modable : les valeurs de jeu sont des données JSON validées par schéma.
- La 1.0 couvre 1933-1945 ; les extensions ajoutent du contenu jusqu'en 1980, jamais de systèmes.
- Unity 6 pour la présentation ; simulation en C# pur (`Fix` Q32.32, PCG32, aucun flottant).

## Commandes
Toutes depuis la racine du dépôt. Celles marquées (à venir) arrivent avec le ticket indiqué.
- `tools/check` : vérification complète avant commit (données, dépôt, formatage, build, tests,
  déterminisme, perf rapide ; analyseurs avec T-S0-06). Code non nul au premier échec, < 3 min.
- `dotnet build sim/Sim.sln -warnaserror` : build de la simulation hors Unity (sorties dans `artifacts/`).
- `dotnet test sim/Sim.sln` : tests NUnit (`tests/unit`) et FsCheck (`tests/property`).
- `dotnet run --project tools/Headless -- <verbe>` : `Tools.Headless` en ligne de commande,
  verbes `simulate | calibrate | validate-data | bake-map | replay | hash | bench`. (S1+)
- Build Unity en mode batch : voir `unity/CLAUDE.md` (projet `unity/`, Unity 6000.3 LTS).
- `tools/validate-data.py data` : JSON strict, UTF-8, clés uniques (en attendant `validate-data`, S1).
- CI : `.github/workflows/ci.yml`, jobs `dotnet`, `donnees`, `unity` (10 min au plus chacun).
- Tests d'acceptation de S0 : `tools/check-tree.sh`, `tools/check-claude-md.sh`, `tools/check-ci.sh`,
  `tools/test-check.sh` (lance `tools/check` sur des copies sabotées du dépôt, ~1 min),
  `tools/test-sprint-s0.sh` (critères du sprint, clôture),
  `tools/check-design-docs.sh` (T-S0-07), `tools/check-adr.sh` (T-S0-08), `tools/check-modeles.sh` (T-S0-09),
  `tools/check-licences.py` (registre `docs/assets-licences.csv`, T-S0-10 ; test `tools/test-licences.sh`),
  `tools/test-capture.sh` (T-S0-11 ; captures PNG : `tools/check-png.py`, méthode batch dans `unity/CLAUDE.md`).
- Déterminisme (T-S1-12) : `tools/determinisme.sh [--threads N]` (simulation jouet avec et sans parallélisme, une ligne
  de hash par configuration, comparée entre Windows et Linux en CI) ; test `tools/test-determinisme.sh`.
- Bancs d'essai (T-S1-13) : `tools/perf.py [--update]` (scénarios et référence JSON par machine dans `tests/perf/`,
  rouge au-delà de 10 % de régression ou si le hash change) ; test `tools/test-perf.sh`.
- Critères du sprint S1 (clôture) : `tools/test-sprint-s1.sh` (~3 min, hors `tools/check`).
- Critères du sprint S2 (clôture) : `tools/test-sprint-s2.sh` (~100 s, hors `tools/check` ; `MAP_SEEDS=N` élargit les graines).
- Critères du sprint S3 (clôture) : `tools/test-sprint-s3.sh` (~90 s, hors `tools/check` ; budget de temps en Release, `S3_TICKS=N`).
- Critères du sprint S4 (clôture) : `tools/test-sprint-s4.sh` (~6 min, hors `tools/check` ; 1 000 duels par `simulate duel` et `SprintS4Tests`, `S4_DUELS=N`).
- Critères du sprint S5 (clôture) : `tools/test-sprint-s5.sh` (~1 min, hors `tools/check` ; 1 000 duels par `simulate vehicle-duel`, `S5_DUELS=N`).
- Critères du sprint S6 (clôture) : `tools/test-sprint-s6.sh` (~80 s, hors `tools/check` ; boucle d'images de la démo rejouée sans Unity).
- Briefs de sprint : `tools/check-sprints.sh` (copie conforme de la roadmap, sections, tableau de statut).

## Architecture
- Détail : chapitre 3 de la [roadmap](docs/design/roadmap.md#3-architecture-technique). Trois
  simulations déterministes en C# pur ; Unity lit leur état et envoie des commandes.
- `Core.Math` : `Fix`, vecteurs, géométrie, PCG32, hachage, tables trigo. Ne dépend de rien.
- `Core.Data` (→ Core.Math) : schémas, chargeurs JSON/CSV, identifiants stables, mods, loc.
- `Core.Sim` (→ Core.Math) : boucle à pas fixe, commandes, snapshots, replays, checksums.
- `Sim.Tactical` (→ Core.*) : 20 ticks/s, tableaux de structures, balistique, vision, moral.
- `Sim.Strategic` (→ Core.*) : 1 tick = 1 h ; économie/recherche/politique 1 fois par jour.
- `Sim.Bridge` (→ Sim.Tactical, Sim.Strategic) : `BattleContext`, `BattleReport`, auto-résolution.
- `AI.Tactical`, `AI.Strategic` (→ Sim.*) : commandants IA, IA nationale, plans de théâtre.
- `Net` (→ Core.Sim) : lockstep, on échange des commandes, jamais des états ; `ITransport`.
- `Mod.API` (→ Core.Data) : chargeur de mods, fusion `replace | merge | remove` par identifiant.
- `Tools.Headless` (→ tout) : ligne de commande ; `Game.Presentation` (→ tout) : seul code Unity.
- Assemblies de simulation : packages locaux Unity `noEngineReferences: true`, compilés aussi
  par des `.csproj` .NET hors éditeur. Code dans `sim/<Assembly>/`, tests dans `tests/`.
- Une commande est horodatée au tick ; replay = graine + commandes ; hash 64 bits / 100 ticks.

## Interdits
Chapitre 2 de la roadmap. Les analyseurs Roslyn (T-S0-06) bloquent 1 à 4 au build : `RS0030`
(`sim/BannedSymbols.txt`), `GSR0001` flottants et `GSR0002` Unity (`tools/Analyzers`).
Dans `sim/` (toutes les assemblies de simulation, IA, réseau, mods) :
1. Aucun `float` ni `double` : point fixe `Fix` (Q32.32 dans un `long`) ou entiers.
2. Aucun `System.Random` : un flux PCG32 nommé par système, graine et état dans le snapshot.
3. Aucun `DateTime.Now`, `Guid.NewGuid`, `string.GetHashCode` ni horloge réelle.
4. Aucun `UnityEngine` (ni `UnityEditor`, ni package Unity).
5. Aucune itération sur un dictionnaire non trié : tableaux triés par identifiant.
6. Aucune allocation (LINQ, `new` de classe, `string`, closures) dans les boucles chaudes.
Partout :
7. Aucune valeur numérique de gameplay dans le code : tout vient de `data/`, avec schéma et
   source. Jamais de chiffre historique inventé : sinon marquer la valeur `incertain`.
8. Aucune modification d'un test existant pour le faire passer sans le signaler dans la PR ;
   aucun golden (`tests/golden/`) modifié sans explication.
9. Aucun refactor hors du périmètre du ticket.
10. Aucun cadre de test autre que celui de l'ADR : NUnit (+ FsCheck pour les propriétés).
11. Aucun fichier de code au-dessus de 800 lignes ; aucun asset sans ligne de licence
    (`docs/assets-licences.csv`, T-S0-10).

## Conventions de nommage
- C# : types, méthodes, propriétés, constantes en `PascalCase` ; paramètres et variables
  locales en `camelCase` ; champs privés en `_camelCase` ; interfaces préfixées `I`.
- Espace de noms = nom de l'assembly (`Core.Math`, `Sim.Tactical`…), sous-dossier = sous-espace.
- Un type public par fichier, fichier nommé comme le type (`Fix.cs`).
- Identifiants du code en anglais ; documentation, commentaires et commits en français.
- Identifiants de données : chaînes stables en `snake_case` à points,
  `<type>.<pays>.<nom>` (ex. `unit.ger.panzer_iv_f2`), convertis en entiers triés au chargement.
- Fichiers de données : `data/base/<domaine>/<nom>.json`, schéma `data/schemas/<nom>.schema.json`,
  clés de localisation `data/loc/<langue>/…` (FR et EN dès le départ).
- Tests NUnit : classe `<Type>Tests`, méthode `Methode_Condition_Resultat`.
- Flux aléatoires nommés par système : `tir`, `ia`, `evenements`, `carte`…
- Commits : `type(système): résumé`, types `feat fix chore docs test refactor perf build ci data`,
  système en minuscules `[a-z0-9.-]` (vérifié par `tools/check-tree.sh`).
- Tickets `T-Sxx-nn` ; un ticket = une branche = une PR de 800 lignes neuves et 6 fichiers
  modifiés au plus. ADR : `docs/adr/NNN-titre.md`. Sprints : `docs/sprints/Sxx.md`.

## Méthode d'un ticket
Chapitre 2 et annexe B de la roadmap.
1. Lire ce fichier, `HANDOFF.md`, le brief du sprint, le ticket et les ADR liés.
2. Plan en 5 lignes avant tout code.
3. Tests d'acceptation écrits d'abord, depuis la spec (pas depuis le code) ; ils doivent
   échouer pour la bonne raison.
4. Implémentation minimale dans le périmètre ; au-delà de la taille, proposer un découpage.
5. `tools/check` au vert (à défaut, les tests du ticket).
6. Règle ambiguë : option la plus simple, notée dans `HANDOFF.md` sous « Décisions à valider »,
   sans bloquer.
7. Fin : commit, `HANDOFF.md` à jour (`docs/modeles/handoff.md`), note de session dans `docs/journal/`
   (`docs/modeles/note-de-session.md`), résumé de 10 lignes au plus. Le résumé finit toujours par une demande
   explicite à l'utilisateur : une fois la PR fusionnée, lancer `git switch main` puis `git pull` dans
   `C:\Projets\grand-strategy-rts` avant d'ouvrir Unity, sinon son éditeur local ne voit pas le ticket.
8. Ticket suivant commencé avant la fusion du précédent : partir de sa branche en avance rapide, fusionner dans l'ordre.
9. Sprint : brief `docs/sprints/Sxx.md` avant le premier ticket ; à la clôture, `tools/test-sprint-sxx.sh` reprend mot
   pour mot les tests d'acceptation (vert, ou chaque écart dans « Dette connue ») ; un sprint n'est clos que fusionné
   (chaque ticket dans `git log origin/main`, sinon nommer les PR à fusionner).
10. Démo jouable (décision du 2026-12-08) : chaque ticket enrichit la scène de démo de l'éditeur (menu « GSR ») d'une
    chose visible en Play, même grossière (capsules, couleurs) ; preuve par capture CI, ou dans Unity sur le PC de
    l'utilisateur. Un ticket sans rien de visible le dit dans sa PR et dans `HANDOFF.md`.

## Définition de « fini »
Annexe D de la roadmap. Un ticket est fini quand toutes les cases sont cochées :
- les tests d'acceptation passent et ont été écrits depuis la spécification ;
- `tools/check` est vert (formatage, analyseurs, tests, données) ;
- aucune API interdite, aucun nouvel avertissement du compilateur ;
- les golden n'ont pas changé, ou le changement est expliqué dans la PR ;
- les valeurs de jeu sont dans `data/` avec leur schéma et leur source ;
- le texte visible est localisé (clés, aucun texte en dur) ;
- les budgets de performance (chapitre 12) sont respectés sur le banc d'essai ;
- chaque chiffre affiché a son infobulle `ExplainedValue` ;
- la documentation du module et `HANDOFF.md` sont à jour ;
- pour une fonction visible : une démo de moins de 3 minutes l'illustre.

## Pièges connus
Ajoutés au fil des sprints ; une ligne par piège, avec le sprint d'origine.
- (S0) Unity régénère ses `.csproj` et `.sln` sous `unity/` : jamais versionnés ; les projets
  .NET de `sim/` et `tests/` sont séparés et versionnés.
- (S0) Fins de ligne : `.gitattributes` impose LF (CRLF pour `.ps1/.cmd/.bat`) ; ne pas le contourner.
- (S0) Git LFS pour `*.fbx *.png *.wav *.psd` : surveiller le quota avant d'ajouter des binaires.
- (S0) Le cadre de test est fixé par l'ADR-001 : ne pas en proposer un autre.
- (S0) NUnit 3 (API d'Unity Test Framework), pas NUnit 4 ; donc FsCheck.NUnit 2.x. Écrire
  `[FsCheck.NUnit.Property]` en entier (conflit avec `NUnit.Framework.Property`) dans un `[TestFixture]`.
- (S0) Assembly de simulation = `sim/X/X.asmdef` + `sim/X/X.csproj` : mêmes `.cs`, mêmes références
  (fermeture complète, Unity n'est pas transitif). Jamais de `bin/` ni `obj/` sous `sim/`.
- (S0) BannedApiAnalyzers 3.3.4 ne voit ni `float`/`double` ni `N:` (espace de noms) : `tools/Analyzers` complète.
  Une ligne de `BannedSymbols.txt` mal écrite est ignorée en silence : l'ajouter à `tools/test-analyseurs.sh`.
- (S0) Conteneur cloud sans SDK .NET ni Unity : `apt-get update` puis `apt-get install -y dotnet-sdk-8.0` ; toute preuve
  Unity vient du job CI `unity` (journaux par `gh api …/actions/jobs/<id>/logs`, artefacts bloqués par le proxy).
- (S0) Une fusion rebase ou squash change les SHA : une branche partie de la branche fusionnée entre en conflit avec
  `main` ; y fusionner `main` en gardant son propre contenu avant la PR.
- (S2) Tests coûteux paramétrés par variable d'environnement (`MAP_SEEDS`) : rapides dans `tools/check`, complets dans
  `tools/test-sprint-sxx.sh`.
- (S2) Code Unity vérifiable sans Unity : le compiler contre le paquet NuGet `UnityEngine.Modules` (projet jetable hors
  dépôt, `netstandard2.1`, C# 9).
- (S6) Ce projet jetable charge tous les modules Unity : il ne voit pas un module intégré absent de `unity/Packages/manifest.json`
  (ex. `GUI` → `com.unity.modules.imgui`), seul le job CI `unity` le voit. Toute API d'un nouveau module : l'ajouter au manifeste.
- (S4) Fusion par squash : GitHub reprend le titre de la PR comme message de commit ; titre de PR au format
  `type(système): résumé`, sinon `tools/check-tree.sh` rougit sur `main` (squash de la PR 37 exempté par son SHA).

## Où chercher
- Roadmap complète : [docs/design/roadmap.md](docs/design/roadmap.md).
- Specs par système : `docs/design/` (index `docs/design/INDEX.md`, T-S0-07).
- Décisions d'architecture : `docs/adr/` (ADR fondateurs, T-S0-08).
- Briefs de sprint : `docs/sprints/` ; notes de session : `docs/journal/`.
- Gabarits (ticket, `HANDOFF.md`, note de session, définition de terminé, `CLAUDE.md`) : `docs/modeles/`.
- Sources historiques : `docs/historical/` ; données : `data/base/`, `data/schemas/`, `data/loc/`.
- État courant et décisions à valider : [HANDOFF.md](HANDOFF.md).
- Règles locales : `CLAUDE.md` de chaque assembly (`sim/<Assembly>/`, `tools/Headless/`, `unity/`).
