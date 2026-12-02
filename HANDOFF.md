# HANDOFF : état au 2026-12-02, sprint S0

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

## En cours
- Rien. Branche `claude/epic-cray-skhoxc` = `claude/quirky-fermi-idifzn` (T-S0-02, T-S0-03, avance rapide)
  + T-S0-04. Rien de tout cela n'est encore dans `main`.

## Décisions prises (utilisateur, 2026-12-02)
- Protection de `main` non appliquée : GitHub l'exige payante (Pro) pour un dépôt privé. Repoussée ; en
  attendant, discipline manuelle : jamais de push direct sur `main`, une branche et une PR par ticket,
  fusion (« Rebase and merge ») seulement avec les trois contrôles de CI verts.
- Diffusion : pas de commercialisation prévue, partage éventuel entre amis. Impacts à reprendre dans les
  tickets concernés : hypothèse « Steam » de la roadmap (ch. 1), politique de licences (ADR-006, T-S0-08)
  et colonne « usage commercial » du registre (T-S0-10) : les licences non commerciales deviennent
  acceptables, mais la redistribution à des tiers (amis) reste à vérifier licence par licence.

## Décisions à valider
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

## Pièges rencontrés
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
- `tools/check-tree.sh` exige la branche `main` : il échoue sur les branches de travail
  (`claude/…`, et plus tard les branches de ticket). À assouplir dans T-S0-05 (vérifier seulement
  l'existence de `main`), sinon `tools/check` sera rouge hors de `main`.

## Dette connue
- Protection de `main` (repoussée, voir « Décisions prises ») : contrôles requis `dotnet`, `donnees`, `unity`, à la main sur GitHub (PR obligatoire, 1 approbation, CI verte,
  historique linéaire, ni force-push ni suppression, administrateurs inclus).
- `prompt-source.md` absent (T-S0-07) ; `docs/design/INDEX.md` absent.
- `tools/check-tree.sh` et `tools/check-claude-md.sh` à brancher dans `tools/check` (T-S0-05).

## Mesures
- `tools/check-claude-md.sh` : < 1 s.
- Build + tests .NET depuis zéro (paquets en cache) : 8 s ; 36 tests.
- `tools/check-ci.sh` : < 1 s. CI verte sur GitHub (run 46801084224, tentative 3) : `dotnet` 21 s, `donnees` 7 s, `unity` 6 min 22
  (nettoyage disque 1 min 49, pull image 2 min 47, activation licence 44 s, build 48 s, fumée 1 s :
  « CI-SMOKE OK : scène « Empty » chargée »). Binaire Linux de 85 Mo. Le cache `Library` n'aide pas tant
  que le pull d'image domine ; marge restante ≈ 3 min 30 sous le plafond de 10 min.

## Commandes utiles
- `dotnet build sim/Sim.sln -warnaserror` puis `dotnet test sim/Sim.sln --no-build`.

## Prochain ticket recommandé
T-S0-05 `tools/check` (y brancher
`check-tree.sh` assoupli, `check-claude-md.sh`, `check-ci.sh`, `validate-data.py`).
