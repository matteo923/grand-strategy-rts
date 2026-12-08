# ADR-008 : Direct3D 11 sous Windows

- Statut : accepté
- Date : 2026-12-08
- Origine : première ouverture de la démo jouable (T-S3-07) sur un PC Windows de l'équipe

## Contexte
Unity 6 choisit Direct3D 12 par défaut sous Windows (éditeur et jeu construit). Sur le PC de
l'utilisateur (RTX 5050, pilote 32.0.16.2124), la démo « GSR > Démo jouable » génère bien la carte
(blocs et eau présents dans la hiérarchie) mais n'affiche rien sous Direct3D 12, sans aucune erreur
dans le journal ; relancé avec `-force-d3d11`, l'éditeur affiche la carte. La CI ne l'a pas vu :
elle construit et capture sous Linux, jamais sous Direct3D 12. La cause exacte (shaders `GSR/Ground`
et `GSR/Flat`, tableau de textures, tampons de commandes) n'est pas identifiée.

## Décision
- Windows (éditeur et jeu) : Direct3D 11 seul, choix automatique désactivé
  (`m_BuildTargetGraphicsAPIs` de `unity/ProjectSettings/ProjectSettings.asset`).
- `unity/ProjectSettings/` est versionné en entier pour que ce réglage suive le dépôt.
- Les autres plateformes gardent leur choix automatique (build Linux de la CI inchangé).

## Conséquences
- Plus besoin de `-force-d3d11` dans Unity Hub : le projet ouvert s'affiche en Direct3D 11.
- Direct3D 11 couvre tous les PC visés (Windows 10 et 11, cartes de 2012 et plus).
- Pas de fonctions propres à Direct3D 12 (lancer de rayons matériel, maillages par shaders) :
  y revenir demande un nouvel ADR, après avoir trouvé et testé la cause sur un PC Windows.
- Aucune preuve automatique sous Windows tant que la CI ne construit que pour Linux (dette connue).
