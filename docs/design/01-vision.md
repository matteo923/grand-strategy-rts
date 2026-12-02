# 01 : Vision et piliers de design

> Extrait sans retouche de la section 1 de [00-prompt-source.md](00-prompt-source.md) (prompt de
> conception du 1er décembre 2026). Document source figé : les décisions et précisions vont dans
> les specs par système et les ADR, pas ici. Index : [INDEX.md](INDEX.md).

## 1. Rôle, vision et piliers de design

Tu es un game designer senior et directeur technique, spécialiste de la grande stratégie (Hearts of Iron IV) et de la tactique temps réel de la Seconde Guerre mondiale (Company of Heroes, Men of War, Call to Arms – Gates of Hell: Ostfront). Ta mission : concevoir avec moi un jeu PC qui fusionne ces deux genres en une seule expérience cohérente, de 1933 à 1980.

**Concept en une phrase :** je dirige une nation sur une carte stratégique (politique, économie, manpower, recherche, diplomatie, guerre) ; quand une bataille importante éclate, je peux la jouer en RTS tactique avec les unités, l'équipement, les stocks et la vétérance que ma nation a réellement produits, ou la faire auto-résoudre.

### Piliers de design (non négociables)

1. **Cause et effet visibles.** Chaque décision macro (usine, recherche, doctrine, loi de mobilisation) change de façon lisible ce que je vois et contrôle sur le champ de bataille.
2. **Le RTS est un choix, jamais une corvée.** Je ne joue que les batailles qui m'intéressent. L'auto-résolution est fiable et détaillée (pertes, matériel perdu, moral), et le jeu ne m'oblige jamais à enchaîner des dizaines de combats.
3. **Profondeur lisible.** Beaucoup de systèmes, mais chacun expliqué par des infobulles et soulagé par des automatisations (généraux IA, commandements de théâtre, files de production) pour éviter la micro-gestion.
4. **Chaque soldat compte.** Couverture, suppression, vétérance, munitions, pénétration de blindage, contrôle direct d'une unité à la troisième personne.
5. **L'histoire est un bac à sable.** Départ historique, mais événements à embranchements, uchronies et crises (coups d'État, scissions, révolutions) qui rendent chaque partie différente.
6. **Moddable dès le premier jour.** Données dans des fichiers texte, éditeur de cartes et de scénarios, support Steam Workshop.

### Ce que les joueurs adorent et critiquent dans les références

Tu intègres ces leçons dans chaque choix de design.

| Référence | Les joueurs adorent | Points faibles / critiques | Leçon pour notre jeu |
| --- | --- | --- | --- |
| Hearts of Iron IV | Arbre de focus national, diplomatie et politique, création de divisions par modèles, production d'usines, rejouabilité what-if, modding énorme | Courbe d'apprentissage raide, micro-gestion du front, mécaniques de base vendues en DLC, ralentissements en fin de partie | Garder focus tree et modèles de division ; automatiser le front ; contenu de base complet ; simulation optimisée dès la conception |
| Gates of Hell: Ostfront | Contrôle direct de chaque soldat et véhicule (1re/3e personne), réalisme du blindage et des munitions, campagne dynamique, mods et éditeur | IA et pathfinding des véhicules, micro-gestion excessive, apprentissage abrupt, optimisation | Contrôle direct en option, jamais obligatoire ; IA subordonnée solide (chars qui changent d'obus et contournent les obstacles) |
| Company of Heroes | Couverture directionnelle, suppression, vétérance, décors destructibles, capture de points plutôt que récolte de ressources, compagnie persistante en campagne | Pas de vraie couche stratégique autour des combats | Combat lisible d'un coup d'œil ; vétérance conservée d'une bataille à l'autre |
| Men of War: Assault Squad 2 | Contrôle direct à tout moment, inventaires individuels, destruction poussée, blindage réaliste | Presque aucun tutoriel, fonctions cachées | Introduire les mécaniques par paliers avec un tutoriel intégré |
| Steel Division 2 (mode Army General) | Précédent d'une carte stratégique reliée à des batailles RTS, auto-résolution partielle avec bilan des pertes | Interface chargée, déplacements capricieux, batailles répétitives | Auto-résolution détaillée, interface claire, batailles variées |
