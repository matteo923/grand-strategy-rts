# ADR-005 : structures de tableaux maison plutôt que l'ECS d'Unity

- Statut : accepté
- Date : 2026-12-02
- Ticket : T-S0-08 (premières structures : S1 et S3)

## Contexte
Le RTS doit tenir des centaines d'entités (soldats, véhicules, tirs) sous 8 ms par tick, et la
carte stratégique des milliers de régions, divisions et usines. Une architecture orientée données
s'impose. L'ECS d'Unity (Entities, DOTS) l'offre, avec Burst et le job system.

## Décision
- La simulation stocke ses objets dans des tableaux de structures maison, un tableau par type
  (`Soldiers`, `Vehicles`, `Shots`, `Props` ; régions, divisions, usines…), avec des indices
  stables à génération, itérés dans l'ordre des identifiants. Aucune allocation dans les boucles.
- Les systèmes s'exécutent dans un ordre fixe et documenté par tick ; le parallélisme se fait par
  partitions disjointes dont les résultats sont appliqués dans un ordre fixe.
- On n'utilise pas l'ECS d'Unity (ni Entities, ni Burst, ni le job system) dans la simulation.

Raisons :
1. Déterminisme : l'ordre d'itération des chunks ECS dépend des archétypes et des changements
   structurels ; Burst et Unity.Mathematics reposent sur des flottants. Nos tableaux garantissent
   l'ordre et n'utilisent que `Fix` ([ADR-002](002-point-fixe-q32-32.md)).
2. Tests sans éditeur : Entities est un package Unity, interdit dans `sim/` (`noEngineReferences`,
   GSR0002) ; nos structures se testent avec `dotnet test` en secondes ([ADR-001](001-unity-et-simulation-pure.md)).
3. Mods : les moddeurs et `Tools.Headless` manipulent des types C# simples indexés par
   identifiant de données, sans dépendre d'Unity ni d'une API ECS qui change entre versions.

## Conséquences
- Il faut écrire et tester nous-mêmes stockage, indices à génération et ordonnancement.
- Pas de Burst : la performance vient de la disposition mémoire et de l'absence d'allocation ;
  budgets vérifiés par le banc (`Tools.Headless bench`, ch. 12).
- La présentation reste libre d'utiliser ce qu'elle veut pour le rendu (GameObjects, instancing,
  voire ECS côté vue), tant qu'elle ne fait que lire l'état.
- Snapshot et hash d'état sont simples : on sérialise des tableaux dans l'ordre.
