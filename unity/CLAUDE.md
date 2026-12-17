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

## Pièges connus
- Unity régénère `.csproj` et `.sln` : jamais versionnés ; tout texte visible passe par des clés de localisation.
- Windows : Direct3D 11 seul (ADR-008). Sous Direct3D 12 la carte ne s'affiche pas, sans erreur ; la CI (Linux) ne le voit pas.
  `ProjectSettings/` est versionné : un réglage changé dans l'éditeur se commite avec le ticket qui le demande.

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

## Démo jouable dans l'éditeur (S3, règle 10 de la méthode)
- Menu « GSR > Démo jouable (carte, soldats, caméra) » (`Editor/DemoScene.cs`) : crée si absente
  `Assets/Scenes/Demo.unity` (caméra avec `RtsCameraRig`, objet Carte avec `TerrainView`, `TerrainDemo`,
  `SoldierDemoView`) et l'ouvre ; ouverte seule au premier lancement si la scène active est sans titre.
- Play : caméra WASD/flèches, Q/E, molette, bord d'écran ; F1 à F8 ; clic gauche glissé = cadre, clic = escouade, double clic =
  même rôle à l'écran, Maj = ajout ; Ctrl+1 à 9 = groupe, 1 à 9 = rappel (T-S3-06) ; clic droit = marche (double = course,
  Ctrl = Sneak, Alt = Face, Maj = en file) ; Alt+1 à 5 = formation, Alt+0 = aucune ; H Hold, G Garrison, R Retreat, F Follow ; J/K/L/O = mode de tir (T-S4-03) ; blessés (tache rose, rouge, verte), médecins (croix blanche), évacuation (carré vert) (T-S4-06) ; grenades en vol (cube sombre en arc), explosion (carré orange) (T-S4-07) ; véhicules immobiles (T-S5-09, `Vehicles/VehicleArmorDemoView`, ajouté seul en Play par `RuntimeInitializeOnLoadMethod` à l'objet de `SoldierDemoView`) : F9 = épaisseurs de blindage, survol = jauge de chance de percer ; duel de véhicules en direct (T-S5-10, `Vehicles/VehicleDuelDemoView`, ajouté de même) : F10 = Panzer IV contre T-70 à 500 m au sud du centre, traits de tir, vaincu en gris ; contrôle direct (T-S6-01, `Infantry/SoldierDemoView.Direct`) : F11 = prendre le premier soldat sélectionné (WASD relatifs au lacet, souris, Maj course, clic gauche tir, clic droit visée, R recharge, C accroupi, X couché ; caméra RTS suspendue, caméra de dos grossière), F11 = relâcher (il reprend ses ordres), mort = retour à la caméra RTS et escouade sélectionnée ; caméra épaule (T-S6-02, `Cameras/ShoulderCameraController`, `camera/shoulder_camera.json`) : fondus RTS ↔ épaule sous 200 ms, souris lacet et site, clic droit rapproché, réticule = P_touche de `FireControl.ReadDirectAim` en cône, retour centré sur l'escouade à la mort ; pause et ralenti (T-S6-04, `Infantry/SoldierDemoView.Speed`, `units/tactical_speeds.json`) : Espace = pause, + ou Page haut / - ou Page bas = vitesse 0,25 à 4 par `Time.timeScale` (caméras, double clics et bascule F11 en temps réel non mis à l'échelle), ordres horodatés sur le tick courant, indicateur sans texte en haut à droite ; interface (T-S6-05, `Infantry/SoldierDemoView.Hud`, IMGUI, `render/tactical_hud.json`, textes `loc/*/hud.json`) : objectifs et points de commandement en haut à gauche (réservés jusqu'à S7), mini-carte avec brouillard en bas à gauche, panneau de l'escouade sélectionnée (santé, munitions du chargeur, suppression, infobulles), barre d'ordres (ordres avancés, formations, Tenir, Repli, modes de tir ; G, F, O au clavier), fil d'événements à droite ; un clic sur l'interface n'atteint pas la carte (`HudLayout.Contains`) ; ordres avancés (T-S6-06, `Infantry/SoldierDemoView.Orders`, `units/fire_orders.json`) : V arc de tir vers le curseur, T tir au sol sur le curseur, Y embuscade (aussi bouton), B à couvert près du curseur, Ctrl+V/T/Y efface ; tracé des sélectionnés (bords de l'arc jaunes, trait orange du tir au sol, cercle d'embuscade gris puis rouge) ; aides de lisibilité (T-S6-07, `Infantry/SoldierDemoView.Legibility`, `render/legibility.json`, textes `loc/*/legibility.json`) : survol d'un ennemi repéré = jauge de chance de toucher des sélectionnés, aperçu de trajet avec repères verts (hors de vue) et rouges (en vue d'un ennemi connu), ennemis non repérés cachés et dernière position connue qui s'estompe. Raccourcis reconfigurables (T-S6-08, `Infantry/SoldierDemoView.Controls`, `Controls/KeyboardActions`, `input/input_actions.json`, textes `loc/*/controls.json`) : les touches ci-dessus (sauf caméra, F1 à F10, groupes, formations et clics) sont des actions par défaut ; F12 = écran de remappage (clic sur un emplacement puis touche, Échap annule, Retour arrière efface), profils enregistrés dans `Application.persistentDataPath/controls`. Vue de tireur et de pilote (T-S6-03, `Vehicles/VehicleDuelDemoView.Crew`, `camera/vehicle_camera.json`, `vehicles/gun_sight.json`, textes `loc/*/vehicle_crew.json`) : le duel F10 tourne dans un `VehicleDuelSimulation` (commandes, `SimRunner`) ; Maj+F10 = prendre ou quitter le Panzer IV (un soldat tenu par F11 est relâché, la caméra passe de l'épaule à la lunette en 0,15 s) ; V = tireur, pilote, commandant ; Z = ×3 / ×6 ; Tab = obus ; souris = canon ou regard ; clic gauche = feu ; W/S gaz, A/D direction ; lunette IMGUI : réticule, repères de chute de l'obus chargé (centaines de mètres), distance estimée par la simulation, état du canon. Touches provisoires, hors de l'écran de remappage. `VehicleDuelDemoView.CrewActive` coupe les entrées de `SoldierDemoView` (un joueur, une unité) ; `SoldierDemoView.HandOverCamera` relâche le soldat sans fondu de retour. Logique pure `Cameras/VehicleCameraController` et `VehicleCameraSettings` (testées par `tests/unit`).
- Bibliothèque d'interface (T-S6-09, `UI/`, espace `Game.Presentation.UI`) : `UiLibrary` fabrique les composants UI Toolkit (`Panel`, `Row`, `Label`, `Value`, `Button`) stylés par les jetons de `data/base/ui/ui_theme.json` (`color.`, `font.`, `space.`, `size.` ; jamais de couleur ni de taille en dur), textes par clé relus par `SetText` ; `UiOptionsBar` (posée par `SoldierDemoView.Hud`) crée `PanelSettings` et `UIDocument` à l'exécution, échelle 80 à 150 % par `PanelSettings.scale`, langue en boucle, préférences dans `Application.persistentDataPath/ui/preferences.json`. Sans thème USS : police intégrée `LegacyRuntime.ttf` posée sur la racine. `UI/Core/` (sans Unity, testé) : `UiTheme`, `UiScale`, `UiLanguages`, `UiPreferences`, `UiLocalization`, `UiTokens`, `UiText`. Module `com.unity.modules.uielements` dans le manifeste.
- `Controls/Core/` (sans Unity, testé par `tests/unit`, T-S6-08) : `KeyBinding`, `InputActionSet`, `InputProfile`, `InputProfileStore`. Espace de noms `Game.Presentation.Controls` : jamais `Game.Presentation.Input`, qui masquerait `UnityEngine.Input` dans tout `Game.Presentation`.
- `Infantry/Core/` (sans Unity, testé par `tests/unit`) : `UnitSelection` ; interface tactique (T-S6-05) : `HudLayout`, `SquadPanel`, `OrderBar`, `TacticalEventFeed`, `MinimapRaster` ; aides de lisibilité (T-S6-07) : `HitGauge`, `EnemyMemory`, `PathSightPreview`, `LegibilitySettings` ; `TickClock`, `TickInterpolator`, `SoldierAnimator` (T-S3-07, `soldier_animation.json`). Aperçu du trajet : `InfantrySimulation.PreviewPath` (lecture seule, `soldier_style.json`).
- `Infantry/SoldierDemoView` : `InfantrySimulation` à 20 ticks/s, ordres en `Command` au tick courant (T-S6-04), capsules animées et
  interpolées à la fréquence d'image. Aucune scène versionnée (un clone s'ouvre sans ce menu) ; chaque ticket l'enrichit.
- CI : `-captureDemoOut` capture la démo, `CAPTURE-B64 <png 480×270>` au journal (seule vue du rendu depuis le cloud).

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
