# Game.Presentation

Squelette (T-S0-02) : à compléter quand l'assembly prend forme. Règles générales :
[CLAUDE.md racine](../CLAUDE.md) ; architecture : chapitre 3 de la [roadmap](../docs/design/roadmap.md).

## Rôle
- Projet Unity 6 (URP) : vues, caméras, UI Toolkit, VFX, audio, entrées, Steam.

## Dépendances
- Autorisées : toutes les assemblies de simulation (packages locaux).
- Seule couche autorisée à référencer `UnityEngine` ; elle lit l'état et envoie des commandes, sans règle de jeu.

## Conventions
- Espace de noms racine : `Game.Presentation`.
- Flottants autorisés ici seulement ; conversion depuis `Fix` à la frontière, jamais l'inverse.
- Terrain (`Terrain/`, T-S2-05) : `TerrainView` affiche une `GeneratedMap` (blocs de 64×64, LOD par distance, eau,
  décors par `CommandBuffer.DrawMeshInstanced`) ; `TerrainDemo` génère la carte de démo depuis `data/`. Le code sans
  `UnityEngine` est dans `Terrain/Core/` (`TerrainMesher`, `TerrainStyle`, `InstanceSet`…), compilé aussi par
  `tests/unit` : y garder zéro dépendance Unity. Maillages calculés hors du thread principal, envoyés dans `Update`.
- Shaders `Shaders/` (`GSR/Ground`, `GSR/Flat`) : pipeline intégré (le projet n'a pas URP) ; éclairage propre
  (`_GsrSunDir`, `_GsrAmbient` globaux), indépendant des lumières de la scène. Style lu dans `data/base/render/`.
- (à compléter : ordre des systèmes, formats)

## Pièges connus
- Unity régénère `.csproj` et `.sln` : jamais versionnés ; tout texte visible passe par des clés de localisation.

## Build en mode batch (T-S0-04)
- Version : `ProjectSettings/ProjectVersion.txt` (6000.3.29f1) ; l'image GameCI de `ci.yml` doit suivre.
- Local : `Unity -batchmode -quit -projectPath unity -executeMethod
  Game.Presentation.EditorTools.CiBuild.BuildLinux [-customBuildPath Build/StandaloneLinux64/Game]`.
- La scène vide `Assets/Scenes/Empty.unity` est créée par le build si absente.
- Fumée : `Game -batchmode -nographics -ci-smoke -logFile -` écrit `CI-SMOKE OK` et quitte (code 0).
- CI : secrets GitHub `UNITY_LICENSE` (contenu du `.ulf`) ou `UNITY_SERIAL`, plus `UNITY_EMAIL`
  et `UNITY_PASSWORD` (Settings → Secrets and variables → Actions). Sans eux, le job `unity` échoue.

## Capture automatique (T-S0-11)
- `Unity -batchmode -quit -projectPath unity -executeMethod Game.Presentation.EditorTools.Capture.Run
  [-captureScene Assets/Scenes/Bootstrap.unity] [-captureOut Build/Captures/Bootstrap.png]
  [-captureWidth 1280 -captureHeight 720]` : écrit `CAPTURE OK` et le PNG, code 0 (1 en cas d'échec).
- Jamais `-nographics` (aucun rendu) ; sous Linux sans écran : `xvfb-run`. Vérifier : `tools/check-png.py <png>`.
- La scène `Bootstrap` (caméra, lumière, cube repère) est créée si absente. En CI, `CaptureThenBuildLinux`
  capture puis construit ; PNG publié en artefact `captures`.

## Capture de la carte (T-S2-05)
- `-captureTerrainOut <png>` (avec `Capture.Run` ou `CaptureThenBuildLinux`) capture aussi la scène `Terrain` (créée
  si absente : caméra, objet Carte) après génération synchrone de la carte ; CI : `build/Captures/Terrain.png`.

## Calques de debug (T-S2-07)
- `Terrain/DebugOverlayView` (posé par `TerrainDemo`) : F1 à F8 (grille, hauteur, pente, navigation, couverture, obstacles,
  vue depuis le centre de l'écran, zones sales), même touche = éteint. Rendu par `Sim.Tactical.Debug.OverlayRasterizer`
  (même image que `export-overlay`), texture point posée par `GSR/Ground` via `_GsrOverlay`, `_GsrOverlayOn`, `_GsrOverlaySize`.

## Tests
- Unity Test Framework (mode lecture) ; captures automatiques en mode batch (voir ci-dessus).

## Caméra RTS (T-S2-06)
- `Assets/Game.Presentation/Cameras/` (asmdef `Game.Presentation.Cameras`, références `Core.Math` et `Core.Data` seules :
  la caméra n'influence jamais la simulation, aucune commande ni lecture d'état de simulation).
- Logique pure `RtsCameraController.Step(état, entrées, réglages, limites, dt)` et `Pose`, sans `UnityEngine` : compilée
  aussi par `tests/unit` (`RtsCameraControllerTests`). `RtsCameraRig` (MonoBehaviour) lit les entrées et n'écrit que son
  `Transform`, en temps non mis à l'échelle (`Time.unscaledDeltaTime`).
- Réglages : `data/base/camera/rts_camera.json` (schéma `data/schemas/rts_camera.schema.json`), lus par `StrictJsonReader`.
  Limites : `RtsCameraRig.SetBounds` (à appeler par le rendu de carte), sinon carré `map_extent`.
- Entrées : gestionnaire historique `UnityEngine.Input` (axes Horizontal/Vertical, Q/E, molette, bouton du milieu) ;
  « Active Input Handling » doit valoir *Input Manager* ou *Both*.

## Sélection et ordres (T-S3-06)
- `Assets/Game.Presentation/Selection/` (asmdef `Game.Presentation.Selection`) : logique pure `SelectionModel`, `OrderPlanner`,
  `PathTrace`, `ScreenPositions`, `SelectionSettings`, `ITacticalScene`, sans `UnityEngine`, compilée aussi par `tests/unit`
  (`SelectionTests`). Seul composant Unity : `SelectionController` (exclu des tests), branché par `Bind(ITacticalScene)`.
- L'interface n'écrit dans la simulation que des `Order` (via `ITacticalScene.Submit`, horodatés au prochain tick) ; un point
  cliqué est arrondi au centimètre avant de devenir un `Fix`. Réglages : `data/base/ui/selection.json`.
- Souris : gauche = clic, cadre, double-clic (même rôle) ; droit = ordre ; Maj = ajout ou file. Clavier : Ctrl+1..9, 1..9,
  F, C, T (armés), H, X (immédiats), Échap.

## Vue des soldats et démo de S3 (T-S3-07)
- `Assets/Game.Presentation/Units/` (asmdef `Game.Presentation.Units`) : logique pure `TickFrames`, `SoldierAnimator`,
  `SoldierPose`, `SoldierAnimState`, `SoldierViewStyle`, `DemoBattle`, compilée aussi par `tests/unit` ; composants Unity
  `SoldierView` et `TacticalDemo` (exclus des tests). Réglages et disposition de la démo : `data/base/render/soldier_view.json`.
- Interpolation : la bataille capture les soldats après chaque tick ; chaque image affiche `Frames.Sample(i, Alpha)`,
  `Alpha` = `SimRunner.TickProgressMillionths` / 10^6 (un tick de retard). Animation : `SoldierAnimator.StepAll` une fois par
  image, pose de capsule en fondu ; jamais rien d'écrit dans la simulation.
- Scène `Assets/Scenes/Soldiers.unity` (créée par la capture si absente) : objet Carte avec `TerrainView`, `TerrainDemo`,
  `TacticalDemo` ; `-captureSoldiersOut <png>`. En mode édition ni `Awake` ni `LateUpdate` : `SoldierView` crée ses
  ressources au `Bind` et dessine par un `CommandBuffer` de la caméra (`Refresh`).
