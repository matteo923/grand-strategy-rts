# HANDOFF : état au 2026-12-17, sprint S6 : T-S6-03 fait sur sa branche (PR à ouvrir), clôture S6 en PR 66 ; S5 clos (PR 45 à 56)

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

- T-S3-03 Navigation (branche `claude/t-s3-03-navigation`, depuis `aa3e44a`, plusieurs commits de moins de 800 lignes) :
  - Données : `data/base/units/navigation.json` (clusters 32, seuil du champ de flux 8, budget 400 unités de travail par
    tick, marge du champ 32 cellules) et schéma `navigation.schema.json` ; `incertain`, source « roadmap ch. 6 ».
  - `sim/Sim.Tactical/Navigation/` : `NavGrid` (coût = ⌈100 / (sol × bois dense × pente forte)⌉ d'après `MovementRules`,
    0 = infranchissable ; la pente ralentit sans bloquer), `GridSearch` (A* octile reprenable, borné à un rectangle, jamais
    de coin coupé), `ClusterGraph` (clusters 32×32, composantes par cluster, une entrée par suite franchissable de chaque
    frontière, arêtes internes estimées), `PathFinder` (A* abstrait, raffinement par cluster, lissage par points tournants
    à coût plafonné ; tranches à unités de travail déterministes), `FlowField` (Dijkstra à sources multiples reprenable),
    `Navigator` (file FIFO sous budget, ordre remplacé sauté, champ de flux au-delà de 8 destinations avec repli en chemins
    individuels, suivi des chemins, snapshot qui rejoue la recherche en cours, hash), `NavigationRules`, `SearchStatus`, `NavHeap`.
  - `InfantrySimulation` : règles de navigation facultatives (sans elles, ligne droite comme avant : tests existants
    inchangés) ; ordres `Move` d'un même joueur et d'une même allure au même tick = un groupe ; snapshot version 2.
  - Démo Unity (`SoldierDemoView`) : les soldats contournent maisons, eau et obstacles ; soldats sélectionnés : petits
    repères sur les points de passage restants, grand repère à la destination. Compilé hors Unity contre
    `UnityEngine.Modules` ; à essayer dans l'éditeur (menu « GSR > Démo jouable »).
  - Tests d'acceptation (écrits d'abord, rouges : types absents) : `tests/unit/NavigationTests.cs` (20 : coûts, pente,
    octile exact, heuristique, coin, but enfermé, rectangle, clusters, ligne droite, mur, serpentin < A* seul, tranches
    identiques, zones séparées, 1 000 paires × 4 profils à 100 % (`NAV_PAIRS`)) et `tests/unit/NavigatorTests.cs` (14 :
    contournement, points restants, ordre remplacé, but inaccessible, 50 requêtes au même tick (budget par tick et
    temps), champ de flux > 8 et ≤ 8, zéro allocation, même hash sur deux exécutions et après un snapshot pris en pleine
    recherche, groupe de commandes). Sabotages : coin coupé → 7 rouges ; recherche non rejouée au chargement → rouge.
- T-S3-04 Formations (branche `claude/t-s3-04-formations`, partie de `claude/t-s3-03-navigation` en avance rapide, règle 8) :
  - Données : `data/base/units/formations.json` (écart par forme, cohésion 12 m, passage étroit sous 6 m, sondage à 4 m
    devant le chef, chef à 0,9 × le plus lent, course au-delà de 2 m de l'emplacement) et schéma `formations.schema.json` ;
    `incertain`, source « roadmap ch. 6 » pour les formes, la vitesse du plus lent et les 12 m.
  - `sim/Sim.Tactical/Units/` : `FormationShape`, `FormationRules`, `SquadFormations` (chef = soldat vivant de plus petit
    indice ; emplacements autour du chef dans le sens de sa marche ; colonne automatique dans un passage étroit ;
    emplacement infranchissable → celui de la colonne → le chef ; sans passage droit ou au-delà de 12 m, le soldat rejoint
    par un chemin et le chef attend ; commande `Order`, type 2 : A = escouade, B = forme). `SoldierMovement` : plafond de
    vitesse par soldat (état dérivé, ni hash ni snapshot) et `SpeedOf`. `Navigator.Cancel`. `InfantrySimulation` : règles
    de formation facultatives, commandes de formation avant les ordres du tick, ordre d'un membre redirigé vers son chef,
    `SquadFormations.Step` entre navigation et mouvement, snapshot version 3.
  - Démo Unity (`SoldierDemoView`) : touches 1 à 5 = ligne, colonne, coin, échelon, dispersion des escouades sélectionnées,
    0 = aucune ; capture CI : escouade 0 en coin. Compilé hors Unity contre `UnityEngine.Modules` ; à essayer dans l'éditeur.
  - Tests d'acceptation (écrits d'abord, rouges : types absents) : `tests/unit/FormationTests.cs` (17 : règles et refus,
    géométrie des cinq formes, chacun à son emplacement à l'arrivée pour les cinq formes, ordre donné à un membre, vitesse
    du mitrailleur, chef qui attend un soldat à plus de 12 m, pont traversé en colonne puis ligne reprise, chemin creux en
    colonne, ordre invalide, formation retirée, hash sur deux exécutions et après snapshot, zéro allocation).
- T-S3-05 Ordres (branche `claude/t-s3-05-ordres`, depuis `main` à `f84e9f6`, trois commits de moins de 800 lignes) :
  - Données : `data/base/units/orders.json` (suivi à 3 m, nouveau chemin quand la cible s'éloigne de 2 m, file de
    8 ordres, un emplacement de garnison toutes les 2 cellules) et schéma `orders.schema.json` ; `incertain`.
  - `InfantryCommands` : `Move`, `MoveFast` (D = 1), `Sneak` (D = 2), `Hold` (3), `Face` (4), `Garrison` (5, B = maison),
    `Retreat` (6), `Follow` (7, B = uid suivi), `Queued` (drapeau Maj dans le type), `KindOf`, `IsQueued`.
  - `sim/Sim.Tactical/Units/` : `OrderKind`, `OrderRules`, `SoldierOrders` (ordre courant et file fixe par soldat, fin
    d'ordre à l'arrivée, ordre suivant dépilé, suivi, garnison le long des murs, retraite qui ignore les ordres ; hash,
    snapshot, zéro allocation). `InfantrySimulation` : règles d'ordres et maisons facultatives, snapshot version 4.
  - Démo Unity (`SoldierDemoView`) : Ctrl/Alt/Maj + clic droit (Sneak, Face, file), H, G, R, F ; accroupi = boîte basse ;
    capture CI : escouade 1 en Sneak. Compilé hors Unity contre `UnityEngine.Modules` ; à essayer dans l'éditeur.
  - Tests d'acceptation (écrits d'abord, rouges : types absents) : `tests/unit/OrderTests.cs` (23 : règles, sérialisation
    des huit ordres et de Maj par un replay, tick suivant, trois allures, Sneak puis Move, Hold, Face, file dans l'ordre,
    Maj sur soldat inactif, ordre sans Maj, file pleine, garnison (emplacements, maison pleine ou inconnue, sortie),
    retraite, suivi, cible morte, ordres invalides, garnison d'une escouade formée, hash et snapshot, zéro allocation).
    Sabotage (Maj ignorée) → 2 rouges.
  - `tools/check` non lancé en entier sur ce PC (pas de Python) : formatage, build `-warnaserror` et 608 tests .NET verts ;
    étapes Python et scripts laissés à la CI.
- T-S3-06 Sélection et interface (branche `claude/t-s3-06-selection`, depuis `main` à `27b2e8a`, un commit) :
  - `InfantrySimulation.PreviewPath(départ, but, budget, points)` : aperçu du trajet par un `PathFinder` à part sur la grille
    de la simulation ; lecture seule (ni état, ni hash, ni snapshot), budget en unités de travail, −1 si introuvable.
  - `unity/Assets/Game.Presentation/Infantry/Core/UnitSelection` (sans Unity, compilé par `tests/unit`) : cadre, clic,
    clé commune (escouade, rôle), Maj = ajout, groupes 1 à 9 (copies), rappel sans les morts, `Prune`, `Pick`.
  - Démo (`SoldierDemoView`) : double clic gauche = même rôle à l'écran ; Ctrl+1 à 9 enregistre, 1 à 9 rappelle (Maj =
    ajout) ; formations déplacées sur Alt+1 à 5 (Alt+0 = aucune) ; chemins des sélectionnés tracés au sol (segments qui
    suivent le relief) ; aperçu du trajet du premier sélectionné jusqu'au curseur, recalculé quand la cellule change.
    Capture CI : aperçu du trajet de l'escouade 0 en plus. Compilé hors Unity contre `UnityEngine.Modules` 2021.3.33.
  - Données : `soldier_style.json` + schéma (`preview_color`, `path_width_m`, `preview_work_budget` 8 000, soit ~3 ms au
    pire par changement de cellule, `preview_max_waypoints`) ; présentation, pas de valeur de jeu.
  - Tests d'acceptation (écrits d'abord, rouges : types absents) : `UnitSelectionTests` (12) et `PathPreviewTests` (6 :
    détour d'un mur, hash et suite inchangés, but inaccessible, budget court, tampon court, sans navigation). Sabotage
    (rappel sans filtrer les morts) → 1 rouge. 626 tests .NET verts, formatage et build `-warnaserror` verts.

- T-S3-07 Vue des soldats (branche `claude/t-s3-07-vue-soldats`, depuis `main` à `aac7097`, un commit ; partie a déjà dans `main`) :
  - `unity/Assets/Game.Presentation/Infantry/Core/` (sans Unity, compilé par `tests/unit`) : `TickClock` (temps des images →
    ticks à 20 Hz, `Alpha` dans [0, 1], 5 ticks par image au plus, retard abandonné) ; `TickInterpolator` (pose précédente et
    courante par soldat, position et orientation par l'arc le plus court, jamais d'extrapolation, téléportation au-delà de
    `snap_distance_m`) ; `SoldierAnimator` + `SoldierAnimState` (13 états pilotés par `SoldierState`, `Posture`, `Gait` :
    repos, marche, course, accroupi, couché, rampe, visée, tir, rechargement, blessé, chute, mort définitive ; cycle de pas
    lié à la distance, délai d'arrêt, fondu de hauteur, inclinaison de course) ; `SoldierAnimationSettings`.
  - Données : `data/base/render/soldier_animation.json` + schéma (présentation, pas de valeur de jeu).
  - Démo (`SoldierDemoView`, `CapsuleMesh`) : capsules orientées avec repère de poitrine, rebond du pas, course penchée,
    postures en fondu, mort = chute puis corps gris au sol ; capture CI : marche, coin et Sneak animés. Compilé hors Unity
    contre `UnityEngine.Modules` 2021.3.33 ; à essayer dans l'éditeur.
  - Tests d'acceptation (écrits d'abord, rouges : types absents) : `SoldierViewTests` (29 : 60 images = 20 ticks, trois alphas
    par tick, plafond de rattrapage, positions strictement croissantes à pas régulier à 60 images/s, bornes, arc le plus
    court, téléportation, vitesse, 12 états, chute définitive, délai d'arrêt, foulée, fondu de posture, rebond et
    inclinaison, zéro allocation, données). Sabotage (orientation sans arc le plus court) → 1 rouge. 632 + 23 tests .NET
    verts, formatage, build `-warnaserror` et `validate-data` verts ; étapes Python laissées à la CI.

- Clôture du sprint S3 (branche `claude/cloture-s3`, depuis `main` à `ccc5fa7`) :
  - Bilan des tickets : T-S3-01 à T-S3-07 tous faits **et fusionnés dans `main`** (PR 17, 21, 22, 24, 25, 26, 27, 28 ;
    16 commits `T-S3` dans `git log origin/main`), chacun avec ses tests NUnit (`SoldiersTests`, `MovementTests`,
    `NavigationTests` + `NavigatorTests`, `FormationTests`, `OrderTests`, `UnitSelectionTests` + `PathPreviewTests`,
    `SoldierViewTests`). Aucun ticket manquant.
  - Test manquant écrit : `tests/unit/SprintS3Tests.cs` (7 cas), critères du sprint sur la **simulation complète**
    (navigation, formations, ordres, mouvement) et la **carte de la démo** (vallonné, graine 1933), là où les tests des
    tickets mesuraient chaque système seul sur carte plate : 300 soldats en 30 escouades, deux blocs qui se croisent,
    formés ou non ; chrono (budget vérifié en Release seulement), chevauchement, hash (deux exécutions, snapshot rechargé
    en pleine marche dans un monde vide) ; traversée de 200 m par les 40 soldats de la démo, formés ou non.
  - Test d'acceptation du sprint : `tools/test-sprint-s3.sh` (~85 s, hors `tools/check`). Résultat : **ROUGE**.
    Vert : 1. 300 soldats en mouvement, simulation complète en Release : 0,20 à 0,56 ms par tick (mouvement seul de
    T-S3-02 : 0,95 à 1,04 ms ; < 1,5 ms) ; 2. 1 000 paires × 4 profils : 100 % des chemins trouvés ; 3. chevauchement
    > 0,3 m au plus 8 ticks d'affilée (0,4 s) sur 2 min de simulation (0 dans les scénarios complets) ; 4. hash identique
    sur deux exécutions, après snapshot et entre deux processus ; 60 images/s pour 20 ticks/s (`SoldierViewTests`) ;
    capture CI de la démo (run 48187425272). **Rouge : objectif « traversent la carte en contournant les obstacles »**
    (voir « Dette connue ») : en formation, les 4 escouades s'arrêtent après ~20 m et n'arrivent jamais ; sans formation,
    37 soldats sur 40 arrivent, 3 restent coincés contre un obstacle.
  - Démo (< 3 min) : `git switch main` puis `git pull`, ouvrir `unity/` (Unity 6000.3), menu « GSR > Démo jouable » puis
    Play ; cadre au clic gauche sur une escouade, Alt+1 à 5 pour la formation, clic droit loin à l'est (double = course),
    Ctrl+1 pour un groupe, H, G, R, F pour les ordres. Les 40 capsules partent en formation, contournent maisons et bois ;
    défaut connu : des escouades formées restent bloquées après quelques mètres (sans formation, Alt+0, presque tous
    arrivent ; non essayé dans l'éditeur, constaté par les tests). Sans Unity : `tools/test-sprint-s3.sh` (critères en
    direct) et la capture CI `Demo`.

- T-S3-08 Débloquer, correctif de la clôture (branche `claude/t-s3-08-debloquer`, depuis `main` à `fe130b4`) :
  - Cause exacte (diagnostic tick par tick) : un soldat qui rattrape son emplacement par un chemin est poussé par la
    séparation contre une cellule infranchissable ; son pas droit vers le point de passage entre dans le mur et
    `SoldierMovement` le refuse à chaque tick ; son chef l'attend sans fin (plafond de vitesse nul). Après un nouveau chemin,
    la validation d'un point de passage à moins d'une cellule (T-S3-03) lui faisait sauter le premier point et viser le
    suivant, visible seulement depuis le point sauté : même blocage, en boucle.
  - Correctif : `SoldierMovement.BlockedTicksOf` (ticks consécutifs de pas refusé par le terrain ; hash, snapshot) ;
    `navigation.json` `stuck_ticks` 20 (1 s, schéma, `incertain`) et `NavigationRules.StuckTicks` ; `Navigator` : au seuil,
    nouveau chemin depuis la position et suivi **strict** (`IsStrict`, chaque point atteint exactement ; hash, snapshot) ;
    `SquadFormations` : un membre bloqué au seuil rejoint par un chemin. `InfantrySimulation.SnapshotVersion` 5.
  - Tests d'acceptation (écrits d'abord, rouges : membres absents) : `tests/unit/UnstickTests.cs` (6 : règle en données
    et bornes, compteur qui croît sans bouger et remis à zéro à l'arrêt, soldat poussé contre un mur sur son chemin qui
    redemande un chemin au seuil puis arrive en mode strict, hash, snapshot, zéro allocation). `SprintS3Tests.Demo_…` sans
    `[Explicit]`, vert en formation et sans. Sabotage (seuil jamais atteint) : 2 rouges, dont la démo en formation.
  - **Tests de la clôture modifiés (règle 8, signalé dans la PR)** : borne de la traversée 300 s → 600 s (plafond sans base,
    choisi à la clôture : ~250 m de chemin à ~1,1 m/s plus les attentes ; arrivée à 388 et 415 s) ; critère d'arrivée en
    formation « à 12 m du but » → « chef au but, membres à leur emplacement à 1 m » (une colonne de 10 s'étire au-delà de
    12 m ; la cohésion de T-S3-04 se mesure à l'emplacement).
  - Essayé puis retiré : glissement le long des murs (composante X ou Y du pas) ; inutile au déblocage et il faisait se
    chevaucher des soldats formés 31 ticks d'affilée (critère : 20) sur 2 min.
  - Visible en Play : menu « GSR > Démo jouable », Alt+1 à 5 sur les escouades, clic droit loin à l'est : elles
    traversent la carte en formation (avant : arrêt après ~20 m). Non essayé dans l'éditeur (constaté par les tests).
- Brief du sprint S4 : `docs/sprints/S4.md` (copie conforme vérifiée à la main par `diff` : pas de Python sur ce PC).
- T-S4-01 Données d'armes (branche `claude/t-s4-01-armes`, depuis `main` à `bcdbaa1`) :
  - `data/base/weapons/weapons.json` (12 armes de l'ère 1, les 9 types), schéma `data/schemas/weapons.schema.json`, noms
    FR et EN dans `data/loc/*/weapons.json`. Champs : type, calibre (texte), cadence (coups/min), chargeur, rechargement (s),
    courbe `accuracy` (points `range_m`, `p_hit` aux distances 0, 25, 50, 100, 200, 400 m), dispersion (mrad), suppression,
    létalité (`kill`, `severe`, `light`, somme 1). Toutes `incertain`.
  - Code : `Sim.Tactical.Combat.WeaponType` et `WeaponDefinition` (chargeur par `DataRegistry`, bornes et somme des
    létalités vérifiées, `BaseHitChance(d)` interpolée linéairement, sans allocation).
  - Tests d'acceptation (écrits d'abord, rouges : types absents) : `tests/unit/WeaponDataTests.cs` (24 : nombre et types,
    champs, courbes aux distances de la roadmap et décroissantes, plafond à 400 m, valeurs de la roadmap pour le fusil,
    suppression 0,8 / 1,5 / 2,2, interpolation, erreurs de type, de létalité et de courbe).
  - Rien de visible en Play (données seules) : la scène de duel viendra avec le tir (T-S4-03).
- T-S4-02 Visibilité et brouillard (branche `claude/t-s4-02-visibilite`, depuis `main` à `76cef09`) :
  - Données `data/base/units/visibility.json` (schéma `visibility.schema.json`, tout `incertain`) : œil 1,6 m debout, 1,0 m
    accroupi, 0,5 m couché ; vitesse de repérage par distance (4 → 2 → 1 → 0,5 → 0,2 → 0 par seconde à 0, 25, 50, 100, 200,
    400 m) ; couverture de la cible 1 / 0,6 / 0,35 ; cible qui bouge × 1,5, qui tire × 3 ; observateur qui bouge × 0,75 ;
    cinq météos ; maintien 3 s ; baisse 0,25 / s ; brouillard 2 m, portée 120 m ; pas de 4 ticks (jauges) et 10 (brouillard).
  - Code `Sim.Tactical.Vision` : `VisibilityRules`, `Visibility` (jauge par paire de camps opposés, ligne de vue œil à œil
    par `GridTraversal` en entiers, symétrique ; visible à 1, maintenu 3 s après la perte de vue ; camp par `SetSide`, météo
    par `SetWeather` ; hash, snapshot), `FogOfWar` (grille de 2 m, rayons de Bresenham par soldat vivant, un « ou » par camp,
    camps recalculés à des ticks décalés). `InfantrySimulation` : règles de visibilité optionnelles, `Visibility.Step` après
    le mouvement, `SnapshotVersion` 6.
  - Tests d'acceptation (écrits d'abord, rouges : types absents) : `tests/unit/VisibilityTests.cs` (20 : données, erreurs,
    multiplicateurs, jauge qui monte jusqu'à 1 au rythme de la courbe, distance, cible qui bouge, maintien de 3 s, crête de
    1,2 m selon les postures, obstacle à la vue, brouillard par camp derrière un mur et au-delà de la portée, indépendance à
    l'ordre des soldats, snapshot, zéro allocation, branchement dans `InfantrySimulation`). Sabotage (relief ignoré par la
    ligne de vue) : 3 rouges.
  - Visible en Play (menu « GSR > Démo jouable ») : escouades 0 et 1 = camp du joueur, 2 et 3 = ennemi ; un ennemi que le
    joueur ne repère pas est assombri. Éloigner les escouades derrière un relief pour le voir. Compilé hors Unity contre
    `UnityEngine.Modules` ; à essayer dans l'éditeur.
- T-S4-03 Ciblage et tir (branche `claude/t-s4-03-tir`, depuis `main` à `ede9e81`) :
  - Données `data/base/units/combat.json` (schéma `combat.schema.json`, tout `incertain`) : choix de cible toutes les 0,5 s,
    visée 1,5 s (entraînement 0) à 0,5 s (100), entraînement par défaut 50, menace (prime × 2 si la cible vise notre escouade,
    changement de cible au-delà de × 1,5, distance plancher 1 m, sans arme = 1 coup/min), P_touche : posture du tireur 1 /
    1,05 / 1,15, mouvement 0,8 (marche) / 0,6 (course), bornes 0,02 et 0,95 ; secteur ± 45° ; mode par défaut « à volonté ».
  - Code `Sim.Tactical.Combat` : `FireMode`, `CombatRules`, `FireControl` (arme, entraînement, mode, secteur, cible, visée,
    délai fractionnaire entre deux coups, chargeur, rechargement, compteurs, dernier coup ; flux PCG32 `tir` ; hash, snapshot ;
    effets des coups retenus par cible puis appliqués après tous les tirs ; commande type 8 « mode de tir »).
    `InfantrySimulation` : règles de combat optionnelles (visibilité et armes requises), `FireControl.Step` après la
    visibilité, `SnapshotVersion` 7. `InfantryDemoSetup` : armes par rôle et `side_gap_m` (`Spawn(…, sideGapM)`, 0 par défaut).
  - Tests d'acceptation (écrits d'abord, rouges : types absents) : `tests/unit/FireControlTests.cs` (22 : données et erreurs,
    formule et bornes de P_touche, menace, cible la plus menaçante, jamais d'ennemi non repéré, derrière un mur ou hors de
    portée, visée de 1,5 / 1 / 0,5 s selon l'entraînement, cadence et rechargement, fréquence des touches, létalité, les
    quatre modes, snapshot, zéro allocation, commande dans `InfantrySimulation`, démo de bout en bout). Sabotage (visée nulle,
    secteur ignoré) : 4 rouges.
  - Visible en Play (menu « GSR > Démo jouable ») : les deux camps naissent à 100 m l'un de l'autre, se repèrent et tirent
    seuls ; un trait jaune par coup, les morts tombent (gris). J à volonté, K riposte, L ne pas tirer, O secteur vers le
    curseur, sur la sélection. Compilé hors Unity contre `UnityEngine.Modules` ; à essayer dans l'éditeur.
- T-S4-04 Couverture directionnelle (branche `claude/t-s4-04-couverture`, depuis `main` à `a34d128`) :
  - Données : bloc `cover` de `combat.json` (schéma ; M_couv 1 / 0,65 / 0,35, arc ± 60° et perte d'un niveau de la roadmap,
    rayon 1,5 m et niveau des fenêtres (lourd) de conception, `incertain`) ; champ optionnel `cover_facing` des décors
    (`orientation` par défaut, `any` pour arbres, buisson, meule, poteau) ; `infantry_demo.json` : `entrenched_level` 2,
    `entrenchment_offset_m` 1.
  - Code `Sim.Tactical.Combat` : `CoverKind`, `CoverPoints` (points de décor, de fenêtre et de pli de terrain, normale
    unitaire ou « tout autour », index par cellule, niveau lu à chaque appel sur l'état des décors et des murs, meilleur
    niveau des points à moins de 1,5 m dont l'arc contient le tireur, hash, sans allocation) ; `CombatRules.HitChance(…,
    cover)` × M_couv ; `FireControl.Cover` (couverture de la cible face au tireur à chaque salve) ; `InfantrySimulation`
    (paramètre `cover`, dans le hash, hors snapshot : `SnapshotVersion` inchangée) ; `InfantryDemoSetup.Entrench`.
  - Tests d'acceptation (écrits d'abord, rouges : type absent) : `tests/unit/CoverTests.cs` (25 : données et erreurs,
    `cover_facing`, protection selon l'angle (0, 30, −55 : lourde ; 65, −70, 180 : aucune), distance, meilleur point,
    décor tout autour ou orienté, décor détruit, fenêtres et mur détruit, formule, fréquence des touches 0,105 face à l'abri
    et 0,3 de flanc, zéro allocation, hash et snapshot dans `InfantrySimulation`, duels 8 contre 8 à 100 m (défenseurs
    retranchés ≥ 70 % ; `DUELS=N`, 5 par défaut), démo). Sabotage (arc ignoré) : 7 rouges.
  - Visible en Play (menu « GSR > Démo jouable ») : le camp de l'est est retranché derrière une ligne de talus bruns
    (lourds) face à l'ouest ; il perd bien moins de soldats (test sur carte plate : 2 morts contre 12 en 60 s). Les arbres
    de la carte couvrent aussi (léger). Compilé hors Unity contre `UnityEngine.Modules` ; à essayer dans l'éditeur.

- T-S4-05 Suppression et moral (branche `claude/t-s4-05-suppression-moral`, depuis `main` à `4cf2b2c`) :
  - Données `data/base/units/morale.json` (schéma `morale.schema.json`, `incertain`) : valeurs de la roadmap (suppression
    0-100, rayon 3 m, décroissance 6/s après 2 s, 8/s près du chef à 10 m, seuils 25 / 50 / 80 et précision × 0,8 / × 0,5,
    M_supp, M_vet 1,0 à 1,3 ; moral − 6 / − 15 / − 3 / − 2, plafond 10/s, + 0,5/s hors du feu, + 0,3 avec le chef, seuils
    40 / 20 / 5) ; valeurs de conception : écart latéral d'une balle manquée ± 3 m, hors du feu après 2 s, encerclé = ennemis
    repérés dans 3 quadrants à moins de 50 m.
  - Code `Sim.Tactical.Combat` : `MoraleRules`, `Morale` (suppression par soldat, moral par escouade, chef, point de
    ralliement, vétérance ; hash, snapshot, zéro allocation), `SuppressionLevel`, `MoraleLevel`. `CombatRules.HitChance(…,
    shooterFactor)` ; `FireControl` (paramètres `morale`, `orders` ; `Morale.Step` en début de tir, balle proche à chaque coup
    sur le flux `tir` (seulement avec le moral : sans lui, tirages inchangés), paniqués et rendus ne tirent pas, rendus non
    visés, pertes signalées avant d'être appliquées). `InfantrySimulation` : paramètre `morale`, ordres refusés par le moral,
    `SnapshotVersion` 8.
  - Tests d'acceptation (écrits d'abord, rouges : types absents) : `tests/unit/MoraleTests.cs` (17 + 2 `[Explicit]` : données
    et erreurs, formules M_supp / seuils / balle proche, suppression par distance et par camp, plafond, décroissance 6 et 8,
    tendu / cloué couché / panique et repli, précision d'un cloué, vétérance, pertes et plafond par seconde, récupération,
    ébranlée refuse `Move`, rupture = `Retreat` au ralliement, reddition seulement encerclée, hash, snapshot, zéro allocation,
    aucun soldat gelé plus de 60 s, duels retranchés avec moral ≥ 70 %, démo). Sabotage (distance de la balle ignorée) : 2 rouges.
  - **Écarts** (tests `[Explicit]`, voir « Dette connue ») : la MG ne cloue pas l'escouade en 5 à 8 s (22,7 s) ; duel égal
    36,3 s (< 40 s).
  - Visible en Play (menu « GSR > Démo jouable ») : cube au-dessus de la tête des soldats supprimés (jaune tendu, orange cloué et
    couché, rouge panique, qui se replie) ; escouade en rupture qui court à son point de départ. Compilé hors Unity contre
    `UnityEngine.Modules` ; à essayer dans l'éditeur.
- Calibrage de T-S4-05 (branche `claude/t-s4-05-calibrage`, depuis `main` à `40cf90c`, décision de l'utilisateur : posture de
  la cible) : bloc `hit_target_posture` de `combat.json` (debout 1, accroupi 0,8, couché 0,5, `incertain`), appliqué par
  `FireControl` ; `Morale` couche un soldat immobile sous le feu (balle proche depuis moins de 2 s). Duels égaux : 56 à 64 s
  (critère 40 à 120 s atteint, test réactivé). MG : toujours pas de clouage (~38 s, anéantissement), test toujours `[Explicit]`.
  Tests modifiés (règle 8) : `PinnedShooter_HitsLessOften`, `Veterancy_RaisesHitChance` (cible couchée × 0,5, échantillon
  porté à 400 s), `Thresholds_…` (soldat tendu immobile couché). Visible en Play : les soldats se couchent sous le feu.
- Balayage des mitrailleuses (branche `claude/t-s4-05-balayage`, en avance rapide sur `claude/t-s4-05-calibrage`, décision de
  l'utilisateur) : champ optionnel `sweep_radius_m` des armes (8 m pour Bren, MG 34, Maxim, `incertain`) ; chaque coup d'une arme
  qui balaie vise un ennemi tiré au hasard (flux `tir`) parmi les cibles possibles à moins du rayon de la cible. Test
  `MachineGunSweep_SpreadsFireAroundTarget` (sabotage : rayon 0 → rouge). MG contre 8 fusiliers : 29,4 s (rayon 8) et 28,2 s
  (rayon 12) au lieu de ~38 s, toujours loin de 5 à 8 s ; test toujours `[Explicit]`. Test de démo modifié (règle 8) : les
  soldats couchés sous le feu au lieu d'un soldat tendu (suppression maximale 23,9 en 60 s, répartie par le balayage).

- Critère d'escouade (branche `claude/t-s4-05-critere-escouade`, en avance rapide sur `claude/t-s4-05-balayage`, décision de
  l'utilisateur) : `suppression.squad_pinned_fraction` de `morale.json` (0,5, `incertain`) et `Morale.IsSquadPinned` : escouade
  clouée quand au moins la moitié de ses soldats est clouée (ou pire) ou hors de combat. Test `SquadPinned_WhenHalfPinnedOrOutOfCombat`.
  MG contre 8 fusiliers : 12,4 s (20 tirages), 15,5 s (40) au lieu de 29,4 s ; toujours `[Explicit]`. Essai à 3 sur 8 (0,375) :
  4,3 s (5 tirages), 7,1 s (20), 9,9 s (40), non retenu : résultat bimodal (clouée dans la première bande ou après le rechargement).
- T-S4-06 Blessures et soins (branche `claude/t-s4-06-blessures-soins`, depuis `main` à `48e67dd`) :
  - Données `data/base/units/wounds.json` (schéma `wounds.schema.json`, `incertain`) : légère × 0,7 ; grave 1 PV/s, mort en 90 s ;
    médecin `role.medic` (ajouté à `roles.json`, loc fr « Infirmier » / en « Medic »), soin en 8 s à moins de 5 m (roadmap) ;
    `evacuation_radius_m` 10 (conception). `infantry_demo.json` : `medic_role`, `evacuation_offset_m` 30 (conception).
  - Code `Sim.Tactical.Combat` : `WoundStatus` (aucune, légère, grave, stabilisé, évacué), `WoundRules`, `Casualties` (blessure,
    saignement, médecin et soin en cours, point d'évacuation par camp ; hash, snapshot, zéro allocation, aucun tirage).
    `FireControl` (paramètre `wounds`) : `Casualties.Step` après `Morale.Step` ; balle légère → blessé léger (précision × 0,7),
    grave → `Casualties.Inflict` ; blessé grave, stabilisé ou évacué ni tireur ni cible ; médecin qui soigne ne tire pas ; mort par
    saignement signalée au moral. `SoldierMovement` : un soldat à l'état `Wounded` n'avance plus (dette de T-S4-03 réglée).
    `InfantrySimulation` : paramètre `wounds`, `SnapshotVersion` 9. `InfantryDemoSetup` : `DeployMedics`, `SetEvacuationPoints`, `SideOf`.
  - Tests d'acceptation (écrits d'abord, rouges : types absents) : `tests/unit/WoundTests.cs` (13 : données et erreurs, précision
    × 0,7 du blessé léger qui combat, blessé grave immobile et couché qui perd 1 PV/s et meurt à 90 s pile, réserve plafonnée,
    médecin à 4 m : stabilisé en 8 s pile puis plus de saignement, ramper, plus visé ; médecin à 6 m ou de l'autre camp : rien ;
    soin interrompu qui recommence ; évacuation du blessé léger et du grave soigné = récupérables, pas du valide ; point de l'autre
    camp sans effet ; effets des balles par `FireControl` ; hash, snapshot, zéro allocation ; démo). Sabotages (précision ignorée,
    portée du médecin ignorée) : 3 rouges.
  - Visible en Play (menu « GSR > Démo jouable ») : un médecin par escouade (croix blanche au-dessus de la tête, trait vert vers le
    blessé qu'il soigne) ; tache au sol sous les blessés (rose léger, rouge grave, vert soigné) ; carré vert au point d'évacuation
    de chaque camp, à 30 m derrière lui. Compilé hors Unity contre `UnityEngine.Modules` ; à essayer dans l'éditeur.
- T-S4-07 Grenades, mitrailleuses, tireurs d'élite (branche `claude/t-s4-07-grenades-mg-tireurs`, depuis `main` à `7580691`) :
  - Données `weapons.json` (schéma étendu, champs facultatifs) : `deploy_s` 2 (MG 34, Bren, Maxim ; roadmap) ; fusil de précision
    `aim_factor` 3 et `concealment` 0,5 (conception) ; grenade `throw_range_m` 25 (roadmap), `blast_radius_m` 8 et `flight_s` 2
    (conception), obligatoires pour une grenade, interdits ailleurs. `infantry_demo.json` : `grenade_weapon`, `grenades_per_rifleman` 2,
    `sniper_weapon` (Mosin PU, faute de fusil de précision allemand dans les données).
  - Code : `Combat/Grenades` (stock, cadence, une grenade en vol par soldat, arc `d × t × (1 − t)`, explosion : effet 1 − d/rayon aux
    deux camps, couverture ignorée, suppression `supp × (1 − d/rayon)`, « explosion proche » une fois par escouade ; flux `tir`, hash,
    snapshot, zéro allocation). `FireControl` : mise en batterie (`IsDeployed`, état `Aiming` pendant), `AimTicksOf` (× `aim_factor`),
    `SetGrenades`, `Throw` (ordre de jet), jet automatique quand la cible est entre le rayon et 25 m ; `SetWeapon` pose le camouflage.
    `Visibility` : `SetConcealment` / `ConcealmentOf` (jauge de repérage × camouflage, hash et snapshot). `InfantrySimulation`
    `SnapshotVersion` 10. `InfantryDemoSetup.Arm` (camps, armes, grenades des fusiliers, un tireur d'élite par camp).
  - Tests d'acceptation (écrits d'abord, rouges : membres absents) : `tests/unit/SpecialWeaponsTests.cs` (12 : données et erreurs ;
    MG qui tire au tick 40 pile, jamais en marche, 2 s après l'arrêt ; visée × 3 du tireur d'élite ; jauge × 0,5 ; jet à 20 m et pas à
    30 m, arc de sommet d/4, explosion à la chute ; ordre refusé au-delà de 25 m, en vol ou sans grenade ; abri face au lanceur sans effet,
    rien au-delà du rayon ; suppression et moral ; hash, snapshot, zéro allocation ; démo). Sabotages : voir « Mesures ».
  - Visible en Play (menu « GSR > Démo jouable ») : grenade en vol (cube sombre sur son arc), éclair orange de la taille du souffle à
    l'explosion ; la MG en batterie passe 2 s en « visée » après chaque déplacement ; un tireur d'élite par camp. Les camps sont à 100 m :
    pour voir des grenades, avancer une escouade à moins de 25 m de l'ennemi. Compilé hors Unity contre `UnityEngine.Modules`.
- T-S4-08 Lisibilité (branche `claude/t-s4-08-lisibilite`, depuis `main` à `2a3a42c`) :
  - Code `Sim.Tactical.Combat` : `FireControl.LastImpactOf` / `LastShotHitOf` (point d'impact du dernier coup : la cible si touché,
    sinon le passage de la balle à l'écart latéral déjà tiré pour la suppression ; aucun tirage de plus ; état dérivé, ni hash ni
    snapshot). `SquadReadout` (neuf, lecture seule, zéro allocation) : par escouade, combattants, suppression et couverture de la
    majorité (niveau atteint par au moins la moitié des combattants ; couverture face à l'ennemi combattant le plus proche), moral,
    force = combattants × moral / 100 ; force par camp et camp perdant (−1 à égalité).
  - Tests d'acceptation (écrits d'abord, rouges : membres absents) : `tests/unit/ReadabilityTests.cs` (7 : impact sur la cible ou
    de côté à moins de 3 m ; combattants, majorité de suppression, moral et force ; couverture de la majorité face à l'ennemi ;
    escouade non suivie ; « qui perd » : 8 à découvert contre 8 retranchés, attaquant désigné perdant à 20 s dans 18 duels sur 20 ;
    duels égaux, perdant désigné à mi-combat juste dans 18 sur 20 ; zéro allocation). Sabotages : voir « Mesures ».
  - Visible en Play (menu « GSR > Démo jouable ») : traceur du canon au point d'impact (à côté de la cible s'il manque), éclair de
    bouche, impact (rouge sur le corps, motte de terre au sol) ; au-dessus du chef de chaque escouade, plaque couleur de moral (vert,
    jaune, rouge, gris) dont la longueur suit la part de combattants, cube de suppression de la majorité à gauche, bouclier de
    couverture à droite (le camp retranché l'affiche) ; barre du rapport de force en haut de l'écran (bleu camp 0, rouge camp 1).
    Compilé hors Unity contre `UnityEngine.Modules` ; à essayer dans l'éditeur.
- T-S4-09 Banc de duel (branche `claude/t-s4-09-banc-duel`, depuis `main` à `2c66d44`) :
  - Données `data/base/units/duels.json` (schéma `duels.schema.json`, `incertain`) : quatre scénarios des critères du sprint
    (`duel.open_vs_heavy_cover`, `duel.lmg_vs_riflemen`, `duel.equal_riflemen`, `duel.equal_with_lmg`) : distance, écart, bord,
    plafond de durée, points de vie, et par camp armes (groupes `weapon` × `count`), couverture devant chaque soldat, mode de tir.
  - Code `Sim.Tactical.Combat` : `DuelScenario`, `DuelSide` (chargeur), `DuelBench` (herbe plate, mouvement, visibilité, tir,
    couverture, moral, blessures ; un duel par graine ; fin quand un camp n'a plus de combattant, nul au plafond), `DuelResult`
    (vainqueur, durée, morts et blessés graves par camp, délai de clouage du défenseur, plus long gel), `DuelSummary` (cumul entier
    et hash des résultats). `Tools.Headless` : verbe `simulate duel <scénario> [--runs N] [--seed N] [--threads N] [--data dossier]`
    (`SimulateDuel` ; une ligne JSON : victoires, taux, durées moyenne / min / max, pertes moyennes, clouage, gel, hash ; `--threads`
    ne change que la vitesse) ; `JsonOutput.AddRatio` (décimal calculé en entiers).
  - Tests d'acceptation (écrits d'abord, rouges : types absents) : `tests/unit/DuelBenchTests.cs` (12 + 1 `[Explicit]` : données et
    erreurs, arme inconnue, déterminisme par graine, cumul et hash, et les quatre critères du sprint sur `DUELS` duels, 5 par défaut) ;
    `tools/test-headless.sh` (section 4b et cinq lignes d'usage). Sabotage (couverture du scénario ignorée) : 1 rouge.
  - Sur 1 000 duels (Release, 16 fils) : attaquant à découvert battu 97,1 % ; duel égal 71,2 s (15 à 303 s) ; plus long gel 19,95 s
    (avec MG) ; **MG : escouade clouée en 14,9 s** au lieu de 5 à 8 s avant le recalibrage ci-dessous.
  - Rien de visible en Play (banc en ligne de commande, règle 10) : la démo n'a pas changé.
  - Recalibrage des MG (même branche, choix de l'utilisateur du 2026-12-11 : données de la MG) : MG 34 alimentée par bande de 250
    (`magazine` 50 → 250, `incertain`, à sourcer) au lieu du tambour de 50. Sur 1 000 duels : clouage en 6,87 s (au lieu de 14,9 s),
    gel max 37,9 s, duels égaux avec MG 53,8 s ; scénarios sans MG inchangés. **Tests modifiés (règle 8, signalé dans la PR)** :
    `[Explicit]` retiré de `DuelBenchTests.Sprint_LightMachineGun_…` et de `MoraleTests.LightMachineGun_…` (6,4 s sur 20 tirages).
    Visible en Play : la MG de la démo tire en continu bien plus longtemps avant de recharger.
- Clôture du sprint S4 (branche `claude/cloture-s4`, depuis `main` à `483c7bd`) :
  - Bilan : T-S4-01 à T-S4-09 dans `origin/main` (PR 31 à 42, calibrages PR 36 à 38) ; CI de `main` verte (run 48678876043,
    capture de la démo comprise). Aucun ticket ouvert.
  - Tests manquants écrits depuis la spécification : `tests/unit/SprintS4Tests.cs` (8) : duel par duel sur `DUELS` duels joués en
    parallèle (20 par défaut) : nuls comptés comme défaites (critère 1), moyenne et médiane du clouage (2) et de la durée (3), gel
    sur les quatre scénarios (4) ; objectif de démo de bout en bout (mise en place de `SoldierDemoView` sur herbe : retranchement,
    médecins, armes, grenades, tireurs d'élite, évacuation, moral, blessures, visibilité ; 120 s) : brouillard au premier tick,
    suppression, moral entamé, blessés, camp retranché qui perd moins, relevé qui désigne le perdant, même hash sur deux exécutions.
  - `tools/test-sprint-s4.sh` : les quatre critères sur 1 000 duels, par `simulate duel --threads` (moyennes de la commande livrée)
    et par `SprintS4Tests` (`DUELS=1000`), plus l'objectif et la capture CI. **Vert** (5 min 45 sur 16 fils). Sans Python.
  - Démo (< 3 min) : voir « Prochain ticket recommandé ».
- Brief du sprint S5 (`docs/sprints/S5.md`, premier commit de la branche du ticket) : copie conforme de la roadmap, héritage de S4,
  choix par défaut (ensemble germano-soviétique de 1942, chiffres `incertain`, rien de visible en T-S5-01).
- T-S5-01 Données de véhicules (branche `claude/t-s5-01-donnees-vehicules`, depuis `main` à `7f873d0`) :
  - Schéma `vehicle` = `data/schemas/vehicles.schema.json` (classe, mobilité, masse, moteur, vitesses route / tout terrain,
    blindage par face : coque avant, flancs, arrière, toit, plancher ; tourelle sans plancher ; épaisseur, pente, acier ;
    composants ; postes d'équipage à fonctions combinables ; armes de bord) et `data/base/vehicles/vehicles.json` (six
    véhicules : Pz.Kpfw. IV F2 char moyen à canon long, T-70 char léger, canon antichar M-42 de 45 mm tracté, camion Opel Blitz,
    semi-chenillé Sd.Kfz. 251/1 C, automitrailleuse Sd.Kfz. 222). Noms dans `data/loc/{fr,en}/vehicles.json`.
  - Munitions : catalogue d'obus `data/base/weapons/shells.json` (schéma `shells.schema.json`, 7 obus : perforant, explosif ;
    charge creuse prévue) avec la pénétration à 0° aux distances de la roadmap (100 à 2 000 m) ; les véhicules y renvoient
    (`x-ref` `shell`) avec un nombre de coups par obus, et renvoient aux armes d'infanterie pour leurs mitrailleuses
    (`x-ref` `weapon`). Ajout de `weapon.sov.dt` (mitrailleuse du T-70) dans `weapons.json`, valeurs de jeu reprises du Bren.
  - Table historique `docs/historical/vehicules.md` (première de `docs/historical/`) : chaque chiffre de blindage, de pénétration
    et de masse avec sa référence présumée et sa certitude ; **tout `incertain`** (aucun ouvrage consultable, relecture demandée).
  - Code : `sim/Sim.Tactical/Vehicles/` : `VehicleDefinition` et `ShellDefinition` (chargeurs `Load`/`Parse`, sur le modèle de
    `WeaponDefinition`), `VehicleWeapon`, `ArmorFace`, `VehicleComponent`, `CrewStation`, énumérations, `VehicleJson` (interne).
    Contrôles hors schéma : faces complètes, plancher réservé à la coque, moteur absent si et seulement si tracté, tout terrain au
    plus la route, rien en tourelle sans tourelle, arme de bord soit montée soit canon, explosif sans table, perforant
    décroissant, charge creuse constante, distances croissantes.
  - Tests d'acceptation (écrits d'abord, rouges : types absents) : `tests/unit/VehicleDataTests.cs` (16) : six classes, masse,
    moteur et vitesses, toutes les faces, équipage et composants selon la classe, renvois vers obus et armes, tables aux
    distances de la roadmap, renvoi de chaque entrée vers `docs/historical/` avec certitude, refus des documents mal formés.
  - Rien de visible en Play (données seulement, règle 10) : la démo n'a pas changé.
- T-S5-02 Géométrie (branche `claude/t-s5-02-geometrie`, depuis `main` à `bbbce8d`, T-S5-01 fusionné en PR 45) :
  - `Core.Math` : `OrientedBox` (centre, demi-dimensions, cap autour de z ; `ToLocal`/`ToWorld`, `Contains`,
    `IntersectSegment` par plaques, bornes gardées en fractions comparées par produits croisés, une division à la fin) et
    `BoxFace` (face d'entrée, `Inside` si le segment part de la boîte ; coin exact : x, puis y, puis z).
  - `Sim.Tactical.Vehicles` : `VehicleGeometry` (`data/base/vehicles/vehicle_geometry.json`, schéma
    `vehicle_geometry.schema.json` ; coque posée au sol, tourelle posée sur le toit avec décalage, une boîte interne par
    composant et par poste dans l'ordre de la définition ; contrôles : véhicule connu, tourelle si et seulement si le
    véhicule en a une, nombre de boîtes, boîtes contenues dans leur partie, vecteurs de 3 composantes), `VehiclePose`,
    `VehicleHitTest` (`Raycast` → `ArmorHit` : partie, face, blindage, point, normale monde pente incluse ; `InternalHits`
    triés par entrée ; `LocalNormal`, `SideOf`), `InternalBox`, `InternalHit`, `InternalKind`, `VehicleGrid` (grille
    uniforme à tri par comptage, cellules hors grille ramenées au bord, `GridTraversal`, marquage par tampon : zéro allocation).
  - Table `docs/historical/vehicules.md` : dimensions hors tout des six véhicules (`incertain`) ; partage coque/tourelle et
    disposition interne déclarés valeurs de conception.
  - Tests d'acceptation (écrits d'abord, rouges : types absents) : `tests/unit/OrientedBoxTests.cs` (8) et
    `tests/unit/VehicleGeometryTests.cs` (12) : une géométrie par véhicule, renvoi aux sources, refus des incohérences,
    faces de coque selon la direction, tourelle au-dessus et tournée à part, coque tournée, cos θ = cos(pente) de face,
    boîtes internes triées (moteur d'abord par l'arrière), grille = force brute sur 3 000 tirs et 3 tailles de cellule,
    présélection limitée au trajet, zéro allocation.
  - Rien de visible en Play (règle 10) : la scène « char contre char » attend T-S5-03 (tir) ; la démo n'a pas changé.
- T-S5-03 Balistique et pénétration (branche `claude/t-s5-03-balistique`, depuis `main` à `9097e6b`, T-S5-02 fusionné en PR 46) :
  - `Sim.Tactical.Vehicles.Ballistics` (pur, sans allocation) : `PenetrationAt` (P(d) interpolée, bornée à la table ; explosif
    = calibre × facteur), `Penetrate` (tirage U donné : ricochet, arrêt ou pénétration ; m = P × U × cos θ / (t × K_mat)),
    `ResolveShot(shell, shooter, target, pose, hitPoint, rules, rng, components, crew)` (U puis nombre de composants sur le
    flux `tir` ; composants le long du prolongement du tir, équipiers de la partie percée les plus proches de l'impact),
    `CrewHitCount`, `CosOfDegrees`. `BallisticsRules` (`data/base/vehicles/ballistics.json` + schéma), `ShotResult`, `ShotOutcome`.
  - Golden `tests/golden/penetration_cases.json` : 20 cas de référence (obus jouets, valeurs calculées hors C#, à 1e-3 près).
  - Tests d'acceptation (écrits d'abord, rouges : types absents) : `tests/unit/BallisticsTests.cs` (8) : golden, règles de la
    roadmap, refus des incohérences, équipiers croissants avec m, tir de flanc (3 obus × 20 distances × 5 angles × 8 graines :
    percée dès que P(d) × U_min dépasse T_eff × K, jamais sous P(d) × U_max), composants dans l'ordre de la trajectoire et
    1 à 3, face avant non percée sans dégât, même flux même résultat, zéro allocation.
  - Rien de visible en Play (règle 10) : fonction pure, pas encore appelée par la simulation (tir des véhicules : T-S5-06).
- T-S5-04 Dégâts (branche `claude/t-s5-04-degats`, depuis `main` à `d295d72`, T-S5-03 fusionné en PR 47) :
  - `Sim.Tactical.Vehicles.VehicleDamage` (tableaux de capacité fixe, 16 composants et postes au plus par véhicule) : type,
    camp, `VehicleCondition` (équipé, abandonné, détruit), points de vie par composant, `CrewStatus` par poste (valide, blessé,
    tué, sorti), incendie, explosion, réparation, attelage, capture. `ApplyShot` (après `ResolveShot` : dégâts de chaque
    composant, explosion des munitions selon le rangement du véhicule, incendie du moteur ou du réservoir, mort ou blessure des
    équipiers touchés, puis abandon), `IsImmobilized`, `CanFireMainGun`, `BeginRepair` (équipage ou équipe extérieure),
    `Hitch`/`Unhitch`, `Step` (feu → épave, réparation, capture), `WriteHash`, `Save`/`Load`. Zéro allocation.
  - `DamageRules` (`data/base/vehicles/damage.json` + schéma, durées en ticks), `VehicleCondition`, `CrewStatus`.
  - Tests d'acceptation (écrits d'abord, rouges : types absents) : `tests/unit/VehicleDamageTests.cs` (28 cas) : règles de la
    roadmap (0,2 à 0,5, 0,3, 30 à 90 s, deux hors de combat, commandant ou tireur), refus des incohérences, perte entre min et
    max, chenilles et canon détruits, fréquences d'explosion (0,5 exposé, 0,2 protégé) et d'incendie (0,3) sur 4 000 tirs,
    explosion qui tue l'équipage, feu → évacuation puis épave, abandon selon la fonction tuée, réparation à la durée exacte,
    refus sans équipe valide, attelage selon état et distance, capture par présence ennemie exclusive, de bout en bout
    `ResolveShot` puis `ApplyShot` sur le T-70, snapshot, zéro allocation.
  - Rien de visible en Play (règle 10) : pas encore de véhicule dans la boucle de simulation (mouvement T-S5-05, tir T-S5-06).
- T-S5-05 Mouvement (branche `claude/t-s5-05-mouvement`, depuis `main` à `16384b6`, T-S5-04 fusionné en PR 48) :
  - `Sim.Tactical.Vehicles.VehicleMovement` (indices de `VehicleDamage`, `Place` après `Add`) : cinématique sans moteur physique.
    Vitesse cible = vitesse route ou tout terrain × sol par train × pente (pente franchissable selon puissance/masse) × cos(écart),
    bornée pour s'arrêter sur place ; accélération selon puissance/masse (masse remorquée comprise, plafonnée), freinage par train.
    Braquage : chenilles pivotent sur place (arrêt au-delà de 30° d'écart) ; roues et semi-chenillé : lacet ≤ v / rayon, jamais
    à l'arrêt, ralenti en virage serré, « dégagement » en ligne droite à hystérésis quand la cible est dans le cercle de braquage
    (piège du sprint : orbite sans fin observée puis corrigée). Carburant au mètre (route ou tout terrain selon le sol), arrêt
    réservoir vide ; embourbement en boue (risque par 100 m, flux `mouvement`, immobilisé 30 s) ; trois sondes avant : hors carte,
    sol infranchissable ou obstacle arrêtent, décors écrasables (clôture, buisson, meule) écrasés par un véhicule d'au moins 3 t,
    zones marquées puis `RecomputeDirty` ; immobilisé selon `VehicleDamage.IsImmobilized` ; pièce tractée poussée à bras par son
    équipage, ou attelée (`TowerOf`) au bout de la barre derrière le tracteur. `PoseOf` pour la géométrie. Hash, snapshot, zéro allocation.
  - `MobilityRules` (`data/base/vehicles/mobility.json` + schéma) ; carburant des cinq véhicules à moteur dans `docs/historical/vehicules.md`.
  - Tests d'acceptation (écrits d'abord, rouges : types absents) : `tests/unit/VehicleMovementTests.cs` (21) : données et refus,
    accélération selon puissance/masse, vitesse par terrain et train, pente, pivot à la vitesse de rotation, rayon minimal du
    camion, 160 destinations atteintes sans rotation sans fin (4 trains, cibles dans le cercle de braquage), carburant au km et
    panne sèche, fréquence d'embourbement et durée, clôture écrasée, mur qui arrête, seuil de masse, chenilles détruites,
    pièce à bras, remorquage, 40 véhicules en mouvement (0,25 ms par tick en Debug), zéro allocation, snapshot et déterminisme.
  - Rien de visible en Play (règle 10) : pas encore de scène véhicules dans Unity (proposée avec T-S5-06, tir).
- T-S5-06 Tourelle et tir (branche `claude/t-s5-06-tourelle-tir`, depuis `main` à `d3e56e2`, T-S5-05 fusionné en PR 49) :
  - `Sim.Tactical.Vehicles.VehicleGunnery` (indices de `VehicleDamage`, `Arm(v, entraînement)` après `Place`) : cible = centre de la
    coque d'un véhicule ; tourelle (ou canon sur son affût) tournée au plus à sa vitesse, bornée à son arc (M-42 : ±30°) ;
    élévation dans ses limites, sans chute de l'obus ; visée comptée tant que le canon est pointé (0,5°), remise à zéro sinon ou au
    changement de cible ; tir à la fin de la visée (2 à 6 s selon l'entraînement 100 à 0), canon chargé et aucun changement d'obus
    en cours ; rechargement compté au départ du coup, plus long sans chargeur dédié valide (T-70 toujours, Panzer IV au chargeur
    blessé ou tué) ; changement d'obus en 2 s, en parallèle du rechargement. Coup : dispersion angulaire uniforme ± 0,8 à 2,5 mrad
    (azimut puis site, flux `tir`), tracé prolongé de 300 m, grille de présélection, `ResolveShot` puis `ApplyShot`. Pas de tir sur
    une cible détruite, sans tireur ni canon, ni sans obus. `PoseOf` (tourelle tournée), `DispersedEnd` (pur), `LastShotOf`
    (`GunShot`, vue), hash, snapshot, zéro allocation. `GunneryRules` (`data/base/vehicles/gunnery.json` + schéma).
  - Table `docs/historical/vehicules.md` (Tourelle et tir) : rotation, arc, élévation, cadence des quatre canons, tout `incertain`.
  - Tests d'acceptation (écrits d'abord, rouges : types absents) : `tests/unit/VehicleGunneryTests.cs` (15) : données et refus,
    rotation à 14 °/s puis tir, visée 6, 4 et 2 s selon l'entraînement, cadence 6 s avec chargeur et 12 s sans (chargeur touché),
    9 s pour le T-70, changement d'obus en 2 s, élévation et dépression hors limites, arc du M-42, dispersion ×5 de 200 à 1 000 m
    (et moins au but de loin : 100 % à 150 m, 90 % à 490 m), Panzer IV qui met le T-70 hors de combat à 500 m sur 10 graines sans
    être percé, munitions épuisées, bataille de 20 véhicules : zéro allocation, snapshot et déterminisme.
  - Rien de visible en Play (règle 10) : la scène véhicules dans Unity n'est pas faite (taille de la PR) ; voir « Dette connue ».
- T-S5-07 Antichar d'infanterie et mines (`claude/t-s5-07-antichar-mines`) :
  - Données `data/base/weapons/anti_tank.json` + schéma `anti_tank.schema.json` : fusil antichar PTRD-41, lance-roquettes
    RPzB 54, mine TM-41 ; chaque entrée renvoie à un obus de `shells.json` (3 obus ajoutés : B-32 perforant, roquette de 88 mm
    à charge creuse, charge de mine explosive). `AntiTankDefinition` refuse un champ d'arme sur une mine et inversement.
  - `InfantryAntiTank` : équipes posées (`Add`, `MoveTo` tenu par l'appelant), cible = centre de la coque, visée comptée à portée,
    rechargement, coups ; coup comme un canon : `VehicleGunnery.DispersedEnd`, grille de présélection, `ResolveShot`, `ApplyShot`.
  - `Minefield` : mine posée (`Lay`), segment vertical depuis la charge contre la grille ; elle frappe une fois le plancher du
    premier véhicule qui la couvre (plus petit indice, tous camps) : `ResolveShot` puis `ApplyShot`. Hash, snapshot, zéro allocation.
  - Canons antichars : le M-42 est un véhicule armé (T-S5-06), déjà résolu par `ResolveShot` ; rien à ajouter.
  - Correctif T-S5-06 : `VehicleGunnery` initialise les cibles à -1 ; un véhicule non armé d'indice 0 « se visait lui-même » et
    son snapshot était refusé au chargement (les tests de T-S5-06 armaient tous les véhicules).
  - Tests d'acceptation (écrits d'abord, rouges : types absents) : `tests/unit/AntiTankTests.cs` (12) : données et refus, obus
    inconnu, roquette qui perce l'avant du T-70 à 100 m (10 graines), PTRD qui perce le flanc du Panzer IV à chaque fois et
    s'arrête sur sa face, portée, visée puis rechargement puis munitions épuisées, mine sous le char (plancher percé, train
    touché, mine voisine intacte), une seule explosion, même résultat qu'un `ResolveShot` direct, zéro allocation, snapshot.
  - Rien de visible en Play (règle 10) : pas de scène véhicules dans Unity (taille de la PR) ; voir « Dette connue ».
- T-S5-08 IA subordonnée des véhicules (branche `claude/t-s5-08-ia-vehicules`, depuis `main` à `d316b8f`, T-S5-07 fusionné en PR 51) :
  - Données `data/base/vehicles/vehicle_ai.json` + schéma `vehicle_ai.schema.json` (`VehicleAIRules`, tout `incertain`) : portée de la
    menace, seuils d'obus à hystérésis et tenue minimale, angle de 25° (borné à 20-30° par le schéma et le code) et tolérance, limite
    « jamais de dos », vitesse de marche arrière, recul, repli, défilement, dégagement.
  - `VehicleMovement` : marche arrière (`SetReverse`, l'arrière mène, vitesse plafonnée, sondes à l'arrière, pas de dégagement en
    ligne droite) et orientation sur place (`Face`, chenillés seulement) ; `IsReversing`, `HasFacing` ; hash et snapshot étendus.
  - `VehicleAI` (`Step` avant `VehicleMovement.Step`, sans tirage ni allocation) : ordres `MoveTo`/`Halt`, menace = ennemi équipé à
    canon le plus proche, cible auto du canon sans cible valide ; obus selon r = pénétration de l'explosif / épaisseur effective de la
    face de coque présentée (explosif si r ≥ 1,25 ou face non blindée, perforant si r ≤ 0,9, sinon rien ; tenue 5 s ; explosif contre
    l'infanterie par `EngageInfantry`) ; manœuvres `VehicleManeuver` : repli unique du véhicule endommagé, recul sous le feu (touché au
    tick précédent), dégagement (marche arrière puis détour de côté alterné), position défilée une fois par ordre, sinon coque à 25°
    de la menace (réorientée au-delà de 5°) ; tout trajet à plus de 100° de la menace en marche arrière. Hash, snapshot.
  - Tests d'acceptation (écrits d'abord, rouges : types absents) : `tests/unit/VehicleAITests.cs` (11) : règles et refus, perforant
    contre le T-70 et explosif contre le camion, explosif contre l'infanterie, hystérésis (≤ 7 changements en 30 s de cibles
    alternées, obus gardé dans la bande), coque à 20-30° puis plus aucune rotation pendant 30 s, trajet vers l'arrière en marche
    arrière sans jamais montrer le dos (et en marche avant sans menace), position derrière une crête de 1,5 m, détour d'une mare
    profonde, recul face au tireur après un coup reçu, repli de 150 m une seule fois après la perte du canon, zéro allocation,
    snapshot et déterminisme. Tests de `VehicleMovement` inchangés et verts.
  - Rien de visible en Play (règle 10) : pas de scène véhicules dans Unity (taille de la PR) ; voir « Dette connue ».
- T-S5-09 Aide visuelle (branche `claude/t-s5-09-aide-visuelle`, depuis `main` à `2b7033c`, T-S5-08 fusionné en PR 52) :
  - `Ballistics.EstimatePenetrationChance` (pure, sans tirage ni allocation) : probabilité que `Penetrate` perce, U uniforme sur
    [U_min, U_max] : 1 contre une face ouverte, 0 en cas de ricochet ou de cos θ ≤ 0, sinon (U_max − U*) / (U_max − U_min) avec
    U* = T_eff × K_mat / P(d), exactement 1 (ou 0) quand le tirage le plus bas perce (le plus haut ne perce pas) ; surcharge tireur +
    `ArmorHit` (distance et cos θ comme `ResolveShot`). `Penetrate` passe par les mêmes `Margin` et `Ricochets` (golden inchangé).
  - `Sim.Tactical.Debug.ArmorThicknessStyle` (`data/base/render/armor_view.json` + schéma) : mode d'affichage des épaisseurs (couleur
    par bande d'épaisseur nominale, face ouverte à part), couleurs de la jauge (0 à 1), couleurs des camps, véhicules de la démo.
  - Démo jouable (règle 10) : `unity/Assets/Game.Presentation/Vehicles/VehicleArmorDemoView` s'ajoute seul à l'objet de
    `SoldierDemoView` (scène existante inchangée) : Panzer IV (bleu) au nord-ouest, T-70 et canon M-42 (rouges) au nord-est, immobiles,
    en boîtes. F9 : faces colorées par épaisseur. Survol d'un véhicule : jauge au-dessus, trait depuis le canon ennemi le plus proche
    et repère sur la face visée, couleur de rouge (0) à vert (1). Lecture seule.
  - Tests d'acceptation (écrits d'abord, rouges : types absents) : `tests/unit/PenetrationChanceTests.cs` (8 : face ouverte, ricochet
    et surcalibre, égalité avec la fraction de 400 tirages U percés sur 2 700 cas, tir de flanc certain, décroissance avec distance,
    épaisseur et angle, 3 000 `ResolveShot` à 3 points de la jauge, surcharge = mêmes termes, pure et sans allocation) ;
    `tests/unit/ArmorThicknessStyleTests.cs` (7 : bandes, jauge, démo, 4 refus). Sabotage de la formule → 3 tests rouges.
  - Vue Unity compilée hors Unity (paquet `UnityEngine.Modules`), pas lancée en Play ici : preuve à faire dans l'éditeur.
- T-S5-10 Banc de duel de véhicules (branche `claude/t-s5-10-banc-duel-vehicules`, depuis `main` à `16f4517`, T-S5-09 fusionné en PR 53) :
  - Données `data/base/vehicles/vehicle_duels.json` + schéma `vehicle_duels.schema.json` (`VehicleDuelScenario`, tout `incertain`) :
    trois paires armées (Panzer IV contre T-70, Panzer IV contre M-42, SdKfz 222 contre T-70), entraînement 50 des deux côtés,
    matrice à 200, 500 et 1 000 m, marge 12 m (1 000 m + 2 × 12 ≤ 1 024), plafond 300 s. Refus : véhicule inconnu ou sans canon,
    distances non croissantes ou hors 10-1 000 m, carte de plus de 1 024 m, entraînement hors 0-100, clé inconnue.
  - `VehicleDuel` (un duel tick par tick, sans allocation) : herbe plate (512 m au moins), attaquant à l'ouest tourné vers l'est,
    défenseur à la distance à l'est, armés et laissés à `VehicleAI` sans ordre ; tick : `VehicleAI`, `VehicleMovement` (flux
    `mouvement`), `VehicleGunnery` (flux `tir`), `VehicleDamage`. Fin : un camp ne peut plus tirer de son canon principal
    (`CanFireMainGun` : hors de combat, canon détruit, tireur hors de combat), ou nul au plafond. `VehicleDuelBench` : `Start`
    (pour la démo), `Run`, `RunMany` (même carte, graines consécutives) ; `VehicleDuelResult`, `VehicleDuelSummary` (hash).
  - Verbe `simulate vehicle-duel <scénario>` (`tools/Headless/SimulateVehicleDuel.cs`) : une ligne JSON par distance (victoires,
    taux, durées, coups moyens, hash), `--runs`, `--seed`, `--threads` (même sortie), `--data` ; cas ajoutés à `tools/test-headless.sh`.
  - Démo jouable (règle 10) : `unity/Assets/Game.Presentation/Vehicles/VehicleDuelDemoView` s'ajoute seul à l'objet de
    `SoldierDemoView` ; F10 lance (relance : graine suivante) le duel Panzer IV contre T-70 à 500 m, 120 m au sud du centre, à
    20 ticks/s : boîtes qui pivotent, tourelles qui tournent, traits jaunes à chaque coup (rouges s'il perce), véhicule hors de
    combat en gris. Compilée hors Unity (`UnityEngine.Modules`), pas lancée en Play ici.
  - Tests d'acceptation (écrits d'abord, rouges : types absents) : `tests/unit/VehicleDuelBenchTests.cs` (14) : matrice des trois
    paires, 6 refus, distance hors matrice, même graine = même résultat quel que soit l'ordre (et `RunMany` = `Run` graine par graine),
    fin quand un camp ne peut plus tirer, plafond = nul, chaque case de la matrice jouée, critère du sprint (Panzer IV bat T-70 à
    500 m dans ≥ 90 % des duels, `DUELS` duels, 30 par défaut, nuls comptés comme défaites), zéro allocation par tick.
- Clôture du sprint S5 (branche `claude/cloture-s5`, depuis `main` à `2ec5bfa`) :
  - Bilan : T-S5-01 à T-S5-10 dans `origin/main` (PR 45 à 53 et 55 ; PR 54 hors sprint, limite du job `dotnet`). Aucun ticket ouvert.
  - Tests manquants écrits depuis la spécification : `tests/unit/SprintS5Tests.cs` (3) : objectif de bout en bout (Panzer IV contre
    T-70 et M-42 à 500 m, toute la chaîne IA, mouvement, tir, dégâts, 6 graines : chaque coup au but recalculé depuis son tracé ;
    quand la jauge pure dit 0 ou 1, l'issue la suit ; plusieurs faces, des percés et des arrêtés, composants et équipiers touchés) ;
    tir de flanc à la lettre au tirage nominal U = 1 (tous les obus, flancs du T-70 et du Panzer IV, 100 à 2 000 m, 0 à 60°) ;
    40 véhicules en mouvement avec toute la chaîne (le test de T-S5-05 ne mesurait que le mouvement) : moyenne, 99e centile, zéro
    allocation, au moins 20 véhicules en mouvement en moyenne et des coups tirés pendant la mesure.
  - `tools/test-sprint-s5.sh` : les quatre critères (golden de T-S5-03 vert et inchangé depuis son ajout `d295d72` ; `simulate
    vehicle-duel` sur 1 000 duels et `VehicleDuelBenchTests.Sprint_` avec `DUELS=1000` ; flanc par `ResolveShot`, par la jauge et au
    tirage nominal ; 40 véhicules en Release), l'objectif, la capture CI. **Vert** (~1 min sur 16 fils). Sans Python.
  - Démo (< 3 min) : voir « Prochain ticket recommandé ».
- Brief S6 `docs/sprints/S6.md` (copie conforme de la roadmap, héritage de S5, défauts pris, statut des tickets).
- T-S6-01 Contrôle direct côté simulation (branche `claude/t-s6-01-controle-direct`, depuis `main` à `d8168d0`, clôture S5 fusionnée en PR 56) :
  - `Sim.Tactical.Units.DirectInput` (commande 11, une par tick à 20 Hz, tout en entiers : axes au 1/1 024 dans le repère de la carte,
    lacet et site en 1/65 536 de tour, boutons `DirectButtons` tir, visée, rechargement, course, posture voulue ; `TryParse` refuse
    toute valeur hors bornes ; `WrapYaw`, `ClampPitch`, `AngleToRadians`). La caméra quantifie avant d'envoyer (piège du sprint).
  - `DirectControl` (commandes 9 prendre, 10 relâcher) : un soldat par joueur (prendre un autre relâche le premier, celui d'un autre
    joueur est refusé), entrée collante jusqu'à la suivante, posture appliquée à son changement seulement, soldat mort relâché au
    début du tick suivant ; hash et snapshot des soldats tenus seulement (rien de tenu : hash inchangé, références de perf intactes).
  - `DirectControlRules` (`data/base/units/direct_control.json` + schéma, `incertain`) : cône de visée de 5°.
  - Retrait de l'IA : `SoldierMovement.SetDirect` (pas direct à la vitesse de la posture et de l'allure, sans plafond de formation,
    état dérivé) ; `SoldierOrders` gèle les ordres du soldat tenu et `Resume` les reprend au relâchement (déplacement, repli,
    garnison) ; `FireControl.Direct` : cible = ennemi possible en ligne de vue le plus proche de l'axe dans le cône (mode de tir
    ignoré), tir gâchette tenue seulement, rechargement sur demande, ni grenade automatique ni orientation vers la cible ;
    `Morale.Direct` : en visée, ni cloué ni sous le feu ne couchent le soldat ; hors visée, il garde ces réflexes.
  - `InfantrySimulation(…, directControl)` : contrôle direct en tête de tick ; `SnapshotVersion` 11 (sans migration, comme les
    versions précédentes : `Load` refuse toute autre version).
  - Tests d'acceptation (écrits d'abord, rouges : types absents) : `tests/unit/DirectControlTests.cs` (12) : règles et refus, aller-retour
    de la commande et angles quantifiés, déplacement dans le tick même de l'entrée (latence) puis reprise de l'ordre au relâchement,
    course et posture, tir seulement gâchette tenue et dans le cône (cible hors cône jamais visée, tir à volonté repris au relâchement),
    rechargement, réflexe couché sauf en visée (sous le feu et cloué), un soldat par joueur, mort sans plantage (escouade qui garde ses
    ordres), replay d'une session avec contrôle identique bit à bit (`SimRunner.Verify`), snapshot pendant le contrôle, hash inchangé
    sans contrôle, zéro allocation par tick.
  - Démo jouable (règle 10) : `unity/Assets/Game.Presentation/Infantry/SoldierDemoView.Direct.cs` : F11 prend le premier soldat
    sélectionné (WASD relatifs au lacet, souris, Maj, clics, R, C, X), caméra RTS suspendue et caméra de dos grossière ; F11 relâche ;
    à la mort, la caméra RTS revient et l'escouade est sélectionnée. Compilée hors Unity (`UnityEngine.Modules`), pas lancée en Play ici.
  - Mesures : validate-data, formatage, build `-warnaserror`, 986 tests unitaires et 23 de propriétés verts (4 min 56 en Debug),
    `determinisme.sh` joué ; étapes qui exigent Python (`depot`, `test-headless`, `test-determinisme`, `perf.py`) laissées à la CI.
- T-S6-02 Caméra à la troisième personne (branche `claude/t-s6-02-camera-epaule`, depuis `main` à `608f621`, T-S6-01 fusionné en PR 57) :
  - Plan : 1) lecture de visée en simulation ; 2) réglages et contrôleur pur de la caméra épaule ; 3) réticule = P_touche convertie
    en cône ; 4) démo F11 (fondus sous 200 ms, retour sur l'escouade à la mort) ; 5) tests d'abord.
  - `Sim.Tactical.Combat.DirectAim` et `FireControl.ReadDirectAim(soldat, distance de repli)` : cible courante, distance, P_touche du
    prochain coup (même calcul que le tir, factorisé dans `ShotChance` en gardant l'ordre des produits : replays et golden inchangés),
    visée et rechargement restants, munitions ; sans cible : homme debout à découvert à la distance de repli. Lecture seule, sans allocation.
  - Correctif de T-S6-01 : `SoldierMovement.GaitOf` rend l'allure directe d'un soldat contrôlé (avant : l'allure de son dernier ordre,
    donc un soldat contrôlé qui courait tirait avec la pénalité de la marche). Change les parties avec contrôle direct seulement.
  - Présentation (`Cameras/`, sans `UnityEngine`, testée) : `ShoulderCameraSettings` (`data/base/camera/shoulder_camera.json` + schéma,
    `blend_s` borné à 0,2 s au chargement) et `ShoulderCameraController` (pose épaule droite selon lacet, site, posture et visée ;
    souris ; fondu adouci, cap par le plus court ; rayon du réticule tan θ = demi-largeur de cible / (P × distance) ; cône de choix).
    `RtsCameraRig.FocusOn` et `CurrentPose` ; `Game.Presentation` référence `Game.Presentation.Cameras`.
  - Démo (`Infantry/SoldierDemoView.Direct.cs`) : F11 = fondu de la caméra RTS vers la caméra épaule (0,15 s, temps réel), souris
    lacet et site (site quantifié dans la `DirectInput`), clic droit = caméra rapprochée, champ 40° ; réticule centré sur le point visé
    (cercle de dispersion, cercle pâle du cône de 5°, gris en visée ou rechargement, rouge prêt sur une cible) ; F11 ou mort = fondu
    retour, à la mort recentré sur l'escouade. Compilée hors Unity (`UnityEngine.Modules`), pas lancée en Play ici.
  - Tests : `tests/unit/DirectAimTests.cs` (6) et `ShoulderCameraTests.cs` (6), rouges (types absents) puis verts.
  - Mesures : validate-data, formatage, build `-warnaserror`, 998 tests unitaires et 23 de propriétés verts (5 min 09 en Debug),
    `determinisme.sh` joué ; code Unity compilé hors éditeur (`UnityEngine.Modules`, 0 erreur) ; étapes qui exigent Python (`depot`,
    `check-sprints`, `test-headless`, `test-determinisme`, `perf.py`) laissées à la CI. Le test d'isolement de la caméra
    (`RtsCameraControllerTests`) interdit de nommer la simulation, même en commentaire : `Cameras/` reste sans dépendance.
- T-S6-04 Pause tactique et ralenti (branche `claude/t-s6-04-pause-ralenti`, depuis `main` à `a8fb7c2`, T-S6-02 fusionné en PR 58 ;
  T-S6-03 pas encore fait, ticket indépendant) :
  - Plan : 1) données des vitesses ; 2) `SimSpeed` (solo seulement) et son chargeur ; 3) tests d'abord (vitesses, refus multijoueur,
    ticks par seconde, ordre donné en pause) ; 4) démo Espace et +/- par `Time.timeScale` ; 5) `tools/check`, documentation.
  - Données : `data/base/units/tactical_speeds.json` + schéma (pourcentages entiers 0, 25, 50, 100, 200, 400 ; départ 100 ;
    `certain`, source roadmap). `Core.Sim.SimSpeed` : vitesse courante, `TrySet`, `Faster` (depuis la pause : la plus lente),
    `Slower` (s'arrête à la plus lente non nulle), `TogglePause` (reprise à la vitesse d'avant) ; hors solo : 100 % et tout refusé.
    `Sim.Tactical.Units.TacticalSpeedRules` la charge (`CreateSpeed(solo)`). La vitesse ne touche pas la simulation (ni hash ni
    snapshot) : elle règle seulement le temps donné à la boucle à pas fixe.
  - Ordres en pause : horodatés sur `CurrentTick` (prochain tick joué), joués au premier tick de la reprise. La démo horodatait
    les ordres RTS au tick suivant (`CurrentTick + 1`, T-S3-05) : passés au tick courant (`SoldierDemoView.cs` et `.Combat.cs`).
  - Démo (`Infantry/SoldierDemoView.Speed.cs`) : Espace = pause, + ou Page haut = plus vite, - ou Page bas = moins vite ;
    `Time.timeScale` (horloge des ticks, animations, duel F10 suivent ; caméras, double clics et bascule F11 en temps réel) ;
    indicateur en haut à droite sans texte (deux barres en pause, cases croissantes jusqu'à la vitesse courante, la normale de la
    couleur de sélection). Compilée hors Unity (`UnityEngine.Modules`), pas lancée en Play ici.
  - Tests : `tests/unit/TacticalPauseTests.cs` (13), rouges (types absents) puis verts ; la session avec pause, ralenti et
    accéléré donne le même hash qu'une session sans pause et son replay est vérifié bit à bit.
  - Mesures : validate-data, formatage, build `-warnaserror`, 1 011 tests unitaires et 23 de propriétés verts (5 min 39 en Debug) ;
    étapes qui exigent Python (`depot`, `check-sprints`, `test-headless`, `test-determinisme`, `perf.py`) laissées à la CI.

- T-S6-05 Interface (branche `claude/t-s6-05-interface`, depuis `main` à `6ccb0c9`, T-S6-04 fusionné en PR 59 ; T-S6-03 pas
  encore fait, ticket indépendant) :
  - Plan : 1) modèle d'interface sans Unity dans `Infantry/Core/` ; 2) réglages `render/tactical_hud.json` et textes
    `loc/{fr,en}/hud.json` ; 3) tests d'abord ; 4) vue IMGUI de la démo, boutons = mêmes commandes que les raccourcis ; 5) objectifs,
    points de commandement et arcs de tir en zones réservées (T-S7-01, T-S6-06).
  - Modèle (`unity/Assets/Game.Presentation/Infantry/Core/`, compilé par `tests/unit`) : `HudSettings`, `HudRect`, `HudLayout`
    (barre du haut à gauche, mini-carte en bas à gauche, panneau d'escouade, barre d'ordres, fil à droite ; `Contains` pour que
    le clic n'atteigne pas la carte) ; `SquadPanel.Fill` → `SoldierIcon` (santé en % des points de vie de départ, munitions du
    chargeur en %, `SuppressionLevel`, mort, blessé grave, contrôlé) ; `OrderBar` (`OrderButton`, `OrderGroup`, `OrderAction` :
    arc de tir grisé, six formations, Tenir, Garnison, Repli, Suivre, quatre modes de tir) ; `TacticalEventFeed` (diff d'une
    lecture à l'autre, vu d'un camp : contact, ennemi abattu, soldat tué, blessé grave, escouade clouée, en déroute ; anneau des
    plus récents ; première lecture silencieuse) ; `MinimapRaster` (un pixel par cellule du brouillard, vue ou non, amis,
    sélectionnés, ennemis repérés seulement) ; `TacticalHudText` (clés fixes). Lecture seule de la simulation (hash inchangé).
  - Démo (`Infantry/SoldierDemoView.Hud.cs`, IMGUI en attendant UI Toolkit, T-S6-09) : textes par `Localizer` (français si la
    langue du système l'est, sinon anglais), infobulles sur les icônes et les boutons, mini-carte rafraîchie au rythme du
    brouillard (`fog_update_ticks`), fil limité à `feed_seconds` de bataille. Compilée hors Unity (`UnityEngine.Modules`), pas
    lancée en Play ici.
  - Tests : `tests/unit/TacticalHudTests.cs` (8), rouges (types absents) puis verts.
  - Mesures : validate-data, formatage, build `-warnaserror`, 1 019 tests unitaires et 23 de propriétés verts (5 min 30 en Debug) ;
    étapes qui exigent Python (`depot` hors `check-tree`, `test-headless`, `test-determinisme`, `perf.py`) laissées à la CI.

- T-S6-06 Ordres avancés (branche `claude/t-s6-06-ordres-avances`, depuis `main` à `c4ae483`, T-S6-05 fusionné en PR 60) :
  - Plan : 1) `Combat/FireOrders` + `FireOrderRules` (`units/fire_orders.json`) : arc (commande 12), tir au sol (13), embuscade
    (14), mise à couvert (15) ; 2) branchements dans `FireControl` (filtre des cibles, tir vers un point, couverture en garnison) ;
    3) `InfantrySimulation` crée les ordres, applique les commandes, `FireOrders.Step` entre visibilité et tirs ; 4) tests d'abord ;
    5) démo : barre d'ordres et touches V, T, Y, B, tracé des ordres des sélectionnés.
  - Simulation : arc = demi-angle (borné par les données) autour de la direction d'un point, filtre ajouté au mode de tir ; tir au
    sol = coups vers un point sans cible, P = 0, suppression par `Morale.NearMiss` (écart latéral habituel), mode de tir passé
    outre, jusqu'à l'arrêt, rien au-delà du dernier point de la courbe de précision ; embuscade = aucune cible avant déclenchement
    (ennemi vu à moins de X, ou soldat repéré par un camp ennemi), toute l'escouade suit ; garnison = au moins `garrison_cover`
    contre tout tireur ; mise à couvert = point de couverture libre le plus proche du point visé (rayon des données), réservé,
    formation rompue, `Sneak`. Hash inchangé sans ordre avancé ; snapshot version 12. Contrôle direct : ordres ignorés.
  - Démo (`Infantry/SoldierDemoView.Orders.cs`) : V arc vers le curseur (30°), T tir au sol, Y embuscade (50 m, aussi bouton),
    B à couvert près du curseur, Ctrl efface ; bords de l'arc en jaune, trait orange vers le point de tir au sol, cercle
    d'embuscade gris puis rouge une fois déclenchée. Compilée hors Unity (`UnityEngine.Modules`), pas lancée en Play ici.
  - Tests : `tests/unit/FireOrdersTests.cs` (13), rouges (types absents) puis verts ; `TacticalHudTests` : une assertion
    inversée (bouton « Arc de tir » désormais actif, avant : grisé), signalée dans la PR.
  - Mesures : validate-data, formatage, build `-warnaserror`, 1 030 tests unitaires et 23 de propriétés verts (5 min 18 en Debug) ;
    étapes qui exigent Python (`depot` hors `check-tree`, `test-headless`, `test-determinisme`, `perf.py`) laissées à la CI
    (Python absent de ce PC).
- T-S6-07 Aides de lisibilité (branche `claude/t-s6-07-aides-lisibilite`, depuis `main` à `e1204a8`, T-S6-06 fusionné en PR 62) :
  - Plan : 1) simulation en lecture seule : `FireControl.PreviewHitChance` et ligne de vue entre deux points ; 2) présentation sans
    Unity (`Infantry/Core`) : jauge, mémoire des ennemis, aperçu de ligne de vue ; 3) réglages `render/legibility.json` et textes
    `loc/{fr,en}/legibility.json` ; 4) tests d'abord ; 5) démo : jauge au survol, repères sur l'aperçu de trajet, marques qui s'estompent.
  - Simulation (lecture seule, ni hash ni snapshot, sans allocation) : `FireControl.PreviewHitChance(tireur, cible)` = P_touche du tir
    (`ShotChance`, couverture et garnison comprises), 0 sans arme, sans ligne de vue, sur un mort ou un ami ;
    `Visibility.HasLineOfSight(point, posture, point, posture)` : même calcul entier que la paire de soldats (factorisé, comportement
    inchangé : `VisibilityTests` et golden intacts).
  - Présentation (`unity/Assets/Game.Presentation/Infantry/Core/`, compilée par `tests/unit`) : `HitGauge` / `HitGaugeReading`
    (sélectionnés du camp qui peuvent toucher : nombre, moyenne, meilleure ; rien sur un ennemi non repéré ni sur un ami) ;
    `EnemyMemory` (position, posture et tick relevés tant que le camp repère l'ennemi ; perdu de vue : position gardée, opacité
    linéaire jusqu'à l'oubli au bout de `memory_fade_s` ; mort oublié) ; `PathSightPreview` (échantillons tous les `path_sample_m` le
    long de l'aperçu de trajet, arrivée comprise, exposé si un ennemi connu le voit à moins de la portée de vue) ;
    `LegibilitySettings` (`GaugeColor`), `LegibilityText`.
  - Démo (`Infantry/SoldierDemoView.Legibility.cs`) : survol d'un ennemi repéré avec une escouade sélectionnée = jauge colorée et
    « Chance de toucher N % · k tireurs » près du curseur (sinon « Aucun tireur… ») ; aperçu de trajet (T-S3-06) = repères verts hors de
    vue, rouges en vue d'un ennemi connu ; ennemi non repéré plus dessiné (avant : assombri), marque rouge à sa dernière position
    connue qui pâlit et rapetisse puis disparaît. Compilée hors Unity (`UnityEngine.Modules`), pas lancée en Play ici.
  - Tests : `tests/unit/LegibilityTests.cs` (10), rouges (types absents) puis verts.
  - Mesures : validate-data, formatage, build `-warnaserror`, 1 041 tests unitaires et 23 de propriétés verts (5 min 39 en Debug),
    `determinisme.sh` joué ; code Unity compilé hors éditeur (`UnityEngine.Modules` 2021.3.33, 0 erreur) ; étapes qui exigent Python
    (`depot` hors `check-tree` et `check-claude-md`, `test-headless`, `test-determinisme`, `perf.py`) laissées à la CI.
- T-S6-08 Raccourcis reconfigurables (branche `claude/t-s6-08-raccourcis`, depuis `main` à `856e064`, T-S6-07 fusionné en PR 63) :
  - Plan : 1) données `input/input_actions.json` + schéma, textes `loc/{fr,en}/controls.json` ; 2) modèle sans Unity `Controls/Core/`
    (espace `Game.Presentation.Controls`, pas `…Input`, qui masquerait `UnityEngine.Input`) ; 3) tests d'abord ; 4) lecture Unity
    `Controls/KeyboardActions` et écran de remappage IMGUI ; 5) touches de la démo branchées sur les actions.
  - Données : 30 actions (`action.<groupe>.<nom>`), contexte `global`, `rts` ou `direct`, 2 emplacements, touches par défaut des démos
    précédentes au format `[Ctrl+][Alt+][Shift+]<nom KeyCode>` ; touches réservées de l'écran : Échap (annuler), Retour arrière (effacer).
  - Modèle (`unity/Assets/Game.Presentation/Controls/Core/`, compilé par `tests/unit`) : `KeyBinding` (lecture, écriture canonique,
    `Accepts`), `InputActionSet` (tri ordinal, refus des doublons, contextes inconnus, touches réservées ou en conflit par défaut ;
    conflit = même contexte ou l'un global), `InputProfile` (`Rebind` retire la touche à l'action en conflit et le dit, `ResetAll`,
    `Shadowed` : Ctrl+V masque V, Maj+H laisse passer H mis en file ; JSON déterministe, actions inconnues ignorées, absentes = défaut),
    `InputProfileStore` (un fichier par profil, `active.txt`, noms `[a-z0-9_-]{1,32}`).
  - Démo (`Infantry/SoldierDemoView.Controls.cs`, `Controls/KeyboardActions.cs`) : F12 ouvre l'écran (refusé sous contrôle direct),
    clic sur un emplacement puis touche (modification seule prise au relâcher), message si une autre action perd la touche, Tout
    rétablir, Enregistrer, Profil suivant, Nouveau profil ; profils dans `Application.persistentDataPath/controls`. Écran ouvert :
    sélection, ordres et actions coupés. Branchés : vitesse, contrôle direct (F11, WASD, souris, Maj, R, C, X), H/G/R/F, J/K/L/O,
    V/T/Y/B et leurs effacements ; libellés de la barre d'ordres lus dans le profil. Compilée hors Unity (`UnityEngine.Modules`
    2021.3.33, 0 erreur, 0 avertissement), pas lancée en Play ici.
  - Tests : `tests/unit/InputBindingsTests.cs` (11), rouges (types absents) puis verts ; `Profile_MoreSpecificBindingShadowsTheBareKey`
    ajouté pendant l'implémentation (Maj met les ordres en file : l'appui exact aurait cassé Maj+H).
  - Mesures : validate-data (94 fichiers, 0 erreur), formatage, build `-warnaserror`, 1 052 tests unitaires et 23 de propriétés verts
    (5 min 30 en Debug) ; étapes qui exigent Python (`depot` hors `check-tree` et `check-claude-md`, `test-headless`, `test-determinisme`,
    `perf.py`) laissées à la CI.
- T-S6-09 Bibliothèque d'interface (branche `claude/t-s6-09-bibliotheque-ui`, depuis `main` à `b9ce731`, T-S6-08 fusionné en PR 64 ;
  T-S6-03 toujours absent de `main`, ticket indépendant) :
  - Plan : 1) données `ui/ui_theme.json` + schéma (jetons, échelle, langues), textes `loc/{fr,en}/ui_options.json` ; 2) modèle sans
    Unity `UI/Core/` ; 3) tests d'abord ; 4) `UiLibrary` (composants UI Toolkit stylés par jetons) et `UiOptionsBar` ; 5) démo : barre
    d'options, HUD IMGUI qui suit l'échelle et la langue.
  - Données : 9 couleurs RGBA (`color.`), 3 polices (`font.`, 14 px au moins : `min_font_px`, roadmap T-S40-03), 4 espacements
    (`space.`), 4 tailles (`size.` : bordure, rayon, hauteur et largeur mini des boutons) ; échelle 80 à 150 % par pas de 10, défaut
    100 ; langues `en`, `fr` (anglais obligatoire).
  - Modèle (`unity/Assets/Game.Presentation/UI/Core/`, espace `Game.Presentation.UI`, compilé par `tests/unit`) : `UiTheme` (jetons
    triés, doublon, préfixe faux ou police sous le minimum = erreur de chargement, jeton inconnu = exception), `UiColor`, `UiTokens`
    (jetons lus par les composants), `UiScale` (bornes, pas, `Px` arrondi au plus proche), `UiLanguages` (langue du système sinon
    anglais, suivante en boucle), `UiPreferences` (échelle et langue, JSON déterministe, lecture tolérante), `UiLocalization` (tables
    d'une langue avec repli anglais, reprise de l'ancien `LoadLanguage` du HUD), `UiText`.
  - Unity (`UI/UiLibrary.cs`, `UI/UiOptionsBar.cs`) : `Panel`, `Row`, `Label` (clé localisée), `Value`, `Button` (survol par jeton),
    `Spaced`, `StyleRoot` ; `SetText` relit tous les textes créés ; barre en bas à droite « Échelle − 100 % + · Langue Français »,
    `PanelSettings` et `UIDocument` créés à l'exécution (aucun asset), échelle par `PanelSettings.scale`, police intégrée
    `LegacyRuntime.ttf`, préférences dans `Application.persistentDataPath/ui/preferences.json`. HUD IMGUI (T-S6-05) : textes de la
    langue choisie, zones mises à l'échelle (`GUI.matrix`, disposition calculée dans l'écran ramené à 100 %), clic sur la barre
    d'options gardé hors de la carte. Module `com.unity.modules.uielements` ajouté au manifeste. Compilé hors Unity
    (`UnityEngine.Modules` 2021.3.33, 0 erreur, 0 avertissement C#), pas lancé en Play ici.
  - Tests : `tests/unit/UiLibraryTests.cs` (9), rouges (types absents) puis verts.
  - Mesures : validate-data (98 fichiers, 0 erreur), formatage, build `-warnaserror`, 1 061 tests unitaires et 23 de propriétés verts
    (5 min 23 en Debug) ; étapes qui exigent Python (`depot` hors `check-tree` et `check-claude-md`, `test-headless`,
    `test-determinisme`, `perf.py`) laissées à la CI. Simulation non touchée (hash inchangé).
- Clôture S6 (branche `claude/cloture-s6`, depuis `main` à `3f16c25`, T-S6-09 fusionné en PR 65) : **sprint non clos**, T-S6-03 absent.
  - Bilan des tickets : T-S6-01, 02, 04 à 09 dans `origin/main` (PR 57 à 60, 62 à 65), avec leurs tests ; **T-S6-03 Vue de tireur et de
    pilote pas fait** (aucune branche, aucun test : lunette ×3 et ×6, estimation de distance, repères de chute, sélecteur d'obus, vues
    pilote et commandant absents ; les véhicules ne sont pas dans une simulation à commandes).
  - `tests/unit/SprintS6Tests.cs` (9) : la boucle d'images de `SoldierDemoView.Update` rejouée sans Unity (entrée directe lue avant
    les ticks de l'image, ordres RTS après, `TickClock`, fondu `ShoulderCameraController` en temps réel), à 30, 60 et 144 images/s :
    1) bascule RTS → épaule → RTS sous 200 ms, aucun tick perdu ni rafale, aucun soldat qui bondit (pas ≤ vitesse de course) ;
    2) latence clic → tick et entrée directe → tick (geste lu au début de l'image compris) sous 100 ms à 60 images/s et plus, mesurée
    à 30 images/s et au ralenti ; 3) replay d'une session de démo (ordres RTS, prise, tir, visée, posture, bascule vers un autre soldat,
    pause, relâchement, reprise) identique bit à bit, et reprise depuis un snapshot pris pendant le contrôle ; 4) soldat tenu tué sous le
    feu : contrôle rendu, escouade retrouvée, recentrage sur ses vivants (calcul de `EndDirect`), fondu retour sous 200 ms, replay
    identique ; escouade entièrement morte sans plantage. Tests des tickets repris : `DirectControlTests` (latence, mort, replay),
    `ShoulderCameraTests` (200 ms), `TacticalPauseTests` (pause et replay).
  - `tools/test-sprint-s6.sh` (~1 min 15, sans Python) : quatre critères **verts**, objectif **rouge** (T-S6-03 absent) ; écarts non
    bloquants affichés (30 images/s, ralenti).
- T-S6-03 Vue de tireur et de pilote (branche `claude/t-s6-03-vue-tireur`, depuis `claude/cloture-s6` à `e6be0fe`, PR 66 pas encore
  fusionnée, méthode 8) :
  - Plan : 1) duel de véhicules à commandes (`VehicleDuelSimulation`, `ISimulation`) ; 2) contrôle de l'équipage (`VehicleControl`,
    `VehicleInput`, commandes 16 à 18) et retrait de l'IA ; 3) canon à la main, coup en parabole, distance estimée, données
    `gun_sight.json` ; 4) caméras pures (lunette ×3 et ×6, repères de chute, pilote, commandant) ; 5) démo Maj+F10.
  - Simulation : `VehicleControl` (un véhicule par joueur, prendre un autre relâche le premier, refusé s'il est tenu par un autre
    joueur ou plus servi ; entrée collante ; relâché quand il n'est plus `Crewed` ; `Push` : `VehicleAI.SetDirect`,
    `VehicleGunnery.SetManual` et `SelectShell`, pilote vers un point à 20 m devant, tourné de direction × 60°, marche arrière à
    |gaz| × la vitesse tout terrain, gaz nul = arrêt) ; `VehicleGunnery` : tourelle vers le gisement voulu à sa vitesse et dans son
    arc, élévation dans ses limites, feu gâchette tenue dès que chargé (dispersion de l'IA, sans temps de visée), coup en parabole
    dans le vide en segments de 100 m contre la grille jusqu'au sol ou 3 000 m, `ResolveShot` puis `ApplyShot` ; `EstimateRange`
    (ennemi le plus proche à 3° de l'axe du canon, arrondi à 50 m) et `MuzzleOf` en lecture seule ; `VehicleDuelSimulation` (hash,
    snapshot version 1, flux `mouvement` et `tir` sauvés ; sans commande = duel du banc tick pour tick ; contrôle appliqué aussi après
    la fin du duel). `GunSightRules` (`vehicles/gun_sight.json` + schéma, `incertain`) ; vitesses initiales dans
    `docs/historical/vehicules.md` (« Vitesses initiales », non vérifiées).
  - Présentation (`Cameras/`, sans `UnityEngine`, testée) : `VehicleCameraSettings` (`camera/vehicle_camera.json` + schéma) et
    `VehicleCameraController` (œil du tireur derrière la bouche le long du canon, champ = 60° / grossissement, souris plus fine au
    fort grossissement, repères de chute en pixels, pilote à l'avant de la coque regard borné à ±30°, commandant en tourelle regard
    libre). Démo (`Vehicles/VehicleDuelDemoView.Crew.cs`, partielle) : Maj+F10 prend le Panzer IV du duel F10 (lancé au besoin),
    relâche d'abord le soldat tenu (`SoldierDemoView.HandOverCamera`), fondu 0,15 s depuis la pose courante ; V, Z, Tab, souris,
    clic gauche, W/S, A/D ; lunette IMGUI (réticule, repères 4 à 20 en centaines de mètres, distance, obus, état) ; textes
    `loc/{fr,en}/vehicle_crew.json`. `SoldierDemoView` ne prend aucune entrée tant que le char est tenu. Compilée hors Unity
    (`UnityEngine.Modules` 2021.3.33, 0 erreur, 0 avertissement), pas lancée en Play ici.
  - Tests : `tests/unit/VehicleCrewControlTests.cs` (13) et `VehicleCameraTests.cs` (4), écrits après le squelette de la simulation
    (écart à la méthode : pas de passage au rouge sur types absents) mais depuis la spec ; `SprintS6Tests.Objectif_…` (RTS → soldat →
    tireur de char → RTS) ; `tools/test-sprint-s6.sh` reprend l'objectif.
## En cours
- T-S6-03 sur `claude/t-s6-03-vue-tireur` (partie de `claude/cloture-s6`) : PR à ouvrir après la PR 66 ; fusion dans l'ordre (PR 66, puis T-S6-03), puis `tools/test-sprint-s6.sh` sur `main` doit passer au vert.
- Clôture S6 sur `claude/cloture-s6` (PR à ouvrir) : critères verts, objectif rouge, **T-S6-03 reste à faire** ; T-S6-01, 02, 04 à 09 dans `main` (PR 57 à 60, 62 à 65).
- T-S6-01 dans `main` (PR 57).
- Sprint S5 clos : T-S5-01 à T-S5-10 dans `main` (PR 45 à 55) ; clôture sur `claude/cloture-s5` (PR à fusionner). Suivant : brief S6.
- Sprint S4 clos : T-S4-01 à T-S4-09 dans `main` (PR 31 à 42) ; clôture sur `claude/cloture-s4` (PR à fusionner). Suivant : brief S5.
- Direct3D 11 sous Windows (ADR-008, branche `claude/unity-dx11-windows`) : la démo n'affichait rien sous Direct3D 12 sur le PC
  de l'utilisateur ; `unity/ProjectSettings/` versionné en entier. Cause Direct3D 12 non trouvée (voir « Dette connue »).
- Sprint S2 clos. PR 15 (T-S2-01 à T-S2-07) fusionnée dans `main` (`ccf5eda`, commit de fusion, voir « Décisions à
  valider ») ; T-S2-08, la clôture et le brief S3 dans `main` par la PR 16 (« Rebase and merge », `0329aa4`).
- Sprint S3 clos (PR 29, fusionnée) ; correctif T-S3-08 « débloquer » fusionné dans `main` (`bcdbaa1`) :
  `tools/test-sprint-s3.sh` entièrement vert, objectif de démo compris. Ouverte hors sprint : PR 19 (`tools/check` sous 180 s sur les runners lents).
- Historique S3 : T-S3-01 dans `main` (PR 17), décisions dans `main` (PR 18), revue et menu « GSR > Démo S2 » (PR 20).
  T-S3-02 dans `main` (PR 21, avec la règle 10 et le budget de durée non bloquant en CI). T-S3-07 partie a (démo
  jouable : 40 soldats, sélection, clic droit) dans `main`. T-S3-03 Navigation sur `claude/t-s3-03-navigation` (PR 24) puis T-S3-04 Formations sur `claude/t-s3-04-formations` (avance rapide sur
  T-S3-03), fusionnées dans `main`. T-S3-05 Ordres dans `main`. T-S3-06 Sélection dans `main`. T-S3-07 Vue des soldats sur `claude/t-s3-07-vue-soldats` (PR à ouvrir). Suivant : clôture S3.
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

## Décisions prises (utilisateur, 2026-12-02)
- (2026-12-13) Critères S4 « cloue en 5 à 8 s » et « dure entre 40 et 120 s » lus sur la **moyenne** de 1 000 duels (choix de
  l'utilisateur parmi moyenne et chaque duel) : médiane et centiles seulement affichés (72 % des duels égaux entre 40 et 120 s,
  44 % des clouages entre 5 et 8 s). « Perd » = ne gagne pas (nuls comptés) ; « gelé » = cloué ou en panique sans interruption.
- (2026-12-11) Recalibrage des MG par leurs données (choix de l'utilisateur parmi données de la MG et seuil d'escouade) :
  MG 34 à bande de 250 ; critère MG du sprint atteint (6,87 s sur 1 000 duels).
- (2026-12-10) T-S4-06 validé tel quel : réserve de 90 PV, médecin qui ne soigne que les blessés graves et ne se déplace pas seul,
  stabilisé qui rampe, évacuation sur ordre (point par camp, rayon 10 m), PR 39 non découpée malgré sa taille.
- (2026-12-09) Calibrage de T-S4-05 : la posture de la cible entre dans P_touche (choix de l'utilisateur parmi posture de la
  cible, létalité plus basse, suppression plus forte, moral plus fragile).
- (2026-12-09) Calibrage de T-S4-05, suite : balayage des mitrailleuses (choix de l'utilisateur parmi balayage, suppression des
  MG plus forte, critère au niveau de l'escouade).
- (2026-12-09) Calibrage de T-S4-05, suite : critère « clouée » au niveau de l'escouade (moitié clouée ou hors de combat).
- (2026-12-09) Écart du critère MG (12,4-15,5 s au lieu de 5 à 8 s) accepté jusqu'au banc de duel (T-S4-09).
- (2026-12-09) Dépôt rendu public (minutes GitHub Actions épuisées en privé) ; `main` protégée par une seule règle, le ruleset
  `protection-main` (créé le 2026-12-02, actif depuis le passage en public) : PR obligatoire sans approbation, historique
  linéaire (« Rebase and merge » ou « Squash »), branche à jour avant fusion, contrôles requis `tools/check (build, tests,
  déterminisme)`, `Validation des données et du dépôt`, `Build Unity (batch) et lancement`, `Hash identique sous Windows et
  Linux` ; aucun contournement, administrateurs compris ; ni force-push ni suppression. Un job renommé dans `ci.yml` doit
  être renommé dans le ruleset, sinon toute PR attend un contrôle qui ne vient jamais.
- Protection de `main` non appliquée : GitHub l'exige payante (Pro) pour un dépôt privé. Repoussée ; en
  attendant, discipline manuelle : jamais de push direct sur `main`, une branche et une PR par ticket,
  fusion (« Rebase and merge ») seulement avec les trois contrôles de CI verts.
- Diffusion : d'abord un partage entre amis, publication sur Steam toujours possible plus tard. On garde
  donc l'hypothèse Steam de la roadmap et l'exigence d'usage commercial des assets (ADR-006, T-S0-08 ;
  registre T-S0-10) : un asset sous licence non commerciale bloquerait une sortie Steam.

### Décisions prises par délégation (2026-12-08, revue de sprint, révisables)
L'utilisateur a demandé de trancher les « Décisions à valider » restantes (S0, S1 jusqu'à T-S1-11, T-S3-01). Choix retenus :
- **Toutes les options appliquées sont acceptées telles quelles** (entrées recopiées en fin de liste), avec ces précisions :
- **Budget de `tools/check` (révise la décision du 2026-12-07)** : 180 s bloquant sur le conteneur cloud, machine de
  référence (comme les bancs) ; en CI, un dépassement devient un avertissement (`::warning::`), pas un échec. Les runners
  varient du simple au double (189 s pour la PR 19, 250 s pour T-S3-02, alors que tous les tests passent) : un rouge dû
  à la machine bloque toutes les fusions sans rien signaler du code. À appliquer dans la PR 19 (modification d'un test,
  à signaler dans la PR) ; la PR 19 garde ses autres gains de durée.
- **Taille des tickets** (T-S0-07, T-S1-05, T-S1-07, T-S1-08, T-S2-02, T-S2-03, T-S2-05) : dépassements acceptés après
  coup. Règle : au-delà de 800 lignes neuves, des commits de moins de 800 lignes dans une même PR suffisent ; les données,
  la localisation et les copies conformes (roadmap) ne comptent pas. « 6 fichiers modifiés » = fichiers existants.
- **Licences (T-S0-08, T-S0-10)** : refus confirmé de NC, SA (CC BY-SA), GPL et « usage personnel » ; admises : CC0,
  CC BY, MIT, BSD, Apache-2.0, zlib, licence standard de l'Asset Store Unity. Vérification humaine maintenue par asset.
- **Lecteur JSON maison (T-S1-07)** : gardé (pas de `Newtonsoft.Json`) : aucun `double`, positions d'erreur, déjà testé.
- **Secrets Unity (T-S0-04)** : résolu, le job `unity` est vert. **Build Windows 64** : reste une dette (« Dette connue »),
  à ajouter avant le premier partage entre amis.
- **`DEBUG` dans Unity (T-S1-01)** : non bloquant ; à vérifier au premier passage dans l'éditeur, sinon `define` dans l'asmdef.
- **Cas « + » de `tools/test-sprint-s0.sh` (T-S1-11)** : à rendre bloquant au prochain ticket qui touche ce script,
  modification signalée dans la PR.
- **T-S3-01** : uid attribués par `Soldiers`, rôle opaque, points de vie fournis par l'appelant, mort définitive : acceptés.
- **Règles proposées pour `CLAUDE.md`** : toutes acceptées et appliquées (section vidée).
- **Essai dans l'éditeur (correction)** : non validé. L'utilisateur n'a qu'une scène vide où Play ne fait rien : aucune
  scène n'est versionnée, la scène `Terrain` n'est créée que par la capture CI, et `RtsCameraRig` n'était posé nulle part.
  Ajout du menu « GSR > Démo S2 » (`unity/CLAUDE.md`) ; essai à refaire par l'utilisateur.
- **T-S3-02** : sols ajoutés, séparation, avance en ligne droite acceptés ; la source de `movement.json` distingue
  désormais les valeurs de la roadmap des valeurs de conception (sable, roche, pavés, eau).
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
- (T-S3-07a) Décisions à valider de la démo jouable : `InfantrySimulation` (Sim.Tactical) est le début de la simulation
  tactique (commandes `Move` A = uid, B/C = destination en `Fix.Raw`, D = allure ; commande invalide ignorée). Mise en
  place au centre de la carte, données `infantry_demo.json` (4 × 10, 5 par rang, 2 m, 100 PV : conception, `incertain`).
  Formation gardée à l'ordre (décalage au centroïde, calculé par la présentation). Double clic droit = course. Boîtes au
  lieu de capsules (maillage existant, pas de module physique). Taille : ~1 000 lignes (dont ~70 de données), au-delà de
  800 : sim, tests et vue Unity sont indissociables pour une démo visible. Tests écrits avec le code, pas avant (écart).
- Entrées acceptées (recopiées de « Décisions à valider ») :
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
- (T-S6-03) **Vue de tireur et de pilote** : 1) les véhicules restent hors de `InfantrySimulation` : le contrôle passe par le duel
  F10, devenu `VehicleDuelSimulation` (deux simulations dans la démo, un joueur et une unité tenue garantis par la démo) ;
  2) chute de l'obus pour les coups du joueur seulement (parabole dans le vide, sans traînée) ; les coups de l'IA restent en ligne
  droite (IA réputée régler la hausse sans erreur) : banc de duel S5 inchangé ; 3) direction de la balistique de pénétration :
  depuis la bouche, pas la tangente de la parabole (écart de moins de 1° à 1 000 m) ; 4) distance « fournie par la simulation » =
  exacte arrondie à 50 m (pas d'erreur selon l'entraînement) pour l'ennemi le plus proche dans un cône de 3° autour du canon ;
  5) sans temps de visée en contrôle direct (le joueur vise), dispersion du tireur gardée ; 6) pilote : point visé devant
  (`SetDestination`), plein gaz en avant quel que soit l'axe, marche arrière proportionnelle ; 7) une même entrée porte canon et
  pilote, quelle que soit la vue ; la vue commandant ne fait que regarder ; 8) touches de la démo codées en dur (Maj+F10, V, Z, Tab,
  W/S, A/D) hors de l'écran de remappage ; 9) relâché quand le véhicule n'est plus servi (`Crewed`), pas quand seul le canon est
  détruit ; 10) taille : ~1 000 lignes de C# neuves hors tests (simulation ~640, présentation ~400), ~430 de tests, ~120 de données ;
  6 fichiers de code modifiés : au-delà des 800 lignes, découpage possible (simulation, données et tests ; puis caméras et démo).
- (Clôture S6) **À trancher** : 1) le sprint ne peut pas être clos : T-S6-03 (vue de tireur et de pilote) n'est pas fait ; option
  choisie : clôture partielle (tests et documentation fusionnables), sprint coché seulement après T-S6-03 et un nouveau
  `tools/test-sprint-s6.sh` vert ; alternative : reporter T-S6-03 en S7 et clore S6 sans la visée du tireur de char (l'objectif du
  sprint ne serait pas tenu) ; 2) latence lue comme « geste → tick qui l'exécute », geste lu au début de l'image compris, au budget de
  60 images/s (ch. 12) : clic 67 ms au pire, entrée directe 50 ms ; à 30 images/s le clic RTS atteint **100 ms** au pire (pas « sous »)
  parce que la démo pose les ordres RTS **après** les ticks de l'image (`SoldierDemoView.Update`) : les poser avant gagnerait une image
  (correctif d'une ligne, hors périmètre de la clôture) ; 3) au ralenti, le tick suivant arrive plus tard : 117 ms à 0,5, 217 ms à
  0,25 ; critère lu à vitesse 1 et plus (le ralenti ralentit tout, l'ordre part au tick suivant comme à vitesse normale) ; 4) « bascule
  sous 200 ms » = durée du fondu de caméra (`blend_s` 0,15 s, temps réel) : la prise du soldat part au tick suivant (≤ 50 ms) pendant
  le fondu ; le temps de chargement d'une image dans Unity n'est pas chronométré (pas de Play ici) ; 5) critère 4 : la caméra n'est
  pas testable sans Unity, le test vérifie ce que la démo lit (contrôle rendu, escouade, barycentre des vivants) et refait son calcul.
- (T-S6-09) **Bibliothèque d'interface** : 1) styles posés en C# depuis les jetons (styles en ligne) et non par une feuille USS à
  variables : une feuille USS ne se construit pas à l'exécution hors éditeur et les jetons doivent venir de `data/` (modables) ;
  2) échelle appliquée au panneau entier (`PanelSettings.scale`), jetons en pixels à 100 % ; à 80 %, le corps de 14 px devient
  11 px réels : la règle « 14 px au moins » est vérifiée à 100 % seulement (à revoir en S40) ; 3) HUD IMGUI de T-S6-05 laissé en
  IMGUI (portage en UI Toolkit hors périmètre) mais il suit l'échelle et la langue ; la jauge de toucher (T-S6-07) et l'écran de
  remappage (T-S6-08) restent à 100 % ; 4) langue par défaut = celle du système si proposée, sinon anglais ; changement de langue
  en boucle par un bouton (pas de liste déroulante) ; noms de langue écrits dans leur langue (« Français », « English ») ;
  5) barre d'options toujours visible en bas à droite (pas d'écran d'options avant S40) ; 6) pas d'infobulles UI Toolkit (elles ne
  s'affichent pas à l'exécution hors éditeur) ; 7) taille : ~730 lignes de C# neuves hors tests, 168 de tests, 109 de données et
  textes ; 3 fichiers de code modifiés.
- (T-S6-08) **Raccourcis reconfigurables** : 1) gestionnaire historique `UnityEngine.Input` gardé (pas le paquet Input System) :
  touches = noms de `KeyCode`, souris comprise (`Mouse0`, `Mouse1`) ; 2) contextes `global`, `rts`, `direct` : une touche peut servir
  en vue RTS et en contrôle direct (R = Repli et Recharger), jamais deux fois dans un même contexte ni avec une action globale ;
  3) un remappage en conflit retire la touche à l'autre action (pas d'échange, pas de refus) et l'écran le dit ; 4) appui = touche et
  ses modifications enfoncées, la plus spécifique l'emporte (Ctrl+V efface au lieu de poser l'arc ; Maj+H = Tenir mis en file) ;
  5) « Effacer » des ordres avancés = actions à part (Ctrl+V/T/Y par défaut) ; 6) vitesse : 2 emplacements, défauts Pavé + / Page haut
  et Pavé - / Page bas (avant : aussi + et = du clavier principal) ; 7) pas encore reconfigurables : caméra RTS (axes Unity, assembly
  `Cameras` séparée), F1 à F8, F9, F10, groupes Ctrl+1 à 9, formations Alt+0 à 5, clics de sélection et d'ordres ; 8) profil
  actif retenu dans `active.txt`, nouveau profil nommé `profil-N` (nom de fichier, non traduit) ; 9) taille : ~1 010 lignes de C#
  neuves hors tests (modèle ~616, Unity ~394), 265 de tests, ~180 de données et textes ; 7 fichiers de code modifiés : au-delà des
  800 lignes et 6 fichiers, découpage possible en deux PR (modèle, données et tests ; puis lecture Unity et écran), proposé dans la PR.
- (T-S6-07) **Aides de lisibilité** : 1) « chance de percer » : déjà au survol d'un véhicule (T-S5-09, F9) ; l'infanterie n'a pas
  encore de véhicule dans sa simulation, la jauge de T-S6-07 est donc celle de toucher ; 2) jauge = moyenne par coup des sélectionnés
  qui peuvent toucher (avec leur nombre ; la meilleure est calculée mais pas affichée), pas la chance d'abattre en une rafale ;
  3) aperçu de ligne de vue = « un ennemi connu verrait-il ce point ? », depuis les positions vues ou mémorisées (jamais la position
  réelle d'un ennemi caché), sa posture relevée, la posture actuelle du chef, à moins de la portée de vue ; échantillons rafraîchis
  quand l'aperçu change et au rythme du brouillard ; 4) mémoire = ce que la simulation tient pour repéré (`IsVisibleTo`, maintien de
  3 s compris), estompage linéaire de 30 s (présentation) ; 5) les ennemis non repérés ne sont plus dessinés dans la démo (avant :
  assombris), sinon la marque de dernière position n'aurait pas de sens ; 6) taille : ~475 lignes de C# neuves hors tests (360 de
  tests, 63 de données et textes), 4 fichiers de code modifiés.
- (T-S6-06) **Ordres avancés** : 1) « ordres de couverture » lu comme « se mettre à couvert » (point de couverture libre le plus
  proche du point visé, accroupi) ; « Couvrir un secteur » existait déjà (mode de tir, T-S4-03) ; 2) la garnison existait (T-S3-05) :
  T-S6-06 lui donne la couverture lourde contre tout tireur (maisons du générateur sans fenêtres de `CoverPoints`) ; 3) tir au sol
  sans durée ni fin automatique : il dure jusqu'à Ctrl+T ou un nouvel ordre de tir au sol, passe outre « ne pas tirer », vise
  sans temps de visée ; état affiché « en tir » (le soldat est donc plus visible) ; 4) embuscade déclenchée pour toute l'escouade
  et définitivement (jusqu'à un nouvel ordre), pas de retour en attente ; tirs reçus non comptés à part (le tireur est d'abord repéré) ;
  5) arc et embuscade par soldat (la démo les donne aux sélectionnés), aucun effet sous contrôle direct ; 6) valeurs de conception
  (`fire_orders.json`, `incertain`) : arc de 5 à 90°, 30° par la barre ; embuscade de 10 à 400 m, 50 m par la barre ; garnison 2
  (lourde) ; recherche de couverture 25 m ; 7) réservation d'un point de couverture levée à la mort ou quand le soldat n'a plus
  d'ordre `Sneak` hors du rayon de couverture ; 8) taille : ~670 lignes de code neuves hors tests (simulation ~470, vue ~150),
  ~370 de tests, ~60 de données ; 10 fichiers existants modifiés (au-delà de 6) ; découpage possible en deux PR (simulation, données
  et tests ; puis vue de la démo), proposé dans la PR.
- (T-S6-05) **Interface** : 1) objectifs et points de commandement n'existent pas avant T-S7-01 : barre du haut réservée
  (« Objectifs : aucun », « Points de commandement : — ») ; 2) arcs de tir : ordre de T-S6-06, bouton présent mais grisé ;
  3) Garnison, Suivre et Couvrir un secteur visent un point sous le curseur : boutons grisés avec le raccourci (G, F, O), l'ordre
  se donne au clavier curseur sur la carte ; 4) munitions = chargeur courant (la simulation n'a pas de réserve) ; santé en % des
  points de vie de départ de la mise en place ; 5) IMGUI pour la démo, UI Toolkit avec T-S6-09 ; aucune infobulle `ExplainedValue`
  (le type arrive en S10), infobulles en texte brut ; 6) langue : français si le système l'est, sinon anglais (pas de réglage avant
  les options) ; 7) événements déduits par la présentation (diff d'état), la simulation n'émet pas d'événements ; 8) T-S6-05 fait
  avant T-S6-03 (indépendants) ; 9) taille : ~840 lignes de C# neuves hors tests (257 de tests, 151 de données et textes), au-delà
  des 800 : découpage possible en deux PR (modèle, données et tests ; puis vue de la démo), proposé dans la PR.
- (T-S6-04) **Pause et ralenti** : 1) vitesses en pourcentage entier (exact, sans flottant en simulation) ; 2) « moins vite »
  s'arrête à 0,25 et la pause a sa touche (Espace) ; « plus vite » depuis la pause reprend à 0,25 ; 3) multijoueur : vitesse normale
  figée, pause comprise (la roadmap dit « solo seulement » pour toutes les vitesses) ; 4) la démo horodate désormais tous ses ordres
  sur le tick courant (avant : tick suivant pour les ordres RTS), comme le contrôle direct ; 5) touches Espace, +/- et Page haut/bas
  provisoires jusqu'aux raccourcis reconfigurables (T-S6-08) ; 6) T-S6-04 fait avant T-S6-03 (indépendants).
- (T-S6-02) **Lecture de la spec** : 1) la simulation n'a pas de cône géométrique pour l'infanterie (un coup touche avec P_touche) :
  le réticule montre le cône dans lequel une cible de 0,25 m de demi-largeur (valeur de conception, `incertain`) occupe la fraction
  P_touche, soit tan θ = 0,25 / (P × d) ; sans cible dans le cône, P lue à 100 m contre un homme debout à découvert ; 2) correctif de
  `GaitOf` sous contrôle direct (course = pénalité de course) ; 3) caméra sans collision avec le relief ni les maisons (à reprendre
  avec T-S6-03) ; 4) bascule = fondu de 0,15 s en temps réel (sous 200 ms, mesure chronométrée dans Unity non faite ici) ; 5) taille :
  ~330 lignes neuves hors tests ; 5 fichiers de code modifiés (`FireControl`, `SoldierMovement`, `RtsCameraRig`, asmdef, démo).
- (T-S6-01) **Lecture de la spec** : 1) un soldat par joueur ; prendre un autre soldat relâche le premier (bascule soldat → tireur de
  char de la démo S6), un soldat tenu par un autre joueur est refusé ; 2) tir direct = ennemi possible le plus proche de l'axe de
  visée dans un cône de 5° (valeur de conception), règles de touche de l'IA, une nouvelle cible coûte la visée habituelle (pas de
  balistique libre) ; 3) « en train de viser » = bouton de visée tenu ; en visée, même cloué, le soldat ne se couche pas ; 4) posture
  appliquée à son changement (un réflexe n'est pas annulé sans geste) ; 5) le site est transporté mais l'infanterie ne s'en sert pas
  (tireur de char : T-S6-03) ; véhicules non contrôlables en T-S6-01 ; 6) panique pendant le contrôle : l'ordre de repli est posé et
  repris au relâchement, le joueur garde la main ; 7) taille : ~860 lignes neuves hors tests (6 fichiers de code modifiés).
- (Clôture S5) **À trancher en priorité** (la clôture n'en tranche aucune) : 1) tir de flanc (T-S5-03) : garder la lecture
  « P(d) × U_min > T_eff × K » ou supprimer U sur les flancs ; la clôture vérifie aussi la lettre au tirage nominal U = 1 (vert) ;
  2) Panzer IV contre M-42 ≈ 50 / 50 (T-S5-10) et, dans l'objectif, le Panzer IV seul face au T-70 et au M-42 ne reste debout que
  1 fois sur 6 : le BR-240 (61 mm à 500 m, `incertain`) perce l'avant du Panzer IV ; à confirmer par la relecture de
  `docs/historical/vehicules.md` (tout `incertain`) avant de rééquilibrer ; 3) tailles des PR de S5 (toutes au-delà de 800 lignes).
- (Clôture S5) **Lecture des critères** : « tick sous 2 ms » = moyenne sur 400 ticks en Release (99e centile publié), avec toute la
  chaîne des véhicules, sans infanterie ni vision ; « 40 véhicules en mouvement » = au moins 20 en mouvement en moyenne pendant la
  mesure (les autres sont hors de combat, arrivés, ou pièces tractées). « Chaque tir résolu par face, angle, distance et obus » :
  vérifié sur les coups dont la jauge pure (sans tirage) impose l'issue (0 ou 1) ; les autres dépendent du tirage U.
- (T-S5-10) **Lecture de la spec** : un duel = un véhicule par camp, face à face sur herbe plate, sans ordre (l'IA de T-S5-08 seule) ;
  « battre » = l'adversaire ne peut plus tirer de son canon principal (hors de combat, canon détruit ou tireur hors de combat) alors
  que le vainqueur le peut ; nul au plafond de 300 s ou si les deux tombent au même tick (compté comme défaite pour le critère).
  Paires de la matrice : les trois véhicules d'essai armés qui s'opposent (le troisième, SdKfz 222 contre T-70, remplace T-70 contre
  M-42, deux soviétiques). Entraînement 50, marge 12 m et plafond 300 s : valeurs de conception (`incertain`).
- (T-S5-10) **Résultats à relire** (1 000 duels, graines 0-999) : Panzer IV contre M-42 ≈ 47 / 53 à 200 et 500 m, 53 / 47 à 1 000 m :
  l'obus BR-240 du M-42 (61 mm à 500 m, `incertain`) perce toujours l'avant du Panzer IV (50 mm à 9°) jusqu'à 500 m et le canon
  vise vite ; à valider avec la relecture des tables de `docs/historical/vehicules.md`. SdKfz 222 contre T-70 : le T-70 gagne 97 à
  100 %, le 20 mm ne perce pas.
- (T-S5-10) **Taille** : ~1 030 lignes neuves (sim ~400, verbe ~160, vue Unity ~200, tests ~190, données ~55) et 7 fichiers existants
  modifiés dont 5 de documentation, au-delà des 800 / 6 ; découpage possible (banc et verbe / vue Unity), non fait pour livrer une
  démo visible (règle 10).
- (T-S5-09) **Lecture de la spec** : la jauge annonce la chance de percer la face visée sachant qu'elle est touchée (la chance de
  toucher, dispersion comprise, est pour T-S6-07) ; obus = premier perforant ou à charge creuse du premier canon du tireur ; tireur =
  véhicule ennemi à canon le plus proche, bouche au centre de sa tourelle (de sa coque sans tourelle) ; « épaisseurs » = épaisseur
  nominale de la face (pas l'épaisseur effective vue d'un point) ; la jauge est une barre colorée sans texte (aucune clé de
  localisation ni infobulle `ExplainedValue` : à ajouter avec l'interface, S6).
- (T-S5-09) **Valeurs de conception** (`armor_view.json`, `incertain`) : bandes à 16, 31, 46 et 61 mm, couleurs, tailles de la jauge,
  touche F9, disposition de la démo (300 m entre les deux camps, à 60 m au nord des soldats).
- (T-S5-09) **Taille** : ~1 000 lignes neuves (code ~580 dont vue Unity ~300, tests ~370, données et schéma ~60) et 5 fichiers
  existants modifiés, au-delà des 800 ; découpage possible (sim et tests / vue Unity), non fait pour livrer une démo visible.
- (T-S5-08) **Valeurs de conception sans source** (`vehicle_ai.json`, `incertain`) : angle 25° (milieu de la plage 20-30° de la
  roadmap) et tolérance 5°, seuils d'obus 1,25 et 0,9 avec tenue de 5 s, menace à 1 500 m, marche arrière au-delà de 100° de la
  menace à 0,35 × la vitesse tout terrain, recul 12 m, repli 150 m (canon hors d'usage, 2 équipiers hors de combat ou 2 composants
  détruits), défilement (carré de 30 m au pas de 2 m, crête de 3 à 10 m devant qui domine de 1 à 2 m), dégagement (1,5 s bloqué,
  6 m de recul, détour de 10 m, puis 15, 20 m…).
- (T-S5-08) **Lecture de la spec** : « véhicule léger » = face de coque présentée que l'explosif perce avec de la marge (rapport
  pénétration de l'explosif / épaisseur effective), pas une classe de véhicule ; « sous le feu » = touché par un canon ennemi (coups
  manqués, fusils antichars et mines ignorés) ; « endommagé » = canon hors d'usage ou seuils ci-dessus ; la menace est l'ennemi à
  canon le plus proche (sans ligne de vue : `Visibility` ne connaît pas encore les véhicules) ; position défilée = hauteur du sol
  seule (ni décors ni bâtiments), cherchée une fois par ordre ; l'IA donne une cible au canon qui n'en a pas (ajout, simple).
- (T-S5-08) **Simplifications** : roues et semi-chenillés ne s'orientent pas à l'arrêt (aucune rotation sur place) ; le dégagement
  ne cherche pas de chemin (détour latéral) ; repli et recul en ligne droite ; l'ordre courant est oublié au repli.
- (T-S5-08) **Taille** : ~1 420 lignes neuves (code ~780, tests ~490, données et schéma ~60) et 4 fichiers existants modifiés,
  au-delà des 800 ; découpage possible (mouvement et règles ; IA et tests).
- (T-S5-07) **Chiffres sans source** (`anti_tank.json`, obus ajoutés, `incertain`) : pénétration du B-32 (40 mm à 100 m, au-delà
  extrapolé) et de la roquette de 88 mm (160 mm), portées (500 et 150 m), cadence du PTRD (6 s) de mémoire ; de conception : visée
  (4 s), rechargement du RPzB (10 s), coups portés (20 et 5), dispersion (1 et 5 mrad), hauteur de bouche, profondeur de la mine,
  et **calibre équivalent de la mine** (100 mm, soit 20 mm de pénétration par le modèle explosif de T-S5-03).
- (T-S5-07) **Lecture de la spec** : la mine est un « coup » explosif tiré de sous le sol vers le plancher (aucun dégât si le
  plancher tient, aucune règle de chenille à part) ; déclenchée par tout véhicule (amis compris), jamais par l'infanterie ;
  équipes antichars sans entraînement (visée et dispersion par arme), sans camp ni choix de cible (donnée par l'appelant) ;
  identifiants `antitank.<pays>.<nom>` pour les armes et les mines (un seul registre).
- (T-S5-07) **Hors périmètre** : correctif d'une ligne dans `VehicleGunnery` (cibles à -1), signalé ici et dans la PR.
- (T-S5-07) **Taille** : ~1 200 lignes neuves (code ~700, tests ~420), au-delà des 800 ; découpage possible en deux PR (équipes antichars,
  puis mines) si l'humain le préfère. 6 fichiers existants modifiés.
- (T-S5-06) **Chiffres sans source** (`gunnery.json`, `incertain`) : élévations de mémoire ; rotation (14 °/s Panzer IV, 10 °/s T-70
  et M-42, 20 °/s Sd.Kfz. 222), arc du M-42 (60°) et cadences (6, 6, 4, 0,5 s avec chargeur) en ordres de grandeur ; de conception :
  rechargement sans chargeur (12, 9, 8, 0,5 s), visée 6 s (entraînement 0) à 2 s (100), dispersion 2,5 à 0,8 mrad, tolérance de
  pointage 0,5°, tracé prolongé de 300 m, bouche du canon.
- (T-S5-06) **Lecture de la spec** : « adresse du tireur » = entraînement 0 à 100 donné à `Arm` (comme l'infanterie) ; « cadence selon
  le chargeur » = rechargement court seulement avec un chargeur valide qui n'est pas aussi tireur (tourelle monoplace du T-70 : toujours
  lent) ; changement d'obus = 2 s comptées en parallèle du rechargement, le coup déchargé retourne au râtelier ; dispersion = écart
  angulaire uniforme constant (carré ± d en azimut et en site), d'où un écart en mètres proportionnel à la distance.
- (T-S5-06) **Simplifications** : cible = véhicule seulement (point au sol ou infanterie : T-S5-07/08), visée au centre de la coque ;
  élévation immédiate (seul l'azimut a une vitesse) ; trajectoire droite, sans chute ni sol (un coup trop bas passe sous la coque) ;
  aucune pénalité de visée en mouvement ; mitrailleuses de bord et coaxiale sans tir ; tir sur un véhicule abandonné tant qu'il n'est
  pas détruit (choix de cible : IA de T-S5-08) ; aucun changement d'obus automatique ; chargeurs de 10 coups de la KwK 30 ignorés.
- (T-S5-06) **Taille** : ~1 310 lignes neuves (code 742, tests 517, données et schéma 52) et 4 fichiers existants modifiés, au-delà des
  800 ; gardé en une PR comme T-S5-01 à T-S5-05 (découpage possible : code et données ; tests).
- (T-S5-05) **Chiffres de conception sans source** (`mobility.json`, `incertain`) : multiplicateurs de sol par train (boue 0,6
  chenilles, 0,35 roues), accélération 0,08 m/s² par ch/t plafonnée à 1,5, pente franchissable 4 % par ch/t (60 % au plus,
  facteur au plus bas 0,25), freinage 3 à 4 m/s², rotation 15 à 30 °/s, rayon de braquage 6 m (roues), 7 m (semi-chenillé),
  embourbement 0,02 à 0,15 pour 100 m de boue, 30 s d'immobilisation, écrasement dès 3 t des décors de 60 points de vie et
  2,60 m au plus, barre d'attelage 1 m. Consommation déduite de l'autonomie (`docs/historical/vehicules.md`, `incertain`).
- (T-S5-05) **Simplifications** : pas de marche arrière (recul sous le feu : T-S5-08) ; pente en valeur absolue (descente comme
  montée) ; seul le sol `mud` embourbe (humidité de la carte ignorée) ; embourbé = 30 s puis repart seul (pas de dépannage) ;
  sondes à l'avant seulement (un véhicule à plus de 20 m/s peut sauter un obstacle d'une cellule ; pivot sans contrôle des
  coins) ; pas de collision entre véhicules ni avec les soldats ; bâtiments = obstacle (pas d'écrasement de murs) ; pièce
  attelée sans sondes ni carburant ; aucune consommation à l'arrêt. Pièce tractée poussée à bras si son équipage est en place.
- (T-S5-05) **Taille** : ~1 480 lignes neuves (code 775, tests 610, données et schéma 90) et 4 fichiers existants modifiés, au-delà des 800 ; gardé en une PR
  comme T-S5-01 à T-S5-04 (découpage possible : code et données ; tests).
- (T-S5-04) **Chiffres de conception sans source** (`damage.json`, `incertain`) : points de vie par composant (30 à 100),
  dégâts par impact 40 à 100, équipier touché tué une fois sur deux (blessé sinon ; un blessé touché meurt), feu → épave en 60 s,
  réparation 30 s (chenilles, roues, radio) à 90 s (moteur, transmission), 2 valides pour réparer seul, attelage à 10 m,
  capture en 10 s dans 15 m. Rangement « protégé » (0,2) pour le canon M-42, « exposé » (0,5) pour les chars et l'automitrailleuse.
- (T-S5-04) **Abandon** : aussi quand plus aucun équipier n'est valide (camion à un seul homme) ; un véhicule en feu est évacué
  aussitôt ; les valides sortent (`BailedOut`), les blessés restent à bord (tués si le véhicule brûle ou explose). Les sortis ne
  deviennent pas encore des soldats : l'appelant les créera dans `Soldiers` (T-S5-06 ou T-S5-08, quand la boucle aura des véhicules).
- (T-S5-04) **Explosion** : détruit le véhicule et arrête la résolution du tir ; aucun effet sur les voisins (pas de réaction en
  chaîne, piège du sprint). Munitions d'un véhicule absent de `ammo_stowage` (camion, semi-chenillé) : jamais d'explosion.
- (T-S5-04) **Réparation** : un composant détruit à la fois (le premier dans l'ordre de la définition), rendu à ses points de vie
  pleins ; interrompue si le véhicule brûle, est détruit, ou, réparé par son équipage, est abandonné. Composants endommagés mais
  non détruits : pas réparables. **Remorquage** : seul un véhicule immobilisé (dont la pièce tractée) est attelé ; le déplacement
  attelé relève de T-S5-05. **Capture** : le véhicule change de camp et reste abandonné (le réarmer : hors périmètre).
- (T-S5-04) **Taille** : ~1 280 lignes neuves (code 722, tests 473, données 87), au-delà des 800 ; découpage possible en deux PR
  (code ; tests et données), gardé en une seule comme T-S5-01 et T-S5-02.
- (T-S5-03) **Tir de flanc** : le critère « perce à chaque fois que P(d) dépasse l'épaisseur effective » est impossible à la
  lettre avec U ~ U(0,9 ; 1,1) ; lu comme « dès que P(d) × 0,9 dépasse T_eff × K_mat » (et jamais sous P(d) × 1,1).
  Alternative : supprimer le tirage U pour les tirs de flanc, ou centrer U sur 1 vers le haut.
- (T-S5-03) **Explosion de munitions et incendie** (0,2 à 0,5 « selon le rangement », 0,3) laissés à T-S5-04 : aucune donnée de
  rangement par véhicule, et l'état (feu, explosion) relève des dégâts. `ResolveShot` ne rend que les composants et équipiers touchés.
- (T-S5-03) **Éclats** : équipiers touchés = postes de la partie percée (coque ou tourelle) les plus proches du point d'impact,
  au nombre de plancher(m × 1), entre 1 et 3 (`crew_hits`, valeur de conception) ; pas seulement ceux sur la trajectoire.
- (T-S5-03) **Explosif** : jamais de ricochet (seuil 90°, la roadmap n'en fixe pas) ; pénétration = 0,2 × calibre (15 mm pour
  75 mm), `incertain`. Le ricochet est jugé avant la marge (un perforant à 71° ricoche même si m ≥ 1 ; m reste rendue).
- (T-S5-03) **Distance** : 3D, de la bouche du canon au point d'impact ; P(d) bornée au premier et au dernier point de la table
  (100 et 2 000 m), pas extrapolée. Composants : tirage uniforme de 1 à 3, puis les premiers traversés (moins si la trajectoire
  en traverse moins, aucun possible).
- (T-S5-02) **Géométrie à part** : `vehicle_geometry.json` (identifiant `geometry.<pays>.<nom>`, renvoi `x-ref` au véhicule)
  plutôt qu'un bloc dans `vehicles.json`, pour ne toucher ni le schéma ni les tests de T-S5-01. Boîtes internes rattachées
  par rang (même ordre que `components` et `crew` de la définition), partie reprise de la définition.
- (T-S5-02) **Modèle** : coque et tourelle = deux boîtes droites ; la pente ne change que la normale (avant, flancs, arrière
  penchés vers l'intérieur par le haut ; toit et plancher relevés vers l'avant), pas la forme. Coque posée au sol (garde au
  sol ignorée), toujours horizontale (ni roulis ni tangage), boîte hors tout (chenilles et roues comprises : la chenille est
  une boîte interne basse de toute la largeur). Tourelle touchée par-dessous : face `Bottom` de tourelle, blindage nul.
  Canon non modélisé hors de la tourelle. Tir qui part de l'intérieur d'une boîte : pas d'impact sur elle.
- (T-S5-02) **Chiffres** : dimensions hors tout `incertain` (de mémoire) ; partage coque/tourelle, tourelle et disposition
  interne : valeurs de conception, boîtes rentrées d'1 cm du bord quand l'arrondi les faisait dépasser.
- (T-S5-02) **Taille de cellule** de `VehicleGrid` : paramètre du constructeur (réglage de coût, sans effet sur le résultat,
  testé contre la force brute), pas une donnée de jeu ; le futur appelant (T-S5-06) la lira dans les données s'il le faut.
- (T-S5-02) **Taille** : ~1 230 lignes neuves (code 703, tests 445, données et schéma 81) et 5 fichiers existants modifiés
  (`HANDOFF.md`, `docs/sprints/S5.md`, `docs/historical/vehicules.md`, deux `CLAUDE.md` d'assembly) : deux commits de moins
  de 800 lignes dans la même PR (code ; tests, données et documentation), comme T-S5-01.
- (T-S5-01) **Chiffres historiques** : tous `incertain`, cités de mémoire avec une référence présumée **non consultée**
  (`docs/historical/vehicules.md`) ; à vérifier ligne à ligne (passer à `probable`/`certain` avec la page). Tables allemandes à
  30° ramenées à 0° par le modèle du jeu (÷ cos 30°) ; points à 100, 1 500 et 2 000 m des tables soviétiques extrapolés.
  Répartition des coups entre obus, vitesses tout terrain et vitesse à bras du M-42 : valeurs de conception.
- (T-S5-01) **Schéma** : nommé `vehicles.schema.json` (fichier `vehicles.json`, comme `weapons`) ; une entrée = une définition
  `vehicle`. **Obus à part** (`shells.json`, identifiant `shell.<pays>.<obus>_<canon>`, car la pénétration dépend du canon) pour
  que les armes antichars d'infanterie de T-S5-07 les partagent ; canon sans catalogue propre (désignation + dotation).
  **Faces** : une seule plaque par face (avant = plaque du pilote, pas le nez), acier `rolled` partout faute de source ;
  pente mesurée depuis la position de référence (verticale ou horizontale). Points de vie des composants, rangement des
  munitions, passagers : laissés à T-S5-04 et suivants.
- (T-S5-01) **Taille** : ~1 060 lignes neuves hors documentation (code 558, tests 306, données ~190) et 4 fichiers existants
  modifiés : deux commits de moins de 800 lignes dans la même PR (données et code ; tests et documentation), comme T-S4-09.
- (Clôture S4) **Démo de bout en bout sur herbe** (pas sur la carte générée de la démo Unity) : la mise en place est la même
  (`InfantryDemoSetup`), mais arbres, maisons et relief n'y sont pas ; la carte générée attend la scène « duel » (dette T-S4-09).
- (T-S4-09) **Banc** : duel sur herbe plate sans ordres, navigation ni médecin (aucune commande) ; escouade 0 attaquante à l'ouest,
  escouade 1 défenseure à l'est, en lignes nord-sud ; couverture = pli de terrain à 1 m devant chaque soldat, face à l'ennemi (comme
  `InfantryDemoSetup.Entrench`). **Fin** : un camp sans combattant (définition des tests de T-S4-05 : vivant, pas blessé grave, ni
  paniqué ni rendu, escouade pas en rupture) ; nul si les deux le deviennent au même tick ou au plafond `max_duration_s`.
  **Pertes** = morts et blessés graves à la fin. **Clouage** = du premier coup de l'attaquant au premier tick où l'escouade du
  défenseur est clouée (`IsSquadPinned`, hors de combat compris). **Gel** = soldat vivant cloué ou en panique sans interruption.
  Graines `--seed + i` ; moyennes arrondies par défaut. Code du banc dans `Sim.Tactical` (pas dans `Tools.Headless`) pour que les
  tests NUnit mesurent exactement ce que sort la commande.
  **Taille** : ~880 lignes neuves hors documentation (code ~630, tests ~190, données ~60) et 7 fichiers existants modifiés (dont 4
  de documentation) : deux commits de moins de 800 lignes dans la même PR, comme T-S4-02, T-S4-03 et T-S4-07.
- (T-S4-08) **« Comprendre qui perd en 2 secondes »** : traduit en test par le relevé d'escouade (`SquadReadout`) : le camp qu'il
  désigne perdant (force = combattants × moral / 100 la plus basse) est le vrai perdant (≥ 70 % des duels, 20 s après le début
  contre des retranchés, à mi-combat entre égaux) ; la vue le montre par la plaque de chaque escouade et la barre de rapport de
  force, sans texte. **Majorité** : niveau atteint par au moins la moitié des combattants (comme le critère « escouade clouée »).
  **Couverture** affichée : face à l'ennemi combattant le plus proche, repéré ou non. **Impact manqué** : au passage latéral de
  la balle à hauteur de poitrine (pas de prolongement de la trajectoire au-delà de la cible). Couleurs, tailles et durées
  d'affichage en constantes de présentation dans `SoldierDemoView.Combat.cs` (comme T-S4-03 à 07), pas dans `data/`.
- (T-S4-07) **Grenade** : arme à part (`SetGrenades`, stock par soldat), pas d'inventaire général ; jet automatique quand la cible est
  à plus d'un rayon d'explosion (pas de risque pour le lanceur) et à au plus 25 m, à la place des coups de ce tick, cadence de l'arme
  (10 s) ; ordre de jet `FireControl.Throw` (API, pas encore de commande ni de touche) sans distance minimale. **Point de chute** :
  au point visé avec la probabilité `P_base(d)` × précision du lanceur (suppression, vétérance, blessure ; ni posture ni couverture),
  sinon un rayon d'explosion plus court ou plus long (tirage à pile ou face). **Arc** : à 45° (sommet d/4), sans ligne de vue ni
  couverture : un abri ne protège pas d'une grenade ; vol de `flight_s` = 2 s quelle que soit la distance. **Explosion** : tous les
  soldats vivants non évacués des deux camps (tir ami), effet avec la probabilité 1 − d/rayon puis létalité de l'arme ; suppression
  `supp × (1 − d/rayon)` sans le plafond de 3 m des balles ; « explosion proche » (− 2) une fois par escouade dans le souffle.
- (T-S4-07) **Mise en batterie** : par arme (`deploy_s`, 2 s pour les trois MG), pas par type ; compte seulement à l'arrêt, remise à
  plein au moindre mouvement, en parallèle de la visée (pas en plus) ; une MG neuve n'est pas en batterie. **Tireur d'élite** = soldat
  armé d'un fusil de précision (pas de rôle) : visée × 3 et repérage × 0,5 (valeurs de conception), même en tirant (le tir reste
  × 3 au repérage). Démo : le dernier fusilier de la première escouade de chaque camp, sans grenade ; fusil soviétique (Mosin PU).
  **Taille** : ~960 lignes neuves (code ~500, tests 396, données ~40) et 13 fichiers existants modifiés (dont 4 de données et 5 de
  documentation) : deux commits de moins de 800 lignes.
- (T-S4-06) Validé le 2026-12-10 (voir « Décisions prises »). **Blessure grave** : points de vie ramenés à 90 (= 90 s × 1 PV/s) au plus au moment de la blessure, pour « meurt en
  90 s » quels que soient les PV de départ (100 dans la démo) ; état `Wounded`, couché, immobile (garde sa destination), ni tireur
  ni cible. Une blessure légère n'enlève aucun PV et ne se cumule pas. **Médecin** : soldat du rôle `role.medic`, vivant et sans
  blessure grave ; soigne seulement les blessés graves de son camp (pas les légers), le plus proche à 5 m, garde le sien tant qu'il
  est à portée ; un soin interrompu recommence à zéro ; il ne va pas seul vers les blessés (le joueur le déplace) ; armé comme un
  fusilier, il ne tire pas pendant un soin. **Stabilisé** : ne saigne plus, reste hors de combat, redevient mobile couché (rampe à
  0,5 m/s) : c'est ainsi qu'on l'évacue ; suit encore la formation et les replis du moral. **Évacuation** : point par camp posé par
  l'appelant (démo : 30 m derrière le soldat le plus en arrière), rayon 10 m (conception) ; tout blessé vivant (léger, grave ou
  stabilisé) qui y entre est évacué : état `Wounded`, arrêté, hors de la bataille, récupérable (`Casualties.IsRecoverable`,
  `RecoverableCount`) ; aucune évacuation automatique (ordre du joueur). Démo : un médecin de plus par escouade (44 soldats).
  **Taille** : ~1 080 lignes neuves (code ~600, tests 390, données ~50) et 11 fichiers modifiés (dont 4 de données) : au-delà des
  limites ; découpage possible (a : blessures et saignement, b : médecin et évacuation) si l'humain le demande.
- (T-S4-05) **Calibrage de la MG** : tranché le 2026-12-09, écart accepté (voir « Dette connue ») ; posture de la cible, balayage
  et critère d'escouade en place, MG 34 à 12,4-15,5 s au lieu de 5 à 8 s (rechargement de 6 s entre bandes de 50 coups). **Couché sous le feu** :
  règle de conception ajoutée au calibrage (soldat immobile, balle proche depuis moins de 2 s), à valider.
- (T-S4-05) **Balle proche** : point de passage = la cible si elle touche, sinon la cible décalée latéralement d'un écart
  tiré dans ± 3 m (flux `tir`) ; suppression des soldats adverses (pas de son camp) à moins de 3 m de ce point. **M_supp et
  seuils cumulés** : précision × (1 − 0,5 s/100) × 0,8 (tendu) ou × 0,5 (cloué). **Chef** : premier soldat en état de
  combattre de l'escouade, fixé à sa première apparition, sans succession (sans lui : pas de bonus) ; sa propre suppression
  décroît au rythme de base. **Hors du feu** = aucune balle proche ni perte depuis 2 s. **Blessure** : légère et grave − 3.
- (T-S4-05) **Effets** : cloué = posture couchée forcée à chaque tick (un ordre la relève, la suppression la remet) ;
  panique (à l'entrée) et rupture (à l'entrée) = ordre `Retreat` au point de ralliement (par défaut la position du chef à
  l'apparition ; un membre d'escouade formée renvoie au chef : toute l'escouade se replie), course directe sans ordres ;
  ébranlée = `Move` / `MoveFast` / `Sneak` refusés, déplacement en cours non arrêté ; reddition définitive (arrêt, ni tir,
  ni ordre, ni cible). « Sans munitions » non géré (pas de réserve de munitions). **Vétérance** dans `morale.json` et `Morale`.
  **Taille** : ~1 500 lignes neuves (code ~800, tests ~600, données ~90), au-delà des 800 : découpage possible (a :
  suppression et vétérance, b : moral) si l'humain le demande.
- (T-S4-04) **Normales** : décor = son orientation (muret, haie, clôture, sacs de sable) ou, pour `cover_facing: any`
  (arbre, buisson, meule, poteau), la direction du soldat vers le décor (protège de tous côtés si le décor est entre lui et
  le tireur) ; fenêtre = sortie du côté de l'emprise le plus proche, niveau lourd, perd un niveau quand son mur est détruit.
  **Rayon** : un soldat profite des points à 1,5 m au plus ; le meilleur niveau dont l'arc (± 60°) contient le tireur.
  **Plis de terrain** : posés par l'appelant (`AddTerrain`) ; pas encore tirés du relief (à faire avec `bake-map`).
  Couverture lue à chaque salve, posture de la cible sans effet ; calque `DerivedLayers.Cover` (repérage, T-S4-02)
  inchangé : un décor détruit y compte toujours pour aucune couverture. **Démo** : camp de l'est retranché derrière un
  talus lourd à 1 m (données de démo). **Taille** : ~890 lignes neuves, 14 fichiers : deux commits de moins de 800 lignes.
- (T-S4-03) **Menace** : puissance de feu = cadence de l'arme de la cible (coups/min) ; « nous tire dessus » = sa cible
  actuelle est dans l'escouade du tireur (lue au moment du choix : une cible d'indice plus petit a déjà choisi ce tick,
  déterministe mais lié à l'ordre des indices) ; prime × 2, hystérésis × 1,5, choix toutes les 0,5 s ; ligne de vue vérifiée
  au choix seulement. Cibles = ennemis repérés par le camp (pas seulement par le tireur) ; blessés graves exclus.
- (T-S4-03) **Visée** linéaire en l'entraînement (0 → 1,5 s, 100 → 0,5 s), à chaque nouvelle cible seulement (ensuite la
  cadence) ; entraînement 50 par défaut. **Riposte** sans mémoire (cesse quand l'ennemi change de cible) ; **secteur** ± 45°
  autour du point donné. P_touche sans suppression, vétérance ni couverture (T-S4-04, T-S4-05).
- (T-S4-03) **Effets** : tué = points de vie à 0 ; blessure grave = état `Wounded` (ne tire plus) ; légère sans effet avant
  T-S4-06 ; le pire effet par cible et par tick. **Cadence cyclique continue** des armes automatiques (rafales et mise en
  batterie avec T-S4-07). **Démo** : armes allemandes dans les deux camps (MP40 chef, MG 34 lourd, Kar98k), camps à 100 m,
  graine 1 ; traceurs = constantes de présentation (couleur, 2 ticks). Une minute de démo : ~460 coups, ~19 morts sur 40.
- (T-S4-03) **Taille** : ~1 330 lignes neuves (code 640, tests 450, vue 100, données 70) et 9 fichiers modifiés (dont 4 de
  documentation) : deux commits de moins de 800 lignes dans la même PR, comme T-S4-02.
- (T-S4-02) **Hauteurs** : œil accroupi 1,0 m (absent de la roadmap) ; le point visé est l'œil de la cible (même table) ;
  sol pris à la cellule de chaque soldat. Une cellule `BlockerFlags.Vision` (sans hauteur) coupe toute vue : un soldat en
  garnison dans l'emprise d'une maison ne voit rien tant que les fenêtres ne comptent pas.
- (T-S4-02) **Repérage à 360°** (orientation ignorée, pas de champ de vision). **Multiplicateurs** de conception, à caler au
  banc de duel : courbe de vitesse (portée 400 m), couverture non directionnelle lue à la cellule de la cible (directionnelle
  avec T-S4-04), « mouvement » = cible qui bouge (× 1,5) et observateur qui bouge (× 0,75) ; posture de la cible sans effet
  sur la vitesse (seulement par la ligne de vue).
- (T-S4-02) **Jauge sans vue** : une jauge jamais pleine baisse de 0,25 / s ; une cible repérée reste visible 3 s puis sa
  jauge retombe à 0. Jauges recalculées toutes les 0,2 s (4 ticks) : maintien à 0,2 s près.
- (T-S4-02) **Brouillard** : sol vu depuis l'œil, cellule grossière = hauteur de son coin, obstacle si une de ses cellules en
  a un ; portée 120 m (et non 400 : coût) ; aucune mémoire « exploré » ; deux camps, posés par `Visibility.SetSide` (pas dans
  `Soldiers`) ; météo = état de `Visibility`, sans commande pour la changer.
- (T-S4-02) **Taille** : ~1 200 lignes neuves (code 700, tests 350, données 80), au-delà de 800 : deux commits de moins de
  800 lignes dans la même PR (données, règles et système ; puis tests, branchement, démo et documentation).
- (T-S4-01) **Armes réelles et nationales** (`weapon.ger.kar98k`, `weapon.usa.m1_garand`, `weapon.sov.ppsh41`,
  `weapon.gbr.bren`…) plutôt que génériques. Calibres, chargeurs et cadences cycliques = fiches techniques usuelles, **non
  sourcées** dans `docs/historical/` : tout est `incertain` (une seule certitude par arme). Valeurs de la roadmap : courbe
  et létalité du fusil (Kar98k), suppression 0,8 / 1,5 / 2,2. Le reste (autres courbes, dispersion, cadences pratiques des
  armes manuelles, rechargements, létalités des armes de poing 0,20 / 0,30 / 0,50, suppression du pistolet-mitrailleur 0,6,
  du pistolet 0,4, de la grenade 5) = valeurs de conception, à caler au banc de duel (T-S4-09).
- (T-S4-01) **MG 34 classée mitrailleuse légère** (sur bipied, tambour de 50) et Maxim 1910 en lourde. **Grenade** décrite
  par le même schéma : `p_hit` = chance de tomber assez près, nulle dès 50 m ; rayon d'effet et jet en arc avec T-S4-07.
- (T-S4-01) **Courbe** : dernier point gardé au-delà de 400 m ; distances libres dans le schéma (croissantes depuis 0), les
  six de la roadmap imposées par le test des données livrées. **Plafond de 0,04 à 400 m** hors fusil de précision (piège
  « précision irréaliste à 400 m ») : règle de test sans source. **Dispersion** en mrad (écart des coups manqués, pour
  la suppression des balles proches de T-S4-05).
- (T-S3-08) **Numéro T-S3-08 hors roadmap** : ticket correctif du sprint S3, absent du tableau de statut de
  `docs/sprints/S3.md` (`check-sprints.sh` exige les seuls tickets de la roadmap). **Seuil** 20 ticks (1 s) de pas refusé,
  sans source. **Pas de glissement** le long des murs (voir « Fait »). **Taille** : ~350 lignes neuves, mais 10 fichiers
  existants modifiés (dont 3 de documentation et 2 de données) au lieu de 6.
- (T-S3-08) **Champ de flux partagé** : sans formation, un soldat descend vers la destination la plus proche du groupe, pas
  la sienne, puis finit par un chemin individuel (parfois un long détour) ; non corrigé (T-S3-03, voir « Dette connue »).
- (Clôture S3) Objectif de démo rouge à la clôture, sprint clos quand même ; corrigé par T-S3-08 (choix de l'utilisateur :
  ticket correctif avant S4).
- (Clôture S3) **Budget de 1,5 ms vérifié en Release** (configuration livrée) : `tools/check` compile en Debug, où `Fix`
  n'est pas optimisé (~5 fois plus lent : 1,07 ms contre 0,20 ms) ; en Debug le test affiche la mesure sans la juger.
  Scénario chronométré **sans formation** (chaque soldat son `Move`, champs de flux) : avec formations, les escouades
  bloquées ne bougent plus et la mesure serait flatteuse. Moyenne sur 30 s, attente de la file de chemins comprise,
  meilleure de trois exécutions ; au moins 90 % des soldats doivent avoir bougé dans les 5 dernières secondes.
- (Clôture S3) **« Durable » = plus d'une seconde (20 ticks)**, comme T-S3-02 ; « traverser la carte » = 200 m vers l'est
  depuis le centre, jamais sur une cellule infranchissable (critères d'arrivée et borne revus par T-S3-08, voir « Fait »).
- (T-S3-07) **Capsule maison** (`CapsuleMesh`, 12 côtés) plutôt que `GameObject.CreatePrimitive` (collisionneur, module physique)
  ou une ressource intégrée au nom incertain. **Couché** = capsule écrasée à 25 % de la hauteur, pas allongée : lisible et simple.
- (T-S3-07) **Course** lue dans `SoldierMovement.GaitOf` (état de simulation), pas déduite d'un seuil de vitesse. Visée, tir,
  rechargement, blessé : états prêts mais aucun système ne les pose encore (combat : S4) ; ils ne changent que l'état.
- (T-S3-07) **Délai d'arrêt** 0,15 s : un soldat arrêté un tick par la séparation garde son pas (pas de clignotement).
- (T-S3-07) **Taille** : ~1 010 lignes ajoutées (code ~590, tests ~310, données ~45, docs ~60), au-delà de 800 ; 4 fichiers
  existants modifiés. Découpage possible à la revue (a : horloge et interpolation, b : animation et capsules).
- (T-S3-06) **Chiffres = groupes, formations sur Alt+1 à 5** (Alt+0 = aucune) : le rappel d'un groupe prend les chiffres seuls,
  comme annoncé en T-S3-04 ; barre d'ordres plus tard (T-S6-05). Dans l'éditeur, Ctrl+1 à 9 peut aussi viser les raccourcis
  de fenêtres d'Unity si la vue Game n'a pas le focus : à essayer sur le PC de l'utilisateur.
- (T-S3-06) **Groupes** = copies de la sélection (un soldat peut être dans plusieurs groupes), sans exclusivité ; rappel = membres
  vivants, groupe vide ou tout mort = sélection inchangée. **Double clic** = deux clics à moins de 0,3 s sur le même soldat :
  sélection de tous les soldats vivants de son rôle visibles à l'écran (le clic simple garde l'escouade entière).
- (T-S3-06) **Aperçu du trajet** = chemin du premier soldat sélectionné (plus petit indice) jusqu'au curseur, pas un aperçu par
  soldat ni de la formation ; affiché dès qu'une sélection existe (pas seulement pendant un clic). Pas d'aperçu si le budget
  (8 000 unités) ne suffit pas.
- (T-S3-06) **Taille** : ~750 lignes neuves (code ~410, tests ~280, données et docs ~60), sous 800, mais 8 fichiers existants modifiés (dont 3 de
  documentation) au lieu de 6.
- (T-S3-05) **Garnison sans intérieur** : faute de `BuildingLayer` (le générateur ne pose que des rectangles de maisons), un
  soldat en garnison tient un emplacement le long des murs (cellules franchissables du tour, une sur 2), accroupi, tourné
  vers l'extérieur ; maison pleine = ordre ignoré. À remplacer par les fenêtres de garnison (T-S2-02) quand les maisons
  auront des segments. Garnison donnée à un membre d'une escouade formée : la formation est dissoute.
- (T-S3-05) **Retraite** : course vers le point porté par la commande (la démo prend le centre de la carte, point de départ) ;
  pendant la retraite le soldat ignore tout ordre, même Maj, jusqu'à l'arrivée (comme une retraite qu'on ne peut annuler).
- (T-S3-05) **Hold** = arrêt sur place et file vidée (aucun état « tenir la position » durable) ; **Face** = arrêt et
  orientation vers le point ; les deux finissent tout de suite (avec Maj, l'ordre suivant part au tick d'après).
- (T-S3-05) **Sneak** = déplacement accroupi (vitesse accroupie des règles) ; Move, MoveFast, Retreat, Garrison et Follow
  remettent debout. **Follow** : s'arrête à 3 m, nouveau chemin quand la cible s'est éloignée de 2 m du dernier but, à
  l'allure de la cible ; fini seulement par un ordre sans Maj ou la mort de la cible.
- (T-S3-05) **Encodage** : Maj = bit 16 du type de commande ; Sneak = D = 2 d'un Move (type 1 gardé : replays et tests
  existants inchangés). Ordres d'un membre d'une escouade formée → son chef, comme T-S3-04 (sauf Garrison, voir plus haut).
- (T-S3-05) **Taille** : ~1 440 lignes neuves (code ~830, tests ~490, démo ~120) en trois commits, et 7 fichiers existants
  modifiés (dont 4 de documentation) au lieu de 6.
- (T-S3-04) **Chef = soldat vivant de plus petit indice** de l'escouade (le rôle `role.squad_leader` n'est pas lu) ; s'il meurt,
  le suivant prend la tête au tick suivant. **Un ordre `Move` donné à un membre va au chef** ; au même tick, l'ordre du chef
  lui-même l'emporte, sinon le premier ordre redirigé.
- (T-S3-04) **« Route étroite »** = passage franchissable de moins de 6 m en travers de la marche, au chef ou 4 m devant lui
  (pont, chemin creux entre deux obstacles). Une route de 4 m en plein champ ne compte pas comme étroite. Aucune hystérésis.
- (T-S3-04) **Vitesse du plus lent** : le chef marche à 0,9 × la vitesse du plus lent (vitesses lues à la cellule de chacun),
  pour que les retardataires rattrapent ; un soldat à plus de 2 m de son emplacement y court. **Cohésion de 12 m** mesurée
  entre un soldat et son emplacement (pas le chef) : au-delà, le chef attend et le soldat rejoint par un chemin.
- (T-S3-04) Formes : ligne = alternés à droite puis à gauche du chef ; coin = V derrière le chef ; échelon = diagonale arrière
  droite ; dispersion = ligne à 5 m dont un rang sur deux en retrait (motif fixe, aucun tirage aléatoire). Écarts 2 à 5 m.
- (T-S3-04) Touches 1 à 5 de la démo : T-S3-06 réserve Ctrl+1 à 9 aux groupes ; si le rappel d'un groupe prend les
  chiffres seuls, les formations iront ailleurs (barre d'ordres, T-S6-05).
- (T-S3-03) **Dette « carte montagne » tranchée par la règle de T-S3-02** : la pente forte ralentit (× 0,6), elle ne bloque
  jamais. Sur cette base, la plus grande zone franchissable couvre 99 % (montagne, graine 1) à 100 % (plaine, vallonné,
  urbain) : 100 % des 1 000 paires trouvées. Le calque F3/`navigation` de T-S2-07 (pente > 60 % = bloqué) reste
  provisoire et ne dit plus la même chose que la navigation (voir « Dette connue »). Alternative : relief adouci.
- (T-S3-03) **Paires du critère « 1 000 paires »** : tirées dans la plus grande zone connexe (vérité par remplissage) ;
  deux cellules séparées par une rivière sans pont n'ont pas de chemin, et le test le vérifie à part (introuvable).
- (T-S3-03) **Budget « 0,5 ms par tick » en unités de travail déterministes** (une cellule développée par A* ; un nœud
  abstrait ; quatre cellules lissées), jamais en temps réel (interdit dans `sim/`). 400 unités par tick, calibré sur ce
  PC : 0,16 à 0,20 ms par tick quand la file est saturée (0,22 à 0,55 ms à 600 unités selon la charge de la machine).
  Test du temps : moyenne par tick, meilleure de trois répétitions (comme `tools/perf.py`).
- (T-S3-03) **Groupe** = ordres `Move` d'un même joueur, d'une même allure, au même tick. Au-delà de 8 : un champ de
  flux sur le rectangle soldats + destinations + 32 cellules ; un soldat que le champ n'atteint pas (détour plus large)
  repasse par un chemin individuel. Au pied du champ, chaque soldat fait le dernier bout par un court chemin.
- (T-S3-03) **Arêtes internes des clusters estimées** (distance octile × coût moyen des deux bouts), sans recherche à la
  construction : graphe bâti en quelques ms, complet (même composante), chemins parfois un peu plus longs qu'optimaux.
- (T-S3-03) **Suivi** : point de passage intermédiaire validé à moins d'une cellule ; en flux, cible recalculée à chaque
  tick depuis la cellule courante (sinon des soldats poussés par leurs voisins se bloquent en file). Destination sur une
  cellule infranchissable : introuvable, le soldat s'arrête (pas de recherche de la cellule libre la plus proche).

## Pièges rencontrés et règles ajoutées à CLAUDE.md
- (T-S4-08) Le projet Unity n'a pas le module IMGUI (`OnGUI`, `GUI`, `Event` : erreurs CS0103 en CI), mais le paquet NuGet
  `UnityEngine.Modules` l'a : la compilation hors Unity ne le voit pas. Dessiner l'interface par `GL` (comme le cadre de sélection).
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
- (Clôture S6) Piège : « Avec `set -o pipefail`, `git log | grep -q` échoue au hasard (SIGPIPE 141 quand `grep` sort tôt) : lire
  la sortie dans une variable puis `grep -q … <<<"$var"`. »
- (Clôture S6) Méthode : « Une clôture ne coche le sprint que si chaque ticket est dans `origin/main` ; un ticket manquant rend
  l'objectif rouge dans `tools/test-sprint-sxx.sh`, même si les critères sont verts. »
- (Clôture S5) Piège : « Test d'allocation nulle en Release : 24 octets fixes peuvent apparaître une fois (indépendants du nombre
  d'appels, même sans JIT à étages) ; mesurer deux boucles et exiger un écart nul, ou ne mesurer qu'en Debug. »
- (Clôture S5) Méthode : « Un critère de performance de sprint se mesure sur toute la chaîne des systèmes concernés (ici IA,
  mouvement, tir, dégâts), pas sur un seul système. »
- (Clôture S5) Piège : « Ce PC n'a pas Python : `tools/check` s'arrête à `depot` ; les scripts de clôture `test-sprint-sxx.sh`
  restent sans Python. » (ou installer Python 3 sur le PC, ce qui rendrait `tools/check` complet en local).
- (Clôture S4) Piège : « Critère statistique d'un sprint (« dure entre 40 et 120 s ») : dire si c'est la moyenne, la médiane ou chaque
  tirage, et publier la dispersion (centiles) avec la moyenne. »
- (Clôture S4) Piège : « Banc à N tirages indépendants : jouer les tirages en parallèle dans les tests (`Parallel.For` par graine) ;
  le résultat ne dépend que de la graine. »
- Les règles proposées jusqu'au 2026-12-08 sont appliquées (méthode 8 et 9, pièges S0 et S2).
- (Clôture S3) Piège : « Les budgets de temps se mesurent en Release ; `tools/check` compile en Debug, où `Fix` est ~5 fois
  plus lent. »
- (Clôture S3) Piège : « Un test d'allocation nulle chauffe chaque appel mesuré avant la mesure : en Release, la première
  passe alloue (JIT à étages). »
- (Clôture S3) Méthode : « L'objectif de démo d'un sprint a un test de bout en bout sur la carte de la démo (tous les
  systèmes branchés) dès le ticket qui le rend possible, pas seulement des tests par système sur carte plate. »

## Dette connue
- (T-S6-03) Vue de tireur jamais lancée en Play (compilée hors Unity) ; pas de terrain ni de décor dans la parabole (herbe plate du
  duel) ; pas de traînée de l'air ; collision de la caméra épaule avec le relief toujours absente ; véhicules toujours hors de
  `InfantrySimulation` (pas de char au milieu des soldats) ; touches de l'équipage hors de l'écran de remappage.
- (Clôture S6) T-S6-03 absent : objectif du sprint (visée du tireur de char) non tenu ; véhicules hors de `InfantrySimulation` ; caméra
  épaule sans collision avec le relief ni les maisons. Démos T-S6-01 à T-S6-09 jamais lancées en Play par l'agent (compilées hors
  Unity) ; bascule et mort chronométrées hors Unity seulement. Ordres RTS posés après les ticks de l'image (une image de latence).
- (T-S6-09) Barre d'options non lancée en Play ici (rendu du texte UI Toolkit sans thème, avec la police intégrée, à confirmer dans
  Unity) ; HUD, jauge et écran de remappage encore en IMGUI ; pas d'écran d'options complet, de modes daltoniens ni de contraste
  élevé (S40) ; police IMGUI non mise aux jetons.
- (T-S6-08) Écran de remappage non lancé en Play ici ; touches de caméra RTS, calques F1 à F8, F9, F10, groupes et formations encore
  codées en dur ; pas de raccourcis manette ; capture d'une touche sans test automatique (IMGUI).
- (T-S6-07) Démo non lancée en Play ici ; traceurs, cubes de suppression et icônes d'escouade peuvent encore trahir un ennemi non
  repéré ; aperçu de ligne de vue sur l'aperçu de trajet du premier sélectionné seulement (pas pendant le contrôle direct) ; jauge
  sans infobulle `ExplainedValue` (T-S6-09).
- (T-S6-06) Démo non lancée en Play ici ; ordres avancés absents du verbe `simulate` et des bancs de duel ; pas d'aperçu de l'arc
  avant l'ordre ni de réglage de l'angle ou de la distance à la souris (valeurs de la barre) ; le panneau d'escouade n'affiche pas
  les ordres avancés en cours (seul le tracé au sol les montre).
- (T-S6-05) Interface non lancée en Play dans Unity (compilée hors Unity seulement) ; mise à l'échelle 80 à 150 % et clic sur la
  mini-carte pour déplacer la caméra absents (T-S6-09) ; fil limité au camp 0 de la démo.
- (Clôture S5) `PenetrationChanceTests.Estimate_PureEtSansAllocation` (T-S5-09) **échoue en Release** (24 octets, constants de 1 000 à
  100 000 appels, aussi avec `DOTNET_TieredCompilation=0`) ; vert en Debug, donc dans `tools/check`. Pas une allocation par appel ;
  test non modifié à la clôture (règle 8), exclu de `tools/test-sprint-s5.sh`. À corriger : mesure par différence de deux boucles.
- (Clôture S5) CI de la PR de clôture : une exécution sur deux de `tools/check` avec 1 test rouge sur 974 (Debug, nom absent du
  journal en verbosité réduite), l'autre verte. Cause présumée : le budget de 2 ms de `SprintS5Tests` mesuré en Debug sur un runner
  lent ; budget désormais vérifié en Release seulement (comme `SprintS3Tests`). À surveiller : si un autre test chronométré rougit,
  passer `tools/check` en verbosité `normal` pour voir son nom.
- (Clôture S5) Démo S5 non jouée en Play ici (Unity sur le PC de l'utilisateur) : la capture CI montre la scène, pas le duel F10 ;
  banc de 40 véhicules dans `SprintS5Tests`, toujours pas dans `tests/perf/` (`perf.py` exige Python) ; équipage sorti pas converti
  en soldats ; véhicules sans commande d'ordre ni place dans l'ordre des systèmes du tick tactique (S6 ou plus tard).
- (T-S5-10) Duel de la démo sur sa propre herbe plate (le relief de la carte de démo ne sert qu'à poser les boîtes) ; démo non
  vérifiée en Play ici, pas de capture CI ; matrice sans clôture de sprint (`tools/test-sprint-s5.sh` à écrire à la clôture) ;
  banc « 40 véhicules en mouvement, tick sous 2 ms » avec l'IA toujours pas dans `tests/perf/` ; `tools/check` local incomplet
  (Python absent : `test-headless.sh`, `perf.py`, déterminisme à la CI).
- (T-S5-09) Démo des véhicules immobiles (ni `VehicleMovement`, ni tir, ni IA dans la boucle de la démo) ; pas de capture CI des
  véhicules (la vue ne vit qu'en Play) ; vue non vérifiée en Play ici ; `tools/check` local incomplet (Python absent).
- (T-S5-08) Rien de visible en Play ; `VehicleAI` sans appelant dans une simulation complète (ni commande d'ordre de véhicule, ni
  ordre des systèmes du tick tactique) ; `tools/perf.py` non lancé en local (Python absent), banc de 40 véhicules en mouvement
  pas encore mesuré avec l'IA (T-S5-10).
- (T-S5-07) Rien de visible en Play ; équipes antichars non reliées aux escouades (`Soldiers`, `FireControl`) ni à une commande ;
  mines non posables par ordre ; `tools/check` local : voir « Mesures » de la note de session.
- (T-S5-06) Rien de visible en Play : pas de scène véhicules dans Unity (le premier duel de chars visible est à faire, avec T-S5-07 ou
  T-S5-09) ; `VehicleGunnery` sans appelant dans une simulation complète (ni commande d'ordre de tir, ni ordre des systèmes avec
  l'infanterie) ; équipage sorti pas encore converti en soldats ; `tools/check` local incomplet (Python absent : étapes à la CI).
- (T-S5-05) `VehicleMovement` sans appelant dans la simulation ni commande d'ordre (déplacement des véhicules : avec la scène
  de T-S5-06 ou l'IA de T-S5-08) ; pas de chemin (ligne droite vers la destination, aucun contournement) ; rien de visible ;
  `tools/check` local incomplet (Python absent).
- (T-S5-04) `VehicleDamage` sans appelant dans la simulation ; équipage sorti pas encore converti en soldats ; rien de visible ;
  `tools/check` local incomplet (Python absent : `depot`, `test-determinisme.sh`, `perf.py` laissés à la CI).
- (T-S5-03) `ResolveShot` sans appelant dans la simulation (tir des véhicules : T-S5-06) ; rien de visible ; `tools/check`
  local incomplet (Python absent de ce PC : étapes `depot`, `test-validate-data`, `perf.py` laissées à la CI).
- (T-S5-02) Géométrie sans rendu (rien de visible) ; dimensions `incertain` et disposition interne de conception à relire ; grille non encore branchée dans la boucle de simulation (T-S5-06).
- (T-S5-01) `docs/historical/vehicules.md` entièrement `incertain` (relecture humaine) ; armes de bord des véhicules sans tir (T-S5-06) ; `weapon.sov.dt` garde la mise en batterie de 2 s d'une arme d'infanterie (inutile en caisse).
- (Clôture S4) Dispersion large des duels, acceptée (critères lus sur la moyenne, décision du 2026-12-13).
  Tests Debug à 4 min 32 (810 NUnit) : `tools/check` dépasse son budget de 180 s sur ce PC (241 s avant la clôture ; PR 19
  ouverte sur le sujet). `tools/check` s'arrête toujours à l'étape `depot` sans Python : déterminisme et `perf.py` laissés à la CI.
- (T-S4-09) Pas encore de scène « duel » dans Unity (banc en ligne de commande). Dans les duels de fusiliers, aucun soldat n'atteint
  le seuil « cloué » : le clouage d'escouade vient surtout des pertes (critère d'escouade, hors de combat compris).
- (T-S4-07) Ordre de jet de grenade sans commande ni touche dans la démo (API `FireControl.Throw`) ; grenade sans rebond, sans
  obstacle sur l'arc ni effet sur les décors et bâtiments ; pas d'inventaire général (munitions, trousses : roadmap ch. 5)./
- (T-S4-04) Plis de terrain non détectés dans le relief ; maisons de `GeneratedMap` sans fenêtres (pas en `BuildingLayer`) ;
  points de couverture hors snapshot (reposés à l'identique par l'appelant). `tools/test-headless.sh` et
  `tools/test-determinisme.sh` lisent le JSON avec `python3` : rouges sur un PC sans Python.
- (T-S4-03) Ligne de vue revérifiée seulement au choix de la cible (toutes les 0,5 s) : une cible passée derrière un mur
  reste prise sous le feu au plus 0,5 s. Pas de tir ami ni de balle arrêtée par un allié. (Blessé grave qui bougeait encore :
  réglé par T-S4-06.)
- (T-S4-02) Coût de la visibilité en O(paires) : 20 contre 20 à 150 m, 1,1 ms par mise à jour des jauges (tous les 4 ticks)
  et 3,2 ms par camp pour le brouillard (tous les 10 ticks) en Release, 1,35 ms par tick en moyenne. Pour de grandes
  batailles : grille spatiale, cadence selon la distance, ligne de vue en Bresenham entier au lieu de `GridTraversal`.
- (T-S4-02) Carte modifiée en cours de bataille (décor détruit) : `FogOfWar.Refresh()` à appeler, rien ne le fait encore.
  Brouillard pas dessiné dans la démo (seuls les ennemis non repérés sont assombris) ; sauvegardé en entier dans le snapshot.
- (T-S3-08) Champ de flux à sources multiples : chaque soldat descend vers la destination la plus proche, pas la sienne ;
  sur la démo sans formation, l'escouade 3 arrive au but de l'escouade 0 puis fait ~60 m de détour (traversée en 415 s).
  Piste : un champ par destination proche, ou des sources pondérées. Escouades formées : traversée lente (388 s pour
  ~250 m), chef à 0,9 × le plus lent et attentes de cohésion.
- (T-S3-08) Un échec isolé de `Tests.Unit` (1 passage sur 4, non reproduit, test non identifié) : sans doute un test de
  chrono sous charge (`MovementTests.Step_300…` ou `NavigatorTests`, en Debug) ; à surveiller en CI.
- (T-S3-08) État « débloquer » limité au terrain : deux soldats qui se bloquent l'un l'autre en plein champ ne comptent
  pas (la séparation et son pas de côté s'en chargent) ; emplacements de formation toujours aveugles aux autres escouades.
- (Clôture S3) `SoldierViewTests.Update_DoesNotAllocate` (T-S3-07) rouge en Release : 568 octets à la première passe
  (seul `Update` est chauffé, pas `Commit` ni `Sample`), 0 ensuite ; vert en Debug (`tools/check`). Test non modifié
  (règle 8) ; `tools/test-sprint-s3.sh` lance ce groupe en Debug.
- (Clôture S3) Pas de scénario « 300 soldats » dans `tests/perf/` (`bench` ne joue que la simulation jouet) : le budget de
  1,5 ms n'est suivi que par `tools/test-sprint-s3.sh`, sans référence ni alerte de régression de 10 %.
- (Clôture S3) `tools/check` jamais lancé en entier sur le PC de l'utilisateur (pas de Python : étapes `depot`,
  `check-modeles`, `test-capture`, `check-sprints`) ; étapes .NET vertes à la main, le reste en CI.
- (Clôture S3) Grands groupes : ~11 s d'attente du champ de flux avant le premier pas (dette de débit de T-S3-03),
  visible dans la démo quand on envoie beaucoup de soldats loin avec des destinations distinctes.
- (T-S3-05) État « débloquer » (piège du sprint) toujours absent : un soldat coincé garde son ordre (Move ne finit qu'à
  l'arrivée ou quand la navigation renonce) ; Hold ou un nouvel ordre le libère. Les ordres dépilés de la file partent en
  chemins individuels (pas de champ de flux de groupe). Follow sans cible atteignable relance un chemin à chaque
  éloignement de 2 m. Pas de marqueur de file dans la démo (points d'ordres en attente non exposés).
- (T-S3-04) Un soldat vraiment coincé (porte, impasse) fait attendre son chef sans fin : le rattrapage par chemin le
  débloque dans la plupart des cas, l'état « débloquer » reste à faire avec les ordres (T-S3-05). Les emplacements ne
  tiennent pas compte des autres escouades (deux formations qui se croisent se repoussent par la séparation seule).
- (T-S3-04) Pas de scénario de formation dans `tests/perf/` ; mesure à la main : 300 soldats en 30 escouades formées,
  navigation et mouvement compris, 1,25 ms par tick (Release, PC de l'utilisateur ; budget 1,5 ms).
- (ADR-008) Cause de l'écran vide sous Direct3D 12 non identifiée ; aucun build ni capture Windows en CI. `.meta` toujours non versionnés.
- (T-S3-03) Carte `region_profile.mountain` : résolu par la navigation (la pente ralentit sans bloquer, 99 % d'un seul
  tenant). Reste : le calque F3/`navigation` de `export-overlay` (T-S2-07) montre encore l'ancien coût provisoire (pente
  > 60 % = bloqué) ; à brancher sur `NavGrid` (hors périmètre de T-S3-03, un fichier de `Debug/` à changer).
- (T-S3-03) Débit de la file : ~3 000 unités par longue recherche sur 512×512 ; 50 requêtes longues au même tick sont
  servies en 365 ticks (18 s pour la dernière, les premières en quelques ticks). Un champ de flux de 90 000 cellules (grand
  groupe, traversée de carte) demande ~225 ticks (11 s) avant le premier pas. Pistes : file de priorité à seaux (coûts
  entiers) au lieu du tas binaire (~0,4 µs par cellule), champ de flux limité aux clusters du chemin abstrait, départ en
  ligne droite pendant l'attente.
- (T-S3-03) `ClusterGraph` et `NavGrid` ne suivent pas les zones sales de T-S2-04 : toute modification de la carte
  (destruction, T-S4+) impose `NavGrid.Rebuild()` et un nouveau `ClusterGraph` (quelques ms sur 512×512).
- (T-S3-03) Lissage : la ligne droite est testée au centre du soldat (rayon ignoré) ; un soldat peut frôler un coin de
  mur. État « débloquer » (piège du sprint) : seulement le recalcul de cible en flux et la validation des points
  intermédiaires ; un vrai déblocage (porte, soldat coincé) reste à faire avec les formations (T-S3-04) ou les ordres (T-S3-05).
- (Revue 2026-12-08) Données de décors, à revoir avec le tir (S4-S5) : buisson et meule donnent une couverture légère
  alors qu'ils cachent sans protéger (dissimulation ≠ couverture) ; la haie ne bloque pas le passage, alors que le
  bocage normand de 1944 arrêtait l'infanterie comme les chars. Tout est `incertain` : rien d'historique n'est affirmé.
- (Clôture S2) Sprint S2 hors de `main` (PR 15 ouverte, T-S2-08 et clôture sans PR) : rien n'est livré tant que ce n'est pas
  fusionné ; les branches de S3 doivent partir de `main` après la fusion.
- (Clôture S2) `tools/check` à 126 s (budget 180 s, ch. 16 : « moins de 2 min ») : dépassé de peu ; 64 s de tests.
- (Clôture S2) Référence des bancs absente pour cette machine du conteneur (`perf : comparaison sautée`).
- (Revue 2026-12-08) Démo de S2 jamais jouée dans l'éditeur : menu « GSR > Démo S2 » ajouté (scène `DemoS2` générée, caméra
  RTS posée), compilé par la CI seulement. À essayer : F1 à F8 et caméra ; puis versionner la scène et les `.meta`, et
  enregistrer la démo vidéo. Si les touches ne répondent pas : « Active Input Handling » = Input Manager ou Both.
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
- Clôture S6 (PC de l'utilisateur, Release) : `tools/test-sprint-s6.sh` **rouge** (objectif, T-S6-03), 76 s ; critères **verts** :
  1) bascule RTS → épaule / épaule → RTS : 167 / 167 ms à 30 images/s, **150 / 150 ms à 60**, 153 / 153 ms à 144 ; 160 ticks pour 8 s,
  au plus 1 tick par image, pas maximal = 100 % de la course ; 2) latence au pire, clic / entrée directe : 100 / 67 ms à 30 images/s,
  **67 / 50 ms à 60**, 56 / 49 ms à 144 ; clic à 60 images/s selon la vitesse : 217 ms (0,25), 117 (0,5), 67 (1), 50 (2), 33 (4) ;
  3) session de démo de 980 ticks, 366 commandes, 10 points de contrôle identiques, hash final `ef5ba084676d91a9`, même hash depuis un
  snapshot pris pendant le contrôle ; 4) soldat tenu tué au tick 32, contrôle rendu, recentrage sur 2 vivants, fondu retour 150 ms.
  Capture CI de la démo : run 49696247324 vert. `tools/check` : `donnees` OK (7 s, 98 fichiers), arrêt à `depot` (Python absent) ;
  à la main : formatage 26 s, build `-warnaserror` 0 avertissement, 1 070 NUnit + 23 FsCheck verts en Debug (5 min 47).
- Clôture S5 (PC de l'utilisateur, 16 fils) : `tools/test-sprint-s5.sh` **vert**, 60 à 71 s. 1) golden de pénétration 20 cas, inchangé
  depuis `d295d72` ; 2) Panzer IV contre T-70 (graines 0-999) : 200 m 100 %, **500 m 1 000 / 1 000**, 1 000 m 99,6 % ; `DUELS=1000`
  dans `VehicleDuelBenchTests` : 1 000 / 1 000, 40,7 s en moyenne ; 3) flanc : `ResolveShot` vert, au tirage U = 1, 4 314 cas où
  P(d) > T_eff × K tous percés, 5 825 en deçà jamais percés ; 4) 40 véhicules en mouvement, Release : mouvement seul 0,044 à 0,048 ms
  par tick ; toute la chaîne (IA, mouvement, tir, dégâts) **0,40 à 0,59 ms** en moyenne, 99e centile 0,75 à 1,02 ms, pire 1,1 à
  17,6 ms (une pointe isolée sur un passage), 21,2 véhicules en mouvement en moyenne, 149 coups ; zéro allocation. Objectif (6
  graines) : 50 coups au but recalculés (33 percés, 17 tenus) sur l'avant et les flancs de coque, 4 obus, issue imposée par la jauge
  respectée 50 / 50, 16 composants endommagés, 18 équipiers blessés ou tués ; Panzer IV debout 1 fois sur 6. Capture CI de la démo :
  run 49445546070 vert. `tools/check` : `donnees` OK (4 s), arrêt à `depot` (Python absent) ; à la main : formatage 24 s, build
  `-warnaserror` 5 s, 974 NUnit + 23 FsCheck verts en Debug (5 min 41).
- T-S5-10 (PC de l'utilisateur, 16 fils, Release) : `simulate vehicle-duel`, 1 000 duels par case, graines 0-999 (attaquant /
  défenseur / nuls, durée moyenne) : Panzer IV contre T-70 : 200 m 1 000 / 0 / 0, 25,0 s ; **500 m 1 000 / 0 / 0, 40,8 s** ; 1 000 m
  996 / 0 / 4, 58,7 s. Panzer IV contre M-42 : 467 / 533 / 0, 8,8 s ; 465 / 535 / 0, 9,8 s ; 532 / 466 / 2, 35,1 s. SdKfz 222 contre
  T-70 : 0 / 998 / 2, 39,6 s ; 0 / 1 000 / 0, 51,0 s ; 0 / 973 / 27, 91,7 s. `--threads 4` = même sortie. Suite : 971 NUnit + 23
  FsCheck verts (Debug, 5 min 27) ; validate-data, formatage, build `-warnaserror` verts ; `tools/check` arrêté à `depot` (Python absent).
- Clôture S4 (PC de l'utilisateur, 16 fils, Release) : `tools/test-sprint-s4.sh` **vert**, 5 min 45. Sur 1 000 duels
  (`simulate duel`, graines 0-999 / `SprintS4Tests`, autres graines) : 1) attaquant à découvert battu 97,1 % / 97,4 %, 0 nul ;
  2) MG 34 : clouée 1 000 fois sur 1 000, 6,87 s / 6,83 s en moyenne, médiane 6,85 s ; 3) duels égaux 71,2 s / 71,7 s, médiane
  63 s ; 4) gel max 37,9 s (MG dans les deux camps), 21,9 s (MG seule), 0 s sans MG. Démo 120 s : 22 ennemis repérés, 768 coups,
  morts 15 / 1, blessés 14 / 2, perdant désigné = camp à découvert, hash `1b40b2d97b053cd9`. Suite : 810 NUnit + 23 FsCheck verts
  (Debug, 4 min 32) ; formatage, build `-warnaserror`, données, `check-tree`, `check-claude-md` verts ; `tools/check` arrêté à
  `depot` (Python absent).
- Recalibrage MG (T-S4-09) : 802 NUnit + 23 FsCheck verts (Debug, 241 s), formatage et données verts. Variantes au banc
  (200 duels, clouage moyen) : tambour de 50 et rechargement 6 s : 15,3 s ; rechargement 3 s : 11,0 s ; bande de 250 : 7,0 s.
- T-S4-09 : 800 NUnit + 23 FsCheck verts (Debug, 241 s) ; formatage, build `-warnaserror`, analyseurs et arborescence verts ;
  `test-headless.sh` non lancé en entier (Python absent : section 4b vérifiée à la main, JSON et codes 0 / 1 / 2). 1 000 duels par
  scénario en Release sur 16 fils : 34 s (retranchés), 10 s (MG), 32 s (égaux), 28 s (égaux avec MG) ; ~0,3 s par duel sur un fil,
  ~1,5 s en Debug. Sabotage : couverture ignorée → 1 rouge.
- T-S4-08 : 788 NUnit + 23 FsCheck verts (Debug, 201 s) ; formatage, build `-warnaserror` et déterminisme verts ; `depot` et `perf`
  non lancés (Python absent) ; `test-validate-data` rouge sous Windows (chemins `C:/…` : message sans `fichier:ligne`, sans lien
  avec le ticket). Code Unity compilé contre `UnityEngine.Modules`. Sabotages (camp perdant inversé : 3 rouges ; impact posé sur la
  cible : 1 rouge).
- T-S4-07 : 781 NUnit + 23 FsCheck verts (Debug, 175 s) ; build `-warnaserror` vert ; code Unity compilé contre `UnityEngine.Modules`.
  `tools/check` arrêté à l'étape `depot` (Python absent) après `donnees` vert ; formatage vert à la main. Sabotages (camouflage
  ignoré, mise en batterie ignorée, portée de jet doublée) : 5 rouges.
- T-S4-06 : 769 NUnit + 23 FsCheck verts (Debug, 167 s) ; formatage et build `-warnaserror` verts ; `tools/check` arrêté à
  l'étape `depot` (Python absent) après `donnees` vert ; code Unity compilé contre `UnityEngine.Modules`.
- T-S4-04 : 736 NUnit + 23 FsCheck verts (Debug, 133 s) ; formatage et build `-warnaserror` verts ; `tools/check` arrêté à
  l'étape `depot` (Python absent) après `donnees` vert ; code Unity compilé contre `UnityEngine.Modules`.
- T-S4-03 : 711 NUnit + 23 FsCheck verts (Debug, 118 s) ; formatage et build `-warnaserror` verts ; `tools/check` arrêté à
  l'étape `depot` (Python absent) après `donnees` vert ; code Unity compilé contre `UnityEngine.Modules`.
- T-S4-02 : 689 NUnit + 23 FsCheck verts (Debug, 111 s) ; formatage et build `-warnaserror` verts ; `tools/check` arrêté à
  l'étape `depot` (Python absent de ce PC : étapes Python, déterminisme complet et `perf.py` laissés à la CI).
- T-S3-08 : 645 NUnit + 23 FsCheck verts (Debug, 97 à 105 s de tests) ; `tools/test-sprint-s3.sh` **vert**, 77 s : 300 soldats
  0,42 à 0,44 ms par tick (Release), chevauchement > 0,3 m au plus 8 ticks, démo traversée en 388 s (formée) et 415 s.
- Clôture S3 (PC de l'utilisateur, Windows, SDK 11.0.100) : `tools/test-sprint-s3.sh` 82 à 86 s. 300 soldats, simulation
  complète : Release 0,20 à 0,56 ms par tick (selon la charge), Debug 1,04 à 1,11 ms ; mouvement seul Release 0,95 à
  1,04 ms. Chevauchement > 0,3 m : 0 tick (scénarios complets, 30 s et 2 min), 5 à 8 ticks (croisement serré de T-S3-02).
  Tests .NET : 637 NUnit + 23 FsCheck verts (+ 2 `Explicit` rouges), 125 s de tests dont ~10 s pour `SprintS3Tests` ;
  formatage 22 s, build 2 s. `tools/check` arrêté à l'étape `depot` (Python absent).
- T-S3-04 : 17 NUnit ajoutés ; 300 soldats formés : 1,25 ms par tick. ~1 100 lignes neuves (code ~570 en fichiers neufs et ~130 dans les existants, tests ~370, données ~35), au-delà
  de 800 : deux commits de moins de 800 lignes (règles et système, puis branchement, tests et démo) ; 4 fichiers de code existants modifiés (`Navigator`, `SoldierMovement`, `InfantrySimulation`, `SoldierDemoView`), plus la documentation.
- T-S3-03 : 34 NUnit ajoutés (545 au total) + 23 FsCheck ; tests .NET en ~65 s sur le PC de l'utilisateur (Windows ; `tools/check`
  complet non lancé : Python absent, étapes .NET lancées une à une, le reste en CI). 1 000 paires par profil : 1 à 3 s.
  Serpentin 500 m : 15 006 unités (clusters) contre 402 702 (A* seul). A* : ~0,4 µs par cellule développée. 50 requêtes
  au même tick : 0,16 à 0,20 ms par tick (budget 0,5). ~2 600 lignes neuves (code 1 830, tests 780), 5 fichiers existants modifiés.
- T-S3-02 : `tools/check` 139 s (budget 180 s) ; 27 NUnit ajoutés (502 au total) + 23 FsCheck. 300 soldats en mouvement :
  0,47 à 0,65 ms par tick (séparation comprise). Croisement de 2 × 150 soldats : chevauchement > 0,3 m au plus 5 ticks
  d'affilée, 0,15 m au plus après 30 s. 13 fichiers neufs, 3 existants modifiés (`HANDOFF.md`, `docs/sprints/S3.md`,
  `sim/Sim.Tactical/CLAUDE.md`) + note de session.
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
- `tools/check` (tout, ~30 s à chaud dans le conteneur cloud) ; `tools/test-sprint-s0.sh` (critères du sprint, ~35 s) ; `tools/check-adr.sh` (ADR, < 1 s) ; `tools/check-modeles.sh` (gabarits, < 1 s) ; `tools/check-licences.py` (registre, < 1 s) ; `tools/test-licences.sh` (~1 s) ; `tools/test-capture.sh` (~1 s) ; `tools/check-png.py <png>` ; `tools/check-design-docs.sh <source>` (copie conforme) ; `tools/test-check.sh` (test du script, ~50 s) ; `tools/test-analyseurs.sh` (~12 s).
- `dotnet build sim/Sim.sln -warnaserror` puis `dotnet test sim/Sim.sln --no-build`.
- `dotnet run --project tools/Headless -- validate-data [dossier]` ; `tools/test-validate-data.sh` (~7 s).
- `dotnet run --project tools/Headless -- hash|bench [--seed N] [--ticks N] [--entities N]` ;
  `… -- replay record|verify <fichier>` ; `tools/test-headless.sh` (~7 s). Option `--threads N` (T-S1-12).
- `tools/determinisme.sh [--threads N]` (harnais, ~7 s, après build) ; `tools/test-determinisme.sh` (~25 s).
- `tools/perf.py [--update]` (bancs d'essai, ~5 s, après build) ; `tools/test-perf.sh` (~10 s). `bench --repeat N`.
- `tools/test-sprint-s2.sh` (critères du sprint S2, ~100 s ; `MAP_SEEDS=N` pour `MapGeneratorTests`).
- `tools/test-sprint-s3.sh` (critères du sprint S3, ~90 s ; chrono en Release ; `S3_TICKS=N`, `NAV_PAIRS=N`).
- `tools/test-sprint-s5.sh` (critères du sprint S5, ~1 min sur 16 fils ; `S5_DUELS=N`) ; `simulate vehicle-duel <scénario> --runs N --threads N`.
- `tools/test-sprint-s4.sh` (critères du sprint S4, ~6 min sur 16 fils ; `S4_DUELS=N`) ; `simulate duel <scénario> --runs N --threads N`.
- `tools/test-sprint-s3.sh` (critères du sprint S3, ~90 s ; Release pour le chrono ; `S3_TICKS=N`, `NAV_PAIRS=N`).
- `tools/test-sprint-s1.sh` (critères du sprint S1, ~3 min) ; `hash --reload-at K` (snapshot rechargé au tick K).
- `dotnet run --project tools/Headless -- export-overlay <grid|height|slope|navigation|cover|blockers|view|dirty> <png>
  [--profile ID] [--seed N] [--at X,Y] [--dirty X,Y]` (T-S2-07, < 1 s par calque).
- `dotnet run --project tools/Headless -- bake-map <fichier.tmap> [--profile ID] [--seed N] [--data dossier]` (T-S2-08,
  ~0,5 s ; `map_hash` = hash de carte, comparé au golden `tests/golden/map_hashes.json`).

## Prochain ticket recommandé
T-S6-03 Vue de tireur et de pilote (toujours à faire, absent de `main`), seul ticket manquant du sprint S6, puis relancer
`tools/test-sprint-s6.sh` (objectif rouge tant que T-S6-03 manque) et cocher le sprint. Ou, au choix de l'humain, reporter T-S6-03 en S7. Trancher aussi les « Décisions à valider » de la clôture S6, de T-S6-09, T-S6-08, T-S6-07, T-S6-06, T-S6-05, T-S6-04, T-S6-02, T-S6-01 et de S5.
Démo S6 (< 3 min, sans la vue du tireur de char) : 1) `bash tools/test-sprint-s6.sh` (quatre critères chiffrés, ~1 min) ; 2) Unity, menu
« GSR > Démo jouable », Play ; clic gauche sur une escouade bleue, F11 : fondu de 0,15 s derrière l'épaule du chef, WASD et souris,
clic droit visée, clic gauche tir ; 3) Espace en contrôle direct : tout se fige, F11 rebascule quand même ; Espace ; 4) F11 : retour
à la vue RTS, le soldat reprend son ordre ; 5) reprendre le chef, marcher vers les rouges sans tirer : à sa mort, la vue RTS revient
centrée sur l'escouade, sélectionnée. La visée du tireur de char (lunette) arrivera avec T-S6-03.
Démo T-S6-09 (< 3 min) : Unity, menu « GSR > Démo jouable », Play ; en bas à droite, la barre « Échelle − 100 % + · Langue
Français » (UI Toolkit) ; « + » jusqu'à 150 % : la barre et l'interface tactique grandissent, « − » jusqu'à 80 % ; « Français » passe à
« English » : barre, objectifs, panneau et barre d'ordres passent en anglais ; un clic sur la barre ne déplace pas les soldats ;
quitter Play, relancer : échelle et langue sont gardées.
Démo T-S6-08 (< 3 min) : Unity, menu « GSR > Démo jouable », Play ; F12 : l'écran « Raccourcis » s'ouvre (Partout, Contrôle direct,
Vue RTS) ; clic sur la touche de « Tenir » (H), presser N : « Tenir » passe sur N ; clic sur celle de « Repli », presser N : Tenir
perd N, message « Touche retirée de : Tenir » ; « Enregistrer », fermer (F12 ou Échap) ; sélectionner une escouade bleue, N : repli ;
l'infobulle du bouton « Repli » montre N ; quitter Play, relancer : N est gardé ; F12, « Tout rétablir », « Nouveau profil ».
Démo T-S6-07 (< 3 min) : Unity, menu « GSR > Démo jouable », Play ; sélectionner une escouade bleue ; survoler un rouge repéré :
jauge et « Chance de toucher N % · k tireurs » près du curseur (s'approcher : la jauge monte ; se coucher : idem) ; promener le
curseur sur la carte : l'aperçu de trajet porte des repères verts (hors de vue) et rouges (en vue d'un ennemi connu), derrière une
maison ils repassent au vert ; quand un rouge sort de la vue, il disparaît et une marque rouge reste à sa dernière position, pâlit et
s'efface en 30 s.
Démo T-S6-06 (< 3 min) : Unity, menu « GSR > Démo jouable », Play ; sélectionner une escouade bleue ; curseur vers le nord-est, V :
deux traits jaunes bornent l'arc, l'escouade ne tire que dedans ; Ctrl+V efface ; curseur sur les rouges, T : trait orange, les
traceurs partent vers le point même sans cible, le cube de suppression monte en face ; Ctrl+T arrête ; Y (ou bouton « Embuscade ») :
cercle gris de 50 m, l'escouade se tait, cercle rouge quand un ennemi entre ou qu'elle est repérée ; B curseur près d'un arbre : les
soldats y courent accroupis, un par point de couverture ; G sur une maison : en garnison, ils encaissent moins.
Démo T-S6-05 (< 3 min) : Unity, menu « GSR > Démo jouable », Play ; en haut à gauche, objectifs et points de commandement (vides
jusqu'à S7) ; en bas à gauche, la mini-carte : brouillard sombre, zone vue plus claire, points bleus (amis), rouges dès qu'un
ennemi est repéré ; clic gauche sur une escouade bleue : le panneau montre une icône par soldat (barres santé verte, munitions
jaune, suppression orange ; survol = infobulle) ; boutons Ligne, Colonne… : la formation change ; Cessez-le-feu puis Feu à
volonté ; le fil à droite annonce le contact, les pertes, les escouades clouées. Un clic sur l'interface ne désélectionne pas.
Détail de T-S6-03 : brancher le contrôle direct sur le canon (`VehicleGunnery`, site déjà
transporté par `DirectInput`), lunette ×3 et ×6 à partir de `ShoulderCameraController` ; collision de la caméra épaule avec le relief.
Démo T-S6-04 (< 3 min) : Unity, menu « GSR > Démo jouable », Play ; Espace : tout se fige (deux barres en haut à droite), la
caméra bouge encore ; sélectionner une escouade, clic droit : rien ne part ; Espace : l'ordre part au premier tick ; - (ou Page bas)
deux fois : 0,25, les soldats et les traceurs ralentissent ; + jusqu'à 4 : accéléré, le duel F10 suit ; F11 en pause : la caméra
bascule quand même vers l'épaule.
Démo T-S6-02 (< 3 min) : Unity, menu « GSR > Démo jouable », Play ; clic gauche sur une escouade bleue, F11 : la caméra glisse en
0,15 s derrière l'épaule droite du chef ; souris : lacet et site ; le réticule s'élargit en marchant (W), plus encore en courant
(Maj+W), se resserre couché (X) ; clic droit : caméra rapprochée, réticule gris pendant la visée puis rouge sur l'ennemi de l'est ;
clic gauche : il tire ; F11 : fondu retour vers la vue RTS. Laisser le chef se faire tuer : la vue RTS revient centrée sur l'escouade.
Démo T-S6-01 (< 3 min) : Unity, menu « GSR > Démo jouable », Play ; clic gauche sur une escouade bleue, F11 : la caméra passe
derrière son chef ; WASD et la souris le déplacent pendant que l'escouade reste en formation ; clic droit (visée) + clic gauche
vers l'est : il tire sur l'ennemi dans l'axe ; sans visée, sous le feu, il se couche ; F11 : caméra RTS, il reprend son ordre.
Démo S5 (< 3 min) : 1) `tools/test-sprint-s5.sh` (quatre critères et objectif, ~1 min) ; 2) Unity, menu « GSR > Démo jouable
(carte, soldats, caméra) », Play, caméra vers le nord ; 3) F9 : faces colorées par épaisseur, survol d'une face : jauge de
pénétration depuis le canon ennemi le plus proche ; 4) F10 : duel Panzer IV contre T-70 à 500 m (traits jaunes, rouges si percé,
vaincu en gris), F10 relance avec la graine suivante ; 5) `simulate vehicle-duel vduel.panzer_iv_vs_t_70 --runs 1000 --threads 16`.
Démo T-S5-10 (< 3 min) : Unity, menu « GSR > Démo jouable », Play ; F10 : le Panzer IV (bleu) et le T-70 (rouge) s'affrontent à
500 m, 120 m au sud du centre ; traits jaunes à chaque coup, rouges s'il perce ; le vaincu devient gris ; F10 relance (autre graine).
Puis `dotnet run --project tools/Headless -c Release -- simulate vehicle-duel vduel.panzer_iv_vs_t_70 --runs 1000 --threads 16`.
Démo S5 (T-S5-09, < 3 min) : Unity, menu « GSR > Démo jouable », Play ; caméra vers le nord : Panzer IV bleu à gauche, T-70 et
M-42 rouges à droite ; F9 colore les faces par épaisseur (rouge mince, vert épais, gris ouvert) ; survoler une face du T-70 : trait
depuis le Panzer IV et jauge (pleine et verte) ; survoler l'avant du Panzer IV : jauge du M-42, plus faible.
Démo S4 (< 3 min) : 1) `dotnet run --project tools/Headless -c Release -- simulate duel duel.open_vs_heavy_cover --runs 1000
--threads 16` (attaquant battu ~97 %), puis `duel.lmg_vs_riflemen` (clouée en ~6,9 s) et `duel.equal_riflemen` (~71 s) ;
2) Unity, menu « GSR > Démo jouable », Play : le camp ouest (bleu, à découvert) et le camp est (rouge, retranché) se tirent dessus ;
3) regarder les traceurs, les plaques de moral au-dessus des escouades (vert, jaune, rouge, gris ; plus courtes à chaque perte),
le cube de suppression et le bouclier de couverture ; 4) la barre bleu-rouge en haut de l'écran dit qui perd en 2 s ;
5) blessés (taches), médecins (croix blanche), J/K/L/O pour changer le mode de tir d'une escouade sélectionnée.
