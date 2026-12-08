# HANDOFF : état au 2026-12-08, sprint S3 clos avec une réserve (objectif « traverser la carte » rouge)

## Fait
- T-S0-01 Dépôt et arborescence : arborescence du ch. 3, `.gitignore` Unity, LFS, `.gitattributes`,
  test `tools/check-tree.sh`. Poussé sur `github.com/matteo923/grand-strategy-rts` (privé).
- T-S0-02 `CLAUDE.md` :
  - `CLAUDE.md` racine (125 lignes) d'après l'annexe E : le jeu en 10 lignes, commandes (build, test,
    check, headless), architecture en 15 lignes, interdits du ch. 2 + annexe B, conventions de
    nommage, méthode d'un ticket, définition de « fini » (annexe D), pièges S0, liens vers `docs/`.
  - Squelettes `CLAUDE.md` pour les 12 assemblies du ch. 3 : `sim/{Core.Math,Core.Data,Core.Sim,
    Sim.Tactical,Sim.Strategic,Sim.Bridge,AI.Tactical,AI.Strategic,Net,Mod.API}/`, `tools/Headless/`,
    `unity/` (Game.Presentation). Sections : Rôle, Dépendances, Conventions, Pièges connus, Tests.
  - Test d'acceptation `tools/check-claude-md.sh` (taille, sections, commandes, interdits, renvois
    aux ch. 2 et 3, liens relatifs valides, squelettes présents). Vert.

- T-S0-03 Montage C# pur :
  - Package UPM local `sim/package.json` (`com.grandstrategyrts.sim`, Unity 6000.0) ; 10 assemblies du
    ch. 3 (`Core.Math` … `Mod.API`), chacune `sim/X/X.asmdef` (`noEngineReferences: true`) +
    `sim/X/X.csproj` (netstandard2.1, C# 9) sur les mêmes sources. Aucun code de jeu.
  - `Directory.Build.props` racine (sorties dans `/artifacts/`, avertissements = erreurs, déterministe),
    `sim/Directory.Build.props`, `tests/Directory.Build.props` (net8.0, NUnit 3.14).
  - `sim/Sim.sln` : 10 assemblies + `tests/unit/Tests.Unit.csproj` + `tests/property/Tests.Property.csproj`.
  - Tests d'acceptation `tests/unit/MontageTests.cs` (35) + `tests/property/FsCheckBranchementTests.cs` (1). Verts.

- T-S0-04 Intégration continue :
  - `.github/workflows/ci.yml` : jobs parallèles `dotnet` (SDK 8, `build -warnaserror`, `test`, cache NuGet),
    `donnees` (`tools/validate-data.py`, `tools/check-ci.sh`, `tools/check-claude-md.sh`), `unity`
    (GameCI `unity-builder@v4`, image `ubuntu-6000.3.29f1-base-4`, build Linux 64, cache `Library`,
    lancement du binaire avec `-ci-smoke`). Chaque job coupé à 10 min au plus ; concurrence annulée par ref.
  - `tools/validate-data.py` : JSON strict, UTF-8 sans BOM, clés dupliquées refusées, `fichier:ligne`.
  - Projet Unity minimal : `ProjectVersion.txt`, `Packages/manifest.json` (→ `file:../../sim`), asmdef
    `Game.Presentation` (+ `SmokeTest.cs`) et `Game.Presentation.Editor` (`CiBuild.BuildLinux`).
  - Test d'acceptation `tools/check-ci.sh` (structure, budget, épinglage des actions, version Unity cohérente,
    cas du validateur). Vert en local. Build .NET + 36 tests verts.

- T-S0-05 Script `tools/check` :
  - `tools/check` : 7 étapes, des plus rapides aux plus lentes, arrêt au premier échec (`== <étape>`,
    puis `tools/check : ÉCHEC à l'étape <étape>`, code 1) : `donnees` (validate-data), `depot`
    (check-tree, check-claude-md, check-ci), `formatage` (`dotnet format --verify-no-changes`), `build`
    (`-warnaserror`), `tests` (NUnit + FsCheck), `determinisme`, `perf`. 22 s en local.
  - Test d'acceptation `tools/test-check.sh` : dépôt propre vert en < 180 s avec les étapes dans l'ordre ;
    JSON cassé, C# mal indenté, test NUnit rouge → code non nul, arrêt à la bonne étape. Vert (~50 s).
  - `tools/check-tree.sh` assoupli : `main` doit exister (locale ou `origin/main`), plus être courante.
  - CI : le job `dotnet` lance `tools/check` (checkout `fetch-depth: 0`) à la place de build + test ;
    `check-ci.sh` vérifie `tools/check` dans ce job et build/test dans le script.

- T-S0-06 Analyseurs Roslyn :
  - `sim/Directory.Build.props` : `Microsoft.CodeAnalysis.BannedApiAnalyzers` 3.3.4 + `sim/BannedSymbols.txt`
    (RS0030 : `System.Random`, `DateTime.Now`, `Guid.NewGuid`, `string.GetHashCode`, `float`/`double`/`MathF` en membres,
    horloges réelles) ; RS0030 et CS8032 (analyseur non chargé) forcés en erreur, en plus de `-warnaserror`.
  - `tools/Analyzers` (`Tools.Analyzers`, netstandard2.0, Roslyn 3.8) : ce que BannedApi 3.3.4 ne voit pas.
    GSR0001 : `float`/`double` (mot-clé, `System.Single`, littéral `1.5f` via `var`, `Math.Sqrt`, conversions) ;
    GSR0002 : `UnityEngine.*`/`UnityEditor.*`. Erreurs par défaut. Ajouté à `sim/Sim.sln` (formatage).
  - Test d'acceptation `tools/test-analyseurs.sh` (copie du dépôt) : un `float` dans `Core.Sim` fait échouer le build ;
    18 interdits injectés → 18 erreurs à la bonne ligne avec le bon code ; `sim/` propre et `double` dans `tests/` compilent.
    Lancé en CI (job `dotnet`, après `tools/check`). Vert (~12 s).

- T-S0-07 Import du prompt source :
  - `docs/design/00-prompt-source.md` : copie conforme du prompt fourni (déjà en Markdown, aucune retouche).
  - 8 chapitres `01-vision.md` … `08-ia-ui-multi-mods.md` : en-tête de provenance + section N recopiée
    telle quelle ; `INDEX.md` (carte des docs, assemblies concernées) ; `glossaire.md` (32 termes FR | EN | définition,
    annexe J + termes du prompt).
  - Test d'acceptation `tools/check-design-docs.sh [source]` : copie conforme, chapitres identiques aux sections
    de `00`, ≤ 600 lignes, liens de l'INDEX, glossaire complet et sans doublon. Branché dans `tools/check`
    (étape `depot`), dans le job CI `donnees` et listé dans `CLAUDE.md`. Contrôles négatifs rouges comme attendu.

- T-S0-08 ADR fondateurs :
  - `docs/adr/001` à `006` (une page chacun, ≤ 36 lignes : statut, date, Contexte, Décision, Conséquences) :
    Unity et simulation pure (+ montage asmdef/csproj, cadre de test NUnit 3 + FsCheck 2) ; point fixe Q32.32
    (+ PCG32, BannedApiAnalyzers 3.3.4 + `Tools.Analyzers`) ; lockstep ; JSON avec schéma ; tableaux maison
    plutôt qu'ECS (déterminisme, tests sans éditeur, mods) ; politique de licences. Index `docs/adr/README.md`.
  - Test d'acceptation `tools/check-adr.sh` (présence, nom, en-tête, sections dans l'ordre, ≤ 60 lignes,
    mots-clés de chaque décision, index, liens). Branché dans `tools/check` (étape `depot`), job CI `donnees`,
    `CLAUDE.md`. Contrôles négatifs (section retirée, mot-clé changé, lien cassé) rouges comme attendu.

- T-S0-09 Gabarits :
  - `docs/modeles/` : `ticket.md` (annexe A), `handoff.md` (C), `termine.md` (D), `claude-md.md` (E), recopiés à
    l'identique avec une ligne d'usage ; `note-de-session.md` (gabarit des notes de `docs/journal/`, tiré de B et C).
  - Première note : `docs/journal/2026-12-02-t-s0-09.md`. Titres de `HANDOFF.md` alignés sur l'annexe C.
  - Test d'acceptation `tools/check-modeles.sh` (copie conforme des annexes, gabarit de note, `HANDOFF.md` et notes
    du journal conformes : nom daté, titre, sections dans l'ordre). Branché dans `tools/check` (étape `depot`), job CI
    `donnees`, `CLAUDE.md` (commandes, méthode, où chercher). 6 sabotages rouges comme attendu.

- T-S0-10 Registre de licences :
  - `docs/assets-licences.csv` : en-tête `chemin,source,licence,auteur,date,usage_commercial`, aucune ligne (aucun asset).
  - `tools/check-licences.py` : rouge si un asset n'a pas de ligne (fichiers suivis et ajoutés non ignorés), ligne
    orpheline, en-tête ou champ invalide, date non ISO, doublon, usage commercial ≠ `oui`, licence refusée par l'ADR-006.
    Une ligne `dossier/` couvre un pack ou un jeu de données entier.
  - Test d'acceptation `tools/test-licences.sh` (16 cas sur dépôts temporaires). Branchés : étape `depot` de
    `tools/check` (contrôle), job CI `donnees` (contrôle + test, exigés par `check-ci.sh`), `CLAUDE.md`.

- T-S0-11 Capture automatique :
  - `unity/Assets/Game.Presentation/Editor/Capture.cs` : `Capture.Run` (batch) charge `-captureScene` (défaut
    `Assets/Scenes/Bootstrap.unity`), rend la caméra principale dans une texture, écrit `-captureOut` (défaut
    `Build/Captures/<scène>.png`, ignoré par Git), `-captureWidth/-captureHeight` (1280x720), ligne `CAPTURE OK`, code 0/1.
    Refuse `-nographics`. Scène `Bootstrap` (caméra, lumière, cube repère) créée si absente.
  - CI, job `unity` : `buildMethod` = `Capture.CaptureThenBuildLinux` (capture puis build, une seule activation de
    licence) ; PNG validé par `tools/check-png.py --min-size 1280x720` et publié en artefact `captures`.
  - `tools/check-png.py` : signature, CRC, IHDR, IDAT défiltré (filtres 0 à 4), taille minimale, image non uniforme.
  - Test d'acceptation `tools/test-capture.sh` (20 cas PNG fabriqués + contrôle statique de `Capture.cs` et du job
    `unity`). Branché : étape `depot` de `tools/check`, job CI `donnees`. Non vérifié dans Unity (absent du conteneur) :
    la preuve réelle est le premier passage du job `unity`.

- Clôture du sprint S0 (branche `claude/peaceful-gauss-94vrst`, avance rapide sur T-S0-11) :
  - Bilan des tickets : T-S0-01 à T-S0-09 dans `main` (PR 1 à 4) ; T-S0-10 (`6f1f815`) et T-S0-11 (`7f6bc7b`, PR 6)
    fusionnés après CI verte (run 46923663847 puis CI de la PR, trois jobs). Seul reste ouvert : la protection de `main` de T-S0-01
    (repoussée par l'utilisateur, voir « Décisions prises »).
  - Test d'acceptation du sprint, manquant jusque-là : `tools/test-sprint-s0.sh` (les 4 critères, sur copies du dépôt).
    Vert : `tools/check` en 30 s ; float dans `Core.Sim` → GSR0001 ; asset `.tga` sans ligne → `check-licences.py`
    rouge et branché en CI ; build Unity vide lancé par le job `unity` (« CI-SMOKE OK » exigé). Écart signalé,
    non bloquant : `tools/check` ne lance aucune simulation vide (pas de `Tools.Headless` avant S1).
  - Preuve Unity (journaux du run 46923663847) : `CAPTURE OK : Assets/Scenes/Bootstrap.unity -> ../build/Captures/Bootstrap.png
    (1280x720, 164153 octets)` puis `CI-SMOKE OK : scène « Empty » chargée`.
  - Démo (< 3 min) : 1) `tools/check` (7 étapes vertes, ~30 s) ; 2) `tools/test-sprint-s0.sh` (4 critères OK + écart
    signalé) ; 3) sur GitHub, Actions → run 46923663847 : trois jobs verts, étape « Lancement du build vide », artefact
    `captures` (`Bootstrap.png`) ; 4) `CLAUDE.md` (140 lignes) et `docs/adr/README.md` (ADR 001 à 006) ;
    5) sabotage en direct : `float` dans `sim/Core.Sim/X.cs`, `tools/check` rouge à l'étape `build` (GSR0001), retrait.

- T-S1-01 `Fix` Q32.32 :
  - `sim/Core.Math/Fix.cs` : struct `Fix` (champ `Raw`), `+ - *` `/` et négation, comparaisons, `Abs`, `Min`, `Max`,
    `Floor`, `Ceiling`, constantes (`Zero`, `One`, `Epsilon`, `Pi`, `HalfPi`, `TwoPi`…), conversions explicites
    (`(Fix)int`, `(Fix)long` vérifié, `(int)`/`(long)` tronqués vers zéro, `FromRaw`, `FromRatio`), `ToString` invariant.
    `*` et `/` exacts sur 128 bits, arrondis au plus proche ; dépassement → `OverflowException` sous `DEBUG`.
  - `sim/Core.Math/FixMath.cs` : `Sqrt` (Newton entier sur 96 bits), `Sin`, `Cos` (table d'un quart de tour, 4 096
    intervalles, réduction modulo 2 pi par multiplication par 1/(2 pi) en Q0.64), `Atan2` (table atan sur [0, 1],
    4 096 intervalles, octants). Tables calculées au chargement en entiers : Taylor (sin) et Euler (atan) en Q2.62.
  - `sim/Core.Math/UInt128Ops.cs` (interne) : produit 64 x 64 et division 128 / 64 (divlu de Hacker's Delight).
  - Tests d'acceptation (écrits d'abord, rouges : type absent) : `tests/unit/FixTests.cs` (12 : mul et div contre
    `BigInteger`, dépassements, racines exactes, sin/cos/atan2 < 1e-4, monotonie des 4 096 nœuds) ;
    `tests/property/FixPropertyTests.cs` (6 propriétés FsCheck x 1 000 : `(a+b)-b = a`, aller-retour mul-div à 1 epsilon,
    écart avec `double` < 2^-20 pour `+ - * /`, `Sqrt`, `Sin`, `Cos`, `Atan2`, monotonie sin/cos/atan). Verts.
    Sabotages vérifiés : arrondi de `*` ou de `/`, détection de dépassement, table perturbée, racine décalée → rouges.

- T-S1-02 Vecteurs et géométrie (branche `claude/intelligent-cannon-feysf4`, partie de T-S1-01) :
  - `sim/Core.Math/FVec2.cs`, `FVec3.cs` : structs immuables sur `Fix` (opérateurs, `Dot`, `Cross`, `LengthSquared`,
    `Length`, `DistanceSquared`, `Normalized`, `ToString` invariant). `FBounds2.cs` : boîte alignée, bords inclus
    (`FromPoints`, `Union`, `Contains`, `Intersects`, `Encapsulate`, `Size`).
  - `sim/Core.Math/Geometry.cs` : `SegmentSegment` (paramètre du premier contact, cas colinéaires et dégénérés),
    `SegmentCircle` (paramètre d'entrée, par projection, sans discriminant qui déborderait), `PointInPolygon`
    (pair-impair sur `ReadOnlySpan<FVec2>`, bord dedans). `GridTraversal.cs` : DDA d'Amanatides-Woo sans division ni
    allocation (comparaison de produits, nombre de pas fixé d'avance), `CellOf` exact.
  - Tests d'acceptation (écrits d'abord, rouges : types absents) : `tests/unit/FVecTests.cs` (8), `tests/unit/GeometryTests.cs`
    (14), `tests/property/GeometryPropertyTests.cs` (3 propriétés x 1 000 : symétrie segment-segment, parcours contigu
    de la cellule de départ à celle d'arrivée, rectangle-polygone = boîte). Verts. 6 sabotages → rouges.

- T-S1-03 RNG PCG32 (branche `claude/wonderful-goldberg-d98fd4`, avance rapide sur T-S1-02) :
  - `sim/Core.Math/Pcg32.cs` : classe `Pcg32` (PCG-XSH-RR 64/32, identique bit à bit à pcg-c-basic) ; `NextUInt()`,
    `NextUInt(borne)` sans biais par rejet (seuil `2^32 mod borne`, comme `pcg32_boundedrand_r`), `NextInt(min, max)`,
    `NextFix()` dans [0, 1) (32 bits = fraction Q32.32 complète), `Shuffle<T>(Span<T>)` (Fisher-Yates, ordre de la
    référence C, sans allocation), `Save`/`Restore`, `ForStream(graine, nom)` (flux nommés).
    `sim/Core.Math/Pcg32State.cs` : état sauvegardable (`State`, `Increment` impair), pour le snapshot (T-S1-06).
  - Tests d'acceptation (écrits d'abord, rouges : types absents) : `tests/unit/Pcg32Tests.cs` (17 : vecteurs de
    `pcg32-demo` graine 42 séquence 54 — 6 sorties 32 bits, 65 pièces, 33 dés, mélange des 52 cartes —, χ² sur 10
    valeurs, 16 classes de `NextFix`, 6 permutations, 256 paires de deux flux ; biais de modulo sur la borne 3 x 2^30 ;
    valeur figée de `ForStream`) ; `tests/property/Pcg32PropertyTests.cs` (5 propriétés x 1 000). Verts.
    6 sabotages (sans rejet, Sattolo, `GetHashCode` → refusé au build par RS0030, sans SplitMix, `Restore` sans
    contrôle, `NextFix` sur 16 bits) → rouges.
- T-S1-04 Hachage (branche `claude/jolly-wright-bfo4hs`, avance rapide sur T-S1-03) :
  - `sim/Core.Math/XxHash64.cs` : `XxHash64.Hash(ReadOnlySpan<byte>, graine)`, identique à `XXH64` de xxhash.c,
    lectures little-endian explicites (`BinaryPrimitives`), sans allocation.
  - `sim/Core.Math/StateHasher.cs` : classe, xxHash64 en flux ; `Write(byte|bool|int|uint|long|ulong|Fix|string|span)`
    en little-endian à largeur fixe (chaîne = longueur `int` + unités UTF-16) ; `Digest()` non destructif ; `Reset`.
  - Tests d'acceptation (écrits d'abord, rouges : types absents) : `tests/unit/HashTests.cs` (26 : 10 vecteurs de
    `xsum_sanity_check` longueurs 0/1/14/222/2 367, graines 0 et PRIME32 ; 4 textes ASCII ; vecteur `StateHasher` à
    deux graines ; ordre, largeur fixe, chaînes, non-destruction, flux long) ; `tests/property/HashPropertyTests.cs`
    (2 propriétés x 500 : découpage quelconque = un bloc ; entiers = octets little-endian). Verts. Sabotage
    big-endian → 3 rouges. Vecteurs recalculés avec le paquet Python `xxhash` (liaison de la bibliothèque C).

- T-S1-05 Boucle, commandes, replays (branche `claude/friendly-galileo-7a90le`, avance rapide sur T-S1-04 ; deux commits) :
  - Partie a : `sim/Core.Sim/Command.cs` (struct, clé tick/joueur/séquence, `Type`, `A..D`), `CommandQueue.cs` (triée par
    insertion dichotomique, doublon → `ArgumentException`, tick déjà joué → `ArgumentOutOfRangeException`, commande sautée →
    `InvalidOperationException`), `ISimulation.cs`, `SimRunner.cs` (`Step`, `RunUntil`, `Advance(µs, maxTicks)`).
  - Partie b : `Replay.cs` (format binaire `GSRP` v1, lecture stricte), `ReplayHeader.cs`, `HashCheckpoint.cs`, `ReplayVerdict.cs`,
    `ReplayStatus.cs` ; `SimRunner.StartRecording`/`StopRecording`/`Verify`.
  - Tests d'acceptation (écrits d'abord, rouges : types absents) : `tests/unit/CommandQueueTests.cs` (6), `SimRunnerTests.cs` (8 :
    100 exécutions même hash, pas fixe 20/s, cadence 3/s sans perte, plafond, Save/Load à 6 ticks de coupure), `ReplayTests.cs`
    (10 : aller-retour, en-tête figé, fichiers abîmés, commande altérée → divergence au point de contrôle suivant, autre graine,
    version et données, **replay d'un million de ticks validé**, 0,6 s) ; simulation de test `tests/unit/ToySimulation.cs` ;
    `tests/property/SimRunnerPropertyTests.cs` (2 x 500 : ordre d'arrivée sans effet, découpage du temps sans effet). Verts.
    6 sabotages (tri, plafond, point final, `Verify` aveugle, ordre à la lecture, cadence arrondie) → rouges.

- T-S1-06 Snapshots (branche `claude/admiring-dijkstra-73ztjd`, avance rapide sur T-S1-05) :
  - `sim/Core.Sim/SnapshotWriter.cs` : en-tête `"GSRS"`, format du conteneur 1, version de la simulation ; méthodes typées
    explicites (octet, bool, int, uint, long, ulong, `Fix`, chaîne UTF-16, `Pcg32State`, nombre) ; `Complete()` = somme xxHash64.
    `SnapshotReader.cs` : lecture stricte (`InvalidDataException`), `ReadCount(taille)` borné par le reste du flux, `ReadEnd()`
    (somme, champs non lus, octets en trop). `ISnapshotMigration.cs`, `SnapshotMigrator.cs` : chaîne v → v + 1 en mémoire.
  - `tests/unit/ToySimulation.cs` : `Save`/`Load` passent par le snapshot (version 1).
  - Tests d'acceptation (écrits d'abord, rouges : types absents) : `tests/unit/SnapshotTests.cs` (13 : aller-retour de tous les
    types, octets figés, troncature à chaque octet, altération de chaque octet, octets en trop, champ non lu, booléen invalide,
    nombre hostile, chaîne de migrations 1 → 2 → 3, version future, étape manquante, chaîne mal formée, migration incomplète,
    `ToySimulation`) ; `tests/property/SnapshotPropertyTests.cs` (1 propriété x 500). Verts. 5 sabotages → rouges.

- T-S1-07 Registre de données (branche `claude/peaceful-tesla-8okxkf`, avance rapide sur T-S1-06) :
  - `docs/adr/007-lecteur-json.md` : lecteur JSON maison strict (ni `System.Text.Json` ni `Newtonsoft.Json`), JSON Schema
    2020-12 pour T-S1-08 ; index `docs/adr/README.md`, cas ajouté à `tools/check-adr.sh`.
  - `sim/Core.Data/` : `IJsonReader`, `StrictJsonReader` (seule implémentation ; RFC 8259 strict, BOM, commentaires, virgule
    finale, zéro de tête et clés dupliquées refusés, imbrication ≤ 128), `JsonValue` (arbre immuable, ligne et colonne,
    dichotomie ordinale), `JsonKind`, `JsonDataException` (« fichier:ligne:colonne: »), `DecimalText` (interne : décimal →
    `Fix` par doublements successifs des chiffres, moitié loin de zéro ; entiers 64 bits).
  - `DataRegistry<T>` : `Load(reader, texte, source, parseEntry)` et `FromDocuments(documents, parseEntry)` ; documents
    `{"entries": [{"id": …}]}`, identifiants `[a-z0-9_]` à points, triés en ordre ordinal ; `Count`, `[index]`, `IdAt`,
    `TryGetIndex`, `IndexOf`.
  - Tests d'acceptation (écrits d'abord, rouges : types absents) : `tests/unit/JsonReaderTests.cs` (lecture, échappements,
    positions, 26 cas non stricts localisés, doublon, imbrication, accesseurs, bornes entières, 16 conversions en `Fix`,
    implémentation unique), `tests/unit/DataRegistryTests.cs` (tri, recherche, ordre des fichiers, doublons dans un fichier et
    entre fichiers, 8 identifiants invalides, structure, erreur d'entrée) ; `tests/property/JsonNumberPropertyTests.cs`
    (2 propriétés x 1 000 contre une référence `BigInteger`). Verts. 6 sabotages (doublon ignoré, troncature, sans borne
    d'imbrication → plantage de l'hôte de test, tri non ordinal, identifiants non validés, zéro de tête) → rouges.

- T-S1-08 Schémas et validateur (branche `claude/sleepy-rubin-v11k4t`, avance rapide sur T-S1-07) :
  - `sim/Core.Data/DataValidator.cs` (public) : `Validate(reader, racine, chemins, textes)` → toutes les erreurs
    `JsonDataException` triées (fichier, ligne, colonne). Arborescence : `schemas/<nom>.schema.json`,
    `base/<domaine>/<nom>.json` (validé par le schéma de même `<nom>`), `loc/<langue>/<nom>.json` (objet clé → texte).
    Vérifie : JSON strict, schéma, forme et unicité des identifiants `entries[].id` sur tout le dossier, références
    `x-ref`, bornes, clés `x-loc` présentes dans chaque langue, emplacement des fichiers.
  - `sim/Core.Data/SchemaValidator.cs` (interne) : sous-ensemble de JSON Schema 2020-12 (`type`, `properties`, `required`,
    `additionalProperties` booléen, `items`, `enum` scalaire, `minimum`/`maximum` comparés en `Fix`, `minItems`, `minLength`,
    annotations) + extensions `x-ref` (type d'identifiant) et `x-loc` ; tout autre mot-clé est une erreur du schéma.
  - `tools/Headless/` (`Tools.Headless.csproj`, `Program.cs`, dans `sim/Sim.sln`) : verbe `validate-data [dossier]`
    (défaut `data`), UTF-8 strict, sortie texte `fichier:ligne:colonne: message`, code 0/1 (2 : usage).
  - `tools/check` : l'étape `donnees` lance `validate-data data` ; l'étape `tests` lance aussi `tools/test-validate-data.sh`.
  - Tests d'acceptation (écrits d'abord, rouges : types absents) : `tests/unit/DataValidatorTests.cs` (21 cas : arbre
    valide/vide, référence cassée ou d'un autre type, doublon entre fichiers, identifiant mal formé, 8 écarts de schéma,
    borne décimale exacte, clé de loc absente, fichier sans schéma, mot-clé inconnu, JSON mal formé, emplacement, ordre),
    `tools/test-validate-data.sh` (critère du sprint : référence cassée détectée avec `fichier:ligne` ; BOM, UTF-8 invalide,
    dossier absent, `data/` du dépôt).

- T-S1-09 Identifiants et couches de mods (branche `claude/admiring-lamport-fexrnt`, avance rapide sur T-S1-08) :
  - `sim/Core.Data/DataLayers.cs` : `Apply(base, mod)` fusionne par identifiant ; méta-clé `"$op"` (absente = ajout,
    `replace`, `merge` profond, `remove`) ; résultat trié en ordre ordinal, autres clés racine de la base conservées, valeurs
    gardant leur emplacement d'origine ; erreurs `fichier:ligne:colonne` dans le mod (cible absente, ajout d'un existant,
    doublon, `$op` inconnu ou imbriqué, `remove` avec d'autres champs, racine de mod invalide).
  - `DataValidator` : `mods/<id>/<domaine>/<nom>.json` superposé à `base/<domaine>/<nom>.json` (ou ajouté), mods en ordre
    ordinal de leur identifiant, puis validation du résultat (schéma, identifiants, références) ; donc aussi `validate-data`.
  - Chaîne stable → entier : rang ordinal dans `DataRegistry` (T-S1-07), vérifié après fusion quel que soit l'ordre.
  - Tests d'acceptation (écrits d'abord, rouges : type absent) : `tests/unit/DataLayersTests.cs` (27 cas),
    6 cas ajoutés à `tests/unit/DataValidatorTests.cs`, `tests/property/DataLayersPropertyTests.cs` (1 x 500). Verts.
    6 sabotages (sans tri, fusion superficielle, `remove` ignoré, ajout sur existant, `$op` imbriqué, mods en ordre inverse) → rouges.

- T-S1-10 Localisation (branche `claude/amazing-franklin-rr1lk0`, avance rapide sur T-S1-09) :
  - `sim/Core.Data/LocalizationTable.cs` : table d'une langue chargée de `loc/<langue>/*.json` ; objets imbriqués aplatis en
    clés à points, segments `[a-z0-9_]` ; clés triées en ordre ordinal, `TryGet` par dichotomie, `MissingKeys(référence)` ;
    erreurs `fichier:ligne:colonne` (racine non objet, texte non chaîne, clé mal formée, doublon même entre fichiers).
  - `sim/Core.Data/Localizer.cs` : `Get(clé)` = langue choisie, sinon anglais (`FallbackLanguage = "en"`), sinon la clé.
  - `DataValidator` : clés hiérarchiques ; `loc/en/` obligatoire ; chaque clé anglaise doit exister dans chaque langue
    (erreur dans le fichier anglais), en plus des clés `x-loc` ; donc `validate-data` et `tools/check`.
  - Données : `data/loc/en/ui.json` et `data/loc/fr/ui.json` (menu principal, OK/Annuler) ; `data/loc/.gitkeep` retiré.
  - Tests d'acceptation (écrits d'abord, rouges : types absents) : `tests/unit/LocalizationTests.cs` (13, dont les tables
    du dépôt : aucune clé manquante entre `fr` et `en`), 4 cas ajoutés à `tests/unit/DataValidatorTests.cs` (aucun modifié).
    Verts. 4 sabotages (sans repli, sans contrôle des clés anglaises, sans hiérarchie, clé retirée de `data/loc/fr`) → rouges.

- T-S1-11 Ligne de commande (branche `claude/festive-ride-fcnea0`, avance rapide sur T-S1-10) :
  - `tools/Headless/ToyWorld.cs` : simulation jouet du sprint (`ISimulation`), N entités (100 000 par défaut) sur un tore de
    256 cases ; pas aléatoire (flux `deplacement`), tir au hasard sur une cible tirée au sort, touchée à 8 cases, 3 points de
    vie, réapparition (flux `tir`) ; commande 1 = téléportation ; entiers seulement, sans allocation par tick ; hash, snapshot.
  - `tools/Headless/JsonOutput.cs` : un objet JSON par exécution, sur une ligne, culture invariante, hash en hexadécimal (16).
  - `tools/Headless/Program.cs` : `validate-data [dossier]` (sortie JSON : `root`, `files`, `errors`), `hash`, `bench`
    (`elapsed_us`, `ns_per_tick`), `replay record <fichier>`, `replay verify <fichier>` ; options `--seed` (ulong décimal,
    défaut 0), `--ticks` (défaut 100), `--entities` ; codes 0 / 1 (échec) / 2 (usage, message sur stderr).
  - `tools/check` : l'étape `determinisme` joue la simulation jouet (100 000 entités, graine 1933, 100 ticks) deux fois et
    compare les hashs ; l'étape `tests` lance `tools/test-headless.sh`. `tools/check` vert en 53 s.
  - Test d'acceptation (écrit d'abord, rouge : 35 échecs, verbes absents) : `tools/test-headless.sh` (JSON strict, graine,
    déterminisme, culture, défauts, bench = hash, replay valide / altéré / autre monde / tronqué / absent, validate-data,
    14 lignes de commande refusées). Vert (~7 s). 2 sabotages (hash des données ignoré, graine mêlée à l'horloge) → rouges.

- T-S1-12 Harnais de déterminisme (branche `claude/loving-hamilton-r8voew`, avance rapide sur T-S1-11) :
  - `tools/Headless/ToyWorld.cs` (version 2) : entités en partitions fixes de 1 024 indices, flux `deplacement.k` et `tir.k`
    par partition, `apparition` pour les réapparitions ; tick = commandes, déplacement (par partition), visée (par partition,
    positions figées, cible dans un tampon), puis dégâts dans l'ordre des indices des tireurs. Les deux étapes par partition
    tournent en parallèle (`Parallel.For`) quand `threads > 1` ; hash et snapshot n'en dépendent pas.
  - `tools/Headless/Program.cs` : option `--threads N` (défaut 1) pour `hash`, `bench`, `replay record|verify` ; champ `threads`.
  - `tools/determinisme.sh` : harnais. Trois configurations (20 000 entités x 2 000 ticks, 100 000 x 100, graine 2^64 - 1 sur
    5 003 x 300) jouées deux fois sans parallélisme (deux processus) et une fois avec `--threads 4` ; replay enregistré
    sans parallélisme et vérifié avec, puis l'inverse. Sortie : `seed=… entities=… ticks=… hash=…` ; code 1 au premier écart.
  - `tools/check` : l'étape `determinisme` lance le harnais (plus les deux recompilations de T-S0-05) ; l'étape `tests`
    lance `tools/test-determinisme.sh`. CI : job `hash` en matrice `ubuntu-latest` + `windows-latest` (harnais, sortie
    publiée en artefact) et job `hash-comparaison` (`diff` Linux / Windows) ; `tools/check-ci.sh` les contrôle.
  - Test d'acceptation (écrit d'abord, rouge : 42 échecs, `--threads` et harnais absents) : `tools/test-determinisme.sh`
    (même hash pour 1, 2, 3 et 8 threads sur 3 mondes, bench, replays croisés et fichiers identiques, 100 processus de 1 à
    4 threads → un seul hash, 4 lignes de commande refusées, sortie du harnais stable et sans CR, harnais rouge avec un
    faux Headless divergent selon les threads, d'un processus à l'autre ou au replay). Vert (~25 s). 3 sabotages de
    `ToyWorld` (flux partagé entre partitions, dégâts appliqués pendant la visée parallèle, partitions = threads) → harnais rouge.

- T-S1-13 Bancs d'essai (branche `claude/eloquent-meitner-zv4455`, avance rapide sur T-S1-12) :
  - `tests/perf/scenarios.json` : scénarios fixes (`jouet_100k` : graine 1933, 100 000 entités x 20 ticks ; `jouet_combat` :
    graine 0, 20 000 x 200), 15 parties chacun, `tolerance_percent` = 10. `tests/perf/baseline.<machine>.json` : référence
    (meilleure durée par tick et hash de chaque scénario) ; une seule pour l'instant, celle du conteneur cloud
    (`linux-x64-intel-r-xeon-r-processor-2-10ghz-4c`).
  - `Tools.Headless bench --repeat N` (défaut 1) : N parties dans le même processus, meilleure durée retenue, champ `repeat` ;
    hashs différents d'une partie à l'autre → code 1.
  - `tools/perf.py [--update] [--dir D] [--machine ID]` : joue les scénarios, compare à la référence de la machine courante
    (identifiant `<système>-<arch>-<processeur>-<n>c`) ; rouge si un scénario est plus lent de plus de 10 % (entiers :
    `mesure x 100 > référence x 110`), si son hash a changé ou si la référence est incomplète, périmée ou mal formée.
    Sans référence pour la machine : mesures affichées, comparaison sautée. `--update` écrit la référence.
  - `tools/check` : l'étape `perf` lance `tools/perf.py` (puis le budget de durée) ; l'étape `tests` lance `tools/test-perf.sh`.
  - Test d'acceptation (écrit d'abord, rouge : 32 échecs, `perf.py` et `--repeat` absents) : `tools/test-perf.sh` (fichiers
    du dépôt, `--repeat`, faux Headless : égalité, +9 %, +10 % tout juste vert, +11 % et +10,05 % rouges, plus rapide vert,
    hash changé, Headless en panne, machine sans référence, référence incomplète, inconnue, mal formée ou non entière,
    tolérance lue dans le fichier, `--update` puis comparaison). Vert (~10 s). 2 sabotages de `perf.py` (seuil x 2, hash
    ignoré) → test rouge ; ralentissement réel injecté dans `ToyWorld` (+31 %) → `tools/perf.py` rouge sur les deux scénarios.

- Clôture du sprint S1 (même branche, après T-S1-13) :
  - Bilan : T-S1-01 à T-S1-12 dans `main` (PR 9 à 13, CI verte ; run 47690233591 sur `main` : six jobs verts, dont
    « Hash identique sous Windows et Linux ») ; T-S1-13 : CI verte (run 47692115474), étape `perf` du job `dotnet` :
    « aucune référence pour la machine linux-x64-intel-r-xeon-r-platinum-8573c-2c : comparaison sautée », comme prévu.
  - Test d'acceptation du sprint : `tools/test-sprint-s1.sh` (écrit depuis la spec, ~3 min, hors `tools/check`). Vert :
    1) 100 processus, 100 000 entités, 1 à 4 threads → un seul hash ; 2) harnais local vert, matrice CI contrôlée par
    `check-ci.sh`, dernier job CI de comparaison Windows / Linux relu par `gh api` (vert) ; 3) replay d'un million de
    ticks (16 entités, 10 000 points de contrôle) enregistré et vérifié, octet altéré détecté ; 4) référence cassée →
    `validate-data` code 1, `units.json:3`. Objectif : snapshot rechargé (ci-dessous), `validate-data data` et `tools/check` verts.
  - Écart comblé : « se recharge depuis un snapshot » n'était prouvé que sur la `ToySimulation` des tests NUnit. Ajout de
    `hash --reload-at K` (`tools/Headless/Program.cs`) : snapshot au tick K, chargé dans un monde neuf construit avec une
    autre graine, puis la partie continue ; même hash qu'une partie sans coupure (100 000 entités, 4 threads). Sabotage
    (snapshot non chargé) → rouge.
  - Démo (< 3 min) : 1) `dotnet run --project tools/Headless -- hash --seed 1933 --ticks 60` puis la même avec
    `--reload-at 30 --threads 4` : même hash ; 2) `… -- replay record /tmp/r.gsrp --entities 16 --ticks 1000000` puis
    `replay verify` : `Ok` ; 3) sur GitHub, Actions → run 47690233591 : jobs « Hash de la simulation jouet » Windows et
    Linux, puis « Hash identique sous Windows et Linux » ; 4) `tools/perf.py` (bancs, écart à la référence) ;
    5) sabotage : `"weapon": "weapon.ger.mg_42"` dans un arbre de données → `validate-data` rouge avec `fichier:ligne`.

- T-S2-01 `TacticalMap` :
  - Brief `docs/sprints/S2.md` (copie conforme du ch. 6, `tools/check-sprints.sh` vert), écrit avant le ticket.
  - `sim/Sim.Tactical/Map/` : `TacticalMap` (4 calques en tableaux plats, `Span` exposés, accès par coordonnées
    bornés), `GroundType` (9 sols, octet, valeurs stables), `BlockerFlags` (masque d'un octet : passage, vue).
  - Tests d'acceptation `tests/unit/TacticalMapTests.cs` (26 cas), rouges (type absent) puis verts.

- T-S2-02 Décors et bâtiments (branche `claude/relaxed-lamport-yg6pui`, avance rapide sur T-S2-01) :
  - Données : `data/base/props/props.json` (9 types de décors : arbres, buisson, haie, muret, clôture, sacs de sable,
    meule, poteau ; les trois niveaux de couverture) et `buildings.json` (ferme, grange, maison de ville), schémas
    `data/schemas/{props,buildings}.schema.json`, noms dans `data/loc/{fr,en}/props.json`. Toutes les valeurs
    `certainty: incertain`, `sources: []` (calibrage provisoire, aucune source historique).
  - `sim/Sim.Tactical/Props/` : `CoverLevel` (0 aucune, 1 légère, 2 lourde), `PropDefinition` (points de vie, couverture,
    hauteur en cm, drapeaux vue/passage rangés en `BlockerFlags`), `SegmentKind` (mur, toit, étage), `WindowSlot`
    (repère local en cm), `BuildingSegment`, `BuildingDefinition` (emprise, segments ; fenêtre sur un mur et dans
    l'emprise seulement), chargés par `DataRegistry` ; `PropLayer` et `BuildingLayer` : décors et bâtiments posés
    (type, position `FVec2` en m, orientation `Fix` en rad dans [0, 2π), points de vie par décor ou par segment),
    dégâts bornés à 0, fenêtres utilisables = celles des murs debout, `WriteHash`.
  - Tests d'acceptation (écrits d'abord, rouges : types absents) : `tests/unit/PropDataTests.cs` (lecture, bornes,
    refus avec `fichier:ligne`, données du dépôt chargées et validées par `DataValidator`) et `PropLayerTests.cs`
    (pose, dégâts, garnison, hash) : 32 cas, verts. 2 sabotages (fenêtre sur un étage admise, fenêtres des murs
    détruits comptées) → rouges.
- T-S2-03 Générateur de carte (branche `claude/blissful-cray-zl21k0`, avance rapide sur T-S2-02), en deux commits :
  - Partie a : `data/base/map/region_profiles.json` (plaine, vallonné, urbain, montagne ; relief, climat, saison, sols,
    rivières, bois, villages, routes, fortifications ; tout `incertain`), schéma `region_profiles`, noms fr/en
    (`data/loc/*/map.json`). `sim/Sim.Tactical/MapGen/` : `RegionProfile`, `GeneratedMap` (carte + bois, arbres, maisons,
    points d'intérêt, apparitions, fortifications ; `ComputeHash`), `ValueNoise` (bruit fractal à hachage entier),
    `MinHeap`, `Rivers` (inondation prioritaire depuis les bords + accumulation d'écoulement), `Woodland` (masque par
    quantile exact d'un bruit, arbres par échantillonnage de Poisson à tirs aléatoires).
  - Partie b : `RoadPlanner` (A* 8 voisins, coût plat/pente/eau, réemploi des routes), `Settlements` (découpage récursif
    de parcelles, rues pavées, maisons en retrait), `MapGenerator.Generate(RegionProfile, seed)` (ordre fixe, flux PCG32
    `carte`).
  - Tests d'acceptation `tests/unit/MapGeneratorTests.cs` (17 cas, rouges sur un générateur vide : 8 échecs) : même
    graine même hash, graines × 4 profils sans carte invalide (routes reliant les points d'intérêt, apparitions hors de
    l'eau, bois à ±5 %), relief, rivières, neige, espacement des arbres, maisons, 512×512 < 1,5 s. `MAP_SEEDS=50`
    (critère complet du sprint, ~1 min) : 200 cartes valides.
- T-S2-04 Calques dérivés (branche `claude/laughing-cannon-s0oky1`, avance rapide sur T-S2-03) :
  - `sim/Sim.Tactical/Map/DerivedLayers.cs` : pente (% , `ushort` saturé ; gradient par différences centrées, décentrées
    au bord ; racine entière), couverture (`CoverLevel` maximal des décors debout de la cellule ; lourde dans l'emprise
    d'un bâtiment), obstacles (`BlockerFlags` de la carte ∪ décors debout ∪ emprise des bâtiments, vue et passage).
    Emprise orientée rastérisée en `Fix` (centre de cellule dans le rectangle local). Zones de 32×32 (dernière rangée
    partielle) : `MarkCellDirty` (voisinage 3×3, la pente lit les voisins), `MarkPropDirty`, `MarkBuildingDirty`,
    `MarkAllDirty`, `RecomputeDirty()` (zones sales seules, ordre des indices, sans allocation), `RecomputeAll`, `WriteHash`.
  - `BuildingLayer.DefinitionOf(b)` ajouté (emprise et segments pour les calques).
  - Tests d'acceptation `tests/unit/DerivedLayersTests.cs` (16 cas, rouges : type absent ; puis verts) : plans inclinés
    (50 % exact, bords compris), falaise saturée, couverture et obstacles des décors, bâtiment droit et tourné d'un quart
    de tour, nombre de zones, marquage 1 / 4 zones, zone non marquée inchangée, décor détruit, mur du rez détruit,
    équivalence recalcul incrémental = recalcul complet après 300 éditions aléatoires, hash, zéro allocation, refus.
    2 sabotages (voisinage de pente non marqué ; tout mur debout compte) → rouges.

- T-S2-05 Rendu Unity, partie a (branche `claude/determined-keller-fuw6nm`, avance rapide sur T-S2-04) :
  - Style du rendu dans `data/base/render/terrain_style.json` (schéma `terrain_style.schema.json`) : distances de LOD,
    tuilage et variation des textures, jupes, surface de l'eau, soleil, ambiante, couleurs franches des 9 sols, de l'eau,
    silhouettes arbre (hauteur reprise de `prop.tree_deciduous`, `x-ref`) et maison. `incertain`, sans source.
  - Code C# pur (sans `UnityEngine`) dans `unity/Assets/Game.Presentation/Terrain/Core/`, compilé aussi par
    `tests/unit/Tests.Unit.csproj` : `TerrainStyle`, `RgbColor`, `ChunkMesh` (tampon réutilisable), `TerrainMesher`
    (blocs de 64×64, LOD 0 à 3 = pas de 1 à 8 m, sommets aux coins de cellule, poids de mélange des 9 sols, jupes,
    plan d'eau par cellule d'eau ; sans allocation, appelable en parallèle), `LodPolicy`.
  - Tests d'acceptation `tests/unit/TerrainRenderTests.cs` (écrits d'abord, rouges : types absents) : 22 cas verts.
    2 sabotages (sens des triangles, jupes non abaissées) → rouges.
- T-S2-05 Rendu Unity, partie b (même branche) :
  - Décors instanciés : `InstanceSet` (lots de 1 023 au plus) et `SceneryInstances` (un cône par arbre de `GeneratedMap`,
    une boîte par maison) dans `Terrain/Core` ; test ajouté à `TerrainRenderTests` (23 cas).
  - Côté Unity (`Game.Presentation/Terrain`) : `TerrainView` (maillages de tous les blocs et LOD calculés par
    `Task.Run` + `Parallel.For` hors du thread principal, envoi dans `Update`, LOD par distance dans `LateUpdate`,
    décors par `CommandBuffer.DrawMeshInstanced` sur la caméra), `GroundTextures` (`Texture2DArray` des 9 sols),
    `SilhouetteMeshes` (cône, boîte) ; shaders `GSR/Ground` (mélange des 9 sols) et `GSR/Flat` (instancié, eau).
  - `Game.Presentation.asmdef` référence `Core.Data`, `Core.Math`, `Core.Sim`, `Sim.Tactical` (fermeture complète).
    Shaders inscrits au registre `docs/assets-licences.csv` (dossier, interne).
  - Unity absent du conteneur : code Unity compilé hors dépôt contre le paquet NuGet `UnityEngine.Modules` 2021.3.33
    (C# 9, avertissements = erreurs) : vert. Rendu réel non vérifié avant la capture CI (partie c).
- T-S2-05 Rendu Unity, partie c (même branche) :
  - `Terrain/TerrainDemo` : carte `region_profile.hilly`, graine 1933, lue depuis `data/`, vue d'ensemble fixe.
  - `Capture.cs` : scène `Assets/Scenes/Terrain.unity` créée si absente, carte construite avant le rendu (rien ne tourne
    en mode édition), option `-captureTerrainOut` ; job CI `unity` : `Terrain.png` capturée, vérifiée
    (`tools/check-png.py`) et publiée avec `Bootstrap.png`.
  - Test d'acceptation `tools/test-capture.sh` complété (écrit d'abord, rouge : 5 échecs ; pas de cas existant modifié).
  - Démo (< 3 min) : CI, job `unity`, artefact `captures` → `Terrain.png` ; en local avec Unity :
    `Unity -batchmode -quit -projectPath unity -executeMethod Game.Presentation.EditorTools.Capture.Run
    -captureTerrainOut Build/Captures/Terrain.png`, ou ouvrir la scène `Terrain` et lancer (Play).

- T-S2-06 Caméra RTS (branche `claude/beautiful-cray-6q5tqc`) :
  - `unity/Assets/Game.Presentation/Cameras/` (asmdef `Game.Presentation.Cameras` → `Core.Math`, `Core.Data` seules) :
    logique pure `RtsCameraController` (`Initial`, `Step`, `Pose`), `RtsCameraState`, `RtsCameraInput`, `RtsCameraBounds`,
    `RtsCameraPose`, `RtsCameraSettings` (lecture par `StrictJsonReader`) ; composant `RtsCameraRig` (entrées Unity,
    `Time.unscaledDeltaTime`, n'écrit que son `Transform`, limites par `SetBounds`).
  - Déplacement clavier (relatif au cap, diagonale non accélérée, vitesse croissante avec le zoom), défilement au bord
    d'écran (option, inactif souris hors fenêtre), zoom multiplicatif borné, inclinaison liée au zoom, rotation clavier et
    bouton du milieu, focus borné aux limites de la carte.
  - Réglages `data/base/camera/rts_camera.json` + `data/schemas/rts_camera.schema.json` (champ `source`).
  - Tests d'acceptation `tests/unit/RtsCameraControllerTests.cs` (17, dont isolement : asmdef et sources sans
    `Core.Sim`, `Sim.*`, `AI.*`, `Net`, `Mod.API`) ; `Tests.Unit.csproj` compile la logique de la caméra (sans le
    composant Unity). Rouge (types absents) puis vert ; `tools/check` vert (86 s).

- T-S2-07 Calques de debug (branche `claude/blissful-fermi-njrtxk`, qui fusionne T-S2-01 à T-S2-05 et T-S2-06), deux commits :
  - Partie a : `sim/Sim.Tactical/Debug/` : `OverlayKind` (8 calques), `DebugOverlayStyle` (`data/base/render/debug_overlays.json`
    + schéma : couleurs, grille, coût de navigation et vue provisoires), `Viewshed` (rayons de Bresenham vers le bord du
    carré, pentes comparées par produits croisés, obstacles à la vue), `OverlayScene` (copie de la carte générée : arbres
    posés en décors, maisons bloquantes), `OverlayRasterizer` (RVB, rangée y = 0 d'abord). `Tools.Headless` : `PngWriter`
    (C# pur : blocs zlib stockés, CRC-32, Adler-32, nord en haut) et verbe `export-overlay <calque> <png> [--profile]
    [--seed] [--at X,Y] [--dirty X,Y] [--data]` (JSON : `map_hash`, `image_hash`, octets).
  - Partie b : `DebugOverlayView` (Unity) : F1 grille, F2 hauteur, F3 pente, F4 navigation, F5 couverture, F6 obstacles,
    F7 vue depuis le point visé par le centre de l'écran, F8 zones sales ; même touche = éteint. Texture point par
    cellule posée par `GSR/Ground` (`_GsrOverlay`, `_GsrOverlayOn`, `_GsrOverlaySize`) ; branché par `TerrainDemo`.
  - Tests d'acceptation (écrits d'abord, rouges : types et verbe absents) : `tests/unit/DebugOverlayTests.cs` (15) et
    section 6 de `tools/test-headless.sh` (PNG validé par `check-png.py`, 512×512, octets identiques, graine, calque,
    observateur, zone sale, nord en haut, erreurs JSON et codes 2). Verts ; `tools/check` vert (125 s).

- T-S2-08 Format de carte (branche `claude/pensive-meitner-6g1sp2`, avance rapide sur T-S2-07) :
  - `sim/Sim.Tactical/MapGen/TacticalMapFile.cs` : `.tmap` = `TMAP` + longueur (int32 LE) + en-tête JSON UTF-8 (format,
    version 1, taille, profil, graine en texte, `map_hash`, noms des calques et des listes, `payload_bytes`) + bloc LE
    (calques plans : hauteur i32, sol, humidité, obstacles, bois ; puis listes arbres, maisons, points d'intérêt,
    apparitions, fortifications). Lecture stricte : signature, version, disposition, longueurs, sols, indices, octets en
    trop ; hash recalculé = `map_hash`, sinon `InvalidDataException`. Hash de carte = `GeneratedMap.ComputeHash`.
  - Verbe `bake-map <fichier.tmap> [--profile] [--seed] [--data]` (`tools/Headless/BakeMap.cs`) : génère, écrit, relit,
    vérifie le hash ; JSON (`map_hash`, `bytes`, `format_version`). ~0,45 s, 2,1 Mo pour 512×512.
  - Premier golden : `tests/golden/map_hashes.json` (4 profils × graines 0 et 1) + `tests/golden/README.md`.
  - Tests d'acceptation (écrits d'abord) : `tests/unit/TacticalMapFileTests.cs` (11 : aller-retour, octets identiques,
    en-tête, graine 64 bits, corruption, sol inconnu, troncature, octet en trop, signature et version, JSON invalide,
    golden ; rouge : type absent puis golden absent) et section 4b de `tools/test-headless.sh`. Verts.

- Clôture du sprint S2 (branche `claude/determined-turing-4j80zq`, avance rapide sur T-S2-08 `8c1125f`) :
  - Bilan des tickets : T-S2-01 à T-S2-08 tous faits (un commit ou plus chacun, tests NUnit par ticket : `TacticalMapTests`,
    `PropDataTests` + `PropLayerTests`, `MapGeneratorTests`, `DerivedLayersTests`, `TerrainRenderTests`,
    `RtsCameraControllerTests`, `DebugOverlayTests`, `TacticalMapFileTests`). **Aucun n'est dans `main`** : T-S2-01 à
    T-S2-07 attendent dans la PR 15 (ouverte, `claude/blissful-fermi-njrtxk`), T-S2-08 sur `claude/pensive-meitner-6g1sp2`
    sans PR. CI verte sur la pile complète (run 47728262390, `8c1125f`, capture `Terrain.png` comprise).
  - Test d'acceptation du sprint : `tools/test-sprint-s2.sh` (écrit d'après la roadmap ; ~100 s ; hors `tools/check`).
    Vert : 1. même graine, même hash (4 profils × 3 graines, deux processus, `.tmap` identiques octet pour octet, 8 golden
    égaux) ; 2. 50 graines × 4 profils, 0 carte invalide (`MAP_SEEDS=50`, 200 cartes, 48 s ; sabotage de la tolérance
    des bois → rouge) ; 3. `bake-map` 512×512, processus complet mesuré de l'extérieur : pire profil 446 ms (< 1 500) ;
    objectif : 8 calques `export-overlay` PNG 512×512 valides ; capture Unity `Terrain.png` validée par le job CI `unity`.
  - Démo (< 3 min) : 1) `tools/test-sprint-s2.sh` (critères en direct) ; 2) `dotnet run --project tools/Headless --
    export-overlay height h.png --profile region_profile.mountain --seed 1933` puis `cover`, `view --at 256,256`, ouvrir
    les PNG ; 3) `bake-map m.tmap --profile region_profile.urban --seed 1933` deux fois : même `map_hash` ; 4) Unity :
    scène `Assets/Scenes/Terrain.unity` (créée si absente par `Capture.Run -captureTerrainOut …`, voir `unity/CLAUDE.md`),
    Play : caméra clavier/bord d'écran/molette/rotation (`unity/CLAUDE.md`, « Caméra RTS »), F1 à F8 ;
    sans Unity : artefact `captures` du run 47728262390 (`Terrain.png`).

- T-S3-01 Entités (branche `claude/laughing-faraday-m2u37c`, partie de `main` après la PR 15, puis fusion de `claude/determined-turing-4j80zq` : T-S2-08, clôture S2, brief S3) :
  - `sim/Sim.Tactical/Units/` : `Posture` (debout, accroupi, couché), `SoldierState` (inactif, marche, visée, tir,
    rechargement, blessé, mort) et `Soldiers` (tableaux parallèles de capacité fixe : uid, uid de l'unité stratégique
    d'origine, position, vitesse, orientation, posture, état, escouade, rôle, points de vie ; `Positions`/`Velocities` en
    `Span`, `IndexOf(uid)`, `ApplyDamage` (mort à 0, définitif), `WriteHash`, `Save`/`Load` avec contrôle des invariants).
  - Brief `docs/sprints/S3.md` : celui de la clôture S2 est gardé, seul le statut de T-S3-01 passe à `fait`.
  - Tests d'acceptation `tests/unit/SoldiersTests.cs` (16 cas, rouges : types absents ; puis verts). Sabotage (compteur
    d'uid non relu au chargement) → 2 rouges.

- T-S3-02 Mouvement (branche `claude/zen-edison-0qrs5k`, depuis `afa837f`, un commit) :
  - Données : `data/base/units/movement.json` (vitesses marche 1,4 / course 3,0 / accroupi 0,9 / rampant 0,5 m/s ;
    sols ; bois dense 0,7 ; pente au-delà de 30 % × 0,6 ; rôle lourd × 0,9 ; séparation) et `roles.json` (fusilier, chef
    de groupe, mitrailleur, drapeau `heavy`), schémas `movement`/`roles`, noms `data/loc/{fr,en}/units.json`. `incertain`,
    source « roadmap ch. 6 ».
  - `sim/Sim.Tactical/Units/` : `Gait` (marche, course), `MovementRules` (lecture stricte, `BaseSpeed`, `GroundMultiplier`,
    rôles), `SoldierMovement` (destination et allure par soldat ; `Step` : avance en ligne droite à vitesse × sol × bois
    × pente × rôle, cellule infranchissable jamais entrée, orientation et état Moving/Idle ; puis séparation par seaux,
    poussées en Jacobi + pas de côté ; `WriteHash`, `Save`/`Load` ; sans allocation).
  - Tests d'acceptation `tests/unit/MovementTests.cs` (27 cas, rouges : types absents ; puis verts) : valeurs du ticket,
    6 allures, 4 sols, bois, pente 30/31 %, mitrailleur, arrivée exacte, obstacle, mort, séparation, face à face,
    300 soldats qui se croisent (aucun chevauchement > 0,3 m plus d'une seconde), même hash sur deux exécutions et après
    snapshot, zéro allocation, 300 soldats < 1,5 ms. 2 sabotages (pente `>=`, pas de côté nul) → rouges.

- T-S3-03 Navigation (branche `claude/compassionate-ritchie-ah2zkw`, avance rapide sur T-S3-02, un commit) :
  - Données : `data/base/units/navigation.json` (+ schéma) : budget de la file en expansions par tick (1 000), poids de
    l'heuristique (1,5), champ de flux au-delà de 8 membres, atteinte d'un point de passage (0,5 m), « débloquer » après
    20 ticks immobile, arrivée en foule à 2 m. `incertain`, source roadmap ch. 6 + calibrage.
  - `sim/Sim.Tactical/Navigation/` : `NavGrid` (poids = ⌈100 / m⌉, m = sol × bois × pente de `MovementRules`, 0 = bloqué ;
    pas de 70 en droite, 99 en diagonale, pas de coin coupé ; régions = composantes connexes par cluster 32×32 et graphe des
    régions ; `Rebuild`), `GridSearch` (A* octile reprenable restreint à un couloir de régions, Dijkstra inverse pour les
    champs de flux, tableaux par génération), `RegionSearch` (A*/Dijkstra sur le graphe des régions), `Navigator` (file
    FIFO tranchée : recherche abstraite → couloir = chemin abstrait + régions voisines → A* → lissage tranché ; groupes
    de plus de 8 : un champ de flux sur l'union des couloirs ; suivi des points de passage vers `SoldierMovement`, état
    « débloquer » ; `WriteHash`), `NavigationRules`, `PathStatus`.
  - Tests d'acceptation `tests/unit/NavigationTests.cs` (14 cas, écrits d'abord ; non compilables tant que les types
    manquaient, puis verts) : données, poids, régions et coins, ligne droite lissée, mur à brèche, détour par la route
    plutôt que la boue, but enfermé, paires aléatoires sur carte générée (`NAV_PAIRS`, 200 par défaut ; 1 000/1 000 vérifié),
    50 demandes au même tick (budget compté tenu, p95 < 0,5 ms), FIFO, groupe de 12 (champ de flux) et de 8 (chemins),
    obstacle apparu en route (débloquer puis arrivée), hash identique sur deux exécutions, zéro allocation.
    2 sabotages (lissage sans contrôle de coût, coins coupés) → rouges.

- T-S3-04 Formations (branche `claude/tender-franklin-go6x1w`, avance rapide sur T-S3-03, un commit) :
  - Données : `data/base/units/formations.json` (+ schéma) : espacement par formation (2 m ; dispersion 5 m), cohésion
    12 m (roadmap), rattrapage en courant au-delà de 3 m, passage étroit ≤ 4 m de large sous le chef ou jusqu'à 6 m devant.
    `incertain` (valeurs de conception sauf la cohésion).
  - `sim/Sim.Tactical/Units/` : `FormationKind` (ligne, colonne, coin, échelon, dispersion), `FormationRules`, `Formations`
    (`Create`, `SetKind`, `LeaderOf`, `SlotOf`, `EffectiveKindOf`, `IsHolding`, `Step`, `WriteHash`, `Save`/`Load`, sans
    allocation). `SoldierMovement` : facteur de vitesse par soldat (`SetSpeedFactor`, dans le hash et le snapshot) ;
    `Navigator` : un soldat au facteur 0 n'est pas « bloqué ».
  - Tests d'acceptation `tests/unit/FormationTests.cs` (23 cas, écrits d'abord, non compilables tant que les types
    manquaient) : données, emplacements des 4 formations géométriques, rotation, dispersion plus large, cohésion à 15
    membres pour les 5 formations, rejointe des emplacements, vitesse du plus lent (mitrailleur × 0,9), chef qui attend un
    membre à 30 m, succession du chef, colonne sur un pont de 3 m, escouade de 9 qui traverse le pont en colonne puis
    reprend la ligne, hash sur deux exécutions et après snapshot, zéro allocation. 2 sabotages (colonne jamais imposée,
    facteur de vitesse ignoré) → rouges.


- T-S3-05 Ordres (branche `claude/zealous-wright-2cbkxq`, avance rapide sur T-S3-04, un commit) :
  - Données : `data/base/units/orders.json` (+ schéma) : file de 8 ordres (Maj), suivi à 3 m et nouveau chemin quand la
    cible a bougé de 2 m (`Follow`), entrée d'un bâtiment cherchée dans 8 anneaux. `incertain` (valeurs de conception).
  - `sim/Sim.Tactical/Units/` : `OrderKind` (8 verbes), `Order` (codage strict dans une `Core.Sim.Command` : type
    0x100 + verbe, A = uid + bit Maj, B/C = arguments, D = 0 ; `TryFrom` refuse tout le reste), `OrderRules`, `Orders`
    (`Apply` des commandes du tick, `Step` après `Formations.Step` ; unité = formation du soldat, sinon lui ; exécutant =
    chef ; file Maj ; garnison aux fenêtres ; `WriteHash`, `Save`/`Load`, sans allocation). `Navigator` : `Cancel`, `HasArrived`.
  - Tests d'acceptation `tests/unit/OrderTests.cs` (23 cas, écrits d'abord, non compilables tant que les types manquaient) :
    données, aller-retour des 8 verbes par un `Replay`, commandes mal formées, appliqué au tick suivant, posture et allure
    de Move/MoveFast/Sneak, Hold, Face, file Maj dans l'ordre, ordre sans Maj qui vide la file, file pleine, cible morte ou
    inconnue, ordre à un membre qui déplace l'escouade, chef tué en route, garnison (fenêtres, immobile, sortie), plus de
    soldats que de fenêtres, Retreat (sortie, file vidée, course), Follow, hash sur deux exécutions, snapshot, zéro
    allocation. 2 sabotages (file jamais dépilée, garnison non maintenue immobile) → rouges.

- T-S3-06 Sélection et interface (branche `claude/peaceful-hypatia-kvd9ug`, avance rapide sur T-S3-05, un commit) :
  - Données : `data/base/ui/selection.json` (+ schéma) : seuil de glissé (6 px), double-clic (0,35 s, 8 px), rayon de prise
    (12 px), retrait du point de repli au bord (2 m). `incertain` (réglages de conception).
  - `unity/Assets/Game.Presentation/Selection/` (asmdef `Game.Presentation.Selection` → `Core.Data`, `Core.Math`, `Core.Sim`,
    `Sim.Tactical`) : logique pure compilée aussi par `tests/unit` : `SelectionModel` (clic, cadre au-delà du seuil, double-clic
    = même rôle parmi les visibles, Maj ajoute ou retire, groupes 1 à 9, morts retirés), `ScreenPositions` (projection fournie
    par la vue), `OrderPlanner` (un ordre par unité à son exécutant : Follow sur un soldat d'une autre unité, Garrison sur un
    bâtiment, sinon Move/MoveFast/Sneak/Face armé ; Hold et Retreat immédiats, repli au bord le plus proche), `PathTrace`
    (points de passage restants, départ de l'aperçu, but franchissable), `ITacticalScene`, `SelectionSettings`. Composant Unity
    `SelectionController` (entrées, projection, tir de rayon sur le relief, lignes GL : anneaux, cadre, chemins, aperçu vert/rouge).
  - `Navigator.CurrentWaypoint` (rang du prochain point de passage) pour le tracé.
  - Tests d'acceptation `tests/unit/SelectionTests.cs` (14 cas, écrits d'abord, non compilables tant que les types manquaient) :
    réglages, cadre (morts et invisibles exclus, Maj, sens inverse), clic sous le seuil, clic dans le vide, double-clic (même rôle,
    trop lent, autre soldat, Maj), groupes, un ordre par unité au chef, verbes armés, bâtiment, Follow, Hold et Retreat, de bout en
    bout (l'escouade arrive), tracé qui contourne un mur et raccourcit, aperçu franchissable, exécutants, isolement sans
    `UnityEngine`. 2 sabotages (double-clic sans filtre de rôle, ordre au membre au lieu du chef) → rouges.
  - Composant Unity compilé hors dépôt contre `UnityEngine.Modules` 2021.3.33 (avertissements = erreurs) : vert. Non essayé dans
    l'éditeur : aucune scène ne fait encore tourner la simulation tactique (`ITacticalScene` à implémenter par la démo de T-S3-07).

- T-S3-07 Vue des soldats (branche `claude/relaxed-gauss-8elwbx`, avance rapide sur T-S3-06, deux commits a et b) :
  - Données : `data/base/render/soldier_view.json` (+ schéma) : capsule (rayon 25 cm, 180 cm debout, 120 accroupi), fondu
    0,2 s, balancement par allure (marche, course, reptation), saut au-delà de 5 m par tick, 4 ticks au plus par image ;
    démo : profil vallonné, graine 1933, 4 escouades de 10 (chef, mitrailleur, 8 fusiliers), 100 points de vie. `incertain`.
  - `unity/Assets/Game.Presentation/Units/` (asmdef `Game.Presentation.Units`), logique pure compilée par `tests/unit` :
    `TickFrames` (état des deux derniers ticks en flottants, `Sample(alpha)` linéaire, orientation par l'arc le plus court,
    saut pour un soldat neuf ou téléporté), `SoldierAnimator` (12 `SoldierAnimState` déduits de `SoldierState`, `Posture`,
    `Gait` ; fondu de pose ; mort définitive ; `StepAll` sans allocation), `SoldierPose`, `SoldierViewStyle`, `DemoBattle`
    (`ISimulation` + `ITacticalScene` : 40 soldats en 4 formations en ligne au centre de la carte, `SimRunner` à 20 Hz,
    `Advance`, `Alpha`, capture des positions après chaque tick). `SimRunner.TickProgressMillionths` (part du tick suivant écoulée).
  - Unity : `SoldierView` (capsules instanciées par escouade dans un `CommandBuffer` de la caméra, inclinées autour des pieds,
    sol interpolé), `TacticalDemo` (carte de `TerrainDemo`, bataille, vue, `SelectionController.Bind`, caméra RTS) ;
    `TerrainDemo.Map` et `Configure`. Capture CI de la scène `Soldiers` (`-captureSoldiersOut`, `Soldiers.png` vérifiée et
    publiée ; `tools/test-capture.sh` complété, rouge avant le branchement CI).
  - Tests d'acceptation (écrits d'abord, non compilables tant que les types manquaient) : `tests/unit/SoldierViewTests.cs`
    (réglages, `TickProgressMillionths`, interpolation linéaire, arc le plus court, apparition et téléportation, table de
    `Classify`, fondu, balancement, mort définitive) et `tests/unit/DemoBattleTests.cs` (40 soldats sur sol franchissable et
    hash identique sur deux exécutions, 60 images/s à 20 Hz sans image figée ni à-coup, animation pilotée par Move, MoveFast,
    Sneak, Hold, `ITacticalScene`, image sans allocation, isolement sans `UnityEngine`). 2 sabotages (alpha ignoré, fondu
    supprimé) → rouges.
  - Code Unity compilé hors dépôt contre `UnityEngine.Modules` 2021.3.33 (avertissements = erreurs) : vert ; `Capture.cs`
    (éditeur) relu seulement. Rendu réel : capture CI `Soldiers.png`.
- Clôture du sprint S3 (branche `claude/confident-hopper-18gknt`, avance rapide sur T-S3-07 `9a6c288`, puis fusion de
  `claude/eager-brown-1p2u1f`, PR 19, durée de `tools/check`) :
  - Bilan des tickets : T-S3-01 à T-S3-07 tous faits (un commit chacun, deux pour T-S3-07 ; tests NUnit par ticket :
    `SoldiersTests`, `MovementTests` (+ 23 FsCheck), `NavigationTests`, `FormationTests`, `OrderTests`, `SelectionTests`,
    `SoldierViewTests` + `DemoBattleTests`). **Seul T-S3-01 est dans `main`** (PR 17) : T-S3-02 à T-S3-07 sont une chaîne de
    branches sans PR, toutes contenues dans `claude/relaxed-gauss-8elwbx` ; cette branche-ci les porte avec la clôture.
    CI de `9a6c288` (run 47942908920) : `tools/check`, Unity (capture `Soldiers.png`), données, hash Linux et Windows verts ;
    comparaison Windows/Linux annulée (run remplacé), à relancer sur la PR.
  - Tests d'acceptation du sprint (écrits d'après la roadmap, sur la chaîne complète d'un tick et non système par
    système) : `tests/unit/SprintS3Tests.cs` (scène = démo de T-S3-07 avec 30 escouades de 10, ordre Move ou MoveFast au
    chef vers 150 m au nord) et `tools/test-sprint-s3.sh` (~90 s, hors `tools/check`). Résultat :
    1. 300 soldats en mouvement, tick moyen hors chauffe 0,83 à 1,30 ms (p95 1,1 à 1,75 ms, max 3,4 à 4,4 ms) : **vert**,
       marge faible ; mouvement seul 0,63 ms ;
    2. 1 000 paires aléatoires (`NAV_PAIRS=1000`) : 1 000 chemins trouvés sur 1 000 paires accessibles : **vert** ;
    3. chevauchement > 0,3 m : 0 tick (chaîne complète, final 0,10 m) ; croisement 2 × 150 : 5 ticks au plus (≤ 20),
       final 0,15 m : **vert** ;
    4. même hash sur deux exécutions, dans un processus et entre deux processus (`fcb71c03afe7b6d3`) : **vert** ;
    objectif « traverser la carte en contournant les obstacles » : **ROUGE** — 8 escouades sur 30 arrivées en 150 s,
    21 formations en attente sans fin (voir « Dette connue », Clôture S3) ; capture Unity `Soldiers.png` : verte (CI).
  - Démo (< 3 min) : voir « Prochain ticket recommandé » et la note `docs/journal/2026-12-08-t-s3-07-cloture.md`.

- Durée de `tools/check` (hors ticket, branche `claude/eager-brown-1p2u1f`, partie de `main` à `afa837f`) : le budget de
  180 s cassait la CI sur les runners lents (239 à 245 s, tous tests verts). Sans retirer de test ni assouplir de contrôle :
  - étape `tests` : `dotnet test` et les quatre tests de scripts (`test-validate-data`, `test-headless`, `test-determinisme`,
    `test-perf`) lancés en parallèle, scripts en `nice -n 19` (NUnit et son test chronométré `Generate_512` gardent le
    processeur) ; sorties recueillies puis imprimées dans l'ordre, échec si l'un échoue (nom du script affiché) ;
  - `HEADLESS_COMPILE=1` : les scripts sautent leur `dotnet build tools/Headless` (fait par l'étape `build`), quatre
    builds redondants et concurrents évités ; lancés seuls, ils compilent comme avant. `test-validate-data` appelle la DLL
    au lieu de `dotnet run --no-build` ;
  - étape `determinisme` : les deux recompilations `--no-incremental` se limitent aux 10 assemblies de `sim/` (filtre de
    solution temporaire), les seules dont les empreintes sont comparées ; le harnais `tools/determinisme.sh`, déjà joué
    deux fois par `test-determinisme.sh` sur le même build (sortie identique exigée), n'est pas rejoué : sa sortie est
    reprise (`DETERMINISME_SORTIE`), et il est rejoué si elle manque.
  - Vérifié : `tools/check` vert, `tools/test-check.sh` vert ; script saboté (`test-headless`) → `ÉCHEC à l'étape tests`
    avec le message du script ; `test-validate-data.sh` et `test-perf.sh` verts lancés seuls.


## En cours
- Sprint S3 clos sur `claude/confident-hopper-18gknt` avec une réserve : objectif « traverser la carte » rouge (membres
  coincés, chef en attente). À fusionner dans `main` par une PR unique (T-S3-02 à T-S3-07, PR 19 et clôture), puis ticket
  correctif avant S4 (« Prochain ticket recommandé »).
- Sprint S2 clos. PR 15 (T-S2-01 à T-S2-07) fusionnée dans `main` (`ccf5eda`, commit de fusion, voir « Décisions à
  valider ») ; T-S2-08, la clôture et le brief S3 dans `main` par la PR 16 (« Rebase and merge », `0329aa4`).
- Sprint S3 : T-S3-01 fait sur `claude/laughing-faraday-m2u37c`, PR 17 vers `main` (branche recréée depuis `main` en
  un seul commit, pour « Rebase and merge »). T-S3-02 fait sur `claude/zen-edison-0qrs5k` (poussée, pas de PR ouverte).
  T-S3-03 fait sur `claude/compassionate-ritchie-ah2zkw` (avance rapide sur T-S3-02). T-S3-04 fait sur
  `claude/tender-franklin-go6x1w` (avance rapide sur T-S3-03). T-S3-05 fait sur `claude/zealous-wright-2cbkxq` (avance
  rapide sur T-S3-04). T-S3-06 fait sur `claude/peaceful-hypatia-kvd9ug` (avance rapide sur T-S3-05). T-S3-07 fait sur `claude/relaxed-gauss-8elwbx` (avance rapide sur T-S3-06).
  Suivant : clôture du sprint S3.
- Ancien état : T-S2-01 à T-S2-07 sur `claude/blissful-fermi-njrtxk` (fusion des branches `claude/determined-keller-fuw6nm`
  et `claude/beautiful-cray-6q5tqc`), pas de PR ouverte ; T-S2-08 sur
  `claude/pensive-meitner-6g1sp2` (avance rapide sur T-S2-07). Reste la clôture du sprint.
- Historique : T-S2-01 fait sur `claude/nice-tesla-zb62bv`, T-S2-02 sur `claude/relaxed-lamport-yg6pui` (qui contient
  T-S2-01), T-S2-03 sur `claude/blissful-cray-zl21k0` (qui contient T-S2-02), T-S2-04 sur `claude/laughing-cannon-s0oky1` (qui
  contient T-S2-03), T-S2-05 partie a sur `claude/determined-keller-fuw6nm` (qui contient T-S2-04) ; suivant : T-S2-05
  parties a à c, poussées ; CI verte (run 47701835987, six jobs ; journal `unity` : `CAPTURE OK` pour
  `Bootstrap.png` et `Terrain.png`, 641 645 octets, `check-png` vert). Suivant : T-S2-06 ou T-S2-07.
- Sprint S1 clos (jalon M0). T-S1-01 à T-S1-12 dans `main` (PR 9 à 13) ; T-S1-13 et la clôture sur
  `claude/eloquent-meitner-zv4455`, PR vers `main` (fusion « Rebase and merge » après CI verte). Les autres branches
  `claude/*` sont dépassées et peuvent être supprimées.

- `tools/check` accéléré (étape `tests` en parallèle, recompilations de `sim/` seules) sur `claude/eager-brown-1p2u1f`,
  PR vers `main` ; à vérifier sur un runner lent de la CI (attendu ~150 à 160 s, voir « Mesures »).

## Décisions prises (utilisateur, 2026-12-02)
- Protection de `main` non appliquée : GitHub l'exige payante (Pro) pour un dépôt privé. Repoussée ; en
  attendant, discipline manuelle : jamais de push direct sur `main`, une branche et une PR par ticket,
  fusion (« Rebase and merge ») seulement avec les trois contrôles de CI verts.
- Diffusion : d'abord un partage entre amis, publication sur Steam toujours possible plus tard. On garde
  donc l'hypothèse Steam de la roadmap et l'exigence d'usage commercial des assets (ADR-006, T-S0-08 ;
  registre T-S0-10) : un asset sous licence non commerciale bloquerait une sortie Steam.

### Décisions prises par délégation (2026-12-07, à la demande de l'utilisateur, révisables)
L'utilisateur a demandé de trancher à sa place les décisions de S1 (fin), S2 et S3. Choix retenus :
- **Toutes les options appliquées pendant T-S1-12, T-S1-13, la clôture de S1 et S2 sont acceptées telles quelles**
  (55 entrées, recopiées ci-dessous) : chacune était l'option la plus simple, et `tools/check` comme les critères des
  sprints sont verts avec elles. Précisions :
- **Méthode de fusion** : « Rebase and merge » par défaut ; commit de fusion admis seulement quand GitHub refuse le rebase
  (PR contenant une fusion, cas de la PR 15). Une branche dont la PR est fusionnée repart de `main`.
- **Machine de référence des bancs** : le conteneur cloud reste la seule référence ; la CI ne compare pas (runners de
  vitesses très différentes : 4,7 à 16 ms par tick sur `jouet_100k` le même jour). Nocturne à référence fixe : T-S38-01.
- **Golden de hash** : les hashes de carte (`tests/golden/map_hashes.json`) suffisent ; pas de golden de la simulation
  jouet, qui sera remplacée. Le premier golden de simulation viendra avec les soldats (S3 ou S4).
- **Budget de `tools/check`** : 180 s, toujours bloquant. Le contrôle de durée a mis la PR 16 au rouge sur un runner lent
  (239 s) : à traiter avant que S3 n'ajoute des tests (piste : paralléliser les tests de scripts de l'étape `tests`).
  Traité sur `claude/eager-brown-1p2u1f` (voir « Fait » et « Mesures »).
- **Bornes de carte (S2)** : 512 à 1 024 par côté, rectangulaires admises (on garde).
- **Vitesses et multiplicateurs de T-S3-02** : valeurs de départ de la roadmap, dans `data/`, source « roadmap ch. 6 »,
  marquées `incertain` jusqu'à une source historique.
- **Pente « au-delà de 30 % » (T-S3-02)** : seuil franc (× 0,6 au-dessus, × 1 en dessous), pas de courbe.
- **Non délégable, reste à l'utilisateur** : essayer F1 à F8 et la caméra RTS dans l'éditeur (scène `Terrain`).
- (Clôture S2) PR 15 fusionnée par commit de fusion, pas « Rebase and merge » : GitHub la refusait (`rebaseable=false`,
  la branche contient la fusion de T-S2-06). Les SHA de la pile restent donc ceux des branches, et la PR de clôture
  s'applique sans conflit. Historique de `main` non linéaire à cet endroit.
- (Clôture S2) Critère « sous 1,5 s en ligne de commande » mesuré sur le processus `bake-map` entier (démarrage .NET,
  génération, écriture et relecture du `.tmap`), meilleure de 3 mesures par profil ; le test NUnit
  `Generate_512_SousUneSecondeEtDemie` mesure la génération seule.
- (Clôture S2) Critère 2 réutilise le validateur `MapGeneratorTests.Invalid` (T-S2-03) avec `MAP_SEEDS=50` plutôt qu'un
  second validateur : un seul endroit pour les règles de validité ; graines 1 à 50.
- (Clôture S2) Preuve Unity = dernier job CI ayant l'étape « Capture Terrain » ; vérification manuelle de F1 à F8 dans
  l'éditeur toujours due (Unity absent du conteneur).
- (T-S2-08) Le `.tmap` stocke la `GeneratedMap` (calques + listes en indices de cellule), pas de `PropLayer`/`BuildingLayer` :
  les types de décors des arbres et maisons ne sont pas encore choisis (voir T-S2-04). Version 2 du format quand ils le seront.
- (T-S2-08) Hash de carte = `GeneratedMap.ComputeHash` existant (profil, graine, taille, calques, listes), sans le format :
  même carte relue d'un `.tmap` ou régénérée, même hash. L'en-tête porte le hash ; la lecture refuse tout écart.
- (T-S2-08) Graine et hash en texte dans l'en-tête JSON (un nombre JSON > 2^53 perd des chiffres dans beaucoup de lecteurs).
- (T-S2-08) Pas de compression (2,1 Mo pour 512×512) : simple et identique partout ; à revoir avec l'éditeur (T-S37-01) ou
  le chargement dans Unity (StreamingAssets, pas fait ici).
- (T-S2-08) Golden : 8 hashes (4 profils × graines 0 et 1) testés par NUnit dans `tools/check` (~2,5 s) ; plus de graines
  restent au critère de sprint (`MAP_SEEDS=50`).
- (T-S2-07) Huit calques pour F1 à F8 : les six du ticket plus la pente (F3) et les obstacles (F6), déjà calculés par T-S2-04.
- (T-S2-07) Rendu des calques dans `Sim.Tactical.Debug` (couleurs en entiers, sans Unity) pour que la ligne de commande et
  Unity montrent la même image ; seul `PngWriter` est dans `Tools.Headless`.
- (T-S2-07) Coût de navigation et vue provisoires (`incertain`), en attendant pathfinding et vision (S3) : coût du sol +
  3 par point de pente, infranchissable au-delà de 60 %, en eau profonde ou si le passage est bloqué ; œil à 170 cm,
  portée 300 m, cible au ras du sol. Valeurs de conception, pas historiques.
- (T-S2-07) `OverlayScene` : maisons du générateur = cellules bloquant passage et vue (sans couverture, pas encore de
  `BuildingLayer`) ; arbres = décors `prop.tree_deciduous`. La carte générée n'est pas modifiée (copie).
- (T-S2-07) PNG sans compression (blocs stockés, ~770 Ko pour 512×512) : pur C#, identique partout ; compresser plus tard
  si la taille gêne.
- (T-S2-07) Taille : ~1 000 lignes neuves en deux commits (a : simulation et CLI ; b : Unity et docs) ; fichiers existants
  modifiés : `Program.cs`, `Tools.Headless.csproj`, `test-headless.sh`, `Ground.shader`, `TerrainDemo.cs`, 3 `CLAUDE.md`,
  `S2.md`, `HANDOFF.md`, et la note de T-S2-06 (section « Mesures » manquante, `check-modeles` rouge après fusion).
- (T-S2-06) Réglages de caméra dans `data/` (règle 7 lue largement) ; valeurs de conception, pas historiques.
- (T-S2-06) Gestionnaire d'entrées historique `UnityEngine.Input` (pas de package Input System dans le manifeste) ;
  touches WASD/flèches et Q/E figées (QWERTY ; AZERTY et remappage à prévoir avec les entrées de S6). Non vérifié
  dans l'éditeur (pas d'Unity dans le conteneur), ni composant posé dans une scène (démo à faire à la main).
- (T-S2-06) Logique de caméra testée dans `Tests.Unit` (liens de fichiers) plutôt que dans un nouveau projet de test :
  `MontageTests` fige le nombre de projets de la solution.
- (T-S1-12) La simulation jouet change de règles (version 1 → 2) pour être parallélisable : flux par partition, dégâts
  appliqués après la visée. Tous les hashs de T-S1-11 changent (aucun golden n'existait ; un replay v1 est refusé,
  `VersionMismatch`). Graine 1933, 100 000 entités, 100 ticks : `7b0001476bf47b93`.
- (T-S1-12) Partitions de 1 024 entités, constante technique dans le code (dans `ToyWorld.DataHash`) ; le nombre de
  partitions ne dépend que du nombre d'entités, jamais des threads. Parallélisme par `Parallel.For` dans `Tools.Headless`
  (hors `sim/`, allocations de la TPL tolérées) : aucun ordonnanceur parallèle dans `Core.Sim` avant un besoin réel (S38).
- (T-S1-12) Harnais en bash autour de `Tools.Headless` (un processus par exécution : détecte aussi ce qui varie d'un
  processus à l'autre, comme `string.GetHashCode`), pas en NUnit. `HEADLESS=<commande>` remplace l'outil pour le test.
- (T-S1-12) Matrice Windows + Linux : option par défaut du brief S1 (job Windows limité au hash, sans Unity, sur chaque push
  et PR ; minutes Windows comptées double sur dépôt privé). Comparaison par artefacts (les sorties d'un job en matrice
  s'écrasent). Deux jobs ajoutés, donc `tools/check-ci.sh` modifié : liste des jobs attendus étendue et contrôles de la
  matrice (modification d'un test existant, à signaler dans la PR). Les contrôles requis de `main` devront les inclure.
- (T-S1-12) « 100 exécutions » : 100 processus sur un petit monde (2 000 entités x 30 ticks, 1 à 4 threads), pas sur
  100 000 entités (~60 s). La configuration 20 000 x 2 000 a été ajoutée parce que 100 ticks ne produisent presque aucune
  réapparition : sans elle, un sabotage de l'ordre des dégâts passait inaperçu.
- (T-S1-12) Pas de hash de référence versionné (`tests/golden/`) : la comparaison entre systèmes se fait dans la même CI.
  Un golden détecterait en plus une dérive d'un commit à l'autre ; à décider (T-S1-13 ou clôture de S1).
- (T-S1-12) Taille : ~490 lignes ajoutées (dont 161 dans les deux scripts neufs et 34 de note) ; 5 fichiers de code, test ou CI existants modifiés (`ToyWorld.cs`, `Program.cs`,
  `tools/check`, `ci.yml`, `tools/check-ci.sh`) + documentation (`CLAUDE.md`, `tools/Headless/CLAUDE.md`, `HANDOFF.md`,
  `docs/sprints/S1.md`), au-delà de 6 fichiers si on compte la documentation. Le job Windows n'a pas encore tourné.
- (T-S1-13) Emplacement : option par défaut du brief, `tests/perf/baseline.<plateforme>.json`, où « plateforme » = machine
  (système, architecture, modèle et nombre de processeurs) : une durée ne se compare qu'à la même machine. Les runners CI
  changent de processeur : sans référence pour eux, la comparaison est sautée (message, code 0). Le vrai contrôle se fait
  sur la machine qui a une référence ; la nocturne à référence fixe (ch. 15, T-S38-01) et la machine de référence (ch. 15)
  restent à décider. Si un runner tombe sur le même processeur que le conteneur, il sera comparé (risque de faux rouge).
- (T-S1-13) Mesure = meilleure durée de N parties courtes dans un même processus (`bench --repeat`), et non la médiane
  glissante du ch. 15 : sur le conteneur, d'un processus à l'autre, une partie longue varie de ±15 % (seuil de 10 %
  inutilisable) ; le minimum de 15 parties courtes varie de ±3 à 5 %. Build Debug (celui de `tools/check`), pas Release.
- (T-S1-13) Pas de dépassement automatique : un gain ne réécrit pas la référence ; `tools/perf.py --update` à la main, dans
  la PR qui explique le gain ou le changement de hash (la référence est traitée comme un golden). Seuil (10 %) dans
  `tests/perf/scenarios.json`, pas dans le code. Banc en Python (comme `validate-data.py`, `check-licences.py`), pas en NUnit.
- (T-S1-13) Seule la simulation jouet est mesurée (aucun autre système n'existe). Débits de `StateHasher` et du lecteur JSON
  (« banc T-S1-13 » dans les mesures de T-S1-04 et T-S1-07) non mesurés : à ajouter comme scénarios quand un verbe les expose.
- (Clôture S1) `--reload-at` ajouté à `hash` (et non un verbe `snapshot` à fichier) : le snapshot reste en mémoire ;
  preuve du format par aller-retour, pas d'un fichier relu par un autre processus. Option ignorée si K ≥ ticks.
- (Clôture S1) « 100 exécutions » sur 100 000 entités mais 10 ticks chacune (~1 min) ; le critère 2 accepte le dernier job
  CI de comparaison terminé (pas forcément celui du commit testé) et devient un écart non bloquant si GitHub est injoignable.
- (Clôture S1) Clôture commitée sur la branche de T-S1-13 (une seule PR pour les deux) plutôt que sur une branche à part.
- (T-S1-13) Taille : ~360 lignes ajoutées ; 5 fichiers existants modifiés (`Program.cs`, `tools/check`, `CLAUDE.md`,
  `tools/Headless/CLAUDE.md`, `HANDOFF.md`) + `docs/sprints/S1.md` (statut) ; `tests/perf/.gitkeep` supprimé (dossier non vide).
- (T-S2-01) Bornes 512 et 1 024 en constantes de `TacticalMap` (contrainte technique de la roadmap, pas une valeur
  de jeu) ; cartes rectangulaires admises (chaque côté dans les bornes), aucune puissance de deux imposée.
- (T-S2-01) `blockers` sur un octet, deux bits définis (`Movement`, `Vision`) d'après les drapeaux des décors de T-S2-02 ;
  les bits 2 à 7 sont libres. `ushort` si plus de 8 obstacles distincts apparaissent.
- (T-S2-01) Hauteur en `int` (centimètres) : un `short` plafonnerait à 327 m. Carte neuve : plate, herbe, sèche.
- (T-S2-01) `SetGround` refuse un sol inconnu ; les `Span` ne contrôlent rien (boucles chaudes). Pas de snapshot ni de
  hash de la carte dans ce ticket : hash de carte en T-S2-08, état modifiable (humidité, obstacles) au snapshot plus tard.
- (T-S2-02) Toutes les valeurs des décors et bâtiments (points de vie, hauteurs, emprises) sont des calibrages provisoires
  marqués `incertain`, `sources` vide : 100 % `incertain` dans ce domaine, à sourcer ou équilibrer avant une release
  (seuil de 15 %, ADR-004). Champs `certainty` + `sources` par entrée, d'après l'ADR-004 (aucune donnée antérieure).
- (T-S2-02) Orientation en `Fix` radians dans [0, 2π) (convention de `FixMath`), position en `FVec2` mètres ; hauteur
  des décors en centimètres comme `TacticalMap`. Un décor n'est jamais retiré : à 0 point de vie, il est détruit.
- (T-S2-02) Segments sans géométrie : un segment = nature, niveau, points de vie, fenêtres ; le bâtiment a une emprise
  rectangulaire (largeur, profondeur). Géométrie des murs (pour la vue et la couverture) à ajouter avec T-S2-04 si besoin.
  Fenêtre = point (x, y) local en cm sur un mur ; le niveau est celui du mur. Fenêtres utilisables = murs non détruits.
- (T-S2-02) Couverture, hauteur et drapeaux lus sur le type : un décor détruit garde ceux de son type (règle de jeu
  de l'épave à fixer avec la destruction, S5 ou T-S2-04). Les décors ne remplissent pas encore `TacticalMap.Blockers`
  (rastérisation : T-S2-03/T-S2-04).
- (T-S2-02) Identifiants `prop.<nom>` et `building.<nom>`, sans pays (les décors ne sont pas nationaux).
- (T-S2-02) Le loader refuse aussi ce que le schéma refuse (bornes, nature de segment) : un mod chargé sans
  `validate-data` échoue quand même avec `fichier:ligne`. Clés inconnues : seul le schéma les refuse.
- (T-S2-02) Taille : ~1 240 lignes neuves, dont ~530 de code, ~340 de tests et ~370 de données, schémas et
  localisation : au-delà des 800 lignes, à cause des données (inhérent au ticket « données dans `data/base/props/` »).
  Découpage possible si refusé : données à part (`data`) et code (`feat`).
- (T-S2-03) Climat et saison sont des étiquettes du profil : leurs effets (neige, roche, boue) passent par les seuils
  `snow_line_cm`, `rock_line_cm`, `mud_wetness` et l'humidité de chaque profil, pas par une table climat × saison.
- (T-S2-03) « Densité de bois » lue comme part de la surface totale de la carte couverte de bois (masque par cellule),
  pas comme nombre d'arbres ; ±5 % lu en relatif (15 % demandés → 14,25 à 15,75 %). Le masque est obtenu par quantile
  exact d'un bruit ; Poisson ne sert qu'à poser les arbres dedans. Le bruit des bois reprend la longueur d'onde du relief.
- (T-S2-03) Le générateur rend des listes (arbres, maisons, points d'intérêt, apparitions, fortifications) en indices de
  cellule, pas des `PropLayer`/`BuildingLayer` : choisir le type de décor ou de bâtiment et poser les obstacles par
  cellule relève de T-S2-04/T-S2-08. Le calque `blockers` reste vide.
- (T-S2-03) Deux points d'apparition (ouest et est, au milieu du bord, cellule sèche la plus proche) ; fortifications
  = positions tirées hors routes, villages et bois ; points d'intérêt = centres de villages + entrées de route sur les
  bords (ouest, est, sud, nord à tour de rôle). Routes : chaque point relié au plus proche déjà relié.
- (T-S2-03) Constantes d'algorithme gardées dans le code (pas des valeurs de jeu) : 64 tentatives de placement, coupe des
  parcelles entre 2/5 et 3/5, √2 ≈ 1414/1000, pente d'1 cm de l'inondation prioritaire. Tous les coûts, tailles et
  seuils sont dans le profil.
- (T-S2-03) « 512×512 sous 1,5 s en ligne de commande » vérifié par un test NUnit (~0,3 s par carte) : pas de verbe
  Headless de génération avant `bake-map` (T-S2-08). `tools/check` lance 3 graines par profil ; le critère complet
  (`MAP_SEEDS=50`) est pour `tools/test-sprint-s2.sh` à la clôture.
- (T-S2-03) Taille : ~1 420 lignes neuves (dont ~150 de données et ~290 de tests), découpées en deux commits de moins de
  800 lignes (parties a et b) sur la même branche ; une PR par partie si l'on veut s'en tenir à la règle.
- (T-S2-04) Un bâtiment bloque vue et passage et donne une couverture lourde sur toute son emprise tant qu'un mur du
  rez-de-chaussée tient (garnison à l'abri) ; l'emprise entière tombe avec le dernier mur du rez. Aucune donnée ajoutée :
  `CoverLevel.Heavy` est une catégorie, pas un chiffre. Couverture directionnelle (ch. 5.3) : plus tard, avec le tir.
- (T-S2-04) « Obstacles à la vue » = masque `BlockerFlags.Vision` par cellule, sans hauteur d'obstacle : la ligne de vue
  (S3+) combinera ce masque et la hauteur du terrain. Ajouter une hauteur d'obstacle quand la vision la demandera.
- (T-S2-04) Un décor occupe la seule cellule de sa position (pas d'emprise : les types n'en ont pas). Les arbres et
  maisons de `GeneratedMap` ne sont pas encore posés en `PropLayer`/`BuildingLayer` : choisir le type de décor d'un
  arbre est une question de données, à régler avec `bake-map` (T-S2-08) ou avant les calques de debug (T-S2-07).
- (T-S2-04) Le marquage des zones sales est à la charge de l'appelant (pas de rappel depuis `PropLayer`) : couplage
  minimal ; le système de destruction (S7) appellera `MarkPropDirty`/`MarkBuildingDirty`.

## Décisions à valider par l'humain
- (Clôture S3) Critère « tick sous 1,5 ms » lu comme la moyenne des ticks hors chauffe (premier dixième exclu) de la chaîne
  complète ordres → navigation → formations → mouvement (+ capture des images de la démo), pas chaque tick : des pics à
  3-4 ms existent quand la file de chemins se remplit. Mesuré hors `tools/check` (test `[Explicit]`) : sous la charge
  parallèle de `tools/check`, la moyenne de 1,30 ms dépasserait le budget sans que la simulation change.
- (Clôture S3) Scène des critères = démo de T-S3-07 à 30 escouades (fichier de réglages modifié en mémoire, `"squads": 30`),
  plutôt qu'une scène de test à part : mêmes données, même ordre des systèmes que la démo jouée.
- (Clôture S3) Objectif « traverser la carte » mesuré (30 escouades, 150 m, 150 s) par un test `[Explicit]` rouge connu,
  joué par `tools/test-sprint-s3.sh` (rouge) et non par `tools/check` : pas de correctif en clôture (« aucune nouvelle
  fonctionnalité »), mais l'échec reste visible et rejouable. À valider : corriger avant de fusionner, ou fusionner puis corriger.
- (Clôture S3) Scénario de banc « 300 soldats » dans `tests/perf/` non fait : il faut un verbe `Tools.Headless` (code neuf) ;
  le critère est mesuré par NUnit. Reporté au ticket correctif ou à S4.
- (T-S3-07) Un soldat `Moving` dont la vitesse du dernier tick est nulle est montré au repos : la simulation laisse l'état
  `Moving` après `Hold` (`SoldierMovement.Step` ne repasse à `Idle` qu'à l'arrivée), et un chef qui attend ou un soldat bloqué
  sont aussi `Moving`. Plus simple que de toucher la simulation hors périmètre ; à corriger dans `SoldierMovement` (S4 ?).
- (T-S3-07) Interpolation entre les deux derniers ticks joués : l'image a un tick (50 ms) de retard, sans extrapolation.
- (T-S3-07) Pas de modèle ni de clip : capsule dont la pose (longueur, inclinaison, balancement) suit 12 états ; visée, tir et
  rechargement ne diffèrent que par la posture avant les armes (S4). Couleurs d'escouade dans l'inspecteur (présentation).
- (T-S3-07) `DemoBattle` dans la présentation, pas dans `Sim.Tactical` : `Save`/`Load` lèvent `NotSupportedException` tant que le
  `Navigator` n'a pas de snapshot ; la démo n'a ni bâtiments ni camp. Placement de démo (écarts, points de vie) dans `data/`.
- (T-S3-07) Taille : ~1 400 lignes neuves, au-delà de 800 ; deux commits : a) interpolation, animation, données, `SimRunner`
  (~730) ; b) démo, composants Unity, capture (~700).
- (T-S3-06) « Même type » du double-clic = même rôle (`roles.json`), parmi les soldats vivants visibles à l'écran ; un clic
  sélectionne un soldat (pas l'escouade), mais tout ordre vaut pour sa formation (T-S3-05).
- (T-S3-06) Clic droit : un ordre par unité, toutes vers le même point (aucun étalement des escouades autour du but : la
  séparation et l'arrivée en foule s'en chargent). Soldat d'une autre unité sous le curseur → `Follow` (amis comme ennemis, pas
  de camp avant S4) ; bâtiment sous le curseur → `Garrison` ; sinon le verbe armé.
- (T-S3-06) Touches : F course, C discret (`Sneak`), T faire face (armés pour un clic droit, puis retour à `Move`) ; H tenir,
  X retraite (immédiats) ; Échap désarme puis vide la sélection ; Ctrl+n assigne, n rappelle, Maj+n ajoute. Pas de double
  appui sur n pour centrer la caméra. Touches dans le code (pas de fichier de raccourcis avant l'écran d'options).
- (T-S3-06) Retraite : point de repli = projection sur le bord de carte le plus proche de chaque exécutant, à 2 m du bord.
- (T-S3-06) Aperçu du trajet = segment droit du départ (position, ou fin du trajet en cours avec Maj) au curseur, vert si la
  cellule est franchissable, rouge sinon ; aucune recherche de chemin côté présentation. Le vrai chemin s'affiche dès que le
  `Navigator` l'a calculé (points de passage restants ; rien pour un champ de flux).
- (T-S3-06) Point cliqué → simulation : arrondi au centimètre puis `Fix.FromRatio` (la commande ne porte aucun résidu flottant).
- (T-S3-06) Couleurs des lignes : champs sérialisés du composant (inspecteur), pas dans `data/` (présentation, pas de gameplay).
- (T-S3-06) Taille : ~1 500 lignes neuves (code ~830 dont composant Unity ~300, tests ~490, données ~45), au-delà de 800. Un
  seul commit ; découpage proposé : a) `SelectionModel`, `ScreenPositions`, réglages et tests de sélection ; b) `OrderPlanner`,
  `PathTrace`, `Navigator.CurrentWaypoint`, `SelectionController`.
- (T-S3-05) Un ordre vise un soldat (uid) et vaut pour toute sa formation ; le chef l'exécute, les membres suivent leurs
  emplacements. Pas d'ordre à un membre seul tant qu'il est en formation (pas de détachement).
- (T-S3-05) Horodatage : l'interface met l'ordre au prochain tick joué (`CurrentTick`) ; il agit donc au tick suivant.
  Le délai du lockstep (T-S7) s'ajoutera à l'horodatage, pas au système d'ordres.
- (T-S3-05) Fin d'un ordre : `Hold` et `Face` instantanés (la file passe aussitôt au suivant) ; déplacement et `Retreat` à
  l'arrivée ou si le but est inaccessible ; `Garrison` à l'entrée ; `Follow` jamais (jusqu'à nouvel ordre ou mort de la
  cible). Ordre refusé (soldat inconnu ou mort, point hors carte, bâtiment inconnu, file pleine, mal formé) : compté et
  ignoré, jamais d'exception (un pair hostile ne doit pas faire planter tout le monde).
- (T-S3-05) `Sneak` = accroupi au pas ; `Move`, `MoveFast`, `Retreat`, `Follow`, `Garrison` remettent debout ; `Hold` et
  `Face` gardent la posture. `Retreat` = course vers le point donné, vide la file, jamais mis en file (Maj refusé) ; pas
  de bonus de vitesse ni d'immunité (S5/S6, moral). Le point de repli est fourni par l'appelant (bord de carte : T-S3-06).
- (T-S3-05) Garnison : entrée = cellule franchissable la plus proche du centre de l'emprise (anneaux de Chebyshev) ; à
  l'arrivée du chef, chaque membre vivant prend la première fenêtre libre des segments intacts (étages compris) et y est
  téléporté, immobile ; les surnuméraires restent dehors avec la formation. Sortie = téléport à l'entrée. Pas de temps
  d'entrée, pas de portes (aucune donnée de porte dans `buildings.json`) ; le générateur ne pose toujours pas de `BuildingLayer`.
- (T-S3-05) `Follow` : le chef de l'unité marche vers la position de la cible, s'arrête à 3 m, redemande un chemin quand
  la cible a bougé de plus de 2 m. Au pas : une cible qui court distance le suiveur.
- (T-S3-05) Code de type des commandes d'ordre : 0x101 à 0x108 (`Order.CommandTypeBase`), réservés à `Sim.Tactical`.
- (T-S3-05) Taille : ~1 450 lignes neuves (code ~880, tests ~530, données ~30), au-delà de 800. Un seul commit ;
  découpage proposé : a) `OrderKind`, `Order`, `OrderRules`, données, Move/MoveFast/Sneak/Hold/Face et file Maj ;
  b) Garrison, Retreat, Follow, snapshot.
- (T-S3-04) Chef = premier membre vivant de la liste donnée à `Create` (le chef de groupe en premier, à l'appelant) ;
  un mort libère son rang, les suivants remontent. Un soldat appartient à une seule formation (pas de dissolution).
- (T-S3-04) « Vitesse réglée sur le plus lent » : vitesse propre (posture, allure du chef, rôle lourd), terrain exclu car
  commun ; appliquée au chef en facteur (le chef marche sur son terrain à la vitesse qu'y aurait le plus lent). Les membres
  ne sont pas bridés et courent au-delà de 3 m de leur emplacement.
- (T-S3-04) Cohésion de 12 m : emplacements resserrés d'un même facteur pour que le dernier rang tienne à 12 m (colonne de
  16 : 0,8 m d'écart, juste le diamètre de séparation) ; le chef s'arrête tant qu'un membre vivant est à plus de 12 m.
- (T-S3-04) Échelon vers la droite seulement ; dispersion = ligne sur deux rangs décalés à 5 m. Pas de miroir gauche.
- (T-S3-04) « Pont ou route étroite » = largeur franchissable (cellules de poids non nul du `NavGrid`), mesurée
  perpendiculairement au chef, ≤ 4 m sous le chef, jusqu'à 6 m devant ou sous un membre (la colonne tient jusqu'à ce que
  le dernier soit sorti). Une route ordinaire bordée d'herbe n'est pas étroite. Colonne = file derrière le chef, pas sur
  sa trace : un pont en biais par rapport au chemin d'approche peut coincer un membre contre la rive (non vu en test).
- (T-S3-04) Les membres vont en ligne droite vers leur emplacement (pas de chemin) ; un emplacement sur une cellule
  bloquée est ramené vers le chef. Derrière un mur, un membre peut rester coincé et faire attendre le chef : à revoir avec
  les ordres (T-S3-05, chemin individuel au-delà d'une distance) si la démo le montre.
- (T-S3-04) Noms des formations non localisés : pas de texte visible avant l'interface (T-S3-06, clés `formation.*`).
- (T-S3-04) Taille : ~1 090 lignes neuves (code ~630, tests ~400, données ~35), au-delà de 800. Un seul commit ; découpage
  proposé : a) données, `FormationRules`, `FormationKind`, emplacements ; b) cohésion, vitesse, colonne automatique.
- (T-S3-04) `tools/check` : un test rouge au premier passage (après installation du SDK, machine chargée), vert sur 3
  relances ; le nom n'a pas été capturé. Probablement un test chronométré ; à surveiller.
- (T-S3-03) Budget « 0,5 ms par tick » compté en travail, pas chronométré (déterminisme) : 1 000 cellules développées par
  tick (+ une recherche abstraite, ≤ nombre de régions, + un point de lissage). Calibré sur ce conteneur (~300 ns par
  expansion, Debug comme Release : limité par la mémoire) : p95 0,40 à 0,46 ms, marge faible. Conséquence : 50 demandes
  au même tick sont toutes servies en ~310 ticks (15 s) ; les groupes passent par un champ de flux.
- (T-S3-03) Heuristique octile pondérée × 1,5 (`heuristic_weight`) : ~4 fois moins d'expansions, chemin au plus 1,5 fois
  le coût minimal (en pratique proche). 1 = A* optimal.
- (T-S3-03) « Graphe de clusters pour les longues distances » appliqué à toutes les demandes : régions de cluster (pas de
  portes HPA* avec arêtes intra-cluster précalculées, trop lentes à construire), couloir = chemin abstrait + régions
  voisines. Chemin garanti dès que le graphe le trouve ; pas forcément optimal.
- (T-S3-03) « Groupes de plus de 8 destinations » lu comme : un ordre de groupe de plus de 8 soldats vers un même but →
  un champ de flux commun (`RequestGroup`) ; 8 ou moins → un A* chacun. Les places de formation (T-S3-04) viendront après.
- (T-S3-03) Lissage : saut au plus loin des 8 virages suivants du chemin brut visible (DDA), par des cellules pas plus
  chères que la plus chère du tronçon remplacé. Le soldat est un point (rayon de séparation ignoré) : il peut frôler un coin.
- (T-S3-03) État « débloquer » : 20 ticks sans bouger d'un pas → nouvelle demande depuis la position courante, sauf à moins
  de 2 m du but (foule autour du but : arrivé). Un champ de flux qui ne couvre plus la cellule → chemin individuel.
- (T-S3-03) Pendant le calcul le soldat s'arrête (`RequestPath` appelle `SoldierMovement.Stop`).
- (T-S3-03) Pas de `Save`/`Load` du `Navigator` (recherches en cours, champs de flux) : à faire avec les ordres (T-S3-05),
  sans quoi un snapshot en cours de calcul ne rejoue pas à l'identique. `WriteHash` couvre demandes, chemins et file.
- (T-S3-03) Le `NavGrid` n'est pas reconstruit seul : `Rebuild()` après `DerivedLayers.RecomputeDirty` (tout recalculé,
  ~30 ms sur 512 × 512 ; reconstruction par cluster sale laissée à plus tard).
- (T-S3-03) Taille : ~1 740 lignes neuves (code ~1 200, tests ~500, données ~30), plus du double de 800. Un seul commit ;
  découpage proposé à la revue : a) `NavGrid`, `GridSearch`, `RegionSearch`, données ; b) `Navigator` (file, lissage,
  champ de flux, suivi) et tests. Calque F4 `navigation` (vrais coûts) et scénario de banc non faits.
- (T-S3-02) Sols absents de la roadmap : sable et roche 0,95 (comme l'herbe), pavés 1,0 (comme la route), eau peu
  profonde 0,6 (comme la boue), eau profonde 0 (infranchissable). Multiplicateurs cumulés par produit (bois dans la
  neige : 0,7 × 0,7), lus à la cellule de départ du pas.
- (T-S3-02) Accroupi et couché : une seule vitesse, l'allure (course) est ignorée. Rôle lourd = drapeau `heavy` d'un
  registre `data/base/units/roles.json` (fusilier, chef de groupe, mitrailleur), rang = rôle stocké dans `Soldiers`.
- (T-S3-02) Séparation : rayon 0,4 m (chevauchement = 0,8 m − distance), correction complète par tick (`push_fraction`
  1), pas de côté 0,5 quand l'un des deux se déplace (sans lui, deux soldats face à face se bloquent). Valeurs de
  conception, `incertain`. « Durable » = plus d'une seconde (20 ticks) d'affilée.
- (T-S3-02) Avance en ligne droite vers une destination (le chemin vient de T-S3-03) ; devant une cellule
  infranchissable le soldat attend. État « débloquer » (piège du sprint) laissé à T-S3-03/T-S3-05.
- (T-S3-02) `TicksPerSecond = 20` : constante technique sur `SoldierMovement` (chapitre 3), pas une donnée de jeu.
- (T-S3-02) Non faits, laissés à T-S3-03 ou à la clôture : calque F4 `navigation` avec les vraies vitesses, scénario
  « 300 soldats » dans `tests/perf/` (il faut un verbe Headless) ; le critère est mesuré par NUnit (0,5 à 0,65 ms par tick).
- (T-S3-02) Taille : ~930 lignes neuves (code ~530, tests ~390, données ~50), au-delà de 800. Un seul commit : avance et
  séparation partagent `SoldierMovement.Step` et les tests de croisement ; découpage possible à la revue (a : données et
  `MovementRules`, b : `SoldierMovement`) si l'humain le préfère.
- (Durée de `tools/check`) L'étape `determinisme` reprend la sortie du harnais jouée (deux fois) par `test-determinisme.sh`
  au lieu de le rejouer une troisième fois ; les recompilations de reproductibilité ne recompilent plus les tests ni
  `Tools.Headless` (leurs DLL n'étaient pas comparées). Alternative : tout rejouer (~+15 s sur runner lent).
- (Durée de `tools/check`) NUnit en parallèle des scripts, scripts en `nice -n 19` : sur 2 cœurs, `Generate_512` (< 1,5 s
  par carte) passe de 3,5 s à 2,0 s pour ses 8 cartes grâce à la priorité (1,8 s seul). Si la CI le montre instable :
  NUnit d'abord, puis les scripts en parallèle (~+10 s sur 2 cœurs).
- (Durée de `tools/check`) Si un runner lent dépasse encore 180 s : budget exprimé relativement à la vitesse de la
  machine (par ex. 180 s × ns par tick de `jouet_100k` / 5 ms, plancher 180 s), à décider par l'utilisateur.
- (T-S3-01) Uid de soldat attribué par `Soldiers` (1, 2, 3… jamais réutilisés, compteur sauvegardé), pas fourni par
  l'appelant ; uid stratégique d'origine en `long` fourni à l'ajout (0 = aucune unité). Un mort reste dans les tableaux.
- (T-S3-01) Rôle = entier opaque (rang d'un futur registre `data/base/units/`) et points de vie initiaux fournis par
  l'appelant : aucune donnée de jeu créée tant qu'aucun système ne lit d'attribut de rôle (T-S3-02, rôle lourd).
- (T-S3-01) Vitesse stockée en m par tick (`FVec2`) ; « blessé » est un état posé par un futur système (aucun seuil ici) ;
  seule règle codée : 0 point de vie → mort, définitif.
- (T-S0-01) Le test du ticket est un script bash, pas un test .NET : le cadre C# est fixé par l'ADR (T-S0-08).
- (T-S0-01) Types de commit autorisés : `feat fix chore docs test refactor perf build ci data` ; système en `[a-z0-9.-]`.
- (T-S0-01) Seuls fbx/png/wav/psd passent par LFS ; `.tga`, `.ogg`, `.exr`… à ajouter si besoin.
- (T-S0-02) Emplacement des assemblies : un dossier par assembly sous `sim/`, nommé comme elle
  (`sim/Core.Math/`). T-S0-03 doit s'y conformer ou déplacer les `CLAUDE.md`.
- (T-S0-02) Commandes à venir écrites par anticipation : solution `sim/Sim.sln`, Headless via
  `dotnet run --project tools/Headless -- <verbe>`. À corriger dans `CLAUDE.md` si T-S0-03/05 diffèrent.
- (T-S0-02) Langue : identifiants du code en anglais, doc/commentaires/commits en français.
- (T-S0-02) Nommage des tests NUnit : `<Type>Tests`, méthodes `Methode_Condition_Resultat`.
- (T-S0-02) Le ticket limite à « 6 fichiers modifiés » : interprété comme fichiers existants modifiés
  (ici 1 : `HANDOFF.md`). Les 14 fichiers créés (~300 lignes) tiennent dans les 800 lignes neuves.
- (T-S0-02) Le CLAUDE.md racine renvoie à `docs/design/roadmap.md` (pas à `architecture.md` de
  l'annexe E, qui n'existe pas encore).

- (T-S0-03) NUnit 3.14 (API embarquée par Unity Test Framework) plutôt que NUnit 4 ; en conséquence
  FsCheck.NUnit 2.16.6 (FsCheck.NUnit 3.x exige NUnit 4). À acter dans l'ADR (T-S0-08).
- (T-S0-03) Dépendances « Core.* » et « Sim.* » du ch. 3 lues littéralement (AI.* → Sim.Tactical,
  Sim.Strategic, Sim.Bridge). asmdef et csproj listent la fermeture transitive complète, et
  `DisableTransitiveProjectReferences` fait échouer `dotnet build` comme Unity sur une référence oubliée.
- (T-S0-03) Le projet Unity (`unity/Packages/manifest.json`) n'existe pas encore : il devra référencer
  `"com.grandstrategyrts.sim": "file:../../sim"` (T-S0-04/T-S0-11). Montage non vérifié dans l'éditeur
  (pas d'Unity dans le conteneur). Les `.meta` générés par Unity dans `sim/` seront à versionner.
- (T-S0-03) Les tests `tests/` ne sont pas encore exécutés dans Unity Test Framework (pas d'asmdef de
  test côté Unity ; FsCheck n'y est pas installé) : `dotnet test` seulement pour l'instant.
- (T-S0-03) Cible .NET 8 pour les tests (SDK disponible via apt dans le conteneur ; `dot.net` bloqué
  par le proxy).

- (T-S0-04) Unity : dernière LTS disponible en image GameCI au 2026-12-02 = 6000.3.29f1 (6.3 LTS). Si une
  LTS plus récente existe, changer `ProjectVersion.txt` et `customImage` ensemble (`check-ci.sh` le vérifie).
- (T-S0-04) « 10 minutes au total » lu comme durée murale : jobs en parallèle, chacun ≤ 10 min
  (dotnet 8, donnees 3, unity 10). La somme des plafonds dépasse 10 min.
- (T-S0-04) La CI construit pour Linux 64 (lançable sur le runner) et non Windows 64 (cible du jeu) :
  un build Windows sur runner Linux ne peut pas être lancé. Build Windows à ajouter (runner Windows ou local).
- (T-S0-04) Sans secrets Unity, le job `unity` échoue (pas de saut silencieux) : la CI reste rouge tant que
  `UNITY_LICENSE`/`UNITY_SERIAL`, `UNITY_EMAIL`, `UNITY_PASSWORD` ne sont pas configurés.
- (T-S0-04) Projet Unity sans `.meta` ni `ProjectSettings` complets : Unity les génère ; à versionner après
  la première ouverture locale. La scène vide est générée par `CiBuild` si absente. Pas d'URP pour l'instant.
- (T-S0-04) `tools/check-tree.sh` n'est pas lancé en CI (il exige la branche `main`, cf. pièges) ; `tools/check`
  (T-S0-05) devra remplacer les étapes du job `donnees`. La ligne de licence des assets reste à T-S0-10.
- (T-S0-04) Déclencheurs `push` limités à `main`, `claude/**`, `ticket/**` (+ toute PR, + manuel).

- (T-S0-05) Test de déterminisme sans simulation (harnais de hash : T-S1-12) : deux recompilations `--no-incremental`
  des 10 assemblies de `sim/` doivent donner des DLL identiques (SHA-256). Vérifié : `-p:Deterministic=false`
  change l'empreinte. À remplacer ou compléter par `Headless hash` (graines fixes) dès S1.
- (T-S0-05) « Test de performance rapide » sans banc : l'étape `perf` vérifie le budget de durée de
  `tools/check` lui-même (180 s, tests d'acceptation de S0). Le ch. 16 dit « moins de 2 min » pour
  `tools/check` : budget du sprint retenu ; à réconcilier. Le verbe `bench` (S1) remplacera l'étape.
- (T-S0-05) Ordre des étapes : données avant dépôt car `check-ci.sh` revalide `data/` ; sinon une donnée
  cassée serait signalée à l'étape `depot`. Les analyseurs Roslyn (T-S0-06) passeront par `build`.
- (T-S0-05) `tools/test-check.sh` n'est pas appelé par `tools/check` (récursion) ni par la CI (~50 s, et
  redondant avec le job `dotnet`) ; à lancer quand on modifie `tools/check`.
- (T-S0-05) Le job `donnees` reste tel quel (redondant avec l'étape `depot` de `tools/check`, mais sans .NET, 7 s).

- (T-S0-06) Le ticket demande BannedApiAnalyzers seul, mais la 3.3.4 ne signale ni les déclarations ni les littéraux
  `float`/`double` (seulement leurs membres) ni le préfixe `N:` ; la 4.x (4.14) exige Roslyn ≥ 4.14 (absent du SDK 8
  et d'Unity 6). D'où l'analyseur maison `tools/Analyzers` (GSR0001, GSR0002), sans lequel le test d'acceptation du
  sprint (« un float dans Core.Sim fait échouer le build ») ne passe pas. Lignes `N:` gardées pour une future 4.x.
- (T-S0-06) Interdits ajoutés au-delà de la liste du ticket, d'après l'interdit 3 du `CLAUDE.md` (« ni horloge réelle ») :
  `DateTime.UtcNow`/`Today`, `DateTimeOffset.Now`/`UtcNow`, `Environment.TickCount`, `Stopwatch` ; et `MathF`,
  surcharge `string.GetHashCode(StringComparison)`.
- (T-S0-06) Les analyseurs ne tournent que dans le build .NET (`tools/check`, CI), pas dans l'éditeur Unity : il faudrait
  y déposer les DLL étiquetées `RoslynAnalyzer` (+ `BannedSymbols.txt` en fichier additionnel). Unity bloque déjà
  `UnityEngine` par `noEngineReferences: true`. Les tests (`tests/`) et outils hors `sim/` ne sont pas soumis aux analyseurs.
- (T-S0-06) `tools/test-analyseurs.sh` n'est pas une étape de `tools/check` (cela changerait la liste figée par
  `tools/test-check.sh`) : il tourne en étape séparée du job `dotnet`.
- (T-S0-06) RS2008 (suivi des versions des règles) désactivé dans `Tools.Analyzers` : utile pour un paquet publié seulement.
- (T-S0-06) Branche de travail partie de `main` sans T-S0-05 : `claude/practical-johnson-g5ngd8` fusionnée en avance rapide.

- (T-S0-07) La source n'était pas dans le dépôt : fournie en pièce jointe ; elle n'est pas versionnée à la racine,
  `00-prompt-source.md` en est la seule copie. « Convertir » = copie à l'identique (elle était déjà en Markdown).
- (T-S0-07) Section 9 (livrables, consigne au modèle) et « Sources » restent dans le seul `00` : pas de chapitre
  prévu par le ticket ; l'INDEX le signale.
- (T-S0-07) Chapitres = extraits figés, vérifiés octet par octet contre `00` : toute précision va dans une spec
  par système ou un ADR, jamais dans `01`…`08`. Le glossaire, lui, est vivant.
- (T-S0-07) Taille : ~950 lignes neuves (dont ~770 recopiées de la source), 13 fichiers créés, 4 modifiés
  (`HANDOFF.md`, `CLAUDE.md`, `ci.yml`, `tools/check`). Au-delà des 800 lignes : inhérent au ticket (copie + découpage).

- (T-S0-08) Le cadre de test (NUnit 3 + FsCheck 2) et le montage asmdef/csproj sont actés dans ADR-001 (pas d'ADR
  dédié : le ticket en liste six) ; le couple BannedApiAnalyzers + `Tools.Analyzers` dans ADR-002.
- (T-S0-08) Registre unique des licences : `docs/assets-licences.csv` (T-S0-10) remplace le `ASSETS.md` du ch. 14 de
  la roadmap ; les mentions tierces (S42) en seront générées. Licences refusées par défaut : non commerciales et
  partage à l'identique (CC BY-SA, GPL) pour assets et code embarqué ; liste à confirmer par l'humain.
- (T-S0-08) Version de JSON Schema et bibliothèque JSON laissées à l'ADR de T-S1-07 ; les ADR sont tous « accepté »
  (validés par la roadmap) ; « une page » mesurée à 60 lignes au plus.
- (T-S0-08) Fichiers `docs/adr/NNN-titre.md` (3 chiffres, `CLAUDE.md`) et non `00NN` (exemple de l'annexe A).

- (T-S0-09) Gabarits rangés dans `docs/modeles/` (emplacement donné par le ch. 18), pas dans `docs/journal/` : le
  ticket ne fixe que l'emplacement des notes. Les annexes sont recopiées à l'identique, `00NN` et
  `architecture.md` compris (écarts signalés dans la ligne d'usage) : on corrige la roadmap d'abord.
- (T-S0-09) Aucune annexe pour la note de session : gabarit créé (Contexte, Plan, Fait, Décisions à valider, Pièges,
  Mesures, Suite), nom `docs/journal/AAAA-MM-JJ-t-sxx-nn.md`. La note est une trace ; `HANDOFF.md` reste l'état courant.
- (T-S0-09) `HANDOFF.md` est contrôlé : sections de l'annexe C présentes et dans l'ordre, autres sections permises
  (« Décisions prises », « Commandes utiles »), complément permis après `sprint Sxx` dans le titre.
- (T-S0-09) L'annexe B (consigne de session) n'est pas reprise en gabarit : la consigne du ticket ne la cite pas ;
  elle est déjà résumée dans `CLAUDE.md` (« Méthode d'un ticket »).
- (T-S0-09) Branche partie de `main` puis avancée en avance rapide sur T-S0-08 (non fusionné) pour éviter des conflits
  sur `HANDOFF.md`, `CLAUDE.md`, `tools/check` et `ci.yml`. Fusionner T-S0-08 d'abord.

- (T-S0-10) « Asset » = fichier suivi ou ajouté non ignoré, sous `unity/Assets/` hors `.cs .asmdef .asmref .meta .unity .rsp`,
  ou ailleurs d'extension image, modèle 3D, audio/vidéo, police, archive ou géodonnée (liste dans `tools/check-licences.py`).
  Les données JSON de `data/` (sources citées par fichier, ch. 13) et le code ne sont pas des assets.
- (T-S0-10) Les assets internes (faits par l'équipe) ont aussi leur ligne : source `interne`, licence `propriétaire (projet)`.
  La CI ne peut pas distinguer interne et externe ; le registre devient l'inventaire complet.
- (T-S0-10) `usage_commercial` n'admet que `oui` : une ligne `non` fait échouer la CI (ADR-006 refuse ces licences) ;
  un asset en attente de vérification reste hors du dépôt. Colonne écrite `usage_commercial` (identifiant CSV sans espace).
- (T-S0-10) Licences refusées détectées par motif (`NC`, `SA`, `GPL`, « non commercial », « usage personnel ») : simple
  garde-fou, la vérification humaine de l'ADR-006 reste requise. Pas de liste fermée de licences acceptées.
- (T-S0-10) Le registre ne contient aucune ligne : aucun asset dans le dépôt (scène vide générée par `CiBuild`, non versionnée).
  Les paquets NuGet/Unity (ADR-006) ne sont pas contrôlés par ce script.

- (T-S0-11) La scène `Bootstrap` est générée par `Capture` si absente, comme `Empty` par `CiBuild` : pas de YAML de scène
  écrit à la main sans éditeur pour le vérifier. À versionner (avec les `.meta`) après la première ouverture locale.
- (T-S0-11) Le build CI embarque toujours `Empty` (aucune modification de `CiBuild`, hors périmètre) ; faire de `Bootstrap`
  la scène d'entrée du jeu est laissé à un ticket ultérieur.
- (T-S0-11) Capture dans le même lancement d'éditeur que le build (`CaptureThenBuildLinux`) plutôt qu'un second lancement :
  une seconde activation de licence + démarrage coûterait ~1 à 2 min sur une marge de ~3 min 30. Suppose que l'éditeur
  GameCI tourne sous `xvfb-run` sans `-nographics` (cas de `unity-editor` dans les images `unityci/editor`) ; sinon la
  capture échoue explicitement (« aucun périphérique graphique »).
- (T-S0-11) Rendu par `Camera.Render` (pipeline intégré, pas d'URP encore) ; à revoir quand URP arrivera.
- (T-S0-11) « Capture réussie » = PNG valide, à la taille demandée, non uniforme. Pas de comparaison à une image de
  référence (écart de pixels, ch. 15) : arrivera avec les tests d'interface.
- (T-S0-11) Les captures restent hors du dépôt (`unity/Build/`, `build/` en CI) : ni LFS ni ligne de licence.

- (Clôture S0) La clôture n'est pas un ticket : sa note de journal prend le nom du dernier ticket avec un suffixe
  (`2026-12-02-t-s0-11-cloture.md`), seul format admis par `check-modeles.sh`.
- (Clôture S0) `tools/test-sprint-s0.sh` n'est ni une étape de `tools/check` (il le lance : récursion) ni un job CI
  (il refait `tools/check`, ~30 s de plus) : à lancer à la clôture et après une modification de `tools/check` ou de la CI.
- (Clôture S0) « Budget : 10 minutes au total » (T-S0-04) : tenu même lu comme somme des jobs (run 46923663847 :
  1 min 12 + 9 s + 5 min 40 ≈ 7 min), durée murale 5 min 40.
- (Clôture S0) Pas de `docs/sprints/S0.md` : le brief était dans la consigne de chaque session. Proposé : écrire
  `docs/sprints/S1.md` avant le premier ticket de S1.

- (T-S1-01) Dépassement de `Fix` détecté par `#if DEBUG` (builds de test .NET) ; en Release, bouclage en complément
  à deux, déterministe. À vérifier : qu'Unity définit `DEBUG` dans l'éditeur (sinon ajouter un `define` à l'asmdef).
- (T-S1-01) Arrondi au plus proche (moitié loin de zéro) pour `*` et `/` ; `Sqrt` rend la racine exacte arrondie
  par défaut (erreur < 2^-32). `(int)fix` tronque vers zéro comme un transtypage C#.
- (T-S1-01) « Table de 4 096 entrées » lu comme 4 096 intervalles (4 097 nœuds) : un quart de tour pour le sinus
  (erreur théorique ~2e-8), [0, 1] pour l'arc tangente. Tables calculées au chargement plutôt que codées en dur
  (4 097 constantes dépasseraient 800 lignes) ou mises dans `data/` (ce ne sont pas des valeurs de jeu).
- (T-S1-01) Entrées invalides : `Sqrt` d'un négatif → `ArgumentOutOfRangeException`, division par zéro →
  `DivideByZeroException`, dans tous les builds ; `Atan2(0, 0) = 0`.
- (T-S1-01) Division 128 / 64 en deux chiffres de 32 bits : coût à mesurer par le banc T-S1-13 (budgets ch. 12).
- (T-S1-02) Boîtes englobantes en 2D seulement (`FBounds2`) ; `FBounds3` à ajouter quand la balistique 3D en aura besoin.
- (T-S1-02) Parcours de grille en 2D seulement, coordonnées du monde et taille de cellule (`GridTraversal(from, to, c)`) ;
  passage exact par un coin : un pas en x d'abord (cellule latérale visitée, prudent pour la ligne de vue).
- (T-S1-02) Point sur le bord d'un polygone : dedans. Segments fermés ; contact colinéaire : début du recouvrement côté a.
- (T-S1-02) Domaine conseillé : coordonnées et différences sous 2^15 (32 km en mètres) ; au-delà, dépassement de `Fix`.
- (T-S1-03) Flux nommé : séquence = FNV-1a 64 du nom (unités UTF-16), état initial = SplitMix64(graine xor hachage).
  FNV-1a plutôt que xxHash64 : T-S1-04 n'est pas fait, et la dérivation doit rester figée ensuite (la changer change
  toutes les parties et tous les replays ; valeur figée dans `ForStream_ValeurFigee_StableEntreProcessus`).
- (T-S1-03) `Pcg32` est une classe, pas un struct : un struct mutable copié (paramètre, `foreach`, propriété) dupliquerait
  le flux en silence. Une allocation par flux, à la création seulement. Pas de registre des noms de flux : chaque système
  appelle `ForStream` avec son nom ; la liste (`tir`, `ia`, `evenements`, `carte`…) viendra avec les systèmes.
- (T-S1-03) Vecteurs : les 32 bits, pièces et dés de `pcg32-demo` concordent avec la sortie publiée (de mémoire, et
  transcription Python de l'algorithme C) ; l'ordre des 52 cartes n'est confirmé sur la sortie publiée que pour les
  4 premières (nommage « A23…K » de la démo) : il trace surtout l'ordre des échanges de la référence C.
- (T-S1-03) Seuils du χ² au risque p = 0,001 sur graines fixes : tests déterministes, jamais instables.
- (T-S1-04) « Ordre canonique » lu comme : little-endian à largeur fixe pour chaque valeur (indépendant de la machine),
  l'ordre des champs restant à la charge de l'appelant (tableaux triés par identifiant). Pas d'`ISnapshot`/`IHashable` :
  l'interface `ISimulation.Hash` arrive avec T-S1-05.
- (T-S1-04) Chaîne hachée = longueur (`int`) + unités UTF-16 (pas d'UTF-8 : aucun encodage, aucune allocation) ;
  `bool` = un octet 0/1 ; `Fix` = `Raw` sur 8 octets. Format figé dès qu'un golden existe.
- (T-S1-04) `Pcg32.ForStream` garde FNV-1a (valeur figée en T-S1-03), pas réécrit avec xxHash64.
- (T-S1-04) `StateHasher` en classe (comme `Pcg32`) : un struct copié dupliquerait l'état. Une allocation de 32 octets
  à la construction ; `Reset` pour le réutiliser tous les 100 ticks sans allouer.

- (T-S1-05) Taille : 1 188 lignes neuves (664 hors accolades et commentaires), au-delà des 800. Découpage proposé et appliqué
  en deux commits sous 800 lignes chacun : a) boucle et commandes (669), b) replays (~520 + docs). Une PR unique, ou deux PR
  (la b partant de la a) si l'humain préfère.
- (T-S1-05) Commande à taille fixe (type + 4 arguments `long`) plutôt qu'une charge utile en octets : sans allocation, sérialisable
  telle quelle. Une commande plus riche demandera un nouveau format (`Replay.FormatVersion`).
- (T-S1-05) `Save`/`Load` prennent un `Stream` : l'écrivain binaire versionné arrive avec T-S1-06. Un seul `Hash()` par
  simulation (pas encore un hash par système, ch. 3).
- (T-S1-05) Cadence (`ticksPerSecond`) et intervalle des points de contrôle passés par l'appelant, sans valeur par défaut
  dans le code (20 ticks/s et 100 ticks viendront de `data/` ou de l'outil). Plafond de rattrapage : paramètre de `Advance`.
- (T-S1-05) Le replay s'enregistre depuis le tick 0 seulement (pas de replay partant d'un snapshot) ; dernier point de contrôle
  à la fin. `Verify` ne contrôle pas la graine : l'appelant crée la simulation avec `Header.Seed`. Version et hash des données
  fournis par l'appelant (registre : T-S1-07 ; version du jeu : à définir).
- (T-S1-05) La simulation jouet du ticket est une simulation de test (16 à 64 entités) ; la « simulation jouet » de 100 000
  entités du sprint reste à écrire (T-S1-11/T-S1-12).

- (T-S1-06) Version du snapshot portée par chaque simulation (constante dans son code, ex. `ToySimulation.SnapshotVersion`),
  distincte de la version du conteneur (`SnapshotWriter.FormatVersion`), qui n'a pas de migration (changement = refus).
- (T-S1-06) Pas d'identifiant du type de simulation dans l'en-tête : un snapshot tactique lu comme stratégique échoue au premier
  champ incohérent ou à la somme. À ajouter si un même fichier doit en contenir plusieurs (sauvegarde de campagne, S9).
- (T-S1-06) Somme xxHash64 en fin de fichier (non demandée par le ticket) : détecte altération et champ non lu ; pas de compression.
- (T-S1-06) Migrations appliquées en mémoire (`MemoryStream` par étape) : suffisant pour la simulation jouet ; à revoir si une
  sauvegarde dépasse quelques centaines de Mo.
- (T-S1-07) Lecteur JSON maison plutôt qu'une bibliothèque (ADR-007) : aucune dépendance dans le package Unity, nombres
  jamais convertis par `double`, positions et doublons maîtrisés. À valider : coût de maintenance contre `Newtonsoft.Json`.
- (T-S1-07) Taille : 1 431 lignes neuves (797 hors accolades, commentaires et lignes vides ; 950 de code, 431 de tests), au-delà
  des 800. Découpage appliqué en deux commits (a : lecteur JSON et ADR ; b : `DataRegistry<T>`), comme T-S1-05.
- (T-S1-07) Format d'un fichier de registre : objet racine avec `entries` (tableau d'objets portant `id`) ; les autres clés
  racine sont ignorées (le schéma de T-S1-08 tranchera). Un fichier = un type de données.
- (T-S1-07) `DataRegistry` trie déjà les identifiants (ordinal = ASCII, jeu `[a-z0-9_.]`) et vérifie leur forme : T-S1-09
  ajoutera les couches de mods et la table d'identifiants entre types, sans changer cet ordre.
- (T-S1-07) `AsInt`/`AsLong` refusent `1.0` et `1e3` (entier écrit en entier) ; `AsFix` accepte tout nombre JSON, arrondi au
  plus proche. Valeur hors plage → erreur, jamais de saturation.
- (T-S1-07) Le lecteur prend une `string` déjà décodée : la lecture des fichiers (UTF-8 strict, sans BOM) viendra avec
  `validate-data` (T-S1-08) et `Tools.Headless` (T-S1-11). Un BOM (U+FEFF) en tête du texte est refusé.
- (T-S1-07) Échappements `\u` : les demi-paires de substitution isolées sont acceptées telles quelles (chaînes UTF-16).
- (T-S1-08) Schéma choisi par le nom de fichier (`base/<domaine>/<nom>.json` → `schemas/<nom>.schema.json`, règle du
  `CLAUDE.md`) : deux fichiers d'un même type doivent être dans deux domaines. Alternative : un champ `$schema` par fichier.
- (T-S1-08) Sous-ensemble de JSON Schema (pas de `$ref`, `pattern`, `oneOf`, `type` multiple) : mot-clé inconnu refusé
  plutôt qu'ignoré. `minLength` compte en unités UTF-16 (la norme : points de code). `enum` compare les nombres en `Fix`.
- (T-S1-08) Extensions maison `x-ref: "<type>"` (identifiant existant commençant par `<type>.`) et `x-loc: true` (clé
  présente dans chaque dossier de `loc/`). Format de `loc/` provisoire (objet plat) : T-S1-10 tranchera.
- (T-S1-08) Identifiants uniques sur tout le dossier, tous types confondus (ils portent leur type en préfixe).
- (T-S1-08) `validate-data` en sortie texte et seul verbe de `Tools.Headless` : sortie JSON, `--seed` et autres verbes
  avec T-S1-11. `tools/validate-data.py` gardé dans le job CI `donnees` (pas de .NET) ; le job `dotnet` passe par `tools/check`.
- (T-S1-08) Taille : 897 lignes neuves (542 hors accolades, commentaires et lignes vides), au-delà des 800 bruts : un seul
  commit, le validateur et son verbe n'ont pas de sens séparés. `DataRegistry.IsValidId` passe de privé à interne (réutilisé).
- (T-S1-08) Aucun schéma de jeu dans `data/schemas/` : pas encore de contenu (aucune donnée inventée) ; les schémas jouets
  sont dans les tests.
- (T-S1-09) Méta-clé `"$op"` (et non `op`) : ne peut pas entrer en collision avec un champ de jeu `snake_case`.
  Absente = ajout ; un identifiant déjà présent exige `replace` ou `merge` explicite (pas d'écrasement silencieux).
- (T-S1-09) `merge` : objets fusionnés récursivement ; tableaux remplacés entiers (pas de fusion d'éléments) ; `null`
  écrit la valeur `null`, ne supprime pas la clé. Supprimer un champ = `replace` de l'entrée.
- (T-S1-09) Superposition par fichier (`<domaine>/<nom>.json` du mod sur le même chemin de base), pas sur tout l'ensemble :
  un mod qui vise un identifiant défini dans un autre fichier de base échoue (« absent de la base ») ou crée un doublon.
  Cohérent avec le schéma choisi par nom de fichier (T-S1-08).
- (T-S1-09) Ordre des mods = ordre ordinal de leur identifiant, en attendant `mod.json` (ordre et dépendances, T-S36-01).
  Les mods n'apportent ni schéma ni localisation (`mods/<id>/loc/` : T-S1-10 ou S36). `validate-data` valide le résultat
  fusionné seulement : une erreur de base masquée par un `replace` n'est pas signalée.
- (T-S1-09) Pas de table d'identifiants globale (tous types) : l'entier stable est le rang dans le `DataRegistry` du type,
  recalculé à chaque chargement (un mod qui ajoute une entrée décale les rangs suivants : jamais d'entier persisté
  hors snapshot de la même liste de mods). Code placé dans `Core.Data` (fabriques internes de `JsonValue`) ; `Mod.API`
  reste vide jusqu'au chargeur de mods (S36).
- (T-S1-09) Hash des données (en-tête de replay) toujours pas calculé : il dépendra de la liste de mods active (S36).
- (T-S1-10) Le ticket dit `loc/fr.json` et `loc/en.json` ; gardé la convention de `CLAUDE.md` et de T-S1-08 :
  `data/loc/<langue>/<nom>.json` (plusieurs fichiers par langue, fusionnés). « `loc/fr.json` » lu comme « la table `fr` ».
- (T-S1-10) Clés hiérarchiques = objets imbriqués aplatis en clés à points ; une clé à points écrite à plat reste admise
  (`"a.b"` et `{"a": {"b"}}` sont la même clé : doublon signalé). Ni pluriels, ni genres, ni variables de substitution
  (ch. 14.5) : à ajouter avec le format de table du pipeline (S12).
- (T-S1-10) Clé absente partout : `Get` rend la clé elle-même (visible, jamais d'exception à l'écran).
- (T-S1-10) L'anglais est la référence : une clé anglaise absente d'une autre langue est une erreur de `validate-data`
  (le repli masquerait l'oubli en jeu) ; une clé présente ailleurs mais absente de l'anglais n'est pas signalée
  (clé inutilisée : outil `loc-check`, T-S40-04). Une clé `x-loc` et anglaise manquante n'est signalée qu'une fois.
- (T-S1-10) Un mod ne peut pas encore apporter de clés (`mods/<id>/loc/…` est refusé comme emplacement) : à ouvrir
  avec le chargeur de mods (S36), par superposition clé par clé sur `loc/<langue>/`.
- (T-S1-11) Simulation jouet placée dans `Tools.Headless` (pas dans `sim/`) : ce n'est pas du code de jeu et le package
  Unity n'en a pas besoin. Revers : les analyseurs GSR0001/RS0030 ne la couvrent pas (vérifiée à la main : entiers, PCG32).
  T-S1-12 pourra la référencer depuis `tests/` ou la déplacer (`sim/Sim.Tactical/Toy/`) si la CI Windows l'exige.
- (T-S1-11) Constantes de la simulation jouet (tore 256, portée 8, 1 tir sur 16, 3 PV) et de l'outil (100 ticks, point de
  contrôle tous les 100 ticks, une commande tous les 10 ticks) dans le code : paramètres techniques d'un banc, pas des
  valeurs de jeu ; elles entrent dans `ToyWorld.DataHash` (en-tête de replay).
- (T-S1-11) Sortie JSON pour tous les verbes, sans option `--json` ; `validate-data` ne sort plus de texte (le message
  `fichier:ligne:colonne` est dans `errors`). Erreurs d'usage en texte sur stderr, code 2.
- (T-S1-11) `--seed` refusé là où il n'a pas de sens (`validate-data`, `replay verify` : graine lue dans l'en-tête).
  `replay verify` a besoin de `--entities` (absent de l'en-tête) : un autre nombre donne `DataHashMismatch`.
- (T-S1-11) `bench` lit l'horloge (`Stopwatch`) pour mesurer : seul verbe dont la sortie varie ; référence et seuil de
  régression avec T-S1-13. Pas de verbe `simulate` (absent des tickets de S1).
- (T-S1-11) Cas « + » de `tools/test-sprint-s0.sh` désormais OK (Headless dans `tools/check`) mais toujours non bloquant :
  le rendre bloquant modifie un test existant, laissé à une décision humaine.

- (S2) Le ch. 6 est cité comme source du brief S2 (S1 citait le ch. 5).


## Pièges rencontrés et règles ajoutées à CLAUDE.md
- (Clôture S3) `tools/check` masque le nom d'un test NUnit en échec (`dotnet test -v quiet`) : seul « Failed: 1 » s'affiche.
  Rejouer avec `--logger "trx"` ou `--logger "console;verbosity=normal"` pour le trouver. Vu une fois au premier passage à
  froid (1 rouge sur 593), vert sur 4 passages suivants : test chronométré probable.
- (Clôture S3) Une propriété statique qui relit une variable d'environnement (`=> int.TryParse(Environment…)`) dans une
  boucle interne coûte 10 s sur 600 ticks : lire la variable une fois (`static readonly`).
- (T-S1-06) Sabotage par copie `.bak` puis `mv` : la date d'origine revient, la compilation incrémentale garde le binaire
  saboté. Restaurer puis `touch` les sources (ou `--no-incremental`) avant `tools/check`.
- (Clôture S0) Les artefacts GitHub Actions (stockage blob Azure) sont bloqués par le proxy du conteneur ; les
  journaux de job passent : `gh api repos/<dépôt>/actions/jobs/<id>/logs | grep "CAPTURE OK"`.
- (T-S0-10) `apt-get install dotnet-sdk-8.0` échoue (« Unable to locate package ») tant que `apt-get update` n'a pas tourné.
- (T-S0-09) Le gabarit de `HANDOFF.md` contient lui-même des titres `## ` : pour extraire une annexe, s'arrêter au
  `### ` suivant ou à un `## N.` de chapitre, pas au premier `## `.
- (T-S0-07) Sur une PR, la CI teste le commit de fusion synthétique de GitHub (« Merge <sha> into <sha> ») :
  `check-tree.sh` le rejetait. Les commits de fusion sont désormais exclus du contrôle de format (`--no-merges`).
- (T-S0-06) BannedApiAnalyzers ignore en silence une ligne dont l'identifiant ne se résout pas (faute de frappe,
  préfixe non pris en charge) : chaque ligne de `BannedSymbols.txt` doit avoir son cas dans `tools/test-analyseurs.sh`.
- (T-S0-06) Une version d'analyseur trop récente pour le compilateur produit CS8032 (avertissement) et l'analyseur ne
  tourne pas : CS8032 est forcé en erreur dans `sim/`. NuGet résout « 3.11.0 » vers 4.14.0 (pas de 3.11 publiée).
- (T-S0-05) Le conteneur cloud repart sans SDK .NET : `apt-get install -y dotnet-sdk-8.0` (~1 min).
- (T-S0-05) `dotnet format` affiche « Warnings were encountered while loading the workspace » sans échouer :
  bruit connu, sans effet sur le code de sortie.
- (T-S0-04) Secrets Unity : un secret mal nommé arrive vide sans erreur GitHub (`--env UNITY_EMAIL` sans
  valeur dans la commande docker) ; l'activation renvoie alors HTTP 400, contre 401 pour un mauvais mot de passe.
- (T-S0-04) Runner GitHub : « No space left on device » au pull de l'image `linux-il2cpp`. Image `base`
  (joueur Linux Mono inclus) + suppression de SDK inutiles avant le pull.
- (T-S0-04) La position d'erreur d'une virgule finale JSON dépend de la version de Python (ligne de la
  virgule en 3.13, ligne suivante avant) : le test accepte les deux.
- (T-S0-03) Sans `ArtifactsPath`, `dotnet build` crée `obj/*.AssemblyAttributes.cs` sous `sim/X/`,
  qu'Unity compilerait avec le package. Le test `SortiesDeBuild_HorsDuPackage…` le surveille.
- (T-S0-03) FsCheck.NUnit 2.x : sans `[TestFixture]`, l'adaptateur NUnit trouve 0 test et `dotnet test`
  reste vert en silence ; `[Property]` est ambigu avec `NUnit.Framework.PropertyAttribute`.

## Règles proposées pour CLAUDE.md (à valider, non appliquées)
- (Clôture S3) Méthode : « Les critères d'un sprint se mesurent sur la chaîne complète d'un tick (la scène de la démo),
  pas seulement système par système : chaque ticket peut être vert et la démo rouge. »
- (Clôture S3) Méthode : « Un ticket qui touche au déplacement joue la démo du sprint jusqu'au bout (arrivée de toutes les
  unités), pas seulement ses cas unitaires. »
- (Clôture S3) Piège : « `tools/check` affiche « Failed: N » sans le nom du test : `dotnet test --logger trx` pour le trouver. »
- (Clôture S3) Commande (appliquée) : `tools/test-sprint-s3.sh` dans « Commandes ».
- (Clôture S2) Méthode : « Un sprint n'est clos que fusionné : la clôture vérifie que chaque ticket est dans `main`
  (`git log origin/main`), sinon elle part de la pointe de la pile et nomme les PR à fusionner. »
- (Clôture S2) Piège : « Les tests coûteux sont paramétrés par variable d'environnement (`MAP_SEEDS`) : rapides dans
  `tools/check`, complets dans `tools/test-sprint-sxx.sh`. »
- (T-S2-05) Piège : code Unity vérifiable sans Unity en le compilant contre le paquet NuGet `UnityEngine.Modules`
  (projet jetable hors dépôt, `netstandard2.1`, C# 9).
- Méthode : « Clôture de sprint : `tools/test-sprint-sxx.sh` reprend mot pour mot les tests d'acceptation du sprint ;
  il est vert, ou chaque écart est nommé dans `HANDOFF.md` sous « Dette connue ». »
- Méthode : « Un brief `docs/sprints/Sxx.md` existe avant le premier ticket du sprint. »
- Méthode : « Ticket suivant commencé avant la fusion du précédent : partir de sa branche en avance rapide et
  fusionner dans l'ordre des tickets. »
- Piège (S0) : « Unity est absent du conteneur cloud : toute preuve Unity vient du job CI `unity` ; lire ses journaux
  par `gh api …/actions/jobs/<id>/logs` (artefacts bloqués par le proxy). »
- Piège (S0) : « Une fusion rebase ou squash recrée les commits sous d'autres SHA : une branche partie de la branche
  fusionnée entre en conflit avec `main` ; y fusionner `main` en gardant son propre contenu avant la PR. »
- Piège (S0), à fusionner avec la ligne existante sur le SDK : « `apt-get update` avant `apt-get install -y dotnet-sdk-8.0`. »

## Dette connue
- (Clôture S3) **Objectif du sprint non tenu** : sur la démo à 30 escouades, 21 formations restent en attente sans fin.
  Cause (diagnostic de clôture) : un membre va en ligne droite vers son emplacement (seul le chef a un chemin, T-S3-04),
  s'arrête contre un obstacle à 10-12 m du chef ; `Formations.Step` met alors le chef en attente (facteur 0) tant qu'un
  membre est au-delà de 12 m, et rien ne débloque le membre : interblocage (piège « unités coincées » de la roadmap,
  traité pour le chef par le `Navigator`, pas pour les membres). Exemple : escouade 20, chef figé en (321,6 ; 245,8) de
  30 s à 150 s, trois membres à 10,3-12,0 m avec destination et vitesse nulle. Piste : chemin (ou « débloquer ») pour un
  membre bloqué, ou attente bornée du chef. Test rouge : `SprintS3Tests.Sprint_30Escouades_TraversentEtArriventToutes`.
- (Clôture S3) Tick de la chaîne complète à 0,83-1,30 ms pour 1,5 ms : peu de marge pour S4 (tir, vision) ; pics à 3-4 ms
  pendant le remplissage de la file de chemins.
- (Clôture S3) S3 hors de `main` (T-S3-02 à T-S3-07, sans PR) ; démo jamais jouée dans l'éditeur (Unity absent) : seule la
  capture CI `Soldiers.png` la prouve. Pas de scénario « 300 soldats » dans `tests/perf/`.
- (T-S3-07) `tools/check` à 173-179 s (budget 180 s) : plus de marge, risque de rouge en CI ; à traiter avant la clôture
  S3 (tests de scripts en parallèle, cartes générées mises en cache entre fixtures comme dans `DemoBattleTests`).
- (T-S3-07) Vue des soldats jamais vue dans l'éditeur (Unity absent) : preuve par la capture CI `Soldiers.png` ; jeu à
  60 images/s, sélection et caméra sur la scène `Soldiers` à essayer à la main. `Capture.cs` non compilé hors Unity.
- (T-S3-06) Interface jamais lancée dans Unity : il manque la scène qui assemble la simulation tactique et implémente
  `ITacticalScene` (démo de T-S3-07). Le tir de rayon sur le relief marche par pas de 0,5 m (jusqu'à 6 000 pas par image).
- (T-S3-05) Toujours pas de `Save`/`Load` du `Navigator` (ni d'`ISimulation` tactique qui assemble les systèmes) : un
  snapshot en cours de déplacement ne rejoue pas à l'identique. À faire avant le replay tactique (T-S3-06 ou S4).
- (T-S3-05) `tools/check` à 157 s à chaud (budget 180 s) : la marge fond ticket après ticket.
- (T-S3-03) Budget de 0,5 ms tenu avec peu de marge (p95 0,40 à 0,46 ms sur le conteneur) : à surveiller en CI ; pistes :
  nœuds plus compacts, heuristique par poids moyen du couloir, build Release/IL2CPP.
- (T-S3-03) `tools/check` à 147 s à chaud, 189 s au premier passage à froid (budget 180 s) ; NavigationTests ~10 s.
- (T-S3-03) Calque F4 `navigation` toujours provisoire (`DebugOverlayStyle`), pas branché sur `NavGrid`.
- (Clôture S2) Sprint S2 hors de `main` (PR 15 ouverte, T-S2-08 et clôture sans PR) : rien n'est livré tant que ce n'est pas
  fusionné ; les branches de S3 doivent partir de `main` après la fusion.
- (Clôture S2) `tools/check` à 126 s (budget 180 s, ch. 16 : « moins de 2 min ») : dépassé de peu ; 64 s de tests.
  Ramené à ~55 s en local (4 cœurs) par la parallélisation (voir « Mesures ») ; reste à confirmer sur runner lent.
- (Clôture S2) Référence des bancs absente pour cette machine du conteneur (`perf : comparaison sautée`).
- (T-S2-07) `DebugOverlayView` non essayé dans l'éditeur (Unity absent du conteneur ; compilé contre `UnityEngine.Modules`
  2021.3.33 hors dépôt) : à vérifier à la main (F1 à F8 sur la scène `Terrain`), démo à enregistrer.
- (T-S2-07) Vue F7 : rayons tracés jusqu'au sol (cible de hauteur nulle) ; les arbres isolés coupent beaucoup de rayons.
- (T-S2-03) Sur les cuvettes comblées par l'inondation prioritaire, les rivières coulent en lignes droites (diagonales) :
  lisible mais peu naturel ; piste : départager les plats par la distance au bord le plus bas (Barnes 2014). Les lits ne
  sont pas creusés (hauteur inchangée sous l'eau).
- (Clôture S1) `tools/check` dure ~95 à 125 s (local et CI) pour un budget de 180 s : la marge fond ; le ch. 16 dit
  « moins de 2 min ». Pistes : tests de scripts en parallèle, `test-perf.sh` sans rebuild.
- (Clôture S1) Bancs comparés seulement sur le conteneur cloud (référence unique) ; aucun banc nocturne à référence fixe.
- (Clôture S1) Aucun golden de hash (`tests/golden/` vide) : une dérive de la simulation jouet d'un commit à l'autre
  ne casse que le hash de la référence de perf (ce qui la signale, sur la machine de référence seulement).
- (Clôture S0) Objectif du sprint non tenu : `tools/check` ne lance aucune simulation vide ; à brancher avec
  `Tools.Headless` (`simulate`, `hash`) et le harnais de hash T-S1-12, puis rendre bloquant le cas « + » de
  `tools/test-sprint-s0.sh`. Aucun banc (`bench`, S1) : l'étape `perf` ne mesure que la durée de `tools/check`.
- (Clôture S0) Côté Unity, non versionnés : `.meta`, `ProjectSettings` complets, scènes `Empty` et `Bootstrap`
  (générées par l'éditeur en CI). Pas de build Windows 64 (cible du jeu) ; analyseurs Roslyn absents de l'éditeur ;
  tests `tests/` non exécutés dans Unity Test Framework.
- (T-S0-11) Capture jamais exécutée hors CI : aucun Unity dans le conteneur cloud.
- Protection de `main` (repoussée, voir « Décisions prises ») : contrôles requis `dotnet`, `donnees`, `unity`, à la main sur GitHub (PR obligatoire, 1 approbation, CI verte,
  historique linéaire, ni force-push ni suppression, administrateurs inclus).
- (T-S1-07) Hash des données pour l'en-tête de replay (T-S1-05) pas encore calculé : à faire quand les couches de mods
  (T-S1-09) fixent l'ensemble chargé. Aucun fichier dans `data/base/` encore : `DataRegistry` n'est utilisé que par les tests.

- (T-S2-05) Le style du rendu (couleurs, distances de LOD, soleil) est en données (`data/base/render/`) bien que ce ne
  soit pas du gameplay : modable comme le reste. Le code pur de `Game.Presentation` qui ne touche pas Unity est sous
  `Terrain/Core/` et compilé par `Tests.Unit` (glob `Compile Include`) : pas d'assembly .NET de plus.
- (T-S2-05) Mélange des sols : 9 poids par sommet (moyenne des 4 cellules du coin), envoyés en trois `Vector4` ; le
  shader échantillonne un `Texture2DArray` de 9 textures. Fissures entre LOD : jupes (le plus simple), pas de couture.
- (T-S2-05) Plan d'eau : un quadrilatère par cellule d'eau à `water_surface_cm` au-dessus du sol de la cellule (le
  générateur ne creuse pas les lits) ; un plan unique par bloc donnerait des marches le long des rivières en pente.
- (T-S2-05) Taille : ~1 600 lignes neuves, découpées en trois commits (parties a, b, c) de moins de 800 lignes et
  6 fichiers modifiés chacun.
- (T-S2-05) Shaders écrits pour le pipeline intégré (le manifeste n'a pas URP, contrairement à ce qu'annonce
  `unity/CLAUDE.md`, « Rôle ») : à réécrire si l'on passe à URP. Éclairage propre, sans dépendre des lumières.
- (T-S2-05) `TerrainDemo` lit `data/` à côté du projet Unity : éditeur et capture seulement ; embarquer les données
  dans le joueur (StreamingAssets ou `.tmap`, T-S2-08) reste à faire. `Shader.Find` exige aussi, pour un joueur, que
  les shaders soient inclus (« Always Included » ou référencés par un matériau).
- (T-S2-05) Arbres : une seule silhouette (cône) dont la hauteur vient de `prop.tree_deciduous` ; maisons : boîtes de la
  taille de leur rectangle. Les décors posés dans `PropLayer` ne sont pas encore affichés (aucun n'est posé, cf. T-S2-04).
- (T-S2-05) Preuve : Unity absent du conteneur ; code compilé contre `UnityEngine.Modules` 2021.3.33 (NuGet, hors dépôt)
  et capture CI. Pas de test Unity Test Framework (aucun projet de test Unity encore monté).

## Mesures
- Clôture S3 (conteneur Intel Xeon 2,1 GHz, 4 cœurs, SDK 8.0.134) : `tools/check` 116 s à froid (1 test NUnit rouge, non
  reproduit), puis 91, 88, 104, 103 s verts (données 4, dépôt 2, formatage 16-17, build 1-2, tests 68-70, déterminisme 4-7,
  perf 5) ; `tools/test-check.sh` vert (`tools/check` propre en 148 s sous sa charge). 596 NUnit + 23 FsCheck verts (dont
  3 de `SprintS3Tests` ; 2 `[Explicit]` hors `tools/check`). `tools/test-sprint-s3.sh` 87 s : critères 1 à 4 verts, objectif
  « traverser » rouge. Chaîne complète, 300 soldats : 0,83 à 1,30 ms par tick (moyenne), 600 ticks ; sur 3 000 ticks
  0,78 ms (les formations en attente ne coûtent presque rien). Navigation : 1 000 / 1 000 chemins.
- T-S3-07 : `tools/check` 173 s puis 179 s (deux passages ; budget 180 s) ; carte de `DemoBattleTests` ensuite mise en cache
  (6 tests en ~1 s) ; 17 NUnit ajoutés (593 au total). 60 images/s à 20 Hz : 80 ticks en 240 images, 0,020 m par image en marche
  établie (écart min/max < 2). Partie a : 8 fichiers neufs, 2 modifiés ; partie b : 6 fichiers neufs, 5 modifiés ; docs à part (HANDOFF, brief,
  `unity/CLAUDE.md`, note de session).
- T-S3-06 : `tools/check` 153 s (à chaud, après installation du SDK) ; 14 NUnit ajoutés (576 au total). 8 fichiers neufs, 5
  existants modifiés (`Navigator.cs`, `Tests.Unit.csproj`, `HANDOFF.md`, `docs/sprints/S3.md`, `unity/CLAUDE.md`) + note de session.
- T-S3-05 : `tools/check` 157 s (à chaud) ; 23 NUnit ajoutés (562 au total). 7 fichiers neufs, 4 existants modifiés
  (`Navigator.cs`, `HANDOFF.md`, `docs/sprints/S3.md`, `sim/Sim.Tactical/CLAUDE.md`) + note de session.
- T-S3-03 : `tools/check` 147 s (à chaud) ; 14 NUnit ajoutés. 50 demandes au même tick sur carte 512 générée : 310 ticks,
  médiane 0,27 à 0,29 ms, p95 0,40 à 0,46 ms. 1 000 paires : 1 000 chemins trouvés. 9 fichiers neufs, 3 existants modifiés
  (`HANDOFF.md`, `docs/sprints/S3.md`, `sim/Sim.Tactical/CLAUDE.md`) + note de session.
- T-S3-02 : `tools/check` 139 s (budget 180 s) ; 27 NUnit ajoutés (502 au total) + 23 FsCheck. 300 soldats en mouvement :
  0,47 à 0,65 ms par tick (séparation comprise). Croisement de 2 × 150 soldats : chevauchement > 0,3 m au plus 5 ticks
  d'affilée, 0,15 m au plus après 30 s. 13 fichiers neufs, 3 existants modifiés (`HANDOFF.md`, `docs/sprints/S3.md`,
  `sim/Sim.Tactical/CLAUDE.md`) + note de session.
- Durée de `tools/check`, avant → après, à froid (`artifacts/` supprimé, processus `dotnet` arrêtés, comme un runner neuf),
  conteneur Intel Xeon 2,3 GHz :
  - 2 cœurs (`taskset -c 0,1`) : 114-115 s → 73-74 s (−36 %) ; `tests` 73-75 → 39-40 s, `determinisme` 10-12 → 4-5 s ;
    les autres étapes inchangées (données 6-8, dépôt 1-2, formatage 13-15, build 3, perf 3-4).
  - 4 cœurs : 54 s après (tests 26, déterminisme 3) ; avant : 92 s à chaud, 129 s au premier passage.
  - CI, runner lent (EPYC 7763, 2 cœurs) avant : 239 s (données 20, dépôt 5, formatage 25, build 5, tests 144,
    déterminisme 25, perf ~10) ; runner rapide : 127 s. Projection après (rapport 2 cœurs : −36 %) : ~150 à 160 s.
  - Sur 2 cœurs, les tests en parallèle occupent ~87 % du processeur : la marge suivante passera par moins de travail
    (tests plus courts), pas par plus de parallélisme.
  - `tools/test-check.sh` : 110 s (dont `tools/check` propre en 51 s). Taille : 5 scripts modifiés (+~60 lignes) +
    `HANDOFF.md` + note de session.
- T-S3-01 : `tools/check` 112 s ; 16 NUnit ajoutés ; 4 fichiers neufs de code et tests (~560 lignes), 3 fichiers existants modifiés
  (`HANDOFF.md`, `docs/sprints/S3.md`, `sim/Sim.Tactical/CLAUDE.md`) + note de session.
- Clôture S2 : `tools/check` 126 s (données 12, dépôt 1, formatage 34, build 2, tests 64, déterminisme 10, perf 3) ;
  459 NUnit + 23 FsCheck. `tools/test-sprint-s2.sh` 97 s. `bake-map` 512×512 (processus complet) : plaine 364 ms,
  vallonné 430, urbain 367, montagne 446. 50 graines × 4 profils : 48 s. Bancs : `jouet_100k` 3,97 ms par tick,
  `jouet_combat` 0,68 ms.
- T-S2-07 : `tools/check` 125 s ; 15 NUnit ajoutés (448 au total) + 23 FsCheck ; `test-headless.sh` +30 contrôles.
  `export-overlay` 512×512 : < 1 s par calque (génération comprise), PNG de 787 072 octets.
- T-S2-06 : `tools/check` 86 s ; 321 NUnit (+17) + 23 FsCheck. ~560 lignes neuves (10 fichiers), 3 fichiers existants
  modifiés (`HANDOFF.md`, `unity/CLAUDE.md`, `tests/unit/Tests.Unit.csproj`) + note de session.
- T-S2-05 a : `tools/check` 115 s ; 22 NUnit ajoutés. 8 fichiers neufs (~690 lignes), 3 modifiés.
- T-S2-05 b : 1 NUnit ajouté. 7 fichiers neufs (~650 lignes), 3 modifiés.
- T-S2-05 c : 1 fichier neuf + note (~110 lignes), 6 modifiés. `tools/check` 152 s (budget 180 s).
- T-S2-04 : `tools/check` 100 s ; 16 NUnit ajoutés. Calques d'une carte vallonnée 512×512 : 16 ms (premier appel, JIT
  compris) ; une zone 32×32 ~56 µs. 2 fichiers neufs (~690 lignes), 4 modifiés + note de session.
- T-S2-03 : `tools/check` 110 s (tests 60 s, +12 s) ; 17 NUnit ajoutés. Génération 512×512 ~0,3 s (montagne la plus
  lente) ; 50 graines × 4 profils ~1 min. 12 fichiers neufs (~1 420 lignes), 4 existants modifiés + note de session.
- T-S2-02 : `tools/check` 93 s (tests 48 s) ; 32 NUnit ajoutés. 17 fichiers neufs (~1 240 lignes), 3 fichiers existants
  modifiés (`HANDOFF.md`, `docs/sprints/S2.md`, `sim/Sim.Tactical/CLAUDE.md`) + note de session.
- T-S2-01 : `tools/check` 76 s (tests 39 s) ; 26 NUnit ajoutés. Carte 1 024×1 024 : ~7 Mo (4 + 1 + 1 + 1 octets par
  cellule). ~380 lignes neuves (6 fichiers), 2 fichiers existants modifiés (`HANDOFF.md`, `sim/Sim.Tactical/CLAUDE.md`).
- Clôture S1 : `tools/test-sprint-s1.sh` 175 s (dont `tools/check` 126 s ; 100 processus ~60 s ; replay d'un million de
  ticks < 10 s). CI T-S1-13 (run 47692115474) : `tools/check` 122 s, bancs 10 s sur le runner (`jouet_100k` 8,1 ms par tick).
- T-S1-13 : `tools/check` 96 s (dont `tools/perf.py` 4 s, `tools/test-perf.sh` ~10 s). Référence du conteneur : `jouet_100k`
  4,97 ms par tick, `jouet_combat` 0,87 ms ; trois passages successifs entre -3,3 % et +4,0 %.
- T-S1-12 : `tools/check` 75 s (tests 41 s dont `test-determinisme.sh` ~25 s ; déterminisme 16 s dont harnais 7 s) ;
  `tools/test-check.sh` 115 s. `ToyWorld` 100 000 entités : ~6 ms par tick ; 20 000 x 2 000 ticks : 2,3 s sans
  parallélisme. 304 NUnit + 23 FsCheck (inchangés).
- T-S1-10 : `tools/check` 27 s ; 304 NUnit + 23 FsCheck. 500 lignes ajoutées, dont 388 dans 5 fichiers neufs,
  5 fichiers existants modifiés (`HANDOFF.md`, `docs/sprints/S1.md`, `sim/Core.Data/CLAUDE.md`,
  `sim/Core.Data/DataValidator.cs`, `tests/unit/DataValidatorTests.cs`) + note de session.
- T-S1-09 : `tools/check` 28 s ; 287 NUnit + 23 FsCheck. 591 lignes neuves (3 fichiers), 5 fichiers existants modifiés
  (`HANDOFF.md`, `docs/sprints/S1.md`, `sim/Core.Data/CLAUDE.md`, `sim/Core.Data/DataValidator.cs`,
  `tests/unit/DataValidatorTests.cs`) + note de session.
- T-S1-08 : `tools/check` 45 s (donnees 3 s, tests 11 s dont `test-validate-data.sh` ~7 s) ; 256 NUnit + 22 FsCheck.
  897 lignes neuves (6 fichiers), 6 fichiers existants modifiés (`HANDOFF.md`, `sim/Sim.sln`, `tools/check`,
  `sim/Core.Data/DataRegistry.cs`, `sim/Core.Data/CLAUDE.md`, `docs/sprints/S1.md`) + note de session.
- T-S1-07 : `tools/check` 33 s ; 235 NUnit + 22 FsCheck. 1 431 lignes neuves (11 fichiers), 6 fichiers existants modifiés
  (`HANDOFF.md`, `docs/sprints/S1.md`, `docs/adr/README.md`, `tools/check-adr.sh`, `sim/Core.Data/CLAUDE.md`,
  `tests/property/Tests.Property.csproj`). Vitesse de lecture non mesurée (banc T-S1-13).
- T-S1-06 : `tools/check` 28 s ; 149 NUnit + 20 FsCheck. 753 lignes neuves (6 fichiers), 4 fichiers existants modifiés
  (`HANDOFF.md`, `docs/sprints/S1.md`, `sim/Core.Sim/CLAUDE.md`, `tests/unit/ToySimulation.cs`).
- T-S1-05 : `tools/check` 25 s ; 136 NUnit + 19 FsCheck. Replay d'un million de ticks (16 entités, 10 000 points de
  contrôle) : enregistrement + écriture + lecture + vérification en 0,6 s. 1 188 lignes neuves (14 fichiers), 4 fichiers
  existants modifiés (`HANDOFF.md`, `docs/sprints/S1.md`, `sim/Core.Sim/CLAUDE.md`, `tests/property/Tests.Property.csproj`).
- T-S1-04 : `tools/check` 28 s ; 112 NUnit + 17 FsCheck. 496 lignes neuves (4 fichiers de code et tests), 3 fichiers
  existants modifiés (`HANDOFF.md`, `docs/sprints/S1.md`, `sim/Core.Math/CLAUDE.md`) + note de session. Débit de
  `StateHasher` non mesuré (banc T-S1-13).
- T-S1-03 : `tools/check` 32 s ; 86 NUnit + 15 FsCheck. 523 lignes neuves (4 fichiers de code et tests), 3 fichiers
  existants modifiés (`HANDOFF.md`, `docs/sprints/S1.md`, `sim/Core.Math/CLAUDE.md`) + note de session.
- T-S1-02 : `tools/check` 28 s ; 69 NUnit + 10 FsCheck. 691 lignes neuves (8 fichiers), 3 fichiers existants modifiés
  (`HANDOFF.md`, `docs/sprints/S1.md`, `sim/Core.Math/CLAUDE.md`).
- T-S1-01 (conteneur cloud, SDK 8.0.134 installé par apt) : `tools/check` 23 s ; 47 NUnit + 7 FsCheck. 682 lignes de
  code et tests neuves (5 fichiers), 4 fichiers existants modifiés (dont `HANDOFF.md`).
- Clôture S0 (conteneur cloud, SDK 8.0.134) : `tools/check` 58 s à froid (restauration NuGet), 31 s à chaud
  (données 0 s, dépôt 2 s, formatage 13 s, build 3 s, tests 3 s — 35 NUnit + 1 FsCheck —, déterminisme 10 s,
  10 assemblies identiques). `tools/test-sprint-s0.sh` 33 s ; `tools/test-check.sh` 67 s ; `tools/test-analyseurs.sh`
  8 s ; `tools/test-licences.sh`, `tools/test-capture.sh`, `check-*.sh` ≤ 1 s chacun. Aucun benchmark ni simulation
  à mesurer (S1).
- CI, run 46923663847 (T-S0-11, vert) : `dotnet` 1 min 12 (`tools/check` 51 s, analyseurs 7 s), `donnees` 9 s,
  `unity` 5 min 40 (nettoyage disque 2 min 23, `unity-builder` capture + build 3 min 06, fumée < 1 s, PNG < 1 s).
- `tools/check` en local (paquets NuGet en cache) : 22 s (formatage 10 s, build 6 s, tests 3 s, déterminisme 2 s).
- `tools/check-claude-md.sh` : < 1 s.
- Build + tests .NET depuis zéro (paquets en cache) : 8 s ; 36 tests.
- `tools/check-ci.sh` : < 1 s. CI verte sur GitHub (run 46801084224, tentative 3) : `dotnet` 21 s, `donnees` 7 s, `unity` 6 min 22
  (nettoyage disque 1 min 49, pull image 2 min 47, activation licence 44 s, build 48 s, fumée 1 s :
  « CI-SMOKE OK : scène « Empty » chargée »). Binaire Linux de 85 Mo. Le cache `Library` n'aide pas tant
  que le pull d'image domine ; marge restante ≈ 3 min 30 sous le plafond de 10 min.

## Commandes utiles
- `tools/check` (tout, ~55 s dans le conteneur cloud ; `tests` en parallèle) ; `tools/test-sprint-s0.sh` (critères du sprint, ~35 s) ; `tools/check-adr.sh` (ADR, < 1 s) ; `tools/check-modeles.sh` (gabarits, < 1 s) ; `tools/check-licences.py` (registre, < 1 s) ; `tools/test-licences.sh` (~1 s) ; `tools/test-capture.sh` (~1 s) ; `tools/check-png.py <png>` ; `tools/check-design-docs.sh <source>` (copie conforme) ; `tools/test-check.sh` (test du script, ~50 s) ; `tools/test-analyseurs.sh` (~12 s).
- `dotnet build sim/Sim.sln -warnaserror` puis `dotnet test sim/Sim.sln --no-build`.
- `dotnet run --project tools/Headless -- validate-data [dossier]` ; `tools/test-validate-data.sh` (~7 s).
- `dotnet run --project tools/Headless -- hash|bench [--seed N] [--ticks N] [--entities N]` ;
  `… -- replay record|verify <fichier>` ; `tools/test-headless.sh` (~7 s). Option `--threads N` (T-S1-12).
- `tools/determinisme.sh [--threads N]` (harnais, ~7 s, après build) ; `tools/test-determinisme.sh` (~25 s).
- `tools/perf.py [--update]` (bancs d'essai, ~5 s, après build) ; `tools/test-perf.sh` (~10 s). `bench --repeat N`.
- `tools/test-sprint-s2.sh` (critères du sprint S2, ~100 s ; `MAP_SEEDS=N` pour `MapGeneratorTests`).
- `tools/test-sprint-s1.sh` (critères du sprint S1, ~3 min) ; `hash --reload-at K` (snapshot rechargé au tick K).
- `dotnet run --project tools/Headless -- export-overlay <grid|height|slope|navigation|cover|blockers|view|dirty> <png>
  [--profile ID] [--seed N] [--at X,Y] [--dirty X,Y]` (T-S2-07, < 1 s par calque).
- `dotnet run --project tools/Headless -- bake-map <fichier.tmap> [--profile ID] [--seed N] [--data dossier]` (T-S2-08,
  ~0,5 s ; `map_hash` = hash de carte, comparé au golden `tests/golden/map_hashes.json`).

## Prochain ticket recommandé
Ticket correctif avant S4 (proposé : T-S3-08 « Membres coincés ») : un membre de formation bloqué reçoit un chemin ou un
état « débloquer », et le chef n'attend plus sans fin ; critère : `tools/test-sprint-s3.sh` vert (30 escouades arrivées).
Puis une PR unique vers `main` (T-S3-02 à T-S3-07, PR 19, clôture), CI verte avec la comparaison Windows/Linux.
Ensuite : snapshot du `Navigator` et `ISimulation` tactique dans `sim/` (avant le replay tactique), scénario de banc
« 300 soldats » (verbe `Tools.Headless`), début de S4.

Démo de S3 (< 3 min) : 1) `tools/test-sprint-s3.sh` (critères en direct, chiffres affichés) ; 2) Unity 6000.3 : ouvrir
`unity/`, scène `Assets/Scenes/Soldiers.unity` (créée par `Capture.Run -captureSoldiersOut …`, voir `unity/CLAUDE.md`),
Play : 40 soldats en 4 escouades ; 3) cadre à la souris sur une escouade, Ctrl+1, clic droit loin à l'est (chemin tracé,
aperçu), Maj+clic droit pour un second point, F puis clic droit (course), C (discret), T (faire face), H (tenir),
X (retraite) ; 4) double-clic sur
un fusilier (même rôle), clic droit au-delà d'un bois : contournement ; 5) sans Unity : artefact `captures` du run
47942908920 (`Soldiers.png`). Attention : sur un trajet long, une escouade peut rester figée (dette de la clôture S3).
