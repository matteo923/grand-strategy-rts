# Décisions d'architecture (ADR)

Une page par décision : contexte, décision, conséquences, date, statut. Opus lit les ADR liés
avant de proposer autre chose (roadmap, ch. 2). Une décision ne se modifie pas : un nouvel ADR la
remplace (`Statut : remplacé par ADR-NNN`). Format vérifié par `tools/check-adr.sh`.

| N° | Décision | Statut |
| --- | --- | --- |
| 001 | [Unity pour la présentation, simulation en C# pur](001-unity-et-simulation-pure.md) | accepté |
| 002 | [Point fixe Q32.32 et aléatoire PCG32](002-point-fixe-q32-32.md) | accepté |
| 003 | [Multijoueur en lockstep déterministe](003-lockstep.md) | accepté |
| 004 | [Valeurs de jeu en JSON validé par schéma](004-donnees-json-avec-schema.md) | accepté |
| 005 | [Tableaux maison plutôt que l'ECS d'Unity](005-tableaux-plutot-que-ecs.md) | accepté |
| 006 | [Politique de licences](006-politique-de-licences.md) | accepté |
| 007 | [Lecteur JSON maison strict et JSON Schema 2020-12](007-lecteur-json.md) | accepté |
| 008 | [Direct3D 11 sous Windows](008-direct3d-11-sous-windows.md) | accepté |
