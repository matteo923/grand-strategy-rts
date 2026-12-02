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
- (à compléter : types principaux, ordre des systèmes, formats)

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

## Tests
- Unity Test Framework (mode lecture) ; captures automatiques en mode batch (T-S0-11).
