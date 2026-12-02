# ADR-001 : Unity pour la présentation, simulation en C# pur

- Statut : accepté
- Date : 2026-12-02
- Ticket : T-S0-08 (montage validé par T-S0-03 et T-S0-04)

## Contexte
Le jeu a besoin d'un moteur 3D sur PC Windows (Steam), d'un RTS tactique et d'une carte stratégique.
Il exige aussi replays, lockstep multijoueur, auto-résolution, sauvegardes et mods, donc une
simulation déterministe, testable sans éditeur, en ligne de commande et en CI en quelques secondes.
Le code dépendant d'Unity n'est ni déterministe entre machines (flottants, ordre des objets) ni
testable hors de l'éditeur. Le moteur peut changer de licence ou de version (risque R21, ch. 17).

## Décision
- Unity 6, version LTS figée (6000.3 au 2026-12-02), sert uniquement à la présentation :
  vues, caméras, UI, VFX, audio, entrées, Steam. Un seul assembly Unity : `Game.Presentation`.
- Toute la logique de jeu vit dans trois simulations déterministes en C# pur (tactique,
  stratégique, pont), plus l'IA, le réseau et les mods, dans `sim/<Assembly>/` (ch. 3).
- Chaque assembly de simulation existe deux fois sur les mêmes sources :
  `sim/X/X.asmdef` avec `noEngineReferences: true` (package local Unity `com.grandstrategyrts.sim`)
  et `sim/X/X.csproj` (netstandard2.1, C# 9) compilé par le SDK .NET hors éditeur.
  Les deux listent la fermeture complète des références.
- Unity lit l'état des simulations et leur envoie des commandes ; il n'écrit jamais l'état.
- Cadre de test unique : NUnit 3 (l'API embarquée par Unity Test Framework, pas NUnit 4)
  et FsCheck 2 (`FsCheck.NUnit` 2.x) pour les propriétés, dans `tests/`. Aucun autre cadre.
- `Tools.Headless` (ligne de commande) exécute la même simulation sans Unity.

## Conséquences
- `dotnet build sim/Sim.sln` et `dotnet test` tournent sans licence Unity, en CI et en local.
- Changer de moteur ne toucherait que `Game.Presentation`.
- Deux descriptions de projet par assembly à tenir synchrones (`tests/unit/MontageTests.cs` le vérifie).
- Les `.csproj` générés par Unity sous `unity/` ne sont jamais versionnés ; aucun `bin/` ni `obj/`
  sous `sim/` (Unity les compilerait).
- Les tests ne tournent pas encore dans Unity Test Framework (FsCheck absent côté Unity).
- Voir aussi [ADR-002](002-point-fixe-q32-32.md) (nombres) et [ADR-005](005-tableaux-plutot-que-ecs.md) (stockage).
