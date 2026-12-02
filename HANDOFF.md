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

## En cours
- Rien. Branche de travail de la session : `claude/quirky-fermi-idifzn` (contient T-S0-02, fusionné
  en avance rapide depuis `claude/determined-pasteur-tlueds`, non encore dans `main`).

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

## Pièges rencontrés
- (T-S0-03) Sans `ArtifactsPath`, `dotnet build` crée `obj/*.AssemblyAttributes.cs` sous `sim/X/`,
  qu'Unity compilerait avec le package. Le test `SortiesDeBuild_HorsDuPackage…` le surveille.
- (T-S0-03) FsCheck.NUnit 2.x : sans `[TestFixture]`, l'adaptateur NUnit trouve 0 test et `dotnet test`
  reste vert en silence ; `[Property]` est ambigu avec `NUnit.Framework.PropertyAttribute`.
- `tools/check-tree.sh` exige la branche `main` : il échoue sur les branches de travail
  (`claude/…`, et plus tard les branches de ticket). À assouplir dans T-S0-05 (vérifier seulement
  l'existence de `main`), sinon `tools/check` sera rouge hors de `main`.

## Dette connue
- Protection de `main` à configurer à la main sur GitHub (PR obligatoire, 1 approbation, CI verte,
  historique linéaire, ni force-push ni suppression, administrateurs inclus).
- `prompt-source.md` absent (T-S0-07) ; `docs/design/INDEX.md` absent.
- `tools/check-tree.sh` et `tools/check-claude-md.sh` à brancher dans `tools/check` (T-S0-05).

## Mesures
- `tools/check-claude-md.sh` : < 1 s.
- Build + tests .NET depuis zéro (paquets en cache) : 8 s ; 36 tests.

## Commandes utiles
- `dotnet build sim/Sim.sln -warnaserror` puis `dotnet test sim/Sim.sln --no-build`.

## Prochain ticket recommandé
T-S0-04 Intégration continue (job .NET : SDK 8, les deux commandes ci-dessus).
