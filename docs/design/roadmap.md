# Roadmap de développement : Grand Strategy + RTS tactique (1933-1980)

Dec 1, 2026 · @Matteo

## 1. Synthèse, périmètre et hypothèses

Cette roadmap découpe le jeu en 47 sprints (S0 à S46) répartis en 9 phases et 8 jalons jouables ; chaque sprint est écrit pour être confié à Opus 5.5 ticket par ticket, avec le « comment » de chaque fonctionnalité.

Le design du prompt source (1933-1980, toutes les nations, 32 joueurs, mods) représente plusieurs dizaines d'années-homme dans un studio. Avec un humain et Opus 5.5, la seule façon d'y arriver est de livrer des **tranches verticales jouables**, de construire tous les systèmes tôt et de repousser le contenu (pays, ères, unités) à la fin. C'est aussi ce que demande le prompt source : les extensions ajoutent du contenu, jamais des systèmes.

### Hypothèses de cadrage

Le prompt source demande au plus cinq questions de cadrage ; faute de réponse, voici les hypothèses retenues. Dis-moi lesquelles changent, la roadmap se recale en quelques ajustements.

| Question | Hypothèse retenue | Conséquence sur la roadmap |
| --- | --- | --- |
| Équipe | 1 humain (direction créative, QA, intégration, direction artistique) + Opus 5.5 comme développeur principal, prestataires ponctuels (audio, 3D, traduction) | Sprints courts, tickets petits, vérification automatisée partout ; le goulot est ta validation, pas le code |
| Moteur | Unity 6 (C#, URP) pour la présentation ; simulations écrites en C# pur, sans dépendance à UnityEngine | Tests lancés sans l'éditeur (dotnet test), déterminisme maîtrisé, migration possible vers un autre moteur |
| Plateforme | PC Windows 64 bits, distribution Steam ; Linux et Steam Deck non ciblés au départ | Pas de portage avant la 1.0 ; le code reste portable |
| Budget | Très serré : abonnements IA et outils, quelques milliers d'euros d'assets et d'audio jusqu'à l'Alpha | Art stylisé et lisible, packs sous licence, génération 3D assistée, pas de capture de mouvement |
| Public | Joueurs PC de grande stratégie et de RTS tactique, 18-45 ans, FR et EN | Tutoriel et infobulles prioritaires, localisation FR/EN dès le départ |

### Périmètre par palier

| Palier | Contenu | Jalon et sprint |
| --- | --- | --- |
| Tranche verticale | 1 nation, 20 régions, 3 modes de résolution, cartes RTS générées, 1 peloton à 1 compagnie en RTS | M3, S17 |
| Alpha | Europe 1939-1945, 8 nations jouables dont 4 avec arbre de focus complet, environ 180 régions, 150 technologies, environ 120 unités RTS, tutoriel | M4, S31 |
| 1.0 | Monde 1933-1945 (Europe, Afrique du Nord, Pacifique), 5 scénarios de départ, multijoueur, outils de mod et Workshop | M6, S42 |
| Extensions | Guerre froide 1945-1980 : 4 extensions d'ère (Corée, décolonisation, Vietnam, tensions finales) | M7, S46 |

**Coupé de la première version (décision de gameplay, pas d'histoire) :**

- campagne multijoueur à 32 joueurs : la 1.0 vise 16 joueurs, le passage à 32 vient après les tests de charge ;
- déformation du relief par les cratères : les cratères sont des décors et des bonus de couverture, pas une modification du terrain ;
- batailles navales jouables en RTS : la marine reste stratégique, et le RTS ne reprend que les appuis navals et les débarquements ;
- budget réaliste (dette, inflation) : livré mais désactivé par défaut, en bas de la liste de priorités.

### Comment lire un sprint

Chaque sprint a la même forme : **objectif et démo**, **prérequis**, **tickets** (identifiant T-Sn-xx, avec la façon de faire : structures, formules, valeurs), **tests d'acceptation** vérifiables par machine, **pièges** et **consigne** pour Opus. Un ticket tient dans une session de travail d'Opus : 300 à 800 lignes de code neuf, 6 fichiers modifiés au plus. Quand un sprint n'indique pas de prérequis, le prérequis par défaut est le sprint précédent ; quand il n'indique pas de consigne, la consigne type de l'annexe B s'applique (chapitre 18).

Un sprint dure deux semaines nominales, soit 10 à 14 tickets. La durée est une hypothèse à recalibrer après S4, en mesurant la vélocité réelle : 47 sprints font environ 22 mois nominaux jusqu'à la fin des extensions, 19 mois jusqu'à la 1.0. Prévois 1,3 à 1,6 fois plus pour l'imprévu, soit 2 à 2,5 ans pour la 1.0.

## 2. Méthode de travail avec Opus 5.5

Opus 5.5 livre du code fiable quand chaque ticket est petit, spécifié et vérifiable par une machine ; toute la méthode sert à ça. Un jeu de cette taille ne tient dans aucun contexte : il faut donc que le repo porte la mémoire du projet (specs, décisions, conventions), pas la conversation.

### Sept principes

1. **Spec avant code.** Chaque système a une spec Markdown dans `docs/design/`, tirée du prompt source puis complétée par cette roadmap. Opus lit la spec, jamais une description de mémoire.
2. **Simulation pure, testable sans éditeur.** Tout le gameplay vit dans des assemblies C# sans `UnityEngine`. Opus lance `dotnet test` et des simulations en ligne de commande, sans ouvrir Unity ni voir l'écran.
3. **Boucle de vérification fermée.** Un ticket n'est « fini » que si le build, les tests, la validation des données et le replay de référence passent. C'est la condition qui remplace ton œil sur chaque ligne.
4. **Données avant code.** Armes, véhicules, technologies, lois et focus sont des fichiers JSON validés par schéma. Équilibrer, c'est modifier des données, pas du code.
5. **Rendre le jeu lisible pour une IA.** Opus ne voit pas l'image ; on lui donne donc des rapports JSON de simulation, des rendus de debug exportés en PNG, des replays et une console de commandes (voir S0 et S2).
6. **Un ticket, une branche, une PR, une note de session.** Le découpage rend chaque retour en arrière peu coûteux.
7. **Décisions écrites.** Tout choix d'architecture va dans `docs/adr/NNN-titre.md` ; Opus les consulte avant de proposer autre chose.

### Cycle d'un ticket

1. Le ticket est rédigé depuis le gabarit de l'annexe (objectif, périmètre, fichiers concernés, critères d'acceptation, hors-périmètre).
2. Opus lit `CLAUDE.md`, la spec du système et les ADR liés, puis propose un plan de dix lignes au plus avant de coder.
3. Il écrit d'abord les tests d'acceptation, qui doivent échouer.
4. Il implémente par petits incréments, en compilant et en lançant les tests à chaque étape.
5. Il lance la suite complète, la validation des données et le test de déterminisme.
6. Il met à jour la spec, le changelog et, si besoin, un ADR.
7. Il pousse la branche ; l'intégration continue doit être verte.
8. Tu relis le diff et la démo (capture ou GIF) en dix minutes, puis tu fusionnes ou tu renvoies avec une remarque.

### Gérer le contexte d'Opus

- `CLAUDE.md` à la racine : 200 lignes au plus ; un `CLAUDE.md` local par assembly avec ses conventions et ses pièges.
- Specs découpées : un fichier par système, 600 lignes au plus, index dans `docs/design/INDEX.md`.
- Un brief par sprint dans `docs/sprints/Sxx.md` : copie de la section correspondante de cette roadmap, plus les décisions prises en cours de route.
- Aucun fichier de code au-dessus de 800 lignes : au-delà, un ticket de découpage est créé.
- Fin de session : Opus écrit un `HANDOFF.md` (état, ce qui reste, commandes utiles) pour qu'une session suivante reprenne à froid.
- Parallélisme : des tickets indépendants peuvent tourner sur des worktrees séparés (données historiques pendant qu'un système évolue). Trois au plus en même temps, pour que ta revue reste possible.

### Boucles de vérification automatiques

| Type de changement | Vérification | Seuil d'acceptation |
| --- | --- | --- |
| Maths et simulation | Tests unitaires et tests par propriétés | 100 % verts |
| Déterminisme | Replay de référence : même graine, même hash d'état tous les 100 ticks | Égalité exacte |
| Données | Validation de schéma et des références croisées | 0 erreur |
| Performance | Bancs d'essai chronométrés sur scénarios fixes | Pas plus de 10 % de régression |
| Équilibrage | Simulations de masse (au moins 2 000 batailles) | Métriques dans les fourchettes de la spec |
| Réseau | Deux clients sans écran, 10 000 ticks, comparaison des hashs | 0 désynchronisation |
| Rendu et interface | Captures automatiques en mode batch + checklist humaine | Ta validation |

### Ce qui reste humain

- La direction artistique et le ressenti de jeu (sensation de tir, poids des chars, rythme de la carte).
- L'équilibrage final : Opus règle les chiffres avec les simulations, tu décides si c'est amusant.
- La vérification historique : le prompt source demande de signaler les données incertaines au lieu de les inventer ; chaque table historique est donc relue par toi avec une source.
- Les arbitrages de périmètre, les licences d'assets, la page Steam et la communauté.

### Interdits à écrire dans `CLAUDE.md`

- Aucun `UnityEngine`, `float` ni `double` dans les assemblies de simulation (point fixe uniquement).
- Aucun `System.Random`, `DateTime.Now`, `Guid.NewGuid` ni itération sur un dictionnaire non ordonné dans la simulation.
- Aucune allocation (LINQ, `new` de classe, `string`) dans les boucles chaudes.
- Aucune valeur numérique de gameplay dans le code : tout vient des fichiers de données.
- Aucune modification d'un test existant pour le faire passer sans le signaler dans la PR.
- Aucun refactor hors du périmètre du ticket.

## 3. Architecture technique

Le jeu est fait de trois simulations indépendantes et déterministes (tactique, stratégique, pont), écrites en C# pur, et d'une couche de présentation Unity qui se contente de lire leur état et d'envoyer des commandes. Cette séparation est la décision la plus importante du projet : elle permet les tests sans éditeur, le multijoueur, les replays, l'auto-résolution et les mods avec le même code.

(schéma : architecture · couches d’assemblies, simulation en C# pur ; voir la version en ligne du doc)

Le tableau ci-dessous donne les dépendances exactes de chaque assembly ; le schéma en montre l’empilement.

### Assemblies

| Assembly | Rôle | Dépend de | Unity |
| --- | --- | --- | --- |
| `Core.Math` | Point fixe, vecteurs, géométrie, RNG PCG32, hachage, tables trigonométriques | rien | non |
| `Core.Data` | Schémas, chargeurs JSON et CSV, identifiants stables, couches de mods, localisation | Core.Math | non |
| `Core.Sim` | Boucle à pas fixe, file de commandes, snapshots binaires, replays, checksums | Core.Math | non |
| `Sim.Tactical` | Monde RTS : soldats, véhicules, balistique, vision, suppression, appuis, objectifs | Core.\* | non |
| `Sim.Strategic` | Monde carte : régions, économie, manpower, recherche, politique, diplomatie, armées | Core.\* | non |
| `Sim.Bridge` | `BattleContext`, `BattleReport`, ratio d'échelle, auto-résolution | Sim.Tactical, Sim.Strategic | non |
| `AI.Tactical`, `AI.Strategic` | Commandants IA, IA nationale, plans de théâtre | Sim.\* | non |
| `Net` | Lockstep tactique, session de campagne, abstraction `ITransport` | Core.Sim | non |
| `Mod.API` | Chargeur de mods, sandbox de données, documentation générée | Core.Data | non |
| `Tools.Headless` | Ligne de commande : `simulate`, `calibrate`, `validate-data`, `bake-map`, `replay` | tout | non |
| `Game.Presentation` | Vues, caméras, UI Toolkit, VFX, audio, entrées, Steam | tout | oui |

Les assemblies de simulation sont des packages locaux Unity avec `noEngineReferences: true`, compilés aussi par un `.csproj` de test hors éditeur. S0 valide ce montage dans un ADR avant toute ligne de gameplay.

### Règles de la simulation déterministe

- **Point fixe.** Toute valeur de gameplay est un entier ou un `Fix` (Q32.32 dans un `long`, multiplication protégée contre le dépassement). Les sinus, cosinus et racines viennent de tables ou d'algorithmes entièrs. Les flottants n'existent que dans la présentation.
- **Aléatoire maîtrisé.** Un RNG PCG32 par flux (tir, IA, événements, génération de carte), graine et état dans le snapshot.
- **Ordre déterministe.** Itération sur des tableaux triés par identifiant ; jamais sur un dictionnaire. Le parallélisme se fait par partitions disjointes dont les résultats sont appliqués dans un ordre fixe.
- **Commandes.** Toute action du joueur ou de l'IA est une commande sérialisable, horodatée au tick. Un replay = graine + liste de commandes.
- **Hash d'état.** Un hash 64 bits par système tous les 100 ticks, comparable entre machines, entre runs et entre versions.
- **Pas de simulation.** Tactique : 20 ticks par seconde. Stratégique : 1 tick = 1 heure de jeu (mouvement, combat, ravitaillement) ; l'économie, la recherche et la politique tournent une fois par jour de jeu, la démographie une fois par mois.
- **Vitesses de la carte.** Les vitesses 1 à 5 valent 6, 12, 24, 48 et 96 heures de jeu par seconde réelle. Budget : moins de 6 ms par tick horaire en fin de partie à la vitesse 5.

### Simulation tactique

- **Stockage.** Tableaux de structures par type (`Soldiers`, `Vehicles`, `Shots`, `Props`), indices stables avec génération, zéro allocation en boucle. 340 entités (300 fantassins, 40 véhicules) tiennent largement ; la cible dépasse cela pour les batailles de coop.
- **Ordre des systèmes par tick.** Commandes, ordres et IA subordonnée, mouvement, visibilité, tir et balistique, dégâts, suppression et moral, appuis, objectifs, rapport. L'ordre est fixe et documenté.
- **Carte.** Grille de 1 m (512×512 à 1024×1024), couches de hauteur, sol, couverture, obstruction de vue, occupation. Les destructions marquent des zones sales de 32×32 m ; navigation et visibilité sont recalculées par zone.
- **Navigation.** A\* hiérarchique sur des clusters de 32×32, champs de flux pour les groupes, empreinte et rayon de braquage par véhicule, coût selon boue, neige et pente.
- **Tirs.** Armes automatiques : rafales résolues par formule. Obus : le tir calcule sa trajectoire, programme l'impact à t + temps de vol et résout pénétration et dégâts à cet instant.
- **Budget.** Tick de simulation sous 8 ms sur un CPU cible de 6 cœurs milieu de gamme, pour laisser 16 ms de rendu à 60 images par seconde.

### Simulation stratégique

- **Données.** Régions (graphe), états, pays, divisions, stocks, usines, lignes de production, armées, équipements, tous en tableaux indexés.
- **Moteur d'effets.** Un modificateur = champ, opérateur (ajout ou multiplication), valeur, source, durée. Les valeurs agrégées sont mises en cache et invalidées par événement ; l'infobulle de chaque valeur lit la liste des sources.
- **Langage de données.** Focus, lois, technologies et événements décrivent conditions et effets en JSON (`if`, `all`, `any`, `not`, `then`) interprétés par un moteur compilé en arbre de délégués au chargement. C'est ce qui rend le jeu modable sans code.
- **Parallélisme.** Phase de calcul parallèle par état, puis phase d'application séquentielle dans l'ordre des identifiants.

### Le pont

- `BattleContext` (carte vers RTS) : version de schéma, graine, profil de région (relief, météo, saison, heure, forts, infrastructure), deux camps avec ordre de bataille (identifiants uniques d'unité, modèles, effectifs, équipements, entraînement, vétérance, moral, stocks, général), doctrines et technologies, appuis disponibles, renseignement, objectifs, ratio d'échelle.
- `BattleReport` (RTS vers carte) : hash du contexte, durée, vainqueur, par unité (tués, blessés, prisonniers, disparus, équipement perdu ou capturé, munitions et carburant consommés, vétérance gagnée), terrain (secteurs contrôlés, ponts, voies et usines détruits), prisonniers, civils, renseignement, récit des événements.
- **Invariants** : un rapport s'applique une seule fois (idempotence) ; les pertes se convertissent avec un arrondi stochastique et un reste fractionnaire conservé par unité, de sorte que la somme des pertes réelles reste égale à la somme des pertes RTS multipliée par le ratio.

### Réseau

- **Un seul modèle** : lockstep déterministe. Les clients échangent des commandes, jamais des états ; un délai d'entrée de 2 à 3 ticks masque la latence en tactique.
- **Désynchronisation.** Hash comparé tous les 20 ticks tactiques et tous les jours stratégiques ; en cas d'écart, les deux clients exportent un dump et un replay.
- **Campagne.** L'hôte séquence les commandes ; la reconnexion se fait par snapshot puis rattrapage. Une bataille ouvre une salle tactique pour les joueurs engagés ; son `BattleReport` remonte à la campagne avec son hash.
- **Transport.** Interface `ITransport` ; l'implémentation Steam vit dans la présentation.

### Données, mods et sauvegardes

- Arborescence `data/base/` plus `mods/<id>/` ; fusion par identifiant avec les opérations `replace`, `merge`, `remove`. Les identifiants sont des chaînes stables (`unit.ger.panzer_iv_f2`) converties en entiers triés au chargement.
- Sauvegarde = snapshot binaire versionné + migrations. Test : sauvegarder puis charger à n'importe quel tick donne le même hash au tick suivant.

### Structure du dépôt

```text
/CLAUDE.md                   règles d'équipe pour Opus (200 lignes max)
/docs/{design,adr,sprints,journal,historical}
/data/{base,schemas,loc}     données de jeu, schémas, localisation
/sim/                        C# pur : Core.*, Sim.*, AI.*, Net, Mod.API
/tools/Headless/             ligne de commande de simulation et de calibrage
/tests/{unit,property,golden,perf,masse}
/unity/                      projet Unity (Assets, Packages, ProjectSettings)
/.github/workflows/          intégration continue
```

## 4. Vue d'ensemble : phases, jalons et sprints

Neuf phases mènent de l'atelier vide à la fin des extensions ; chacune se termine par un jalon jouable dont les critères de sortie sont mesurables. Tant qu'un jalon n'est pas validé, on ne commence pas la phase suivante : c'est la protection contre le syndrome du projet qui avance sur dix fronts sans rien de jouable.

(schéma : feuille de route · 9 phases, 8 jalons, 47 sprints à l’échelle ; voir la version en ligne du doc)

La phase 4 est la plus longue (10 sprints) et ne porte aucun jalon propre : ses systèmes se valident à l’alpha (M4). Les extensions M7 viennent après la sortie 1.0 du sprint 42.

### Jalons et critères de sortie

| Jalon | Sprint | Critère de sortie |
| --- | --- | --- |
| M0 Fondations | S1 | Intégration continue verte ; replay identique bit à bit sur deux machines ; une donnée chargée depuis JSON ; build Unity qui démarre |
| M1 Tranche RTS | S8 | Un peloton et un char contre l'IA sur une carte de 512×512 ; 60 images par seconde avec 300 fantassins et 40 véhicules ; zéro désynchronisation sur 100 replays |
| M2 Tranche stratégique | S13 | 20 régions, une nation, production vers division vers mouvement vers contact ; une année de jeu sans erreur ; moins de 2 ms par tick horaire |
| M3 Boucle complète | S17 | Contact vers trois modes vers rapport vers carte ; auto-résolution à moins de 5 points de probabilité de victoire et 10 % de pertes d'écart par rapport à l'IA contre l'IA en RTS, sur 20 scénarios × 2 000 runs |
| M4 Alpha | S31 | Partie Europe 1939-1945 de bout en bout ; 8 nations ; fin de partie sous 6 ms par tick à la vitesse 5 ; tutoriel jouable ; 10 testeurs terminent une partie |
| M5 Fonctionnalités complètes | S37 | 16 joueurs pendant une heure sans désynchronisation ; mods chargés et publiés ; 5 scénarios jouables |
| M6 Lancement 1.0 | S42 | Beta fermée avec moins d'un plantage pour 10 heures de jeu ; 80 % des testeurs réussissent le tutoriel ; page Steam validée |
| M7 Extensions | S46 | 1945-1980 jouable : chars de combat principaux, hélicoptères, missiles filoguiés, crises nucléaires |

### Les 47 sprints

| Sprint | Phase | Titre | Démo livrée |
| --- | --- | --- | --- |
| S0 | 0 Fondations | Atelier et montage du dépôt | CI verte, `CLAUDE.md`, build Unity vide, premiers ADR |
| S1 | 0 Fondations | Noyau déterministe et données | Replay identique sur deux machines, donnée JSON chargée |
| S2 | 1 RTS | Terrain et carte tactique | Carte 512×512 générée et affichée, calques de debug |
| S3 | 1 RTS | Infanterie : déplacement et ordres | 40 soldats en formation traversent la carte |
| S4 | 1 RTS | Combat d'infanterie | Escouade contre escouade : couverture, suppression, moral |
| S5 | 1 RTS | Véhicules et blindage | Char contre char avec pénétration par face |
| S6 | 1 RTS | Contrôle direct, caméras, interface tactique | Bascule RTS, troisième personne, tireur de char |
| S7 | 1 RTS | Appuis, objectifs, destruction | Capture de points, mortiers, bâtiments destructibles |
| S8 | 1 RTS | IA tactique et tranche verticale RTS | Bataille complète contre l'IA à 60 images par seconde |
| S9 | 2 Carte | Carte et temps stratégiques | 20 régions, pause active, vitesses 1 à 5, sauvegarde |
| S10 | 2 Carte | Économie de base | Usines, ressources, ligne de production |
| S11 | 2 Carte | Manpower et concepteur de divisions | Une division composée depuis des modèles |
| S12 | 2 Carte | Mouvement et ravitaillement | Armée qui avance, dépôts, lignes coupées |
| S13 | 2 Carte | Contact et IA nationale minimale | Deux nations qui se rencontrent ; tranche stratégique |
| S14 | 3 Pont | Du contexte à la bataille | Une division devient une bataille RTS |
| S15 | 3 Pont | Du rapport à la carte | Pertes et vétérance remontent sur la carte |
| S16 | 3 Pont | Flux d'engagement et supervision | Score d'importance, trois modes, curseur d'implication |
| S17 | 3 Pont | Auto-résolution et calibrage | Estimation, résolution et calibrage sur 40 000 simulations |
| S18 | 4 Systèmes | Recherche et arbres | 30 technologies, pilote automatique |
| S19 | 4 Systèmes | Concepteur de matériel | Un char conçu, produit, vu en RTS |
| S20 | 4 Systèmes | Politique intérieure et lois | Stabilité, lois, cabinet |
| S21 | 4 Systèmes | Événements et arbres de focus | Un arbre de focus complet jouable |
| S22 | 4 Systèmes | Diplomatie et blocs | Alliances, garanties, guerre, paix |
| S23 | 4 Systèmes | Air et mer | Escadrilles, convois, débarquements |
| S24 | 4 Systèmes | Renseignement, occupation, résistance | Agents, garnisons, insurrection |
| S25 | 4 Systèmes | Économie avancée | Commerce, carburant synthétique, pillage |
| S26 | 4 Systèmes | IA nationale | Pays IA en mode historique ou libre |
| S27 | 4 Systèmes | Généraux, doctrines, commandement de théâtre | Flèches d'offensive exécutées par l'IA |
| S28 | 5 Alpha | Carte d'Europe 1939 | Environ 180 régions |
| S29 | 5 Alpha | Nations et focus de l'ère 1 | 8 nations jouables |
| S30 | 5 Alpha | Contenu RTS de l'ère 1 | Environ 120 unités, cartes types |
| S31 | 5 Alpha | Tutoriel, polish, Alpha | Alpha jouable |
| S32 | 6 Complet | Pacifique et Asie | Japon, Chine, États-Unis, guerre amphibie |
| S33 | 6 Complet | Scénarios, guerres civiles, campagne continue | 5 dates de départ |
| S34 | 6 Complet | Multijoueur tactique | Escarmouche 8 contre 8 |
| S35 | 6 Complet | Multijoueur de campagne | 16 joueurs |
| S36 | 6 Complet | Outils de mod I | Mods de données, éditeur de scénarios |
| S37 | 6 Complet | Outils de mod II et Workshop | Éditeur de cartes, publication |
| S38 | 7 Lancement | Performance | Fin de partie fluide |
| S39 | 7 Lancement | Audio, effets, animation | Passe sensorielle |
| S40 | 7 Lancement | Interface, accessibilité, localisation | FR et EN, options d'accessibilité |
| S41 | 7 Lancement | Beta fermée | Télémétrie, correctifs |
| S42 | 7 Lancement | Candidat à la sortie 1.0 | Steam, lancement |
| S43 | 8 Extensions | Extension 1 : 1945-1953 | Corée, premiers réacteurs, bloc de l'Est |
| S44 | 8 Extensions | Extension 2 : 1953-1962 | Contre-insurrection, crises à escalade |
| S45 | 8 Extensions | Extension 3 : 1962-1975 | Vietnam, chars de combat principaux, missiles |
| S46 | 8 Extensions | Extension 4 : 1975-1980 | Tensions finales, victoire, mode libre |

## 5. Phase 0 : Fondations (S0 à S1)

Cette phase ne produit aucun gameplay : elle construit l'atelier qui permet à Opus de travailler seul, vite et sans casser le déterminisme. Les erreurs de cette phase coûtent dix fois plus cher quand on les découvre en S20. Jalon **M0** à la fin de S1.

### S0 — Atelier et montage du dépôt

**Objectif et démo.** Un dépôt où une seule commande (`tools/check`) compile, teste, valide les données et lance une simulation vide en moins de 3 minutes, avec une intégration continue verte et un build Unity qui démarre sur une scène vide.

**Prérequis.** Unity 6 (version LTS la plus récente à l'ouverture du projet), SDK .NET, Git, un dépôt GitHub privé, Opus 5.5 avec accès au shell et au dépôt.

**Tickets.**

- **T-S0-01 Dépôt et arborescence.** Créer l'arborescence du chapitre 3, un `.gitignore` Unity, Git LFS pour les binaires (`*.fbx`, `*.png`, `*.wav`, `*.psd`), une branche `main` protégée, des commits au format `type(système): résumé`.
- **T-S0-02 `CLAUDE.md`.** Fichier racine de 200 lignes au plus : le jeu en dix lignes, les commandes (build, test, check, headless), l'architecture en quinze lignes, les interdits du chapitre 2, les conventions de nommage, la définition de « fini », les liens vers `docs/`. Un squelette de `CLAUDE.md` par assembly.
- **T-S0-03 Montage C# pur.** Package local Unity pour la simulation avec `noEngineReferences: true`, solution et projets de test .NET compilant les mêmes sources. Choisir NUnit pour tout (il sert aux deux mondes : Unity Test Framework et `dotnet test`), plus FsCheck pour les tests par propriétés.
- **T-S0-04 Intégration continue.** GitHub Actions avec trois jobs : build et tests .NET, validation des données, build Unity en mode batch (action GameCI ou machine locale). Budget : 10 minutes au total.
- **T-S0-05 Script `tools/check`.** Un seul point d'entrée : formatage, build, tests, validation des données, test de déterminisme, test de performance rapide. Code de sortie non nul au premier échec.
- **T-S0-06 Analyseurs Roslyn.** Paquet `BannedApiAnalyzers` avec un fichier `BannedSymbols.txt` qui interdit dans les assemblies de simulation : `float`, `double`, `System.Random`, `DateTime.Now`, `Guid.NewGuid`, `string.GetHashCode`, `UnityEngine.*`. Avertissements traités comme erreurs.
- **T-S0-07 Import du prompt source.** Convertir le document source en `docs/design/00-prompt-source.md`, puis le découper en chapitres (`01-vision.md`, `02-boucle.md`, `03-strategie.md`, `04-recherche.md`, `05-rts.md`, `06-pont.md`, `07-chronologie.md`, `08-ia-ui-multi-mods.md`) et un `INDEX.md`. Créer le glossaire FR/EN.
- **T-S0-08 ADR fondateurs.** ADR-001 Unity et simulation pure ; ADR-002 point fixe Q32.32 ; ADR-003 lockstep ; ADR-004 données JSON avec schéma ; ADR-005 structures de tableaux maison plutôt qu'ECS Unity (raisons : déterminisme, tests sans éditeur, mods) ; ADR-006 politique de licences.
- **T-S0-09 Gabarits.** Gabarit de ticket, de note de session (`docs/journal/`) et de `HANDOFF.md` (annexe).
- **T-S0-10 Registre de licences.** Fichier `docs/assets-licences.csv` (chemin, source, licence, auteur, date, usage commercial) ; un script de CI échoue si un asset n'a pas de ligne.
- **T-S0-11 Capture automatique.** Une scène `Bootstrap` et une méthode batch qui charge une scène et exporte un PNG, pour qu'Opus puisse produire des captures sans intervention.

**Tests d'acceptation.** `tools/check` passe en moins de 3 minutes. Un `float` ajouté dans `Core.Sim` fait échouer le build. Un fichier ajouté sans ligne de licence fait échouer la CI. Le build Unity vide se lance.

**Pièges.** Unity régénère ses `.csproj` : ne pas les versionner et garder des projets de test séparés. Fins de ligne (`.gitattributes`). Quota de Git LFS. Ne pas laisser Opus choisir un autre cadre de test que celui de l'ADR.

**Consigne pour Opus.** Lis le chapitre 3 de la roadmap et `docs/design/INDEX.md`. N'écris aucune fonctionnalité de jeu. Livre T-S0-01 à T-S0-11 dans l'ordre, un commit par ticket, et termine par un `HANDOFF.md`.

### S1 — Noyau déterministe et données

**Objectif et démo.** Une « simulation jouet » de 100 000 entités qui bougent et tirent au hasard produit exactement le même hash sur Windows et Linux, se rejoue depuis un fichier de replay et se recharge depuis un snapshot. Les données sont chargées depuis JSON et validées.

**Prérequis.** S0.

**Tickets.**

- **T-S1-01 `Fix` Q32.32.** Addition, soustraction, multiplication et division sûres, racine par Newton entière, `Sin`, `Cos` et `Atan2` par table de 4 096 entrées avec interpolation linéaire (erreur inférieure à 1e-4), conversions explicites, détection de dépassement dans les builds de test. Tests par propriétés : `(a+b)-b = a`, aller-retour multiplication-division, monotonie des tables, écart avec `double` sous 2^-20 sur des entrées aléatoires.
- **T-S1-02 Vecteurs et géométrie.** `FVec2` et `FVec3`, boîtes englobantes, intersection segment-segment et segment-cercle, parcours de grille par DDA (Amanatides-Woo), point dans polygone.
- **T-S1-03 RNG PCG32.** Flux nommés et indépendants, tirage entier sans biais (rejet), `NextFix`, mélange de Fisher-Yates, sauvegarde et restauration d'état. Tests : vecteurs de référence de PCG32, test du χ² sur la distribution.
- **T-S1-04 Hachage.** xxHash64 et un `StateHasher` qui écrit les entiers dans un ordre canonique ; vecteurs de test connus.
- **T-S1-05 Boucle, commandes, replays.** `ISimulation` (`Tick`, `Hash`, `Save`, `Load`), `CommandQueue` triée par (tick, joueur, séquence), `SimRunner` à pas fixe pour Unity et en mode le plus rapide possible pour la ligne de commande. Replay : en-tête (version, hash des données, graine), commandes, points de contrôle de hash.
- **T-S1-06 Snapshots.** Lecteur et écrivain binaires versionnés, chaîne de migrations, écriture explicite champ par champ (pas de réflexion).
- **T-S1-07 Registre de données.** `DataRegistry<T>` et un seul lecteur JSON derrière l'interface `IJsonReader` (le choix de la bibliothèque est noté dans un ADR).
- **T-S1-08 Schémas et validateur.** Schémas dans `data/schemas/`, commande `validate-data` qui vérifie schéma, unicité des identifiants, références croisées, bornes de valeurs et clés de localisation, avec des messages `fichier:ligne`.
- **T-S1-09 Identifiants et couches de mods.** Chaîne stable vers entier, tri alphabétique au chargement, fusion `replace`, `merge`, `remove` entre `data/base/` et un mod.
- **T-S1-10 Localisation.** `loc/fr.json` et `loc/en.json`, clés hiérarchiques, repli sur l'anglais, test qui détecte les clés manquantes.
- **T-S1-11 Ligne de commande.** `Tools.Headless` avec `validate-data`, `replay`, `hash` et `bench`, sortie JSON, option `--seed`.
- **T-S1-12 Harnais de déterminisme.** Jouer deux fois la même simulation, avec et sans parallélisme, et comparer les hashs ; matrice de CI Windows et Linux qui compare les hashs entre systèmes.
- **T-S1-13 Bancs d'essai.** Mesures dans `tests/perf/` avec un fichier de référence en JSON ; échec si plus de 10 % de régression.

**Tests d'acceptation.** 100 exécutions de la simulation jouet donnent le même hash ; hash identique entre Windows et Linux ; replay d'un million de ticks validé ; une référence cassée dans un fichier de données est détectée par `validate-data`.

**Pièges.** Le `string.GetHashCode` de .NET est aléatoire d'un processus à l'autre. L'ordre d'itération des `Dictionary` et `HashSet` n'est pas contractuel. `List.Sort` n'est pas stable : toujours départager par identifiant. Les conversions de texte en nombre dépendent de la culture : forcer la culture invariante. Les threads ne peuvent pas écrire dans un état partagé.

**Consigne pour Opus.** Lis `docs/adr/` et `CLAUDE.md`. Implémente les tickets dans l'ordre ; pour chacun, écris d'abord les tests et ne passe au suivant que s'ils sont verts. Aucune référence à Unity dans ce sprint.

## 6. Phase 1 : Tranche verticale RTS tactique (S2 à S8)

On construit le RTS en premier parce que c'est la partie la plus risquée du jeu : si le combat n'est pas agréable à jouer, la carte stratégique ne sauvera rien. Tous les chiffres de cette phase sont des **valeurs de départ** stockées dans `data/base/` ; l'équilibrage se fait par données et simulations de masse, jamais en modifiant le code. Jalon **M1** à la fin de S8.

### S2 — Terrain et carte tactique

**Objectif et démo.** Une carte 512×512 générée à partir d'une graine, affichée dans Unity avec relief, sols et décors, plus des calques de debug exportables en PNG depuis la ligne de commande (c'est ce qui permet à Opus de « voir » la carte).

**Prérequis.** M0.

**Tickets.**

- **T-S2-01 `TacticalMap`.** Grille de 1 m × 1 m en tableaux : `height` (entier en centimètres), `ground` (octet : herbe, route, boue, neige, sable, roche, eau peu profonde, eau profonde, pavé), `wetness` (octet, pour la boue), `blockers` (masque de bits). Cartes de 512×512 à 1 024×1 024.
- **T-S2-02 Décors et bâtiments.** Un décor a un type, une position, une orientation, des points de vie, un niveau de couverture (0 aucune, 1 légère, 2 lourde), une hauteur et deux drapeaux (bloque la vue, bloque le passage). Un bâtiment est un ensemble de segments (murs, toit, étage) avec points de vie et emplacements de fenêtres pour la garnison. Données dans `data/base/props/`.
- **T-S2-03 Générateur de carte.** `MapGenerator.Generate(RegionProfile, seed)`. Le profil donne relief, climat, saison, densité de bois, villes, routes, rivières, fortifications. Algorithmes entièrs seulement : bruit fractal à hachage entier pour le relief, rivières par accumulation d'écoulement, routes par A\* entre points d'intérêt, bois par échantillonnage de Poisson, villages par découpage de parcelles.
- **T-S2-04 Calques dérivés.** Pente, couverture par cellule, obstacles à la vue, recalcul par zones sales de 32×32.
- **T-S2-05 Rendu Unity.** Maillage de terrain par blocs de 64×64 avec niveaux de détail, mélange de textures par type de sol, décors instanciés sur GPU, plan d'eau. Style volontairement lisible : silhouettes simples, couleurs franches.
- **T-S2-06 Caméra RTS.** Déplacement (clavier, bord d'écran), zoom, rotation, limites ; la caméra n'influence jamais la simulation.
- **T-S2-07 Calques de debug.** Raccourcis F1 à F8 : grille, hauteur, coût de navigation, couverture, vue depuis un point, zones sales. Commande `export-overlay` qui écrit le calque en PNG sans Unity (écrivain PNG en C# pur).
- **T-S2-08 Format de carte.** Fichier `.tmap` binaire avec en-tête JSON, commande `bake-map`, hash de carte.

**Tests d'acceptation.** Même graine, même hash. 50 graines × 4 profils (plaine, vallonné, urbain, montagne) : 0 carte invalide (points d'intérêt reliés par route, aucun point d'apparition dans l'eau, bois à ±5 % de la densité demandée). Génération 512×512 sous 1,5 s en ligne de commande.

**Pièges.** Un bruit en flottants casse le déterminisme : utiliser un bruit à hachage entier. Générer les maillages hors du thread principal. Ne pas lier la logique de couverture aux objets Unity.

**Consigne pour Opus.** Lis `docs/design/05-rts.md` (sections 5.1 et 5.6). Implémente la simulation de carte avant tout rendu, vérifie-la par `export-overlay`, puis fais le rendu.

### S3 — Infanterie : déplacement et ordres

**Objectif et démo.** 40 soldats en 4 escouades, sélectionnables, qui reçoivent des ordres (déplacement, formation, garnison, retraite) et traversent la carte en contournant les obstacles, avec un rendu fluide à 60 images par seconde.

**Tickets.**

- **T-S3-01 Entités.** Tableaux `Soldiers` : position, vitesse, orientation, posture (debout, accroupi, couché), état (inactif, marche, visée, tir, rechargement, blessé, mort), escouade, rôle, points de vie. Chaque soldat porte un `uid` stable et l'`uid` de l'unité stratégique d'origine (indispensable pour le pont, chapitre S14).
- **T-S3-02 Mouvement.** Vitesses de départ : marche 1,4 m/s, course 3,0 m/s, accroupi 0,9 m/s, rampant 0,5 m/s. Multiplicateurs de terrain : route 1,0, herbe 0,95, bois dense 0,7, neige 0,7, boue 0,6, pente au-delà de 30 % 0,6. Rôle lourd (mitrailleur) × 0,9. Séparation entre soldats par un pas de évitement en point fixe.
- **T-S3-03 Navigation.** A\* avec heuristique octile sur la grille, graphe de clusters 32×32 pour les longues distances, lissage de chemin, champ de flux pour les groupes de plus de 8 destinations, file de requêtes tranchée dans le temps (budget : 0,5 ms par tick, quelle que soit la charge).
- **T-S3-04 Formations.** Ligne, colonne, coin, échelon, dispersion ; emplacements calculés autour du chef ; vitesse réglée sur le plus lent ; cohésion maximale de 12 m ; passage automatique en colonne sur un pont ou une route étroite.
- **T-S3-05 Ordres.** `Move`, `MoveFast`, `Sneak`, `Hold`, `Face`, `Garrison`, `Retreat`, `Follow`, file d'ordres avec Maj. Tout ordre est une commande sérialisable, appliquée au tick suivant.
- **T-S3-06 Sélection et interface.** Sélection au cadre, double-clic pour le même type, groupes Ctrl+1 à Ctrl+9, clic droit pour ordonner, tracé des chemins, aperçu du trajet.
- **T-S3-07 Vue des soldats.** Capsules ou modèles simples, machine d'états d'animation pilotée par l'état de simulation, interpolation entre deux ticks pour afficher 60 images par seconde avec une simulation à 20 Hz.

**Tests d'acceptation.** 300 soldats en mouvement : tick sous 1,5 ms ; 100 % des chemins trouvés sur 1 000 paires aléatoires ; aucun chevauchement durable supérieur à 0,3 m ; hash identique sur deux exécutions.

**Pièges.** Pics de calcul quand cinquante soldats demandent un chemin au même tick. Unités coincées dans les portes : prévoir un état « débloquer ». Les formations qui s'étirent sur les ponts.

### S4 — Combat d'infanterie

**Objectif et démo.** Deux escouades se battent avec couverture directionnelle, suppression, moral, blessures et brouillard de guerre, dans une scène lisible d'un coup d'œil (principe « Company of Heroes » du prompt source).

**Formules de départ (toutes en données).**

```latex
P_{touche} = \mathrm{clamp}\big(P_{base}(d)\times M_{posture}\times M_{mvt}\times M_{supp}\times M_{vet}\times M_{couv},\ 0{,}02,\ 0{,}95\big)
```

- `P_base(d)` : courbe d'arme interpolée aux distances 0, 25, 50, 100, 200 et 400 m (fusil : 0,75 → 0,55 → 0,40 → 0,22 → 0,09 → 0,03).
- Postures : couché × 1,15, accroupi × 1,05, debout × 1,0 ; en mouvement × 0,6 (course) ou × 0,8 (marche).
- `M_supp` = 1 − 0,5 × (suppression / 100) ; `M_vet` = 1,0 / 1,1 / 1,2 / 1,3 selon le niveau de vétérance.
- `M_couv` : 1,0 sans couverture, 0,65 en couverture légère, 0,35 en couverture lourde, seulement si le tireur est dans l'arc de protection (±60° autour de la normale de l'abri).
- Une balle qui touche tue avec la probabilité `lethality.kill` de l'arme (fusil : 0,30), cause une blessure grave (0,30) ou légère (0,40).
- **Suppression** (0 à 100 par soldat) : une balle qui passe à moins de 3 m ajoute `supp_arme × (1 − d/3)` (fusil 0,8 ; mitrailleuse légère 1,5 ; mitrailleuse lourde 2,2 ; explosion de mortier 6). Décroissance de 6 par seconde après 2 s sans tir, 8 si le chef est à moins de 10 m. Seuils : 25 tendu (précision × 0,8), 50 cloué (rampe seulement, précision × 0,5), 80 panique (repli ou fuite).
- **Moral** (0 à 100 par escouade) : mort d'un soldat − 6, mort du chef − 15, blessure − 3, explosion proche − 2 ; récupération + 0,5 par seconde hors du feu, + 0,3 avec le chef. Seuils : 40 ébranlé (n'avance plus), 20 rupture (repli au point de ralliement), 5 reddition si encerclé ou sans munitions.

**Tickets.**

- **T-S4-01 Données d'armes.** `data/base/weapons/` : identifiant, type, calibre, cadence, chargeur, rechargement, courbe de précision, dispersion, suppression, létalité. Une douzaine d'armes pour l'ère 1 (fusil à verrou, semi-automatique, pistolet-mitrailleur, mitrailleuse légère et lourde, pistolet, grenade, carabine, fusil de précision).
- **T-S4-02 Visibilité et brouillard.** Chaque soldat remplit une jauge de repérage 0 à 1 par ennemi potentiel, vitesse selon distance, couverture, mouvement, tir et météo ; l'ennemi est visible quand la jauge atteint 1 et le reste 3 s après. Lignes de vue par parcours de grille avec hauteur d'œil 1,6 m debout, 0,5 m couché. Brouillard par camp sur une grille de 2 m.
- **T-S4-03 Ciblage et tir.** Score de menace (puissance de feu divisée par la distance, prime aux cibles qui nous tirent dessus), temps de visée de 0,5 à 1,5 s selon l'entraînement, modes tir à volonté, riposte seulement, ne pas tirer, couvrir un secteur.
- **T-S4-04 Couverture directionnelle.** Chaque point de couverture (décor, fenêtre, pli de terrain) a une normale ; la protection se calcule par l'angle entre la direction du tir et cette normale. Un décor détruit perd un niveau de couverture.
- **T-S4-05 Suppression et moral** selon les formules ci-dessus.
- **T-S4-06 Blessures et soins.** Blessure légère : le soldat continue avec une précision × 0,7. Blessure grave : au sol, perd 1 PV par seconde, meurt en 90 s sans soin. Le médecin soigne un blessé en 8 s à moins de 5 m. Un blessé évacué vers l'arrière devient récupérable (clé du rapport de bataille, S15).
- **T-S4-07 Grenades, mitrailleuses, tireurs d'élite.** Jet en arc à portée de 25 m ; mitrailleuse qui doit se déployer en 2 s ; tireur d'élite à temps de visée long et bonus de camouflage.
- **T-S4-08 Lisibilité.** Traceurs, éclats de bouche, impacts, icône de suppression et de couverture au-dessus de l'escouade, couleur de moral. Un joueur doit comprendre qui perd en 2 secondes.
- **T-S4-09 Banc de duel.** Commande `simulate duel` : escouade contre escouade, N tirages, sortie JSON (taux de victoire, durée, pertes).

**Tests d'acceptation (sur 1 000 duels).**

- Une escouade de 8 fusiliers en terrain découvert attaquant 8 fusiliers en couverture lourde à 100 m perd au moins 70 % du temps.
- Une mitrailleuse légère cloue une escouade de fusiliers en terrain découvert en 5 à 8 s à 100 m.
- Un combat entre escouades égales dure entre 40 et 120 s.
- Aucun soldat ne reste gelé plus de 60 s sans ordre.

**Pièges.** Boucle d'avalanche : un soldat tué fait fuir tout le monde (plafonner la perte de moral par seconde à 10). Suppression qui s'empile au point de rendre le feu inutile (plafond de 100, décroissance garantie). Précision irréaliste à 400 m. Le brouillard doit rester déterministe : aucune dépendance à l'ordre des soldats.

### S5 — Véhicules et blindage

**Objectif et démo.** Un char moyen affronte un char léger et un canon antichar ; chaque tir est résolu par face de blindage, angle, distance et type d'obus, avec un modèle de dégâts par composants et par membre d'équipage.

**Règle de données historiques.** Tous les chiffres de blindage, de pénétration et de masse viennent de `docs/historical/` avec une colonne de certitude (`certain`, `probable`, `incertain`). Opus n'invente jamais un chiffre : sans source, il met `incertain` et une valeur plausible clairement marquée. Tu relis chaque table.

**Formules de départ.**

```latex
T_{eff} = \frac{t}{\cos\theta}, \qquad \cos\theta = -\,\vec{d}\cdot\vec{n}
```

```latex
m = \frac{P(d)\times U}{T_{eff}\times K_{mat}}, \qquad U \sim \mathcal{U}(0{,}9;\ 1{,}1)
```

- `t` : épaisseur de la face en mm ; `d` : direction de l'obus ; `n` : normale de la face (pente incluse) ; `P(d)` : pénétration à 0° interpolée dans une table de l'obus aux distances 100, 500, 1 000, 1 500 et 2 000 m.
- `K_mat` : 1,0 acier homogène, 0,95 acier moulé, 1,1 acier cimonté. La face est percée si `m ≥ 1`.
- **Ricochet** : au-delà de 70° pour un obus perforant (72° pour une charge creuse), sauf si le calibre vaut au moins trois fois l'épaisseur (surcalibre : pas de ricochet).
- **Charge creuse** : pénétration constante avec la distance ; explosif : pénétration proportionnelle au calibre, utile contre toit et blindage mince.
- **Après pénétration** : 1 à 3 composants touchés le long de la trajectoire (chenille, moteur, réservoir, munitions, canon, équipage). Plus `m` est grand, plus les éclats touchent d'équipiers. Une munition touchée explose avec 0,2 à 0,5 de probabilité (selon le rangement), un réservoir ou un moteur prend feu avec 0,3.

**Tickets.**

- **T-S5-01 Données de véhicules.** Schéma `vehicle` : masse, moteur, vitesses, épaisseur et pente par face de coque et de tourelle, composants, postes d'équipage, armes et munitions. Six véhicules d'essai : char léger, char moyen, canon antichar tracté, camion, semi-chenillé, voiture blindée.
- **T-S5-02 Géométrie.** Boîtes orientées pour la coque et la tourelle, boîtes internes pour les composants, lancer de rayon avec présélection par grille.
- **T-S5-03 Balistique et pénétration.** Fonction pure `ResolveShot(shell, shooter, target, hitPoint)` documentée par un tableau de cas de référence (golden tests).
- **T-S5-04 Dégâts.** Composants avec points de vie, équipage individualisé (pilote, tireur, chargeur, commandant, radio), incendie, explosion, abandon de l'équipage quand deux membres sont hors de combat ou que le commandant ou le tireur est tué, réparation en 30 à 90 s par une équipe, remorquage, véhicule abandonné capturé par l'ennemi.
- **T-S5-05 Mouvement.** Modèle cinématique avec limites d'accélération et de braquage (pas de moteur physique), vitesse par rapport puissance-masse et terrain, consommation de carburant par kilomètre, risque d'embourbement en terrain boué, écrasement des clôtures et petits obstacles.
- **T-S5-06 Tourelle et tir.** Vitesses de rotation et limites d'élévation, temps de visée selon l'adresse du tireur, cadence selon le chargeur, changement d'obus en 2 s, dispersion croissante avec la distance.
- **T-S5-07 Antichar d'infanterie et mines.** Canons antichars, mines, fusils antichars, lance-roquettes de l'ère : tout passe par la même fonction `ResolveShot`.
- **T-S5-08 IA subordonnée des véhicules.** Choix d'obus selon la cible (perforant contre blindé, explosif contre infanterie ou véhicule léger) avec hystérésis, orientation du blindage frontal vers la menace (inclinaison de 20 à 30°), jamais de dos à l'ennemi, recherche de positions défilées sur les pentes, dégagement automatique des obstacles, recul sous le feu, repli quand le véhicule est endommagé.
- **T-S5-09 Aide visuelle.** `EstimatePenetrationChance` (pure, sans aléatoire) pour la jauge au survol, mode d'affichage des épaisseurs de blindage.
- **T-S5-10 Banc de duel de véhicules.** Matrice de duels à 200, 500 et 1 000 m.

**Tests d'acceptation.** Les cas de référence de pénétration donnent exactement les résultats attendus. Un char moyen à canon long bat un char léger à 500 m dans au moins 90 % des duels. Un tir de flanc perce à chaque fois que `P(d)` dépasse l'épaisseur effective. 40 véhicules en mouvement : tick sous 2 ms.

**Pièges.** Véhicules qui tournent sur place à l'infini. Alternance rapide perforant/explosif (d'où l'hystérésis). Réaction en chaîne des explosions de munitions. Les lancers de rayon contre boîtes orientées doivent passer par une grille de présélection.

### S6 — Contrôle direct, caméras et interface tactique

**Objectif et démo.** Le joueur passe en moins de 200 ms de la vue RTS au contrôle d'un soldat à la troisième personne, puis à la visée du tireur d'un char, et revient, sans que la simulation ne saute.

**Tickets.**

- **T-S6-01 Contrôle direct côté simulation.** Commande `DirectInput` à 20 Hz : vecteur de déplacement, angles de visée quantifiés en point fixe, tir, rechargement, posture. L'IA subordonnée se met en retrait pour l'unité contrôlée (garde ses réflexes : se coucher sous le feu si elle n'est pas en train de viser) et reprend ses ordres au relâchement.
- **T-S6-02 Caméra à la troisième personne.** Caméra épaule, réticule qui montre le cône de dispersion réel de la simulation.
- **T-S6-03 Vue de tireur et de pilote.** Lunette avec grossissements ×3 et ×6, estimation de distance fournie par la simulation, repères de chute, sélecteur d'obus, vue pilote, vue commandant.
- **T-S6-04 Pause tactique et ralenti.** Vitesses 0, 0,25, 0,5, 1, 2 et 4 (solo seulement). Les ordres donnés en pause sont horodatés sur le tick courant et exécutés à la reprise.
- **T-S6-05 Interface.** Panneau de l'escouade sélectionnée (icônes de soldats avec santé, munitions, suppression), barre d'ordres (arcs de tir, formations, comportements), objectifs et points de commandement en haut, mini-carte avec brouillard, fil d'événements.
- **T-S6-06 Ordres avancés.** Arcs de tir, tir de suppression au sol, embuscade (ne tire qu'à distance X ou après détection), garnison, ordres de couverture.
- **T-S6-07 Aides de lisibilité.** Jauge de chance de toucher ou de percer au survol d'une cible, aperçu de la ligne de vue le long d'un trajet, dernières positions ennemies connues qui s'estompent.
- **T-S6-08 Raccourcis reconfigurables.** Système d'actions d'entrée avec écran de remappage et sauvegarde des profils (base de l'accessibilité, S40).
- **T-S6-09 Bibliothèque d'interface.** Composants UI Toolkit avec jetons de style (couleurs, tailles, espacements), mise à l'échelle de 80 à 150 %, gestion des langues.

**Tests d'acceptation.** Bascule de vue sous 200 ms. Latence d'entrée (clic, tick de simulation) sous 100 ms. Un replay d'une session avec contrôle direct est identique bit à bit. L'unité contrôlée qui meurt renvoie la caméra sur son escouade sans plantage.

**Pièges.** La caméra est en flottants : quantifier les angles avant de les envoyer dans une commande. Ne jamais lire l'état de la simulation depuis un autre thread sans copie. Deux unités contrôlées en même temps (cas limite à interdire explicitement).

### S7 — Appuis, objectifs, destruction

**Objectif et démo.** Une bataille de 15 minutes autour de trois points de capture, avec mortiers, fumées, un appui aérien simple, des bâtiments qui s'effondrent et des fortifications construites par le génie.

**Tickets.**

- **T-S7-01 Points de commandement.** Gagnés en tenant des secteurs (0,2 point par seconde et par point de valeur 1), dépensés pour des appuis (mortier 40, obusiers 120, appui aérien 150, valeurs de départ) dans la limite des stocks réels (en S14, ils viendront de la carte).
- **T-S7-02 Capture et front.** Rayon de 15 m par point, vitesse de capture proportionnelle à la somme pondérée des soldats présents, blocage quand les deux camps sont présents. Carte d'influence par propagation depuis les points tenus ; la frontière entre influences est la ligne de front (lisible à l'écran).
- **T-S7-03 Conditions de victoire.** Tenir 60 % des secteurs pendant 3 minutes, ou épuiser le pool de moral adverse (somme de la puissance de combat restante), ou détruire un objectif.
- **T-S7-04 Artillerie et mortiers.** Appel par observateur avec ligne de vue ou radio, délai (mortier 10 à 15 s, obusier 30 à 60 s), barrage en zone avec dispersion (50 % des obus dans un rayon de 20 à 50 m), zone létale de rayon proportionnel à la racine de la charge, zone de suppression de trois fois ce rayon, cratère en décor.
- **T-S7-05 Fumées.** Durée de 40 s, bloque dynamiquement la ligne de vue ; le vent décale le nuage dès S7 (paramètre de météo).
- **T-S7-06 Appui aérien simplifié.** Entrée par le bord de carte après 60 à 90 s, bombardement ou mitraillage sur une ligne, réponse antiaérienne simple ; le système complet vient en S23.
- **T-S7-07 Destruction.** Segments de bâtiment avec points de vie, dégâts d'explosion proportionnels à `puissance × (1 − distance/rayon)`, effondrement en cascade par parcours de graphe de dépendances, débris qui deviennent couverture légère, soldats ensevelis qui subissent des dégâts, zones sales de navigation et de vue recalculées.
- **T-S7-08 Fortifications du génie.** Barbelés (45 s), sacs de sable, tranchées (couverture lourde avec bonus d'accroupi, 90 s par segment), mines cachées révélées par le génie, bunkers placés par la carte.
- **T-S7-09 Météo et heure.** `WeatherState` (clair, pluie, brouillard, neige, nuit) qui modifie visibilité (nuit × 0,3, brouillard × 0,4), mobilité (boue × 0,6), précision et acoustique.
- **T-S7-10 Renforts.** Points d'arrivée et délais ; pool simple en attendant le ravitaillement réel.

**Tests d'acceptation.** Le scénario standard à trois points se termine par une victoire décisive en moins de 25 minutes dans 95 % des parties IA contre IA. L'effondrement en cascade est identique sur 100 exécutions. 200 décors destructibles sans perte sous 60 images par seconde.

**Pièges.** Cascades d'effondrement qui dépassent la cible de performance : limiter à 4 segments par tick. Recalcul de navigation qui bloque le tick. Fumées qui rendent l'IA aveugle indéfiniment.

### S8 — IA tactique et tranche verticale RTS

**Objectif et démo.** Une bataille complète contre un commandant IA crédible, sur trois cartes types, à 60 images par seconde avec 300 fantassins et 40 véhicules. Fin de la phase : jalon **M1**.

**Architecture de l'IA (trois couches, sans triche).**

1. **Commandant.** Lit objectifs, forces, renseignement (brouillard compris) et affecte des rôles aux escouades (assaut, tenue, flanc, réserve). Score d'un objectif : `U = 0,4×valeur + 0,3×(1 − force ennemie estimée) + 0,2×proximité − 0,3×risque` ; replanification toutes les 10 s ou sur événement.
2. **Chefs d'escouade.** Arbres de comportement : progression par bonds (une moitié tire pendant que l'autre avance), débordement par l'itinéraire qui minimise l'exposition, embuscade, repli quand le moral est sous 40 ou que le rapport de forces tombe sous 0,5, appel d'appui quand l'escouade est clouée.
3. **Soldats.** Les règles de S4 et S5 (couverture, cibles, obus).

**Tickets.**

- **T-S8-01 Cartes d'influence.** Menace, présence amie, qualité de couverture et vulnérabilité à 8 m de résolution, mises à jour une fois par seconde.
- **T-S8-02 Commandant.** Affectation gloutonne par utilité (algorithme hongrois si le glouton s'avère insuffisant), gestion de la réserve, appels d'appui.
- **T-S8-03 Comportements d'escouade** : bonds, débordement, embuscade, repli, retraite en bon ordre.
- **T-S8-04 IA de véhicules en meute.** Les chars s'appuient sur l'infanterie, utilisent les défilés, ne foncent pas seuls sur un canon antichar connu.
- **T-S8-05 IA de défense.** Occupation des bâtiments et fortifications, réserve de contre-attaque, repli sur positions préparées.
- **T-S8-06 Difficultés par paramètres.** Facile, normal, difficile, expert : délai de réaction × 1,5, 1, 0,8, 0,6 ; fréquence de replanification 20, 10, 6 et 4 s ; jamais de bonus caché, les éventuels bonus de précision sont affichés.
- **T-S8-07 Scénarios jouables.** Trois scénarios en JSON (village, col de montagne, carrefour urbain) avec liste de forces, objectifs et météo.
- **T-S8-08 Menu minimal et flux.** Choix du scénario, de la difficulté, du camp ; écran de fin de bataille avec bilan.
- **T-S8-09 Passe de performance.** Profilage de la simulation et du rendu ; budgets de S2 à S7 vérifiés ensemble.
- **T-S8-10 Simulation de masse.** Commande `simulate battle --scenario X --seeds 1..N` qui sort durée, pertes, taux de victoire par camp ; fondation du calibrage de S17.

**Tests d'acceptation.** 1 000 batailles IA contre IA : 0 plantage, durée moyenne de 8 à 20 minutes, aucune bataille au-delà de 45 minutes, moins de 5 % de matchs nuls par blocage. 60 images par seconde avec 300 fantassins et 40 véhicules. 100 replays sans désynchronisation.

**Playtest M1 (toi).** Joue 10 batailles avec ce compte rendu : 3 choses qui te plaisent, 3 qui te frustrent, 1 moment où tu n'as pas compris ce qui se passait, et le temps que tu as mis à comprendre qui gagnait. Le jalon n'est franchi que si le ressenti est bon : sinon on reste en phase 1.

**Pièges.** Deux IA qui défendent toutes les deux : ajouter un terme de pression temporelle à l'utilité. IA omnisciente par erreur : tester avec un brouillard activé. Cartes d'influence trop coûteuses : mise à jour par zones.

## 7. Phase 2 : Carte stratégique minimale (S9 à S13)

On construit une carte stratégique volontairement petite (20 régions, deux nations) mais complète : temps, économie, manpower, divisions, mouvement, ravitaillement, contact. Elle sert de banc d'essai à tous les systèmes suivants. Jalon **M2** à la fin de S13. Chaque valeur numérique est à nouveau une valeur de départ.

### S9 — Carte et temps stratégiques

**Objectif et démo.** Une carte de 20 régions affichée en couleurs politiques, déplaçable et zoomable, un calendrier qui avance avec pause active et vitesses 1 à 5, et une sauvegarde qui se recharge identique.

**Tickets.**

- **T-S9-01 Modèle de données.** `regions.json` : identifiant, nom, état, polygone, centroïde, voisins (avec type de frontière : terre, fleuve, détroit, liaison maritime), profil (relief, climat, végétation, urbanisation, niveau de fortification, infrastructure, population, ressources). `states.json` regroupe les régions ; `countries.json` définit les pays. Le profil de région alimente directement le générateur de carte RTS (S2) : une seule source de vérité.
- **T-S9-02 Carte d'essai.** Générateur déterministe de 20 régions par diagramme de Voronoï (relaxation de Lloyd, entiers), noms tirés d'une liste, ressources et villes placées par règles. Les vraies régions arrivent en S28.
- **T-S9-03 Rendu de la carte.** Maillage trié par triangulation des polygones, bordures de région et d'état, étiquettes, niveaux de détail selon le zoom.
- **T-S9-04 Caméra et sélection.** Caméra orthographique, zoom jusqu'à l'échelle d'une région, sélection par point-dans-polygone avec grille spatiale.
- **T-S9-05 Modes de carte.** Politique, terrain, propriétaire, infrastructure ; chaque mode est un petit objet de données (fonction région vers couleur) pour que S18 et suivants en ajoutent sans toucher au rendu.
- **T-S9-06 Horloge.** Tick horaire, calendrier (date de départ configurable), pause active (les ordres restent possibles), vitesses 1 à 5 du chapitre 3, ralentissement automatique sur événement majeur (réglable).
- **T-S9-07 Sauvegarde.** Snapshot versionné, sauvegarde automatique mensuelle, mode Ironman (un seul emplacement).
- **T-S9-08 Centre de notifications.** File d'alertes avec gravité, filtres par catégorie, clic pour centrer la carte.
- **T-S9-09 Coque d'interface.** Barre du haut (date, vitesse, ressources), panneau latéral de région, aperçu des armées. Règle : jamais plus de trois niveaux de menus pour atteindre un système.

**Tests d'acceptation.** Sauvegarde puis chargement à un tick quelconque : hash identique au tick suivant. Un an de jeu à la vitesse 5 en ligne de commande en moins de 5 secondes. Les 20 régions sont toutes connectées.

**Pièges.** Triangulation de polygones concaves ; polygones qui se chevauchent. Sélection de région très fine à fort zoom.

### S10 — Économie de base

**Objectif et démo.** Un pays construit des usines, extrait des ressources, lance des lignes de production et voit son stock d'équipement monter, avec une infobulle détaillée sur chaque chiffre.

**Formules de départ.**

```latex
PP_{jour} = N_{usines} \times 1{,}0 \times E_{ligne} \times S_{ressources}
```

- Une usine militaire produit 1 point de production (PP) par jour à efficacité pleine. Coût en PP par unité : fusil 0,5 ; mitrailleuse légère 4 ; canon de campagne 12 ; camion 25 ; char léger 60 ; char moyen 120 ; chasseur 80.
- `E_ligne` : démarre à 0,30 sur un nouveau modèle et gagne 0,005 par jour jusqu'à 1,0 (140 jours). Changer de modèle dans la même famille conserve 80 % de l'efficacité, changer de famille remet à 0,30.
- `S_ressources` = ressources disponibles divisées par ressources demandées, plafonnées à 1 : une pénurie réduit la production, elle ne la bloque pas.
- Construction : une usine civile apporte 5 points de construction par jour ; une usine militaire coûte 3 000 points, une usine civile 3 000, un niveau d'infrastructure 1 500, un niveau de fortification 1 000 (valeurs de départ).

**Tickets.**

- **T-S10-01 Ressources.** Acier, aluminium, tungstène, chrome, caoutchouc, charbon, pétrole ; production par région `base × (1 + infrastructure)`, stock national, consommation par les lignes de production.
- **T-S10-02 Usines et emplacements.** Nombre d'emplacements par état limité par l'infrastructure et l'urbanisation ; usines civiles, militaires, chantiers navals, raffineries, instituts (le contenu de ces trois derniers arrive plus tard).
- **T-S10-03 File de construction.** Projets avec coût, avancement, priorité ; les usines civiles assignées financent les projets dans l'ordre.
- **T-S10-04 Lignes de production.** Une ligne = un équipement, un nombre d'usines, une efficacité ; répartition des usines entre lignes par l'utilisateur ou en automatique.
- **T-S10-05 Équipements.** `data/base/equipment/` : famille, coût en PP, coût en ressources, référence vers l'arme ou le véhicule tactique (le lien avec le RTS est posé dès maintenant).
- **T-S10-06 Système d'explication.** Un type `ExplainedValue` (valeur finale + liste de contributeurs avec source et valeur) que toute formule d'économie renvoie. L'interface affiche l'infobulle de n'importe quel nombre sans code supplémentaire. C'est la fondation du pilier « profondeur lisible » du prompt source.
- **T-S10-07 Interface d'économie.** Écran de production, de construction et de ressources avec infobulles.
- **T-S10-08 Banc d'économie.** Commande `simulate economy --years 5 --seed` qui produit un CSV : stocks, production, efficacités.

**Tests d'acceptation.** Aucun stock négatif ; 10 usines sur des fusils donnent 20 fusils par jour à efficacité pleine ; courbe d'efficacité conforme à la formule ; une pénurie de 50 % divise la production par deux.

**Pièges.** Économie qui diverge (inflation de stock) : tester sur 20 ans. Valeurs flottantes cachées dans l'infobulle : tout est en `Fix`.

### S11 — Manpower et concepteur de divisions

**Objectif et démo.** Le joueur compose une division depuis des modèles de bataillons, voit ses statistiques et sa composition RTS prévisualisée, puis la recrute en payant manpower et équipement.

**Tickets.**

- **T-S11-01 Manpower.** Réserve par région : `population × taux de recrutement`. Taux de départ selon la loi : volontaires 1 %, conscription limitée 2,5 %, élargie 5 %, mobilisation totale 8 %. Effet sur l'économie : production civile de 0, − 5, − 10 et − 20 %.
- **T-S11-02 Loi de conscription.** Seule loi livrée en S11 ; les autres lois arrivent en S20.
- **T-S11-03 Données d'organisation.** `battalion` décrit ses compagnies, chaque compagnie ses pelotons, chaque peloton ses escouades, chaque escouade ses rôles et armes (7 fusiliers, 1 mitrailleur, 1 chef…). C'est cette arborescence qui devient l'ordre de bataille du RTS ; elle est dans les données, pas dans le code.
- **T-S11-04 Modèles de division.** Une grille de bataillons (5 colonnes × 5 lignes) ; statistiques agrégées (effectif, besoin en équipement, puissance de feu, défense, organisation, vitesse, consommation) avec `ExplainedValue`.
- **T-S11-05 Instances et équipement.** Une division possède son propre stock d'équipement. Chaque jour, le stock national est distribué par priorité d'armée. Un équipement manquant réduit les capacités : fusils anciens, moins de véhicules, pas d'armes lourdes.
- **T-S11-06 Entraînement et recrutement.** Une division est mise en file, épuise le manpower et l'équipement requis, s'entraîne de 30 à 90 jours, sort avec un niveau d'entraînement de 0 à 100.
- **T-S11-07 Concepteur de divisions (interface).** Glisser-déposer des bataillons, panneau de statistiques, aperçu de la composition RTS (liste des escouades générées sans lancer de bataille).

**Tests d'acceptation.** Conservation : la somme (stock national + stocks de divisions + pertes) d'un équipement est constante à la production près. Idem pour le manpower. La composition RTS générée d'un modèle contient exactement les soldats décrits.

**Pièges.** Distribution d'équipement dépendante de l'ordre des divisions (trier par priorité puis identifiant). Modèles d'unité qui changent après création (une division garde une copie de son modèle).

### S12 — Mouvement et ravitaillement

**Objectif et démo.** Une armée traverse trois régions, ses stocks de ravitaillement diminuent, et couper une route ou une voie ferrée se voit sur la carte de ravitaillement.

**Tickets.**

- **T-S12-01 Armées et divisions sur la carte.** Entités, position (région ou en transit avec avancement), vitesse de la division (km/h) multipliée par terrain et infrastructure.
- **T-S12-02 Ordres et chemins.** Recherche de chemin sur le graphe de régions, ordres `Move`, `Attack`, `Defend`, `Fortify`.
- **T-S12-03 Réseau de ravitaillement.** Dépôts (ports, gares, aéroports), capacité par région selon routes et voies ferrées, propagation par Dijkstra multi-sources à capacité décroissante ; résultat : ravitaillement disponible par région.
- **T-S12-04 Consommation et stocks.** Par division et par jour : rations (1 par homme), munitions (proportionnelles au combat), carburant (proportionnel au mouvement des motorisés), pièces d'usure. Chaque division stocke 7 jours au maximum, et ces stocks seront importés tels quels dans le RTS.
- **T-S12-05 Contrôle et coupures.** Un changement de contrôle de région marque le réseau « sale » et déclenche un recalcul ciblé.
- **T-S12-06 Retranchement.** Une division immobile gagne un bonus de fortification de 0,5 % par jour jusqu'à plafond ; il se traduit en tranchées et barbelés dans le RTS.
- **T-S12-07 Ordres de théâtre v0.** Une liste ordonnée de régions cibles avec affectation automatique des divisions libres (la version à flèches vient en S27).
- **T-S12-08 Interface.** Drapeaux d'unités, flèches de mouvement, mode de carte ravitaillement, infobulles.

**Tests d'acceptation.** La somme du ravitaillement distribué ne dépasse jamais la capacité d'un dépôt. Couper une voie ferrée réduit le ravitaillement des régions dépendantes au tick suivant. Un déplacement de 100 km à 4 km/h dure 25 heures de jeu ± 1.

**Pièges.** Recalcul de l'ensemble du réseau à chaque tick (utiliser les zones sales). Divisions qui oscillent entre deux ordres.

### S13 — Contact et IA nationale minimale

**Objectif et démo.** Deux nations jouent une partie complète sur la carte d'essai : le joueur produit, recrute, avance, rencontre l'ennemi, et les combats sont résolus par un résolveur provisoire. Jalon **M2**.

**Tickets.**

- **T-S13-01 Engagements.** Un `Engagement` est créé quand deux forces en guerre se rencontrent dans une région ou quand un ordre d'attaque atteint la frontière ; au plus un par région et par jour ; cycle de vie : créé, en attente de choix, résolu.
- **T-S13-02 Résolveur provisoire.** Interface `IEngagementResolver` et une implémentation naïve (comparaison des puissances de feu et de la défense avec un aléa) ; remplacée en S17.
- **T-S13-03 IA nationale v0.** Priorités : usines jusqu'à N, lignes de production selon un ratio de besoin des modèles, création de divisions, affectation au front, attaque de la région la plus faible quand le rapport de forces dépasse 1,5.
- **T-S13-04 État de guerre.** Guerre déclarée par scénario ; prise de la capitale = capitulation.
- **T-S13-05 Scénario « Terre d'essai ».** JSON : deux pays, 20 régions, ressources, usines de départ.
- **T-S13-06 Écran de fin.** Bilan de la partie.
- **T-S13-07 Banc de campagne.** `simulate campaign --years 1 --seed N` produit un rapport annuel ; 200 parties IA contre IA pour détecter plantages et blocages.

**Tests d'acceptation M2.** 200 parties d'un an sans erreur, moins de 2 ms par tick horaire, au moins 90 % des parties se concluent avant 3 ans de jeu.

**Playtest M2 (toi).** Une partie de 30 minutes avec ce compte rendu : comprends-tu pourquoi tu perds ou gagnes ? Le nombre de clics pour recruter une division ? Les infobulles suffisent-elles ?

**Pièges.** IA qui reste passive : ajouter un terme de pression. Engagements qui se recréent à chaque tick (verrou d'idempotence).

## 8. Phase 3 : Le pont et l'auto-résolution (S14 à S17)

C'est le cœur du projet, et le prompt source le dit : si la carte ne sert qu'à enchaîner des batailles, elle est superflue ; si l'auto-résolution s'écarte du combat joué, elle paraît injuste. Cette phase construit les deux sens du pont, le choix entre trois modes et un résolveur automatique mesuré contre le RTS. Jalon **M3** à la fin de S17.

### S14 — Du contexte à la bataille

**Objectif et démo.** Un clic sur un engagement de la carte génère une bataille RTS dont les soldats, véhicules, munitions, terrain, météo et appuis viennent exactement de l'état stratégique, chargement sous 8 secondes.

**Tickets.**

- **T-S14-01 Schéma `BattleContext` v1.** Contenu décrit au chapitre 3, sérialisation JSON et binaire, validateur (aucune unité en double, totaux cohérents), exemples de référence (annexe).
- **T-S14-02 Sélection des forces.** Chaque région a une largeur de front (plaine 80, forêt 60, ville 50, montagne 40, valeurs de départ) ; on engage des bataillons par ordre d'arrivée jusqu'à saturer la largeur ou le plafond RTS (300 soldats, 40 véhicules). Les autres sont en réserve : ils arrivent en renforts selon l'infrastructure, ou pas du tout.
- **T-S14-03 Ratio d'échelle.** Défaut : 1 soldat RTS pour 10 hommes, 1 char RTS pour 3 chars réels, paramétrable. Si l'effectif dépasse le plafond, le ratio s'adapte (`ratio = max(ratio_base, ceil(total / plafond))`) et le joueur le voit. L'allocation par escouade utilise la méthode du plus fort reste, avec le reste conservé par unité.
- **T-S14-04 Équipement et qualité.** Chaque soldat reçoit son arme selon la composition réelle du stock de la division (par quotas déterministes : 60 % de semi-automatiques, 40 % de fusils à verrou donne cette proportion dans le RTS). Un équipement absent supprime l'emplacement ou le remplace par l'arme de repli. Entraînement 0 à 100 : temps de visée × 1,5 à × 0,8, précision × 0,85 à × 1,1, résistance à la suppression. Vétérance par peloton selon l'expérience de la division. Moral initial = organisation de la division × (0,7 + 0,3 × bonus du général).
- **T-S14-05 Ravitaillement.** Munitions et carburant de départ proportionnels aux stocks de la division ; nombre de camions de ravitaillement et fréquence des convois selon l'état du réseau de S12.
- **T-S14-06 Terrain, météo, heure.** Le profil de région appelle le générateur de S2. Fortification 0 à 5 : barbelés, tranchées, blockhaus. Météo tirée par un `WeatherModel` déterministe (climat, mois, graine issue de l'engagement), heure = tick de début de l'engagement.
- **T-S14-07 Appuis et renseignement.** Suprématie aérienne (−1 à +1) vers nombre d'appels aériens ; batteries d'artillerie non engagées vers points d'appui ; reconnaissance vers brouillard réduit et risque d'embuscade.
- **T-S14-08 Types de bataille.** Assaut, défense, rencontre : déploiement initial (attaquant par un bord, défenseur retranché, ou deux bords) et objectifs de capture sur les villes et points forts de la région. Les autres types arrivent avec leurs sprints.
- **T-S14-09 Chargement.** Construction asynchrone avec écran de briefing ; pré-génération de la carte quand un engagement est prévisible (unités à moins de 2 jours de la frontière avec un ordre d'attaque).
- **T-S14-10 Outil de diagnostic.** `simulate context --engagement X` écrit un JSON lisible et un résumé de l'ordre de bataille.

**Tests d'acceptation.** Aller-retour : contexte, monde tactique, `ExtractOrbat()` redonne les effectifs à l'arrondi près. 1 000 engagements aléatoires : composition conforme, construction du contexte sous 100 ms, chargement RTS sous 8 s.

**Pièges.** Unités de soutien oubliées. Double compte entre RTS et réserves. Ratio qui dérive d'un engagement à l'autre : le ratio est fixé dans le contexte, pas recalculé.

### S15 — Du rapport à la carte

**Objectif et démo.** Après une bataille jouée, les morts, blessés, prisonniers, équipements perdus ou capturés, munitions consommées, vétérance, généraux et contrôle du terrain se retrouvent sur la carte, une seule fois.

**Conversions.**

```latex
N_{r\acute{e}el} = \mathrm{arrondi\_stoch}\big(N_{RTS}\times \rho\big),\qquad \text{reste conserv\acute{e} par unit\acute{e}}
```

```latex
H_{strat\acute{e}giques} = \mathrm{clamp}\Big(6 + 18\times\min\big(1,\tfrac{\text{minutes RTS}}{45}\big),\ 6,\ 24\Big)
```

- Un soldat RTS tué retire `ρ` hommes (`ρ` = ratio d'échelle). Un soldat blessé grave évacué est récupérable avec la probabilité `0,6 + 0,2 × niveau médical` ; sinon il compte comme perte définitive. Les récupérables reviennent au manpower après 30 à 120 jours (hôpitaux).
- Un char détruit est perdu ; un char abandonné sans incendie est récupérable par celui qui tient le terrain, avec 50 % de chance de réparation. Les armes ramassées s'ajoutent au stock du vainqueur.
- Soldats en fuite à la fin : une part est « dispersée » et revient en 5 à 15 jours.
- Un général présent au front meurt avec la probabilité `0,02 × exposition` (son décès a un coût stratégique).
- Le contrôle d'une région change si l'attaquant tient au moins 60 % des points de capture à la fin et que l'adversaire s'est replie ou a été anéanti.

**Tickets.**

- **T-S15-01 Schéma `BattleReport` v1.** Validateur, exemples de référence.
- **T-S15-02 Extraction.** `TacticalWorld.BuildReport()` agrège chaque entité RTS sur l'`uid` de son unité stratégique.
- **T-S15-03 Conversion des pertes** avec arrondi stochastique et reste persistant.
- **T-S15-04 Blessés, prisonniers, dispersés.** Prisonniers transférés au vainqueur avec leur équipement.
- **T-S15-05 Équipement perdu, abandonné, capturé.** Modèles capturés listés pour la recherche (S18).
- **T-S15-06 Consommation.** Munitions et carburant déduits des stocks de division ; ravitaillement arrivé pendant la bataille déduit du stock national.
- **T-S15-07 Vétérance, officiers, généraux.** Expérience par unité (tirs au but, survie, objectifs), seuils de niveau, traits gagnés, mort possible.
- **T-S15-08 Terrain.** Changement de contrôle, dommages de région (ponts, voies, usines détruits en RTS abaissent infrastructure et capacité industrielle de 1 niveau par 50 % de points de vie perdus).
- **T-S15-09 Application transactionnelle.** `ApplyReport(report)` construit la liste des effets, vérifie qu'aucun stock ne devient négatif, puis applique tout ou rien ; idempotent par identifiant de rapport ; journal d'audit.
- **T-S15-10 Écran de bilan.** Pertes par unité, matériel, vainqueur, moments clés.

**Tests d'acceptation.** Tests par propriétés sur 10 000 rapports aléatoires : conservation (pertes carte = pertes RTS × ratio, à un reste près), aucun stock négatif, double application impossible, état toujours valide (validateur de cohérence stratégique).

**Pièges.** Biais d'arrondi qui drainerait lentement les effectifs (d'où le reste persistant). Rapport appliqué à un état qui a changé pendant la bataille : le contexte est figé par hash, les divisions engagées sont verrouillées.

### S16 — Flux d'engagement et supervision

**Objectif et démo.** Le jeu ne propose le RTS que pour les batailles qui méritent d'être jouées, avec trois résolutions au choix et un curseur d'implication, sans jamais enchaîner les combats.

**Score d'importance (0 à 100, pondérations en données).**

| Facteur | Points |
| --- | --- |
| Capitale ou ville clé en jeu | +30 |
| Arme nucléaire tactique en jeu | +40 |
| Encerclement possible | +25 |
| Débarquement | +25 |
| Percée | +15 |
| Part des forces nationales engagées | 0 à +20 |
| Région avec usines | +10 |
| Rapport de forces proche de 1:1 | +10 |
| Déséquilibre supérieur à 4:1 | −15 |
| Déjà un engagement joué dans la région le même jour | −10 |

**Préréglages.** Stratège : proposé à partir de 70. Équilibré : à partir de 45 sur le théâtre principal et de 70 partout. Tacticien : à partir de 25. Plafonds : 3, 4 et 6 propositions par semaine de jeu ; 12 heures de refroidissement après une bataille jouée ; tout ce qui dépasse est auto-résolu.

**Tickets.**

- **T-S16-01 Score d'importance** en données (`data/base/engagement_importance.json`, modifiable par mods).
- **T-S16-02 Préréglages.** Théâtre principal choisi par le joueur ou, par défaut, celui qui concentre le plus de forces.
- **T-S16-03 File des engagements.** Tri par importance, plafonds, refroidissement, bouton « tout résoudre automatiquement ».
- **T-S16-04 Fenêtre de décision.** Lieu, forces, météo, heure, estimation de l'auto-résolution (S17), boutons Jouer, Superviser, Auto-résoudre, Reporter de 6 h (une fois), et case « ne plus proposer ce type ».
- **T-S16-05 Mode supervisé.** Le RTS démarre avec un commandant IA pour le joueur ; un tableau de plan par secteur (Attaquer, Tenir, Retraiter) ; « prendre la main » sur un secteur à tout moment, auquel cas l'IA lui rend ses escouades.
- **T-S16-06 Temps suspendu.** Horloge stratégique en pause pendant le RTS en solo, puis avance de `H_stratégiques` ; en préréglage Tacticien, la vitesse de carte est limitée à 2.
- **T-S16-07 Persistance.** État d'un engagement en attente de choix sauvegardé ; résolution automatique au bout de 2 jours de jeu.
- **T-S16-08 Test de boucle complète.** Scénario de bout en bout sans écran : carte, engagement, contexte, RTS avec IA des deux côtés, rapport, carte.

**Tests d'acceptation.** Sur 1 000 campagnes d'un an : nombre moyen de propositions par semaine de jeu inférieur aux plafonds, aucun blocage, reprise correcte depuis une sauvegarde faite au milieu d'un engagement.

**Pièges.** Boîtes de dialogue en rafale (sérialiser). Mode supervisé où l'IA et le joueur se disputent une escouade (propriété par secteur, jamais par escouade).

### S17 — Auto-résolution et calibrage (jalon M3)

**Objectif et démo.** L'auto-résolution rend un résultat instantané et détaillé, avec estimation avant et explication après, et ses résultats coïncident statistiquement avec le RTS joué par des commandants IA de niveau normal.

**Modèle.** Résolution par pas de 15 minutes de bataille (jusqu'à 96 pas) : chaque catégorie de force (infanterie, antichar, blindés par classe, artillerie, appui aérien) inflige des pertes attendues `K_ij = n_i × r_ij(terrain, météo, posture) × Δt × f_ravitaillement × f_moral` à chaque catégorie adverse ; tirage stochastique ; mise à jour du moral ; retraite quand le moral passe sous le seuil. Les taux `r_ij` ne sont **pas écrits à la main** : ils sont ajustés sur des simulations RTS de masse.

```latex
\min_{r}\ \sum_{s\in\text{scénarios}}\Big[(P^{auto}_{vict}(s)-P^{RTS}_{vict}(s))^2+\lambda\sum_{c}\big(\tfrac{\overline{L}^{auto}_c(s)-\overline{L}^{RTS}_c(s)}{\overline{L}^{RTS}_c(s)}\big)^2\Big]
```

**Tickets.**

- **T-S17-01 Catégories de puissance** extraites du `BattleContext` (le résolveur lit exactement le même objet que le RTS).
- **T-S17-02 Modèle par pas** avec moral et retraite.
- **T-S17-03 Rapport identique en forme.** Allocation des pertes aux unités selon leur exposition ; produit un `BattleReport` que `ApplyReport` accepte tel quel.
- **T-S17-04 Banc de calibrage.** 20 scénarios types en JSON (infanterie en terrain découvert, en couverture, en ville ; char contre char ; blindés et infanterie contre antichar ; défense retranchée ; nuit ; boue ; percée…) avec générateur de variations de forces, exécution parallèle, reprise après panne, graines fixes pour la reproductibilité.
- **T-S17-05 Ajustement.** Descente par coordonnées puis Nelder-Mead sur la fonction ci-dessus ; sortie `data/base/calibration/autoresolve.json` et rapport d'erreur.
- **T-S17-06 Validation.** Sur des scénarios mis de côté (jamais utilisés pour l'ajustement) : écart de probabilité de victoire inférieur à 5 points, écart relatif de pertes moyennes inférieur à 10 %, distance de Kolmogorov-Smirnov inférieure à 0,10 sur la distribution des pertes. Tests de monotonie : plus de troupes ne peut pas réduire la probabilité de victoire.
- **T-S17-07 Estimation avant résolution.** 200 tirages du résolveur (moins de 100 ms) : probabilité de victoire, fourchette de pertes (10e à 90e centile), matériel en risque, niveau d'incertitude (faible, moyenne, élevée selon la variance).
- **T-S17-08 Explication après résolution.** Contrefactuels : on rejoue en neutralisant un facteur (ravitaillement plein, terrain neutre, suprématie aérienne nulle) et on liste les trois facteurs qui changent le plus la probabilité de victoire.
- **T-S17-09 Seuils d'écart (section 6.5 du prompt source).** Avec une IA « experte » comme substitut d'un bon joueur : à 3:1 en blindés de qualité égale, le camp faible gagne moins de 15 % ; à 1,5:1, il gagne entre 25 et 40 %. Contre l'IA normale, l'IA experte ne gagne pas plus de 15 points de plus que l'auto-résolution sur un scénario équilibré.
- **T-S17-10 Détection de dérive.** La CI relance un échantillon réduit (200 batailles × 5 scénarios) à chaque changement de données d'armes ou de véhicules et signale « calibrage obsolète » au-delà de 7 points d'écart.
- **T-S17-11 Interface.** Fenêtre d'estimation et bilan détaillé avec raisons.

**Budget de calcul.** 40 000 batailles (20 scénarios × 2 000) à environ 20 à 50 secondes chacune en ligne de commande, soit 250 à 550 heures-cœur : une nuit sur une machine à 16 cœurs ou quelques heures de location cloud. Ne recalibrer que les archétypes touchés par un changement.

**Jalon M3 et playtest.** Joue trois heures la boucle complète. Questions : préfères-tu jouer les batailles ou les auto-résoudre ? As-tu eu l'impression que l'auto-résolution te punissait ou te récompensait trop ? Les estimations te semblent-elles justes ?

**Pièges.** Sur-ajustement aux scénarios d'entraînement (d'où le jeu de validation à part). Calibrage fait sur des scénarios trop faciles. IA experte qui triche : elle respecte le brouillard. Un résolveur qui devient toujours meilleur que le jeu manuel supprimerait l'intérêt du RTS : le test T-S17-09 le surveille.

## 9. Phase 4 : Systèmes de grande stratégie (S18 à S27)

La boucle est jouable ; on ajoute maintenant la profondeur de la couche stratégique. Chaque sprint suit la même règle du prompt source : **but, variables, interface, ce que l'IA automatise, lien avec le RTS**. Un système qui n'a pas de lien visible avec le RTS ou qui n'est pas automatisable est réduit avant d'être livré. Tous les systèmes s'appuient sur le moteur d'effets et sur `ExplainedValue` posés en S10 et S20.

### S18 — Recherche et arbres

**But.** Un joueur choisit quoi rechercher, comprend pourquoi, et voit l'effet sur le terrain. **Lien RTS.** Seuls les modèles débloqués apparaissent dans `BattleContext`.

**Règles de départ.**

```latex
J_{effectifs}=\frac{J_{base}\times M_{ann\acute{e}e}}{1+B_{instituts}},\qquad M_{ann\acute{e}e}=\begin{cases}\min(3,\ 1+0{,}5\,\Delta) & \Delta>0\ (\text{en avance})\\ \max(0{,}5,\ 1+0{,}15\,\Delta) & \Delta\le 0\ (\text{en retard})\end{cases}
```

- `Δ` = année historique de la technologie moins l'année courante : avance coûteuse (+50 % par an d'avance, plafond × 3), rattrapage économique (−15 % par an de retard, plancher × 0,5). Jamais d'interdiction stricte.
- Emplacements de recherche : 2 au départ, +1 par institut jusqu'à 5.
- Accélérations par l'action : modèle ennemi capturé (−10 % du temps restant par modèle, jusqu'à −30 % par technologie), démonstration au combat (fin de bataille avec le matériel concerné), licence achetée (S22), espionnage (S24).

**Tickets.**

- **T-S18-01 Schéma de technologie.** Identifiant, branche, ère, jours de base, année historique, prérequis (tous ou un parmi), effets (modificateurs) et déblocages (équipements, bataillons, bâtiments, lois, capacités RTS). Validateur : aucun cycle de prérequis, toute référence existe.
- **T-S18-02 Moteur de recherche.** Emplacements, progression quotidienne, événement de fin.
- **T-S18-03 Coût historique** selon la formule.
- **T-S18-04 Effets et déblocages** branchés sur le moteur d'effets.
- **T-S18-05 Accélérations** : matériel capturé (rapport de S15), démonstration.
- **T-S18-06 Pilote automatique.** File recommandée fondée sur l'ordre historique, les équipements devenus obsolètes et les besoins du théâtre ; chaque suggestion affiche sa raison.
- **T-S18-07 Interface.** Arbre en colonnes par ère, filtres par domaine, année et effet, infobulle avec effet chiffré et prévisualisation de l'unité RTS débloquée.
- **T-S18-08 Trente technologies** (infanterie, blindés légers et moyens, antichar, industrie, logistique, entraînement) avec sources dans `docs/historical/`.

**Tests.** Aucun cycle ; formule de coût sur 20 cas ; impossible de produire un équipement dont la technologie manque ; test d'intégration « recherche terminée, modèle disponible en RTS ».

**Pièges.** Effet d'une technologie appliqué deux fois. Arbre illisible : plus de 12 nœuds par colonne à l'écran.

### S19 — Concepteur de matériel

**But.** Le joueur compose un char (châssis, canon, blindage, moteur) avec des compromis ; le modèle produit apparaît en RTS avec exactement ses statistiques. **IA.** Presets historiques et conception assistée.

**Règles de départ.**

- Masse = somme des composants + volume de blindage × densité. Vitesse selon le rapport puissance-masse et la suspension ; fiabilité décroît avec la complexité ; coût en PP et ressources ; équipage selon la tourelle.
- Pénétration d'un canon : formule de jeu `P(100 m) = c × calibre × (longueur/calibre)^0,35`, constantes ajustées par régression sur le tableau historique pour retrouver les canons connus à ±10 % ; décroissance par 500 m selon la classe d'obus.
- Seuls chars et véhicules ont un concepteur dans la 1.0 ; avions et navires utilisent des variantes prédéfinies (concepteurs après la 1.0).

**Tickets.**

- **T-S19-01 Composants** en données (châssis, moteurs, suspensions, tourelles, canons, blindages, options) et déblocage par technologie.
- **T-S19-02 Calcul des statistiques** avec `ExplainedValue`.
- **T-S19-03 Formule de pénétration** et test de régression contre le tableau historique.
- **T-S19-04 Génération d'une définition `vehicle`** (même schéma que S5) avec validation.
- **T-S19-05 Variantes** et lignes de production liées (S10) ; modernisation d'un modèle en service.
- **T-S19-06 Interface.** Presets, curseurs, comparaison avec un modèle existant, aperçu 3D procédural.
- **T-S19-07 Rendu RTS du modèle conçu.** Assemblage de pièces (coque, tourelle, canon à longueur variable) selon la classe de châssis.

**Tests.** Les statistiques affichées dans le concepteur et celles utilisées en RTS ont le même hash ; un modèle hors limites (masse supérieure à celle qu'un pont supporte) est signalé.

**Pièges.** Explosion combinatoire d'options : limiter à 6 emplacements. Modèles « optimaux » dégénérés : tester l'enveloppe de performance (aucune combinaison ne domine toutes les autres).

### S20 — Politique intérieure et lois

**But.** Les décisions politiques ont un prix et un effet lisible sur la production, le manpower et le moral en RTS.

**Contenu et valeurs.**

- **Idéologies et partis** : démocratie, fascisme, communisme, autocratie ou monarchie, non-alignés ; popularités (somme 100) qui évoluent par événements, focus, victoires et défaites.
- **Trois jauges** (0 à 100) : stabilité, soutien à la guerre, lassitude de guerre. Effets : production × (0,8 + 0,2 × stabilité/100) ; moral initial en RTS × (0,85 + 0,15 × soutien/100) ; lassitude qui décale les seuils de panique.
- **Lois** : mobilisation économique, conscription, commerce, économie de guerre, régime d'occupation, censure. Chaque loi a des effets, un coût en **capital politique** (CP, pour ne pas le confondre avec les points de production) et un délai.
- **Cabinet** : chef d'État, six ministres, conseillers avec traits, qui changent de camp quand l'idéologie change.

**Tickets.**

- **T-S20-01 Langage conditions et effets** (`if`, `all`, `any`, `not`, `then`), scènes de portée (pays, état, région, division), compilé en délégués ; tests exhaustifs. Tout le reste du jeu l'utilise.
- **T-S20-02 Idéologies et popularité.**
- **T-S20-03 Jauges** avec formules et `ExplainedValue`.
- **T-S20-04 Lois** (données, changement avec délai).
- **T-S20-05 Capital politique** (gain quotidien, dépenses).
- **T-S20-06 Cabinet** (embauche, renvoi, traits, défection).
- **T-S20-07 Liens RTS.** Moral initial et seuils de panique lus dans `BattleContext`.
- **T-S20-08 Interface politique.**

**Tests.** Chaque loi du jeu de base passe un test automatique « appliquée puis retirée, l'état revient à l'identique ». Les jauges restent entre 0 et 100 sur 20 ans en simulation libre.

### S21 — Événements et arbres de focus

**But.** Un arbre de focus par nation donne l'histoire en bac à sable : embranchements historiques et alternatifs, coups d'État, guerres civiles.

**Contenu et valeurs.**

- Un focus : identifiant, coût en jours (35 ou 70), prérequis, exclusions mutuelles, conditions de disponibilité, effets, poids pour l'IA, position sur la grille. Un seul focus à la fois ; vitesse modulée par la stabilité.
- Événements : pays, état, cachés, avec options, chaînes, délais. Tirages aléatoires par temps moyen avant occurrence : `P(jour) = 1 − 0,5^(1/MTTH)`.
- Guerre civile : `CivilWarSpawn(pays, idéologie, part)` répartit régions et divisions selon la popularité et la loyauté des garnisons, crée un nouveau pays avec son chef et déclare la guerre.

**Tickets.**

- **T-S21-01 Modèle et chargeur de focus.**
- **T-S21-02 Moteur d'avancement** et d'achèvement.
- **T-S21-03 Interface de l'arbre** (déplacement, zoom, filtres, états : disponible, en cours, terminé, verrouillé).
- **T-S21-04 Événements** (types, MTTH, options, chaînes).
- **T-S21-05 Coups et guerres civiles.**
- **T-S21-06 Linter `focus-lint`** : nœuds inaccessibles, impasses, exclusions incohérentes, clés de localisation manquantes.
- **T-S21-07 Premier arbre** de 20 à 30 focus et 10 événements, chacun avec `historical_note` et source.
- **T-S21-08 IA de focus** : suit le chemin historique avec une probabilité, sinon évalue `ai_will_do`.

**Tests.** Sur 10 000 tirages, la moyenne observée d'un événement MTTH 30 jours est de 30 ± 5 % ; un coup d'État conserve exactement les divisions et régions (somme avant = somme après).

**Pièges.** Contenu historique inventé : le champ `source` est obligatoire, `incertain` autorisé. Textes d'événement trop longs : 60 mots au plus.

### S22 — Diplomatie et blocs

**But.** Alliances, garanties, embargos, prêt-bail, volontaires, casus belli, tension mondiale et conférence de paix, sans que la diplomatie devienne un tableur.

**Contenu et valeurs.**

- Opinion bilatérale de −100 à +100, somme de modificateurs explicables. Actions : améliorer les relations, accord commercial, garantie d'indépendance, accès militaire, alliance, embargo, prêt-bail (part de la production transférée), volontaires, déclaration de guerre.
- **Tension mondiale** (0 à 100) : somme décroissante des actions agressives récentes ; elle verrouille ou débloque des options (les démocraties ne peuvent pas déclarer la guerre sans casus belli sous 20).
- **Blocs** : chef, membres, buts communs, appel aux armes avec évaluation par l'IA de chaque membre.
- **Conférence de paix** après capitulation : chaque participant reçoit des points proportionnels à sa contribution (part de la valeur d'occupation), qu'il dépense pour prendre des régions, créer des protectorats, exiger des réparations ou imposer la démilitarisation.

**Tickets.**

- **T-S22-01 Relations et opinion.**
- **T-S22-02 Actions diplomatiques** (propositions, acceptation par l'IA avec raison affichée).
- **T-S22-03 Casus belli et tension mondiale.**
- **T-S22-04 Blocs et appel aux armes.**
- **T-S22-05 Prêt-bail et volontaires** : transferts d'équipement entre stocks, divisions envoyées sous un autre commandement.
- **T-S22-06 Conférence de paix** (points, dépenses, IA de partage simple).
- **T-S22-07 Licences** : achat de licence de production et de technologie (liaison S18).
- **T-S22-08 Interface diplomatique** (liste filtrable, jauges d'opinion avec infobulle).

**Tests.** Tout transfert (prêt-bail, protectorat) conserve la somme des équipements et des régions ; une alliance ne peut pas former de cycle ; 1 000 parties IA : aucun état de guerre incohérent (A allié de B et en guerre contre B).

### S23 — Air et mer

**But.** L'air et la mer pèsent sur la guerre terrestre sans devenir deux autres jeux : ils se résolvent à l'échelle stratégique et ne se jouent en RTS que par leurs appuis.

**Contenu et valeurs.**

- **Escadres** : type (chasse, bombardier tactique, appui rapproché, bombardier stratégique, transport, reconnaissance), effectif, rayon d'action, base. Missions : supériorité aérienne sur une région, appui au sol, interdiction du ravitaillement, bombardement stratégique, reconnaissance, parachutage, patrouille navale.
- **Suprématie aérienne** d'une région : `S = (A_att − A_déf) / (A_att + A_déf + ε)` entre −1 et +1, où `A = somme (effectif × qualité)` avec bonus de radar et d'antiaérienne. Effet RTS : nombre d'appels aériens `= arrondi(2 + 6 × max(0, S))`.
- **Bombardement stratégique** : réduit de 0 à 40 % la production des usines ciblées et l'infrastructure, réparé par la capacité civile.
- **Mer** : zones maritimes en graphe, flottes (groupes de bâtiments), missions (escorte, raid, patrouille, bombardement côtier, transport amphibie). Combat naval résolu chaque jour par zone avec forces de surface, sous-marines et aériennes embarquées.
- **Débarquement** : capacité de transport limitée par les navires ; il crée un engagement de type *débarquement* jouable en RTS.

**Tickets.**

- **T-S23-01 Escadres et missions.**
- **T-S23-02 Résolution aérienne quotidienne** et calcul de suprématie par région.
- **T-S23-03 Liaison RTS.** Appels aériens et délais d'arrivée dans `BattleContext`, remplaçant la version simplifiée de S7.
- **T-S23-04 Bombardement stratégique** et réparation.
- **T-S23-05 Zones maritimes, flottes, missions.**
- **T-S23-06 Combat naval** et soutien-feu côtier (points d'appui RTS).
- **T-S23-07 Transport amphibie** et capacité.
- **T-S23-08 Bataille de débarquement (RTS).** Péniches comme véhicules qui suivent un couloir et débarquent à la côte, obstacles, mines et blockhaus sur la plage, soutien-feu naval.
- **T-S23-09 Parachutage (RTS).** Largage avec dispersion de 50 à 300 m selon météo et défense antiaérienne.
- **T-S23-10 Interface** air et mer (missions par glisser-déposer, zones, alertes).

**Tests.** Conservation des appareils et navires (pertes comptées) ; `S` toujours dans l'intervalle \[−1, 1\] ; le test de débarquement joue 200 parties IA contre IA sans plantage.

**Pièges.** Péniches coincées sur le rivage. Escadres qui changent de mission à chaque tick (délai minimal de 24 h).

### S24 — Renseignement, occupation et résistance

**But.** Savoir (ou croire savoir) ce que fait l'ennemi, et payer le prix de tenir un territoire hostile. **Lien RTS.** Le renseignement fixe le brouillard de départ et le risque d'embuscade ; la résistance donne des batailles de contre-insurrection.

**Contenu et valeurs.**

- **Réseaux d'agents** par pays cible (0 à 100). Opérations de 30 à 90 jours : étendre le réseau, voler une technologie (bonus de recherche), saboter, décoder (révèle ordres et positions), désinformer, contre-espionnage. Succès : `clamp(0,5 + 0,01 × (compétence + réseau − contre-espionnage), 0,05, 0,95)`.
- **Niveau de renseignement** : précision de l'estimation des forces ennemies affichée sur la carte (erreur de ±(1 − q) × 50 %).
- **Occupation** : garnison requise de 4 hommes pour 1 000 habitants ; jauge d'obéissance 0 à 100 ; la résistance monte avec la dureté de la loi, le temps et l'idéologie, et déclenche des unités de partisans au-delà de seuils.
- **RTS de contre-insurrection** : unités cachées parmi des civils (entités non combattantes avec état de suspicion), embuscades, quartiers urbains. Les civils tués sont comptés dans le rapport et nourrissent la résistance et l'opinion.

**Tickets.**

- **T-S24-01 Réseaux et opérations.**
- **T-S24-02 Niveau de renseignement** et affichage flou sur la carte.
- **T-S24-03 Lien `BattleContext`** (brouillard, embuscade).
- **T-S24-04 Occupation** : garnisons, obéissance, lois d'occupation.
- **T-S24-05 Résistance** et partisans.
- **T-S24-06 Civils en RTS** (entités non combattantes, comportement de fuite) et bataille de contre-insurrection.
- **T-S24-07 Rapport :** civils, prisonniers, traitement et conséquences politiques.

**Tests.** Les chiffres de renseignement restent dans les bornes ; 1 000 batailles de contre-insurrection sans civil bloqué.

**Complexité.** Élevée ; en cas de retard, la 1.0 garde le renseignement complet et une version réduite des civils (fuite simple, pas de suspicion) ; voir le tableau de priorités.

### S25 — Économie avancée

**But.** Les routes de ravitaillement, le carburant et le blocus ont des conséquences sur le front.

**Contenu et valeurs.**

- **Commerce** : routes terrestres et maritimes avec capacité ; transferts de ressources par accord ; convois (capacité de transport contre besoins) et pertes par raid sous-marin ; le blocus d'une zone coupe la route.
- **Carburant** : le pétrole alimente les unités motorisées (consommation proportionnelle au mouvement) ; usines de synthèse transforment charbon en pétrole à un taux fixé ; une pénurie réduit le mouvement et la production de véhicules ; le carburant se retrouve dans le RTS.
- **Économie d'occupation** : une part (de 20 à 60 % selon la loi) des ressources d'une région occupée va à l'occupant, au prix de la résistance.
- **Budget réaliste (optionnel, désactivé par défaut)** : dette, intérêts, inflation, aide étrangère.
- **Constructeurs d'armement et licences** : un constructeur affecté à une famille d'équipement donne un bonus d'efficacité de départ ; une licence rapporte de la production contre une redevance.

**Tickets.**

- **T-S25-01 Routes commerciales et capacité.**
- **T-S25-02 Convois, raids, blocus.**
- **T-S25-03 Carburant** et usines de synthèse.
- **T-S25-04 Économie d'occupation.**
- **T-S25-05 Module de budget** (activable) et aide étrangère.
- **T-S25-06 Constructeurs et licences.**
- **T-S25-07 Interface** (cartes de routes, indicateurs de blocus).

**Tests.** Banc d'économie sur 20 ans avec chaque option activée puis désactivée : pas de stock négatif ni d'inflation infinie ; couper une route de carburant réduit la mobilité des divisions concernées dans le RTS.

### S26 — IA nationale

**But.** Les pays gouvernés par l'IA réagissent de façon crédible, avec deux modes : historique guidé ou libre. Elle ne triche pas : elle respecte le brouillard, les stocks et les règles.

**Architecture.**

1. **Stratège** (tous les 7 jours) : évalue menaces, opportunités, économie, état de guerre, choisit une stratégie (préparer, étendre, défendre, survivre, appuyer un allié) et des cibles.
2. **Exécutants** : production (écart d'équipement par modèle, équilibre usines civiles et militaires), recherche (pilote automatique de S18 selon la doctrine), diplomatie (alliances par menace et idéologie, guerre quand le rapport de forces dépasse un seuil), focus (S21), recrutement (modèles de division adaptés à l'ère).
3. **Mode historique guidé** : des scripts de données (`data/base/ai_history/ALL.json`) donnent les focus, alliances et guerres attendus avec des fenêtres de dates ; si les conditions ne sont plus valides (la Pologne est devenue alliée), l'IA bascule en mode libre pour cet objectif.

**Tickets.**

- **T-S26-01 Stratège et évaluations.**
- **T-S26-02 IA de production et de recrutement.**
- **T-S26-03 IA de recherche et de focus.**
- **T-S26-04 IA diplomatique.**
- **T-S26-05 Mode historique** (format des scripts, validation).
- **T-S26-06 Budget de calcul :** chaque nation consomme 0,3 ms par jour en moyenne, échelonné par identifiant de pays.
- **T-S26-07 Niveaux de difficulté** : agressivité, efficacité économique, réactivité, bonus affichés.
- **T-S26-08 Banc d'IA.** `simulate campaign --ai-only --start 1936 --years 10` sur 1 000 parties.

**Tests.** En mode historique, au moins 70 % des événements majeurs de référence (liste de 15) surviennent à ±1 an ; en mode libre, l'entropie des vainqueurs montre de la diversité (aucun pays ne gagne plus de 60 % des parties) ; aucun pays n'est inactif plus de 30 jours.

**Pièges.** IA qui déclare la guerre à tout le monde. IA qui reste à l'écart toute la partie. Dépendance à l'ordre d'évaluation des pays.

### S27 — Généraux, doctrines et commandement de théâtre

**But.** Le joueur commande par intentions (flèches d'offensive ou de défense) plutôt que division par division ; les généraux et doctrines nourrissent le RTS.

**Contenu et valeurs.**

- **Généraux** : compétences (attaque, défense, planification, logistique, manœuvre) de 1 à 5, traits, expérience par bataille. Effets stratégiques et capacités de commandement en RTS ; le général présent au front meurt avec la probabilité de S15.
- **Doctrines** : quatre écoles terrestres (puissance de feu, assaut de masse, guerre mobile, défense en profondeur), la contre-insurrection après 1945, plus air et mer. Choisir une école ferme les autres. Chaque doctrine débloque des modificateurs et des **capacités RTS** : feu roulant (barrage préparé), assaut de masse (bonus de moral pour l'infanterie qui charge), défense en profondeur (lignes de repli et blockhaus), action aéroportée.
- **Commandement de théâtre** : un groupe d'armées avec un maréchal ; le joueur trace des flèches (attaque en rouge, défense en bleu, tenir en gris). L'exécutant affecte les divisions selon proximité, ravitaillement et rôle, vise un rapport de forces de 1,5:1 avant d'attaquer, et **signale les problèmes** (ravitaillement insuffisant, ligne trop étirée) par alerte au lieu d'échouer en silence.
- **Vétérance** : trois niveaux. Quand une division se refait, les remplaçants arrivent sans expérience : `vét = (vét_anc × n_anc) / (n_anc + n_nouv)`, arrondie ; le RTS voit des pelotons mélangés.

**Tickets.**

- **T-S27-01 Généraux** (données, expérience, traits, assignation).
- **T-S27-02 Doctrines** (arbres, exclusion mutuelle).
- **T-S27-03 Capacités RTS** : barre de capacités, coût en points de commandement, délai de recharge, effets branchés sur la simulation tactique.
- **T-S27-04 Commandement de théâtre** : tracé de flèches, exécutant, alertes.
- **T-S27-05 Vétérance et refonte** (dilution, retrait pour refonte).
- **T-S27-06 Officiers nommés.** Les meilleurs commandants de peloton gagnent des traits et peuvent devenir généraux.
- **T-S27-07 Interface** des généraux et des doctrines.

**Tests.** Un plan de front simulé 1 000 fois n'envoie jamais une division au combat sans ravitaillement au-dessus du seuil ; la dilution de vétérance conserve l'expérience totale à l'arrondi près.

**Fin de la phase 4.** À ce stade tous les systèmes du prompt source existent en version jouable ; reste le contenu, la carte réelle et la finition.

## 10. Phase 5 : Première ère complète et Alpha (S28 à S31)

Les systèmes existent ; il faut maintenant du contenu réel, d'abord sur un théâtre limité : l'Europe en 1939-1945. Cette phase est la plus lourde en données historiques et la plus dépendante de ta relecture. Jalon **M4** (Alpha) à la fin de S31.

**Chaîne de production de contenu historique (valable pour toutes les ères).**

1. Tu valides la liste des sources (ouvrages, sites de référence, bases de données à licence compatible).
2. Opus produit des tableaux dans `docs/historical/` avec pour chaque ligne : valeur, source, certitude (`certain`, `probable`, `incertain`).
3. Le validateur refuse toute ligne sans source ou sans certitude.
4. Tu relis 100 % des chiffres de forces et d'arbres de focus, et 20 % des autres lignes au hasard.
5. Les données passent en `data/base/` seulement après ta validation ; les lignes `incertain` sont visibles dans le jeu par un marqueur discret dans l'encyclopédie.

### S28 — Carte d'Europe 1939

**Objectif et démo.** Environ 180 régions couvrant l'Europe, l'Afrique du Nord et l'ouest de l'URSS, 60 états, 25 zones maritimes, affichées à 60 images par seconde, avec villes, ports, gares, aéroports et ressources de 1939.

**Tickets.**

- **T-S28-01 Outil `MapBuilder` hors ligne.** Importe des données géographiques ouvertes (contours de référence, altitudes, occupation du sol), les simplifie et les convertit dans le format de S9. Jeux de données envisagés : Natural Earth (domaine public), SRTM (domaine public), ESA WorldCover (CC BY 4.0). **Chaque jeu de données est inscrit dans le registre de licences avec le texte de sa licence avant usage.**
- **T-S28-02 Découpage en régions.** Partition guidée par les frontières de 1939, les villes importantes et les obstacles naturels, avec taille cible de 40 000 à 120 000 km² à l'ouest et plus large à l'est. Les frontières de 1939 sont un point d'attention : une source dont la licence interdit l'usage commercial est exclue ; sinon, partir des frontières actuelles et les corriger à la main avec une table de corrections sourcée.
- **T-S28-03 Attributs de région.** Relief (écart-type d'altitude et pente moyenne), climat simplifié (probabilités météo par mois), végétation, urbanisation, population 1939 (jeu historique à licence vérifiée, sinon table manuelle).
- **T-S28-04 Villes, ports, gares, aéroports.** Environ 60 nœuds de transport majeurs et leurs liaisons ferroviaires et routières principales.
- **T-S28-05 Ressources et industrie.** Gisements de charbon, pétrole, fer et autres, usines de départ par état (table historique avec certitude).
- **T-S28-06 États et pays.** Frontières de 1939, capitales, possessions coloniales dans le périmètre de la carte.
- **T-S28-07 Zones maritimes et adjacences** région-mer.
- **T-S28-08 Rendu optimisé.** Un seul maillage par bloc de régions, bordures par shader, étiquettes avec niveaux de détail.
- **T-S28-09 Outils de validation.** Connectivité, capitale par pays, distances entre paires de villes connues à ±15 % de la réalité, export PNG pour relecture visuelle.

**Tests.** Tous les nœuds sont reliés ; aucune région de moins de 5 000 km² ; 60 images par seconde sur la carte entière à tous les niveaux de zoom ; temps de chargement de la carte sous 3 s.

**Pièges.** Licences de données (le plus gros risque de cette phase). Régions trop petites qui noient le joueur : le prompt source demande des régions groupées en états, pas une mosaïque. Exactitude des frontières : toute incertitude est marquée.

### S29 — Nations et focus de l'ère 1

**Objectif et démo.** Huit nations jouables sur le scénario « Europe 1939 » : Allemagne, URSS, Royaume-Uni et France avec arbre de focus complet (40 à 60 focus chacun), Italie, Pologne, Finlande et États-Unis (hors carte, entrée par convois, prêt-bail et débarquements) avec arbres génériques adaptés. Les autres pays sont gouvernés par l'IA avec des arbres génériques ; ils deviennent jouables dans les mises à jour.

**Tickets.**

- **T-S29-01 Format de nation** : dirigeants, cabinet, partis, ressources de départ, traits nationaux (identité : chaînes de blindés allemandes, marine britannique, masse soviétique, industrie américaine).
- **T-S29-02 Ordres de bataille de 1939.** Modèles de division, effectifs, équipements, entraînement, avec colonne de certitude. Les chiffres de forces sont toujours relus par toi.
- **T-S29-03 Quatre arbres de focus complets** avec embranchements historiques et alternatifs.
- **T-S29-04 Environ 100 événements**, textes FR et EN, 60 mots au plus.
- **T-S29-05 Arbres génériques** (industrie, armée, politique, diplomatie) paramétrés par région et idéologie, pour que le contenu reste réalisable.
- **T-S29-06 Doctrines de départ et généraux** par nation (10 à 15 chacune).
- **T-S29-07 Scénario « Europe 1939 »** : conditions de départ, objectifs, difficultés recommandées.
- **T-S29-08 Scripts de l'IA historique** par nation (S26).
- **T-S29-09 Revue historique** : rapport de couverture (lignes avec source, part de `incertain`).

**Tests.** `focus-lint` propre ; 100 % des lignes ont source et certitude ; 200 parties IA contre IA en mode historique avec les 15 événements de référence dans leurs fenêtres à au moins 70 %.

**Pièges.** Contenu inventé présenté comme historique : la colonne de certitude empêche cela. Textes trop longs. Biais de gameplay dans les arbres : un embranchement alternatif doit rester viable (test IA).

### S30 — Contenu RTS de l'ère 1

**Objectif et démo.** Les huit nations ont leurs unités en RTS : environ 120 unités (armes, véhicules, canons, appuis), six types de cartes, un style visuel cohérent.

**Tickets.**

- **T-S30-01 Pipeline d'import.** Conventions de nommage, vérification automatique (nombre de triangles, échelle, os, matériaux), génération des prefabs. Budgets : fantassin 1 500 triangles au niveau de détail 0 et 600 au niveau 1 ; véhicule 8 000 à 15 000 ; décor 200 à 2 000 ; textures 2K en atlas.
- **T-S30-02 Catalogue d'armes** (environ 30 : fusils, pistolets-mitrailleurs, mitrailleuses, grenades, mortiers, lance-roquettes).
- **T-S30-03 Catalogue de véhicules** (environ 35 : chars légers, moyens, lourds, camions, semi-chenillés, canons antichars, artillerie, antiaérien).
- **T-S30-04 Infanterie par nation** : variantes d'uniformes par jeux de textures (changement de palette), équipements par rôle.
- **T-S30-05 Décors et bâtiments** d'un biome européen (environ 150 décors, 40 types de bâtiments).
- **T-S30-06 Animations** (environ 40 clips : repos, marche, course, rampement, visée, tir, rechargement, lancer, touché, mort), issues d'une bibliothèque à licence commerciale claire.
- **T-S30-07 Audio de base** : trois à cinq variations par arme, impacts, moteurs, ambiances.
- **T-S30-08 Effets visuels** : éclats de bouche, traceurs, explosions, fumée, feu.
- **T-S30-09 Équilibrage par matrice.** Banc de duel sur toutes les paires d'unités : chaque unité a un rôle clair (le résultat « pierre-feuille-ciseaux » est un test, pas un hasard).
- **T-S30-10 Six cartes types** : plaine agricole, bocage, village, ville, forêt et marécages, steppe.

**Production des assets.** La génération 3D assistée (par exemple avec l'outil Meshy disponible dans l'environnement) sert de premier jet ; chaque modèle est retouché, optimisé et gréé avant intégration, et sa licence est notée. On ne reproduit pas des modèles de jeux existants. Prévoir 1 à 2 jours de retouche par véhicule.

**Tests.** Chaque unité charge sans erreur et respecte son budget ; la matrice de duels ne contient aucune unité dominante ni inutile ; 60 images par seconde avec 300 fantassins et 40 véhicules de ces modèles.

**Pièges.** Style incohérent entre modèles générés et achetés (fixer une feuille de style avant). Droits sur les animations et sons.

### S31 — Tutoriel, polish et Alpha (jalon M4)

**Objectif et démo.** Un joueur qui n'a jamais lancé le jeu va de la première mission du tutoriel à une partie Europe 1939 sans documentation externe. Dix testeurs finissent une partie.

**Tickets.**

- **T-S31-01 Système de tutoriel piloté par les données.** `TutorialStep { condition, message, surbrillance, verrouillage d'interface }` en JSON, bouton pour passer, jamais de code spécifique par mission.
- **T-S31-02 Sept missions courtes de 6 à 12 minutes** : un peloton (déplacement, couverture, tir) ; suppression et moral ; compagnie, véhicules et blindage ; appuis et points de commandement ; production, divisions et manpower sur la carte ; mouvement, ravitaillement, contact et choix des trois modes ; diplomatie, focus et recherche. Les mécaniques arrivent par paliers, comme le demande le prompt source.
- **T-S31-03 Mode assisté.** Automatise production, recherche et ordres de théâtre pour les débutants ; désactivable à tout moment.
- **T-S31-04 Encyclopédie.** Générée à partir des données (unités, technologies, lois) et du glossaire, liée aux infobulles.
- **T-S31-05 Menus et paramètres.** Menu principal, choix de scénario, graphismes, audio, commandes, sauvegardes.
- **T-S31-06 Rapport de plantage et télémétrie.** Consentement explicite (RGPD) ; données anonymes limitées : plantages, temps de tutoriel, boutons utilisés, décisions d'engagement.
- **T-S31-07 Test de fin de partie.** Une partie IA seule 1939-1945 à la vitesse 5 : moins de 6 ms par tick horaire ; corrections des points chauds.
- **T-S31-08 Première passe d'équilibrage** : taux de victoire par nation en parties IA ; ajustements par données.
- **T-S31-09 Build de playtest.** CI qui produit un build et le pousse vers une branche privée de Steam (SteamPipe).

**Protocole de playtest (dix testeurs).** Observation silencieuse de la première heure ; mesure du temps jusqu'au premier choix d'engagement, du temps pour finir le tutoriel, des points de confusion notés ; questionnaire de cinq questions ; les vingt premiers problèmes sont triés et corrigés ou reportés avec une raison.

**Jalon M4.** Critères du chapitre 4.

**Pièges.** Tutoriel codé en dur. Télémétrie sans consentement. Optimiser la fin de partie trop tard : le test de S31 est un test de contrôle, la performance se surveille depuis S13.

## 11. Phase 6 : Pacifique, scénarios, multijoueur et mods (S32 à S37)

Cette phase rend le jeu complet pour la période 1933-1945 : le second grand théâtre, plusieurs dates de départ, le jeu en réseau et les outils de la communauté. Jalon **M5** à la fin de S37.

### S32 — Pacifique et Asie

**But.** Le Japon, la Chine et les États-Unis deviennent jouables sur une carte étendue (environ 120 régions et 30 zones maritimes de plus), avec des guerres de jungle et d'îles.

**Tickets.**

- **T-S32-01 Extension de carte** avec `MapBuilder` : Japon, Chine, Corée, Indochine, Philippines, Indonésie, Australie, Pacifique central, Inde.
- **T-S32-02 Nations et arbres de focus** : Japon, Chine (avec guerre civile entre nationalistes et communistes), États-Unis complets (la nation devient réellement sur la carte), plus Australie et Inde britannique en arbres génériques.
- **T-S32-03 Pack de biomes RTS.** Forêt tropicale, rizières, plage de corail, village de montagne ; végétation dense qui bloque la vue et ralentit.
- **T-S32-04 Unités de l'ère** (environ 60 : infanterie, chars légers, moyens, artillerie, appuis navals et aériens).
- **T-S32-05 Guerre de porte-avions** dans le résolveur naval de S23 : rayon d'action, escadres embarquées, ravitaillement en mer, îles-aérodromes.
- **T-S32-06 Attrition tropicale.** Perte de manpower mensuelle liée au climat et au ravitaillement médical, paramétrée en données.
- **T-S32-07 Scénarios.** 1937 (guerre sino-japonaise) et 1941 (Pearl Harbor).

**Tests.** Les 1 000 parties IA du théâtre Pacifique se terminent sans blocage ; 200 batailles amphibies IA contre IA sans plantage.

### S33 — Scénarios, guerres civiles, campagne continue

**But.** Cinq dates de départ (1933, 1936, 1939, 1941, 1944), des guerres civiles scripts (Espagne 1936, Chine), des conditions de victoire variées et le mode continu 1933-1945.

**Tickets.**

- **T-S33-01 Format de scénario.** Fichier de différences par rapport au monde de base : propriétaires de régions, divisions, techniques acquises, lois, focus déjà terminés, événements en cours.
- **T-S33-02 Vérificateur de cohérence.** Références, alliances sans cycle, divisions à des positions valides, ressources non négatives.
- **T-S33-03 Cinq scénarios** avec situation historique, pays recommandés selon le niveau de difficulté et objectifs optionnels.
- **T-S33-04 Guerre d'Espagne** (chaîne d'événements, volontaires, aide étrangère) et **guerre civile chinoise** comme guerres par procuration.
- **T-S33-05 Conditions de victoire** : domination militaire, influence idéologique (part de la population mondiale), prédominance économique, survie et prestige pour les petites nations, objectifs historiques. Langage de données pour en écrire de nouvelles ; la partie peut continuer après la victoire.
- **T-S33-06 Modes de jeu** : historique guidé, bac à sable, Ironman.
- **T-S33-07 Sélection de scénario** (carte, description, difficulté).

**Tests.** Chaque scénario charge et se joue un an en IA seule sans erreur ; un test de régression compare l'état initial de chaque scénario à un hash de référence.

### S34 — Multijoueur tactique

**But.** Escarmouche RTS jusqu'à 8 contre 8 avec armes et époques au choix, pour la communauté compétitive.

**Tickets.**

- **T-S34-01 Lockstep.** Assembly `Net` : échange de commandes seulement, délai d'entrée adaptatif `clamp(RTT_p95 / 50 ms + 1, 2, 6)` ticks, hash toutes les 20 ticks, pause sur retard avec délai maximal, remplacement par l'IA à la déconnexion, retour par snapshot.
- **T-S34-02 Transport Steam** derrière `ITransport` (bibliothèque à licence permissive, vérifiée).
- **T-S34-03 Salons** : création, équipes, choix de carte, époque et jeux d'unités, prêt/non prêt, discussion, ping.
- **T-S34-04 Budget d'escarmouche.** Chaque unité a un coût dérivé par régression de la matrice de duels (S30), pas fixé à la main ; chaque joueur achète sa compagnie dans un plafond de points.
- **T-S34-05 Mode spectateur et replays partageables.**
- **T-S34-06 Outils de désynchronisation.** Export automatique de dump et replay aux deux clients ; fuzzing : 100 parties de 2 à 4 clients sans écran avec commandes aléatoires.
- **T-S34-07 Simulation de réseau** : latence, gigue et perte de paquets dans les tests.

**Tests.** 0 désynchronisation sur 100 parties fuzzées de 10 000 ticks ; une partie reste jouable avec 150 ms de latence et 5 % de perte.

**Avertissement honnête.** Le lockstep fait simuler l'état complet à chaque client : une carte révélée par un logiciel tiers est donc possible. C'est acceptable pour du jeu coopératif ou entre amis ; un mode classé ne doit pas être promis à la sortie.

### S35 — Multijoueur de campagne

**But.** Jusqu'à 16 joueurs sur la carte stratégique en 1.0 (32 après tests de charge), en coopération ou en blocs adverses.

**Tickets.**

- **T-S35-01 Session de campagne.** L'hôte séquence les commandes par lots quotidiens ; tous les clients simulent.
- **T-S35-02 Vitesse et pause.** Vitesse réglée par l'hôte, bornée par le client le plus lent ; mode optionnel où le temps ne passe que quand tous les joueurs humains sont prêts.
- **T-S35-03 Attribution des nations**, coop (plusieurs humains pour une nation ou un bloc), IA pour le reste.
- **T-S35-04 Batailles en multijoueur.** Un engagement avec au moins un joueur humain ouvre une salle tactique (sous-session lockstep) entre les joueurs concernés ; les autres attendent un délai réglable de 3 à 15 minutes réelles. À l'expiration, `FastForwardResolver` termine la bataille : simulation sans écran à grande vitesse depuis l'état tactique courant avec des commandants IA des deux côtés, ce qui donne un rapport cohérent avec le RTS.
- **T-S35-05 Reconnexion, remplacement par l'IA, mode spectateur.**
- **T-S35-06 Resynchronisation.** En cas d'écart de hash, le client fautif reçoit le snapshot de l'hôte ; l'incident est journalisé.
- **T-S35-07 Clients robots.** Joueurs simulés qui émettent des commandes plausibles, pour tester 16 clients pendant une heure.
- **T-S35-08 Interface** : liste des joueurs, indicateurs de prêt, discussion, délai des batailles.

**Tests.** 16 clients sans écran pendant une heure réelle sans désynchronisation, bande passante moyenne par client sous 50 ko/s, `FastForwardResolver` qui termine en moins de 60 s.

### S36 — Outils de mod I

**But.** N'importe qui peut ajouter un pays, une unité ou un scénario avec des fichiers texte, sans toucher au code du jeu.

**Tickets.**

- **T-S36-01 Chargeur de mods.** `mods/<id>/mod.json` (identifiant, nom, version, versions du jeu compatibles, dépendances, ordre), fusion par identifiant (S1), rapport de conflits, profils de mods ; le hash de la liste active est dans l'en-tête des sauvegardes et des replays, et doit être identique entre joueurs en multijoueur.
- **T-S36-02 Documentation générée.** Pour chaque schéma : champs, types, bornes, exemples, générée par un outil à partir des schémas pour ne jamais diverger du code.
- **T-S36-03 Trois mods d'exemple** : nouveau pays, nouvelle unité, nouveau scénario.
- **T-S36-04 Éditeur de scénarios** dans le jeu : date de départ, propriétaires, divisions, techniques, lois ; export JSON et validation intégrée.
- **T-S36-05 Console de développement et rechargement à chaud** des fichiers de données.
- **T-S36-06 Sûreté des mods.** Données et assets seulement, aucun code exécutable en 1.0 ; limites de taille et de nombre de triangles à l'import.
- **T-S36-07 Politique de compatibilité.** Version de schéma, migrations, avertissements de dépréciation sur deux versions.

**Tests.** Les trois mods d'exemple se chargent, se combinent et se retirent sans erreur ; un mod cassé produit un rapport clair et n'empêche pas le démarrage du jeu.

### S37 — Outils de mod II et Workshop (jalon M5)

**But.** Éditeur de cartes RTS, import de véhicules, publication sur le Steam Workshop.

**Tickets.**

- **T-S37-01 Éditeur de cartes RTS.** Sculpture de relief au pinceau, peinture des sols, placement de décors et bâtiments, points de capture, zones d'apparition, tranchées ; sauvegarde `.tmap` ; test de jeu immédiat ; validation (connectivité, absence d'obstruction totale).
- **T-S37-02 Import de véhicules.** Un modèle 3D plus un `vehicle` JSON ; assistant qui place pivots de tourelle, affrét du canon, écoutilles et zones de dommages avec aperçu des faces de blindage.
- **T-S37-03 Steam Workshop.** Publication, abonnement, dépendances, mise à jour, navigateur intégré.
- **T-S37-04 Documentation publique** et exemples.
- **T-S37-05 Revue de sécurité des mods** : chemins de fichiers, tailles, formats.

**Jalon M5.** Critères du chapitre 4 : 16 joueurs pendant une heure, mods chargés et publiés, cinq scénarios jouables.

**Pièges de la phase.** Lockstep qui n'est pas vraiment déterministe d'une machine à l'autre (d'où la CI croisée de S1). Mods qui dépendent de l'ordre de chargement. Éditeur de cartes qui produit des cartes injouables.

## 12. Phase 7 : Performance, finition et lancement 1.0 (S38 à S42)

Le jeu est complet ; il faut le rendre fluide, agréable, accessible et fiable. Jalon **M6** (lancement 1.0) à la fin de S42.

### S38 — Performance

**But.** Tenir les budgets du prompt source en conditions réelles : partie 1933-1945 fluide jusqu'au bout, 60 images par seconde avec 300 fantassins et 40 véhicules, chargements courts.

**Configuration cible (hypothèse à confirmer).** Recommandée : 6 cœurs à 3,5 GHz, 16 Go de mémoire, carte graphique d'équivalent GTX 1660 ou RX 580, 1080p. Minimale : 4 cœurs, 8 Go, carte d'équivalent GTX 1050, 1080p en détails bas.

| Mesure | Budget |
| --- | --- |
| Tick stratégique horaire, fin de partie, vitesse 5 | 6 ms au plus |
| Tick tactique, 300 fantassins et 40 véhicules | 8 ms au plus |
| Image de rendu RTS | 16,6 ms au plus (60 images par seconde) |
| Chargement d'une bataille | 8 s au plus |
| Chargement d'une partie sauvegardée | 8 s au plus |
| Sauvegarde | 2 s au plus, 20 Mo au plus compressée |
| Croissance de mémoire en test d'endurance de 48 h | moins de 1 % par heure |

**Tickets.**

- **T-S38-01 Scénarios de performance automatisés** : fin de partie stratégique, bataille 300+40, campagne à 16 clients ; exécution de nuit en CI avec courbes de tendance.
- **T-S38-02 Zéro allocation en boucle chaude.** Test qui mesure les octets alloués pendant 1 000 ticks et exige 0.
- **T-S38-03 Simulation stratégique.** Drapeaux de modification, caches de valeurs agrégées, parallélisme par état, structures de tableaux.
- **T-S38-04 Simulation tactique.** Mise en cache des lignes de vue, navigation à tranches de temps, recherche spatiale par grille.
- **T-S38-05 Rendu.** Animation des foules par textures de sommets, instanciation GPU, niveaux de détail, élimination des objets invisibles, budget d'ombres.
- **T-S38-06 Chargements.** Ressources adressables, chargement asynchrone, préchauffage des shaders.
- **T-S38-07 Test d'endurance de 48 h** sans écran avec journal de mémoire.
- **T-S38-08 Tableau de bord de performance** accessible à tous (tendances, régressions).

**Pièges.** Optimiser sans mesurer ; une optimisation qui casse le déterminisme (le test de hash tourne avant chaque fusion).

### S39 — Audio, effets, animation

**But.** Que le jeu soit lisible et satisfaisant à l'oreille et à l'œil : on doit entendre qui perd.

**Tickets.**

- **T-S39-01 Mixage.** Groupes (musique, ambiance, armes, véhicules, voix, interface) avec atténuation automatique ; audio positionnel avec atténuation par distance et occlusion par bâtiments (lancer de rayon peu coûteux sur la grille).
- **T-S39-02 Musique adaptative.** Couches activées par une jauge d'intensité calculée depuis la simulation (pertes par minute, nombre d'unités clouées) ; musique de carte par ère.
- **T-S39-03 Conception sonore des armes.** Couches proche, lointain, queue selon l'environnement (champ, ville, forêt) ; moteurs avec hauteur liée au régime ; ricochets.
- **T-S39-04 Répliques courtes** en FR et EN (informations tactiques : « sous le feu », « rechargement »), version de texte d'abord si le budget manque.
- **T-S39-05 Effets visuels** : particules GPU, décalques de cratères et de brûlures, débris, météo (pluie, neige, brouillard), étalonnage des couleurs par ère et météo.
- **T-S39-06 Animation.** Cinématique inverse de visée, transitions d'entrée et sortie de couverture, variantes pour éviter l'effet de clones, suspension et recul des véhicules.
- **T-S39-07 Polish de la carte stratégique.** Flèches animées, marqueurs de bataille, transition vers le RTS.
- **T-S39-08 Revue de ressenti** (liste de contrôle : retour de tir, puissance perçue des armes, tremblement de caméra modéré).

**Règle.** L'animation et le son réagissent à la simulation, ne la pilotent jamais.

### S40 — Interface, accessibilité, localisation

**But.** Une interface claire (jamais plus de trois niveaux de menus), accessible et traduite.

**Tickets.**

- **T-S40-01 Audit d'interface.** Parcours de référence chronométrés (créer une division en moins de 6 clics, lancer une recherche en 3, résoudre un engagement en 2).
- **T-S40-02 Couverture des infobulles.** Test automatique qui liste tous les widgets numériques et vérifie qu'ils sont liés à un `ExplainedValue`.
- **T-S40-03 Accessibilité.** Mise à l'échelle de 80 à 150 %, corps de texte de 14 px minimum à 1080p, modes pour daltoniens (palettes par jetons de couleur et formes d'icônes, jamais la couleur seule), contraste élevé, réduction des mouvements, sous-titres, pause tactique et vitesse de jeu réglables, commandes entièrement reconfigurables.
- **T-S40-04 Localisation complète FR et EN** ; outil `loc-check` (clés manquantes ou inutilisées, dépassement de longueur avec pseudo-localisation à +30 %) ; polices avec repli pour de futures langues ; structure ouverte à la communauté.
- **T-S40-05 Intégrations Steam.** Succès (30 environ), sauvegardes dans le cloud (quota à vérifier), présence enrichie.
- **T-S40-06 Second playtest d'onboarding** avec dix nouveaux testeurs.

**Tests.** Couverture d'infobulles à 100 % ; aucune clé de traduction manquante ; tous les écrans lisibles à 150 % ; contrôle des modes daltoniens avec simulateur.

### S41 — Beta fermée

**But.** Trouver ce qu'aucun test automatique ne trouve : confusion, équilibrage, plantages rares.

**Tickets.**

- **T-S41-01 Infrastructure de beta.** Branche Steam privée, distribution de clés à 100 à 300 testeurs, canal de discussion, notes de version hebdomadaires.
- **T-S41-02 Rapports de plantage et télémétrie** avec consentement (S31) ; tableaux de bord : plantages par heure, abandon de tutoriel, choix de mode d'engagement, taux de victoire par nation, cartes de chaleur des morts en RTS.
- **T-S41-03 Tri des bogues.** S1 plantage ou perte de données (correction sous 48 h), S2 blocage de partie, S3 majeur, S4 mineur.
- **T-S41-04 Replays de bogues vers tests.** Tout plantage ou désynchronisation fournit un replay qui devient un test de non-régression.
- **T-S41-05 Patches d'équilibrage** pilotés par les données et la télémétrie ; recalibrage de l'auto-résolution si nécessaire (S17).
- **T-S41-06 Gel du contenu et de la localisation** deux semaines avant la fin de la beta.

**Critères de sortie.** Moins d'un plantage pour 10 heures de jeu ; aucun bogue S1 ou S2 ouvert ; 80 % des testeurs réussissent le tutoriel ; durée médiane de session supérieure à 45 minutes ; moins de 30 % des testeurs jugent l'auto-résolution « injuste ».

### S42 — Candidat à la sortie 1.0 (jalon M6)

**But.** Une version qu'on peut vendre.

**Tickets.**

- **T-S42-01 Page Steam.** Capsules, bande-annonce, captures d'écran, descriptions FR et EN, étiquettes ; calendrier de publication de la page et de la démo (délais minimaux et festivals à vérifier dans la documentation Steamworks).
- **T-S42-02 Juridique.** Licence d'utilisation, politique de confidentialité (RGPD), fichier de mentions tierces généré depuis le registre de licences, questionnaire de classification.
- **T-S42-03 Démo.** Tutoriel et un scénario.
- **T-S42-04 Matrice de test finale.** Systèmes, cartes graphiques, langues, résolutions, 72 h d'endurance, sauvegardes entre versions, mods, installation et désinstallation.
- **T-S42-05 Plan de sortie.** Correctif du premier jour, procédure de retour en arrière, calendrier de correctifs (toutes les 2 semaines le premier mois), communication.
- **T-S42-06 Surveillance post-lancement** : plantages, avis, suggestions, rapport hebdomadaire.

**Jalon M6.** Critères du chapitre 4.

## 13. Phase 8 : Extensions 1945-1980 (S43 à S46)

Les quatre extensions ajoutent des pays, des scénarios et des ères, jamais des systèmes sans lesquels le jeu serait incomplet (règle du prompt source). Les systèmes spécifiques à la Guerre froide (nucléaire, crises, école de contre-insurrection) existent déjà dans la 1.0 comme squelettes désactivés ; chaque extension les remplit de contenu. Chacune suit la chaîne de production de contenu historique du chapitre 14 et son propre cycle court : carte, nations, unités, équilibrage, beta, sortie. Jalon **M7** à la fin de S46.

### S43 — Extension 1 : 1945-1953

**Thème.** Reconstruction, naissance des blocs, décolonisation, premières guerres par procuration, Corée.

**Tickets.**

- **T-S43-01 Carte et états** : frontières de 1945-1950, partages (Allemagne, Corée), nouveaux pays ; scénarios 1946 et 1950.
- **T-S43-02 Nations** : États-Unis, URSS, Royaume-Uni, France, Chine (deux gouvernements), Corées, Israël et voisins arabes, avec arbres de focus de l'ère.
- **T-S43-03 Blocs.** Acte de fondation de l'OTAN et du pacte de l'Est, plan Marshall via le module d'aide étrangère de S25, blocus de Berlin comme première crise à escalade (le moteur arrive en S44 ; ici une version scripts).
- **T-S43-04 Guerres par procuration.** Envoi de conseillers, d'équipement et de volontaires dans un conflit sans guerre déclarée : l'engagement existe côté carte et alimente les batailles du pays hôte.
- **T-S43-05 Premières armes nucléaires.** Recherche, stock, vecteur ; la frappe tactique reste désactivée dans cette extension (usage stratégique seulement).
- **T-S43-06 Contenu RTS.** Matériel de 1945 à 1953, premiers réacteurs en appui aérien, hélicoptères d'évacuation et de liaison, bazookas généralisés ; cartes de Corée (montagnes, hiver, rizières) ; vagues d'infanterie.
- **T-S43-07 Équilibrage de l'ère.** Matrice de duels et simulations de masse avec recalibrage ciblé de l'auto-résolution.

### S44 — Extension 2 : 1953-1962

**Thème.** Course aux armements, décolonisation accélérée, crises à escalade.

**Tickets.**

- **T-S44-01 Moteur de crises à escalade.** Une crise est une courte séquence de décisions : échelle d'escalade de 0 à 10, chaque camp choisit de reculer, négocier ou escalader par tour ; issues dictées par l'échelle, le rapport de forces, l'opinion et la dissuasion ; crises scripts : Berlin, Suez, Cuba.
- **T-S44-02 Dissuasion nucléaire.** Stocks, vecteurs (bombardiers, missiles de portée intermédiaire puis intercontinentaux), défense antimissile limitée ; à chaque échelon d'escalade, la tension mondiale monte.
- **T-S44-03 Décolonisation.** Loyauté de chaque colonie, mouvements d'indépendance, trois choix (libérer, réprimer, négocier) avec effets sur l'opinion, l'économie et les ressources.
- **T-S44-04 Contre-insurrection.** Contenu de l'école de doctrine après 1945 ; Algérie, Indochine finale ; batailles d'embuscade et de quadrillage ; règles de S24 pour les civils.
- **T-S44-05 Opérations aéroportées** modernisées (parachutages déjà en S23), premiers transports blindés, hélicoptères de transport en RTS (entités aériennes basses, zones d'atterrissage).
- **T-S44-06 Scénarios** 1956 et 1962 ; Hongrie, Suez, Cuba, Algérie, Dien Bien Phu.
- **T-S44-07 ONU.** Conseil de sécurité avec droit de veto : résolutions, sanctions, forces d'interposition.

### S45 — Extension 3 : 1962-1975

**Thème.** Guerres de la détente, jungle, chars de combat principaux, missiles filoguiés.

**Tickets.**

- **T-S45-01 Contenu stratégique.** Vietnam, guerre des Six Jours, Printemps de Prague, Yom Kippour, Inde-Pakistan ; crise pétrolière de 1973 comme événement de choc de ressources ; opinion publique (lassitude de guerre fortement liée aux pertes visibles).
- **T-S45-02 Missiles filoguiés.** Entité `GuidedMissile` : le tireur garde la cible dans le viseur pendant le vol (le missile suit tant que la ligne de vue existe), temps de vol, zone morte au lancement, rupture du fil ; l'IA gère le guidage de ses propres tireurs.
- **T-S45-03 Hélicoptères d'attaque et de transport en RTS.** Entités aériennes basses, armes (roquettes, canon, missiles), vulnérabilité, assaut héliporté ; antiaérien portable pour l'infanterie.
- **T-S45-04 Chars de combat principaux et véhicules de combat d'infanterie.** Obus flèches et charges creuses, blindages composites simplifiés (valeurs de résistance par type d'obus), transport d'escouades avec débarquement.
- **T-S45-05 Napalm et guerre électronique.** Zone de feu persistante ; brouillage qui dégrade radios et guidage dans un rayon.
- **T-S45-06 Règles pour que l'infanterie reste viable en 1975** (voir ci-dessous).
- **T-S45-07 Scénarios** 1967 et 1973 ; cartes de jungle, de désert, de ville.

**Règles de viabilité de l'infanterie (section 5.9 du prompt source).**

| Règle | Effet |
| --- | --- |
| Terrain couvert | Les cartes de l'ère ont des lignes de vue courtes (ville, forêt, jungle, montagne) ; un char « fermé » repère 50 % moins loin en ville |
| Armes antichars portées | RPG et missiles menacent les chars, mais l'équipe doit rester exposée un temps ; l'infanterie seule détecte et supprime ces équipes |
| Positions creusées | Les obus explosifs directs infligent 20 % des dégâts normaux à l'infanterie en tranchée ou bunker ; il faut génie, artillerie ou lance-flammes |
| Capture | Seule l'infanterie capture un point (les véhicules ralentissent la capture adverse mais ne capturent pas) |
| Véhicules de combat d'infanterie | L'infanterie reste le noyau : mobilité et protection, appui par canon automatique |
| Menace aérienne | Les hélicoptères sont contrés par l'antiaérien portable, rôle propre à l'infanterie |
| Économie | Points de commandement : un char coûte 3 à 4 fois une escouade ; il ne la remplace pas |

**Test d'équilibrage.** Une compagnie mécanisée attaquant en terrain couvert une infanterie retranchée dotée de RPG et de missiles, à coût de points égal, doit gagner entre 45 et 55 % du temps ; en terrain découvert, les chars doivent dominer (au moins 65 %).

### S46 — Extension 4 : 1975-1980, victoire et mode libre (jalon M7)

**Thème.** Tensions finales, instabilité au Moyen-Orient, équilibre nucléaire, partie qui continue au-delà de 1980.

**Tickets.**

- **T-S46-01 Contenu stratégique.** Chute de Saïgon, Angola, révolution iranienne, Afghanistan, guerre sino-vietnamienne ; scénario 1979.
- **T-S46-02 Déserts et montagnes** en RTS ; combats modérés, hélicoptères d'attaque, guerre électronique plus présente.
- **T-S46-03 Frappe nucléaire tactique en RTS.** Capacité très rare : explosion avec zone de destruction et contamination persistante pendant une durée fixée ; à la fin de la bataille, la tension mondiale monte de 40 points, l'opinion et la diplomatie réagissent ; l'IA ne l'utilise que dans des conditions de désespoir précisées en données.
- **T-S46-04 Conditions de victoire de l'ère** et objectifs historiques ; mode libre après 1980 : l'IA passe en mode libre pur, événements génériques, aucune condition de fin.
- **T-S46-05 Passe d'équilibrage globale** de 1933 à 1980 : simulations de masse sur toutes les ères, recalibrage complet de l'auto-résolution.
- **T-S46-06 Plan post-extensions.** Liste des pays ajoutés, correctifs de communauté, passage de 16 à 32 joueurs après tests de charge.

**Jalon M7.** Critères du chapitre 4 : la partie 1945-1980 est jouable, avec les chars de combat principaux, les hélicoptères, les missiles filoguiés et les crises nucléaires.

**Pièges de la phase.** Dette de contenu : chaque extension doit être préparée pendant la précédente (données historiques en avance). Armes de l'ère qui cassent l'équilibre sans rapport avec les anciennes. Nucléaire utilisé comme gadget : sa rareté et ses conséquences font son intérêt.

## 14. Pipeline de contenu : art, audio, données historiques

Un jeu de cette ampleur contient plus de contenu que de code : des centaines d'unités, des milliers de provinces, des milliers d'événements, des dizaines d'heures de son. Le code se fait avec Opus 5.5 sprint après sprint ; le contenu exige un pipeline à part, sinon il devient le goulot d'étranglement dès la phase 4. Ce chapitre fixe les règles, les formats, les contrôles automatiques et les décisions qui restent humaines.

**Principes.**

- **Le contenu est de la donnée.** Une unité, un événement, une nation, un son sont des fichiers JSON, des assets ou des tables ; aucune valeur de jeu n'est écrite dans le code (chapitre 3).
- **Opus rédige, l'humain valide.** L'IA produit les premières versions des fichiers de données, des textes et des scripts d'import ; les valeurs historiques et les choix artistiques sont revus par une personne avant fusion.
- **Tout passe par un validateur.** `Tools.Headless validate-data` (S0) refuse un contenu qui viole un schéma, référence un identifiant inconnu, ou dépasse un budget. Aucun contenu n'entre dans `main` sans CI verte.
- **Un registre unique des sources et des licences.** Chaque fichier de contenu cite sa source ; chaque asset externe figure dans `ASSETS.md` avec sa licence.
- **Vertical slice d'abord, volume ensuite.** On fabrique 5 % du contenu de chaque catégorie avec le pipeline complet (S9 à S17), on mesure le coût réel par élément, puis on planifie le reste (voir 14.7).

### 14.1 Données historiques

**Sources acceptées, par ordre de préférence.** Ouvrages de référence et atlas militaires, archives publiques (ordres de bataille, tableaux de production), bases de données ouvertes sous licence compatible, sites de passionnés recoupés par au moins deux sources indépendantes. Les données de frontières sous licence non commerciale sont exclues (voir le chapitre 3, licences). Wikipédia sert à trouver des pistes, jamais de source unique.

**Colonne de certitude.** Chaque donnée chiffrée porte un niveau : `certain` (au moins deux sources concordantes), `probable` (une source fiable ou deux divergentes de peu), `incertain` (estimation ou reconstruction). Le jeu n'affiche pas ce niveau au joueur, mais le validateur le compte : une release ne peut pas contenir plus de 15 % de valeurs `incertain` dans les catégories qui structurent l'équilibrage (production, armement, effectifs).

**Fichiers et volumes cibles pour la 1.0 (1933-1945).** Ce sont des ordres de grandeur à ajuster après le vertical slice.

| Catégorie | Contenu | Volume cible | Responsable de la première version | Validation |
| --- | --- | --- | --- | --- |
| Provinces et régions | Découpage, terrain, population, ressources, infrastructures | Plusieurs milliers de provinces, découpage pensé pour la performance (S9, S38) | Script d'import + Opus | Revue humaine par théâtre |
| Nations | Politique, économie de départ, doctrines, focus | Une trentaine de nations jouables en profondeur, le reste en profil simplifié | Opus à partir d'un gabarit | Historien/relecteur |
| Unités RTS | Statistiques, armes, blindage, coûts, modèle visuel | Quelques centaines (infanterie, véhicules, aviation, artillerie) | Opus | Matrice de duels (chapitre 15) |
| Divisions et ordres de bataille | Structure, effectifs, équipements par date | Les armées principales de chaque scénario | Opus + sources | Relecture humaine |
| Événements et décisions | Texte, conditions, effets | Plusieurs milliers à l'échelle de la 1.0 | Opus | Relecture humaine par lots de 50 |
| Technologies | Arbre par branche, coûts, effets | Plusieurs centaines | Opus | Équilibrage (chapitre 15) |
| Personnages | Dirigeants, généraux, ministres, traits | Quelques centaines | Opus | Historien |
| Cartes RTS | Batailles historiques et cartes génériques | Une trentaine de cartes pour la 1.0 | Humain (conception), outil de génération pour l'ébauche | Playtest |

**Procédure de vérification (par lot).**

1. Opus génère le lot dans le format du schéma avec le champ `sources` rempli (titre de l'ouvrage, page ou lien).
2. Le validateur contrôle schéma, identifiants, bornes plausibles (par exemple, vitesse d'un char entre 5 et 80 km/h, épaisseur de blindage entre 0 et 400 mm) et cohérence croisée (un char ne peut pas utiliser un canon introduit en 1944 dans une unité datée de 1939).
3. Une personne relit les lignes `probable` et `incertain`, ainsi qu'un échantillon de 10 % des lignes `certain`.
4. Les écarts relevés sont consignés dans `docs/historical/errata.md` avec la décision (corrigé ou conservé pour l'équilibrage) ; une donnée volontairement modifiée pour la jouabilité est marquée `gameplay_override: true` et justifiée.

**Pièges.** Sources contradictoires sur les effectifs et les productions (consigner la divergence au lieu de choisir en silence) ; anachronismes d'équipement dans les ordres de bataille ; biais de couverture (trop de détail sur les puissances principales, trop peu sur les secondaires) ; IA qui invente une référence plausible : le validateur de sources vérifie que chaque référence existe dans `docs/historical/bibliographie.md`.

### 14.2 Art 3D

**Direction artistique.** Réaliste stylisé et lisible : un joueur doit reconnaître le rôle d'une unité à distance de zoom tactique. La direction (palette, niveau de détail, usure, ambiance de chaque théâtre) est une décision humaine documentée dans `docs/art/direction.md` avant la production de masse.

**Budgets par catégorie** (mesurés avec les budgets de performance du chapitre 12) :

| Catégorie | Triangles LOD0 | Triangles LOD1 | Triangles LOD2 | Matériaux | Textures |
| --- | --- | --- | --- | --- | --- |
| Soldat | 3 000 à 5 000 | 1 500 | 500 | 1 | 1 atlas 1024 partagé par faction |
| Véhicule léger | 8 000 à 12 000 | 4 000 | 1 200 | 1 à 2 | 1 atlas 2048 |
| Char ou véhicule lourd | 15 000 à 25 000 | 7 000 | 2 000 | 2 | 1 atlas 2048 + 1 de détails |
| Avion | 10 000 à 20 000 | 5 000 | 1 000 | 2 | 1 atlas 2048 |
| Bâtiment | 5 000 à 30 000 | 2 500 | 600 | 2 à 3 | trim sheets partagées |
| Décor (arbre, rocher, mur) | 300 à 3 000 | 150 | billboard | 1 | atlas de décors |

Ces valeurs sont des points de départ ; elles sont fixées définitivement après la mesure de S38.

**Chaîne d'import.**

1. Le modèle arrive dans `art/incoming/<catégorie>/<nom>/` avec une fiche `meta.json` (échelle, points d'attache : canon, tourelle, chenilles, fumée, soutes).
2. Un script d'import Unity (Editor) valide : échelle réelle en mètres, orientation, nombre de triangles, présence des LOD, nombre de matériaux, taille des textures. En cas d'échec, l'import est refusé avec un message exact.
3. Le script génère le prefab, branche les points d'attache sur les composants du chapitre 6 (par exemple l'élément `Turret` pour la rotation de tourelle et `MuzzlePoint` pour les tirs), et les variantes de camouflage.
4. Les camouflages sont des variantes de matériau pilotées par données (teinte, motif, usure) selon la nation, le théâtre et la saison (hiver, désert) ; on n'a pas de modèle par camouflage.
5. Un test automatisé charge chaque prefab dans une scène vide, instancie 50 exemplaires et vérifie le budget de temps de rendu.

**Provenance du contenu 3D.** Trois voies, au choix selon l'équipe et le budget : artistes internes ou freelances ; assets sous licence achetés (marketplace) retravaillés pour cohérence ; génération assistée par IA suivie d'une retouche humaine. Quelle que soit la voie, la cohérence stylistique prime ; la décision se prend par catégorie après le vertical slice, et la provenance de chaque asset est consignée.

**Destruction et états.** Les véhicules et bâtiments ont trois états visuels (intact, endommagé, détruit) ; l'état détruit est un modèle distinct (épave), pas une déformation de maillage, pour rester déterministe côté simulation et léger côté rendu (le terrain déformable est exclu de la 1.0).

### 14.3 Art 2D et interface

| Élément | Format | Règle |
| --- | --- | --- |
| Symboles militaires de la carte stratégique | Vectoriel (SVG converti en sprites) | Style lisible à petite taille, couleurs par bloc, variantes daltoniens |
| Drapeaux et emblèmes | Sprites | Dessinés pour le jeu ; les symboles controversés suivent la règle de 14.6 |
| Portraits de dirigeants et de généraux | Illustrations | Style peint cohérent ; voir la règle sur les personnes réelles en 14.6 |
| Icônes d'unités et de capacités | Atlas de sprites | 64x64 et 128x128, généré d'après le prefab (rendu automatique) pour garantir la cohérence |
| Illustrations d'événements | Images 16:9 | Banque d'images d'époque libres de droits ou illustrations commandées ; légende et source dans `ASSETS.md` |
| Interface | UI Toolkit, thème par variables USS | Tailles de police et contrastes conformes au chapitre 12 (accessibilité) |

### 14.4 Audio

**Catégories et exigences.**

- **Bruitages d'armes.** Une signature sonore par type d'arme et par calibre (fusil, mitrailleuse, canon antichar, obus d'artillerie, bombe). Trois variantes par son pour éviter la répétition, avec modulation légère de hauteur et de volume pilotée par le générateur aléatoire du RENDU (pas celui de la simulation).
- **Ambiances.** Boucles par terrain (forêt, ville, désert, mer) et par intensité de combat (calme, tension, combat), mélangées dynamiquement.
- **Musique.** Une bande adaptative par ère et théâtre en couches (calme, tension, combat) avec fondus enchaînés pilotés par l'état de la bataille ou la situation stratégique ; thèmes de menu et de victoire.
- **Voix.** Répliques courtes d'unités (accusé de réception, contact, perte, retraite) dans la langue de la nation (anglais, allemand, russe, japonais, français, italien et autres selon le périmètre) ; sous-titres localisés ; textes courts pour limiter le coût.
- **Interface.** Clics, alertes stratégiques, notifications d'événements.

**Mixage.** Quatre bus : armes, ambiances, musique, voix, plus interface ; un limiteur global ; le « ducking » (la musique baisse quand une alerte parle). Au plus 48 voix simultanées (chapitre 12) avec priorité par importance : voix > armes proches > armes lointaines > ambiance.

**Provenance.** Enregistrement ou conception sonore interne, bibliothèques sous licence, voix d'acteurs ou voix synthétiques. Pour les voix, la décision acteurs ou synthèse relève du studio et doit respecter la licence du fournisseur et la transparence envers les joueurs ; elle est prise avant S30.

### 14.5 Localisation

- Français et anglais dès la 1.0 ; les autres langues (allemand, espagnol, russe, chinois simplifié, polonais, etc.) sont des options de post-lancement, mais **le pipeline est prêt dès S12** : aucun texte en dur, clés stables, pluriels et genres gérés par le format de table choisi (chapitre 3).
- Un export vers un fichier de traduction (CSV ou XLIFF) et un import contrôlé : le validateur refuse une clé manquante, une variable de substitution cassée ou un texte qui déborde de la zone UI (mesure automatique par rendu de test).
- Les textes générés par Opus sont revus par un locuteur natif avant publication ; les textes historiques (événements, biographies) sont relus pour le ton et l'exactitude.

### 14.6 Licences, droits et conformité

| Sujet | Règle | Responsable |
| --- | --- | --- |
| Assets externes | Toute entrée dans `ASSETS.md` : nom, auteur, source, licence, URL, date d'achat. Refus des licences incompatibles avec une distribution commerciale | Humain |
| Polices | Licence commerciale vérifiée, incluse dans `ASSETS.md` | Humain |
| Musique et sons | Licences d'utilisation dans un jeu commercial ; pas de morceaux d'époque protégés sans accord | Humain |
| Marques et noms d'équipements | Les noms historiques d'armes et de véhicules sont généralement utilisables, mais les marques actuelles (par exemple des fabricants encore existants) demandent un avis juridique | Juriste |
| Personnes réelles | Les dirigeants historiques apparaissent dans les jeux de ce genre ; décision à prendre avec un juriste sur les portraits, les citations et les personnes vivantes (la période 1975-1980 touche des personnes encore en vie) | Juriste |
| Symboles historiques sensibles | Certains symboles sont restreints ou interdits dans certains pays (notamment en Allemagne) ; les éditeurs du genre adaptent les symboles par région ou sur option. Le sujet est à trancher avec un juriste et à confirmer auprès des plateformes avant S33 | Juriste + direction |
| Classification par âge | Visée PEGI et ESRB à planifier tôt : la violence de guerre, les thèmes historiques sensibles et leurs formulations influencent la classe | Direction |
| Représentation de la guerre | Le jeu ne glorifie pas les crimes de guerre : le traitement des atrocités historiques (chapitre 9, S24) reste factuel et sobre ; décision de ton à valider par la direction | Direction |

Ces points sont des points d'attention, pas un avis juridique : ils sont à soumettre à un conseil spécialisé.

### 14.7 Volumes, coûts et planning de production

**Mesure obligatoire pendant le vertical slice (S9 à S17).** Pour chaque catégorie, on chronomètre le temps humain et le coût d'Opus par élément fini (de la demande à la fusion), puis on extrapole. Si la projection dépasse le budget, on coupe ou on mutualise avant la phase 4 plutôt qu'après.

| Phase | Contenu à livrer | Parallélisme conseillé |
| --- | --- | --- |
| 1 (S2-S8) | Une dizaine d'unités de test, deux cartes, sons placeholder | Contenu minimal, générique |
| 2 (S9-S13) | Carte de l'Europe de l'Ouest, une poignée de nations, premiers événements | Un humain valide pendant qu'Opus code |
| 3 (S14-S17) | Les unités et cartes nécessaires aux batailles de démonstration | Idem |
| 4 (S18-S27) | Les systèmes de la grande stratégie remplis nation par nation | Lots de 50 événements par session |
| 5 (S28-S31) | Première ère complète : toutes les nations de l'ère, toutes les unités de 1936-1939 | Production maximale ; priorité aux artistes |
| 6 (S32-S37) | Pacifique, scénarios, voix, musique adaptative | Audio et voix lancés dès S30 |
| 7 (S38-S42) | Polissage, correctifs de contenu, textes finaux, localisation | Gel du contenu à S40 |
| 8 (S43-S46) | Une extension par sprint, préparée pendant le sprint précédent | Données historiques en avance de phase |

**Règle de gel.** Le contenu est gelé à la sortie de S40 : après ce sprint, seuls les correctifs sont acceptés. Ajouter du contenu après le gel déclenche un nouveau cycle de validation et d'équilibrage, ce qui met la date en danger.

**Jalon de contrôle du pipeline.** À la fin de S17, une revue décide : le coût par élément est-il tenable ? Sinon, trois leviers : réduire le volume (moins de nations jouables en profondeur), mutualiser les modèles (variantes de matériaux plutôt que modèles uniques), ou augmenter la part d'assets sous licence. La décision est consignée dans un ADR (chapitre 2).

## 15. Stratégie de test, équilibrage et performance

Ce chapitre dit comment on sait que le jeu marche, qu'il est équilibré et qu'il tient ses budgets. Il compte autant que l'architecture : avec une IA qui écrit la majorité du code, ce sont les tests, les rapports automatiques et les playtests qui font office de revue de code et de contrôle qualité. Les valeurs chiffrées sont des cibles de départ, révisées en S4, S17 et S31.

### 15.1 Pyramide de tests

| Niveau | Ce qu'on vérifie | Outil | Quand | Seuil de passage |
| --- | --- | --- | --- | --- |
| Unitaires | Règles isolées : formules de combat, économie, recherche, ordres | NUnit, projet `.csproj` hors Unity | À chaque commit (`tools/check`) | 100 % verts, moins de 60 s au total |
| Propriétés | Invariants sur des entrées aléatoires : conservation des ressources et de la population, aucune valeur négative, idempotence d'`ApplyReport`, aller-retour de sérialisation | FsCheck | À chaque PR | 1 000 cas par propriété en PR, 100 000 la nuit |
| Golden et replays | Une partie rejouée à partir de la graine et des commandes produit exactement la même chaîne de hashs | Replays de référence versionnés dans `tests/golden/` | À chaque PR | Aucun hash divergent ; une mise à jour de golden exige une justification dans la PR |
| Déterminisme croisé | Même replay sur Windows, Linux, macOS, en Mono et en IL2CPP | Matrice CI | Chaque nuit | Hashs identiques sur toutes les plateformes |
| Intégration | Pont stratégie vers RTS et retour, sauvegarde et chargement, superposition de mods | Tests headless | À chaque PR | Verts, scénarios du pont (S14 à S17) inclus |
| Simulations longues | IA contre IA de 1933 à 1945 avec contrôle des invariants et du temps de calcul | `Tools.Headless simulate` | Chaque nuit, 20 graines | Aucun crash, aucun invariant violé, durée dans le budget |
| Réseau | Verrouillage de pas (lockstep) sous latence, perte et gigue simulées ; injection de désynchronisations | Transport simulé en mémoire | À chaque PR touchant au réseau | Aucune désynchronisation non détectée en 10 000 ticks |
| Fuzz | Chargement de données, de mods et de sauvegardes corrompus | Générateur aléatoire de fichiers | Chaque nuit | Aucun crash, erreurs explicites |
| Interface | Parcours de menus, captures d'écran comparées | Unity Test Framework (mode lecture) | À chaque PR touchant à l'UI | Écart de pixels sous le seuil défini par écran |
| Endurance | Parties de 10 heures de jeu accéléré sans fuite mémoire | Banc d'essai headless et profilage | Chaque semaine | Mémoire stable à ±5 % après 3 h |

**Règles propres au travail avec Opus.**

- **Les tests viennent de la spécification, pas du code.** Pour toute règle de jeu, un ticket écrit d'abord les tests d'acceptation à partir du texte du sprint ; un second ticket écrit l'implémentation. Sinon l'IA écrit des tests qui valident ce que fait son code, même faux.
- **Tests de mutation sur les modules de règles.** Un outil comme Stryker.NET modifie le code (inversion de signe, borne décalée) et vérifie que les tests échouent ; un module de règles sous 70 % de mutants tués est rouvert.
- **Revue humaine ciblée.** Un humain relit les tests des règles critiques : combat, économie, déterminisme, pont, sauvegarde. Le reste passe par la CI.
- **Pas d'allocation dans la boucle chaude.** Un test mesure les octets alloués par tick avec `GC.GetAllocatedBytesForCurrentThread` après échauffement ; le seuil est zéro dans la simulation tactique.
- **Jamais de test dépendant du temps réel ou du hasard non seedé.** L'analyseur d'API interdites (chapitre 3) bloque ces appels ; les tests utilisent des horloges et des graines injectées.

### 15.2 Intégration continue

| Étage | Déclencheur | Contenu | Durée visée |
| --- | --- | --- | --- |
| `tools/check` | Avant chaque commit, en local | Formatage, analyseurs, tests unitaires, validation des données | Moins de 2 min |
| Pull request | Chaque PR | Compilation Unity et .NET, tests unitaires, propriétés, golden, intégration, validation des données, 3 graines de déterminisme | Moins de 15 min |
| Nocturne | Chaque nuit | Déterminisme croisé, simulations longues, fuzz, banc d'essai de performance, dérive de l'auto-résolution | 2 à 4 h |
| Hebdomadaire | Chaque semaine | Calibration complète de l'auto-résolution, endurance, matrice de duels complète, rapport d'équilibrage | 8 à 24 h (machines dédiées, voir les risques du chapitre 17) |
| Release | Chaque jalon et chaque candidat de sortie | Build des plateformes, tests de fumée sur machine propre, vérification des licences (`ASSETS.md`) | 1 à 3 h |

**Règle de blocage.** Une PR qui casse un test ou dépasse un budget de performance de plus de 10 % ne fusionne pas ; un test instable est mis en quarantaine dans les 24 h avec un ticket, jamais ignoré.

### 15.3 Équilibrage

**Principe.** L'équilibrage n'est pas un réglage manuel à l'intuition : c'est une boucle mesurée. Les valeurs de départ sont historiques ; les écarts de jouabilité sont explicites (`gameplay_override`, chapitre 14).

**Boucle.**

1. **Matrice de duels.** `Tools.Headless balance-report` fait s'affronter chaque paire d'unités de coût comparable sur plusieurs cartes types, 500 duels par paire et par carte, et produit une carte thermique des taux de victoire.
2. **Scénarios de compagnie.** Des compagnies complètes (infanterie, appui, blindés) se battent à coût de points égal, nation contre nation et ère par ère.
3. **Simulations de masse stratégiques.** Des parties IA contre IA de 1933 à 1945 mesurent la plausibilité historique et la santé de l'économie.
4. **Playtests humains.** Les sensations (fluidité, lisibilité, frustration) ne se mesurent pas en simulation.
5. **Modification et nouveau rapport.** Une PR d'équilibrage touche une seule famille de paramètres, joint le rapport avant/après et reste réversible.

**Cibles de départ.**

| Mesure | Cible | Remarque |
| --- | --- | --- |
| Duel à coût égal entre unités du même rôle | 45 à 55 % de victoires | Hors différences historiques assumées |
| Duel avec contre naturel (antichar contre char, par exemple) | 60 à 75 % pour le contre | Au-delà de 80 %, le jeu devient un pierre-feuille-ciseaux |
| Durée moyenne d'une bataille tactique | 12 à 25 min | Écart-type limité pour éviter les parties interminables |
| Pertes moyennes du vainqueur | 25 à 60 % des points engagés | Évite les victoires sans coût et les massacres mutuels |
| Taux de victoire de l'attaquant sur un point fortifié, à coût égal | 30 à 45 % | L'attaque doit exiger un avantage ou de la manœuvre |
| Économie des nations contrôlées par l'IA | Production et PIB à ±20 % de la trajectoire historique jusqu'en 1939 | Au-delà, l'ère ressemble à un autre jeu |
| Plausibilité historique des parties IA contre IA | Pologne vaincue en 6 semaines dans plus de 90 % des parties à ère historique stricte ; aucune capitulation avant 1939 hors événement | À préciser scénario par scénario |
| Variété des issues IA contre IA en mode libre | Au moins 4 issues majeures différentes sur 100 parties | Évite une histoire unique rejouée |

**Gel.** À partir de S40, seuls les correctifs d'équilibrage justifiés par des données (rapport ou télémétrie de la bêta) sont acceptés ; chaque changement passe par la CI hebdomadaire.

### 15.4 Performance

Les budgets chiffrés (images par seconde, mémoire, temps de simulation, taille de sauvegarde) sont dans le chapitre 12. Ce qui suit dit comment les mesurer et les faire respecter.

- **Mesure.** Le profileur Unity et le gestionnaire de temps d'image pour le rendu ; le Memory Profiler pour les fuites ; `Tools.Headless bench` pour la simulation seule (nombre de ticks par seconde à effectifs fixés, en tactique et en stratégie).
- **Références.** Un fichier `perf/baseline.json` par plateforme cible contient la médiane glissante de chaque mesure. La CI nocturne compare et échoue au-delà de 10 % de régression.
- **Scénarios de stress.** Bataille à effectif maximal (300 soldats et 40 véhicules, plafond du pont), carte stratégique à vitesse 5 avec tous les pays actifs, 16 joueurs en multijoueur, chargement d'une sauvegarde de fin de partie.
- **Ordre d'optimisation.** Mesurer d'abord, puis agir dans cet ordre : algorithmes et structures (grille spatiale, mise en cache des chemins), allocations, multithreading des systèmes indépendants, enfin le rendu (instanciation GPU, LOD, regroupement de matériaux). Toute optimisation de simulation garde la sortie identique octet pour octet (test golden).
- **Machine de référence.** Une configuration minimale et une recommandée, fixées en S1 et testées chaque semaine sur matériel réel, pas seulement sur la CI.
- **Mode de dégradation.** Quand le temps d'image dépasse le budget, le rendu réduit d'abord les effets (ombres, particules), puis la distance de LOD ; la simulation n'est jamais dégradée.

### 15.5 Playtests

| Phase | Qui | Fréquence | Objet |
| --- | --- | --- | --- |
| 1 à 3 | Équipe et proches | Toutes les 2 semaines | Prise en main, lisibilité, plaisir du combat de base |
| 4 | Équipe, joueurs de stratégie | Chaque sprint | Systèmes, compréhension des infobulles, courbe d'apprentissage |
| 5 (alpha) | 20 à 50 testeurs invités | Chaque sprint | Une partie complète 1936-1945, blocages, équilibre |
| 6 | 50 à 100 testeurs invités (alpha étendue) | Chaque sprint | Multijoueur, mods, scénarios, charge réseau |
| 7 | Bêta fermée (S41), puis candidat à la sortie | Hebdomadaire | Stabilité, performance, finition |

**Outils.** Les replays déterministes servent de caméra : un testeur envoie la graine et les commandes, on rejoue la partie à l'identique. La télémétrie, facultative et anonyme, relève : temps avant la première bataille, abandons par écran, durée de parties, ordres les plus utilisés, causes de défaite. Un formulaire court suit chaque session (clarté, plaisir, frustration, bug).

**Indicateurs de santé.**

- Plus de 80 % des nouveaux testeurs terminent le tutoriel.
- Moins de 10 minutes entre le lancement et la première bataille.
- Moins de 1 plantage par 10 heures de jeu en bêta fermée (critère de M6), moins de 1 par 50 heures au candidat de sortie.

### 15.6 Gestion des défauts

| Gravité | Définition | Délai de correction |
| --- | --- | --- |
| P0 | Plantage, perte de sauvegarde, désynchronisation de partie, corruption de données | Immédiat, bloque tout jalon |
| P1 | Fonction majeure inutilisable, blocage de progression | Sous 1 sprint |
| P2 | Défaut visible ou comportement incorrect avec contournement | Planifié |
| P3 | Défaut mineur ou cosmétique | Si temps disponible |

**Seuils de jalon.** À M4 (alpha) : aucun P0 ouvert, moins de 20 P1. À M5 (fonctionnalités complètes) : aucun P0, moins de 5 P1. À M6 (sortie) : aucun P0 ni P1, moins de 30 P2 connus et documentés.

Les rapports de plantage sont collectés automatiquement (service de diagnostic intégré à Unity ou équivalent) avec la graine, la version, la plateforme et les dernières commandes, pour reproduire chaque cas par replay.

### 15.7 Ce que l'humain contrôle toujours

Aucun rapport automatique ne remplace trois jugements : *est-ce que c'est agréable à jouer*, *est-ce que c'est lisible quand dix choses se passent à l'écran*, *est-ce que c'est crédible historiquement*. Ils sont explicitement planifiés à chaque jalon (démo interne obligatoire, session de 2 heures d'une partie complète) et ne se délèguent pas à l'IA.

## 16. Priorités, coupes et variantes selon la taille d'équipe

La roadmap suppose l'hypothèse du chapitre 1 : **un humain plus Opus 5.5**, budget très serré, PC Windows et Steam. Dans ce cadre, le goulot est ta capacité de validation (design, art, test, intégration), pas la vitesse d'écriture du code. Ce chapitre répond à trois questions : qu'est-ce qui est indispensable, qu'abandonner dans quel ordre si le calendrier glisse, et comment le plan change si l'équipe grandit. Les durées sont des estimations de planification, pas des engagements.

### 16.1 Niveaux de priorité

| Niveau | Fonctionnalités | Pourquoi |
| --- | --- | --- |
| **Indispensable** (sans cela, ce n'est pas le jeu) | Simulation déterministe et sauvegarde ; RTS tactique complet (combat, suppression, blindage, couvert, terrain) ; carte stratégique avec production, recherche, diplomatie et guerre ; pont carte vers RTS et retour ; auto-résolution calibrée ; IA stratégique et tactique de base ; tutoriel et infobulles universelles ; localisation FR/EN | Chacun est une promesse du prompt source ; l'absence de l'un d'eux casse la fusion des deux genres |
| **Important** (dans la 1.0 si le calendrier tient) | Théâtre du Pacifique ; multijoueur jusqu'à 16 joueurs ; mods par couches ; doctrines et espionnage ; économie de guerre complète (rationnement, logistique) ; scénarios historiques multiples ; musique adaptative | Ils font la différence face aux jeux existants, mais le jeu reste cohérent sans l'un d'eux |
| **Souhaitable** (livrable après la 1.0) | Voix complètes en plusieurs langues ; éditeur de scénarios avancé ; mode spectateur ; campagnes narratives ; extensions 1945-1980 (S43 à S46) | Valeur de rétention et de communauté, sans bloquer la sortie |
| **Exclu de la 1.0** | Campagne à 32 joueurs ; déformation du terrain par les cratères ; batailles navales en RTS ; budget réaliste activé par défaut | Décisions de périmètre du chapitre 1, justifiées par le coût et le risque |

### 16.2 Ordre de coupe si le calendrier glisse

Quand l'écart dépasse 20 % à un jalon, on coupe dans cet ordre, du moins coûteux en valeur au plus coûteux. Chaque coupe est consignée dans un ADR (chapitre 2) ; les gains de sprints sont des ordres de grandeur.

| Rang | Coupe | Gain approximatif | Conséquence |
| --- | --- | --- | --- |
| 1 | Extensions 1945-1980 reportées après la sortie (déjà planifiées ainsi) | 4 sprints | Aucun sur la 1.0 |
| 2 | Voix limitées à l'anglais, répliques réduites | 1 à 2 sprints | Moins d'immersion, textes sous-titrés |
| 3 | Musique adaptative remplacée par des boucles par ambiance | 1 sprint | Transitions moins fines |
| 4 | Mods limités aux données (pas d'extension de code) | 1 à 2 sprints | Communauté moins libre, risque de sécurité réduit |
| 5 | Multijoueur reporté après la sortie, jeu solo et IA uniquement | 4 à 6 sprints | Perte d'un argument fort pour le public cible, mais la 1.0 sort plus tôt |
| 6 | Pacifique réduit à un scénario ou reporté | 3 à 4 sprints | Monde 1.0 limité à l'Europe et à l'Afrique du Nord |
| 7 | Doctrines et espionnage simplifiés (une dimension chacun) | 2 à 3 sprints | Moins de profondeur stratégique |
| 8 | Nombre de nations jouables en profondeur ramené de 30 à 15 | 2 à 3 sprints | Les autres restent jouables en mode simplifié |

**Ce qu'on ne coupe jamais** : le déterminisme et les tests (la dette se paie au prix fort), l'auto-résolution calibrée (la promesse centrale), le tutoriel (sans lui, le jeu n'est pas jouable par des non-spécialistes), la sauvegarde.

### 16.3 Variantes selon la taille d'équipe

| Équipe | Rôles | Durée estimée jusqu'à la 1.0 | Ce qui change dans la roadmap |
| --- | --- | --- | --- |
| **1 humain + Opus** (référence) | Toi : direction, intégration, QA, art direction ; prestataires ponctuels pour l'audio, la 3D et la traduction | 19 mois nominal ; prévoir 25 à 30 mois avec l'imprévu | Plan tel quel ; une seule session Opus principale, deux worktrees parallèles au plus ; sprints de 2 semaines ; contenu historique produit par lots validés |
| **2 personnes** (toi + un artiste technique ou un game designer) | L'un dirige et intègre, l'autre prend le contenu : art, équilibrage, données historiques | 15 à 18 mois | Le pipeline de contenu (chapitre 14) tourne en parallèle du code dès S9 ; l'équilibrage se fait en continu plutôt qu'en fin de phase ; moins de risque sur les phases 5 et 7 |
| **3 à 5 personnes** (programmeur, deux artistes, designer, audio) | Un humain par domaine ; chaque développeur pilote ses propres sessions Opus | 12 à 15 mois | Phases 4 et 5 découpées par domaine (économie, politique, militaire) avec propriétaires distincts ; revue de code croisée ; une personne dédiée à la CI et aux outils ; multijoueur et mods commencent plus tôt (dès S24) |

Trois mises en garde sur l'agrandissement :

- Le gain n'est pas linéaire : à partir de trois personnes, la coordination (revues, conflits de fusion, décisions de design) consomme une part croissante du temps. La règle du chapitre 2 (tickets petits, un propriétaire par module, specs en dehors des sessions) devient obligatoire.
- Les budgets d'abonnement et d'infrastructure augmentent avec le nombre de sessions Opus actives ; la calibration de masse (chapitre 8) a besoin de machines dédiées quelle que soit la taille d'équipe.
- Un artiste ou un designer embauché trop tôt (avant S9) n'a pas de pipeline où travailler ; le bon moment est quand les formats de données sont stables (fin de S13).

### 16.4 Points de décision go / no-go

Trois revues formelles, où la décision est de continuer, réduire ou arrêter. Chacune s'appuie sur des preuves mesurées, pas sur l'enthousiasme.

| Revue | Moment | Questions | Critère de réussite |
| --- | --- | --- | --- |
| **Le combat est-il amusant ?** | Fin de la phase 1 (S8) | Dix testeurs jouent trois batailles ; le combat à base de suppression est-il lisible et plaisant ? | Au moins 7 sur 10 veulent rejouer ; les retours négatifs ne concernent pas la lisibilité fondamentale |
| **La fusion fonctionne-t-elle ?** | Fin de la phase 3 (S17) | Le va-et-vient carte / bataille est-il fluide ? L'auto-résolution est-elle crédible ? Le coût du contenu est-il tenable (14.7) ? | Parties de démonstration terminées sans bloquer ; auto-résolution conforme aux seuils du chapitre 8 ; coût par élément de contenu dans le budget |
| **Le jeu est-il complet ?** | Fin de la phase 5 (S31, alpha) | Une partie 1936-1945 se termine-t-elle sans blocage ? Les systèmes se comprennent-ils sans aide ? | Moins de 20 P1, 80 % de réussite du tutoriel, une partie complète en moins de 15 h de jeu |

Si une revue échoue, la réponse par défaut est de réduire le périmètre selon 16.2 et de répéter la revue deux sprints plus tard ; un second échec déclenche une décision de fond (recentrer sur le RTS ou sur la stratégie seule, ou arrêter).

### 16.5 Charge humaine par sprint (équipe d'une personne)

Temps de validation estimé par sprint de deux semaines, hors temps de travail d'Opus :

| Activité | Heures |
| --- | --- |
| Rédaction ou relecture des spécifications de sprint et des tickets | 4 à 6 |
| Revue des changements et des rapports de tests | 6 à 8 |
| Playtest de la démo du sprint et notes | 4 à 6 |
| Validation de contenu (données, art, audio) | 4 à 8 |
| Coordination (prestataires, communauté, administration) | 2 à 4 |
| **Total** | **20 à 32 h** |

Au-delà de 30 h par sprint, la qualité de validation baisse ; la mesure est à suivre dans `HANDOFF.md` (annexe). Un sprint où la validation dépasse le budget devient un sprint de stabilisation, sans nouvelle fonctionnalité.

## 17. Risques et mitigations

Le registre ci-dessous est un document vivant (`docs/risques.md`) : il est relu à chaque fin de sprint (10 minutes) et réévalué à chaque jalon. P est la probabilité (F faible, M moyenne, E élevée), I l'impact (F, M, E). Un risque dont la probabilité et l'impact sont tous deux élevés a un propriétaire nommé et une action planifiée dans un sprint, pas seulement une note.

### 17.1 Périmètre et produit

| ID | Risque | P / I | Mitigation préventive | Signal d'alerte et plan B |
| --- | --- | --- | --- | --- |
| R1 | **Dérive du périmètre** : la liste des systèmes du prompt source est immense, chaque idée s'ajoute sans rien retirer | E / E | Périmètre figé par chapitre 1 et 16.1 ; toute nouvelle fonction exige de retirer une équivalente ou de passer par un ADR ; « boîte à idées » post-1.0 | Plus de 20 % de retard cumulé à un jalon : appliquer l'ordre de coupe 16.2 sans débat |
| R2 | **Trop de systèmes, joueur perdu** : la grande stratégie en rajoute sans cesse, la courbe d'apprentissage devient un mur | M / E | Infobulles universelles (`ExplainedValue`), automatisation par défaut des systèmes secondaires, niveaux de complexité, tutoriel progressif ; playtests de nouveaux joueurs dès la phase 4 | Moins de 80 % de réussite du tutoriel : réduire les systèmes visibles au départ, retarder leur déblocage |
| R3 | **Le combat n'est pas amusant** : suppression et blindage trop opaques ou trop lents | M / E | Revue go / no-go de la phase 1 (16.4) ; retours visuels clairs ; réglages en données, itérations courtes | Moins de 7 testeurs sur 10 qui veulent rejouer : retravailler la lisibilité avant d'aller plus loin |
| R4 | **Équilibrage fragile** : un contre domine, ou une nation est injouable | E / M | Matrices de duels et simulations de masse (chapitre 15), correction par données ; un seul paramètre modifié par PR | Déséquilibre supérieur à 80 % dans la matrice : rapport et correction avant fusion |
| R5 | **Marché saturé et visibilité** : le public de la grande stratégie est déjà pris par de gros jeux installés | E / M | Différenciation claire (la fusion avec le RTS tactique) ; page Steam et bande-annonce à l'alpha ; liste de souhaits et démo avant la sortie ; communauté dès la phase 5 | Moins de souhaits que prévu à la bêta : réduire le budget marketing, viser une sortie en accès anticipé |

### 17.2 Technique

| ID | Risque | P / I | Mitigation préventive | Signal d'alerte et plan B |
| --- | --- | --- | --- | --- |
| R6 | **Déterminisme cassé** : un flottant, un tri instable, un hash de chaîne ou un appel d'API non déterministe désynchronise tout | M / E | `Fix` en virgule fixe, générateur PCG32 nommé par flux, analyseur d'API interdites, hashs d'état tous les 100 ticks, matrice de déterminisme croisé en CI nocturne | Un golden diverge sans raison : arrêter toute fusion, réduire la divergence par dichotomie de commits, corriger avant tout |
| R7 | **Dette de code généré par l'IA** : cohérence qui se perd, modules qui se dépassent, tests miroirs | E / E | `CLAUDE.md` court et strict, ADR, tickets de 300 à 800 lignes sur 6 fichiers au plus, tests écrits depuis la spécification, tests de mutation sur les règles, `HANDOFF.md` | Hausse des régressions ou du temps de revue : sprint de stabilisation et refactoring planifiés (un sprint sur six) |
| R8 | **Perte de contexte d'Opus** sur une grosse base de code : réponses incohérentes avec l'architecture | E / M | Fichiers de référence courts par module, index d'API généré automatiquement, une session par ticket, consigne standard (annexe) | Le même défaut réapparaît dans plus de deux tickets : écrire une règle dans `CLAUDE.md` et un test qui l'impose |
| R9 | **Coût de calcul de l'auto-résolution** : la calibration exige de 250 à 550 heures-cœur | M / M | Simulations sélectionnées, optimisation de la boucle RTS headless, mutualisation sur machines louées à la demande, recalibrage partiel à chaque changement | Coût mensuel au-dessus du budget : réduire de 20 à 12 scénarios, ou calibrer par théâtre seulement |
| R10 | **Performance** : carte stratégique avec plusieurs milliers de provinces et RTS avec 300 soldats plus l'IA | E / E | Budgets du chapitre 12 mesurés dès S2, grille spatiale, chemins mis en cache, calculs en tâches parallèles, rendu instancié, CI nocturne de régression | Les 60 images par seconde ne tiennent plus sur la machine recommandée : réduire le plafond d'effectifs et le détail des LOD |
| R11 | **Multijoueur** : désynchronisations, joueur lent qui bloque les autres, triche par lecture de la mémoire (inhérente au lockstep) | E / M | Délai d'entrée adaptatif, hash toutes les 20 ticks, décharge de désynchronisation, `FastForwardResolver` pour les batailles trop longues ; avertissement honnête sur la triche | Parties classées abandonnées : multijoueur coopératif et entre amis seulement |
| R12 | **Sauvegardes** : chaque changement de schéma casse les anciennes ; perte de progression | M / M | Versions de schéma, migrateurs testés sur golden de chaque version ; sauvegarde atomique avec copie de secours | Une migration échoue sur un golden : bloquer la fusion |
| R13 | **Mods avec code** : exécution de code arbitraire chez le joueur | M / E | Mods limités aux données et à un DSL à condition et effets (pas de code natif) ; validation stricte ; sandbox si un script est un jour admis | Un signalement de sécurité : retirer le mod du catalogue, correctif sous 48 h |

### 17.3 Contenu, droits et conformité

| ID | Risque | P / I | Mitigation préventive | Signal d'alerte et plan B |
| --- | --- | --- | --- | --- |
| R14 | **Volume de contenu historique** : plusieurs milliers d'événements, des centaines d'unités, trop de temps de relecture | E / E | Pipeline du chapitre 14, lots validés, `certain` / `probable` / `incertain`, mesure du coût par élément avant la phase 4 | Coût par élément au-dessus du budget à la revue de S17 : réduire le nombre de nations en profondeur |
| R15 | **Erreurs historiques et hallucinations** : dates, effectifs ou références inventés par l'IA | E / M | Champ `sources` obligatoire, validateur de bibliographie, échantillon de 10 % relu, errata publiés | Un lot contient plus de 5 % d'erreurs : arrêter la génération, revérifier tout le lot |
| R16 | **Cohérence artistique** : modèles issus de sources différentes, style hétéroclite, qualité basse avec budget serré | E / M | Direction artistique écrite avant la production, budgets de triangles, import validé, rendu d'icônes automatisé, un seul style de textures | Les captures d'écran du jeu paraissent disparates en revue : passe d'unification des matériaux et de l'éclairage |
| R17 | **Licences et droits** : assets sans licence claire, marques actuelles, personnes réelles, musique | M / E | `ASSETS.md` obligatoire, refus d'une entrée sans licence, avis juridique avant la phase 6 (14.6) | Un asset douteux apparaît : le retirer immédiatement, le remplacer, le consigner |
| R18 | **Symboles sensibles et classification par âge** : refus ou restriction d'une plateforme ou d'un pays | M / E | Système de variantes de symboles par région ou option, vérification des règles des plateformes avant S33, ton sobre (14.6) | Un refus de plateforme : variante de symboles appliquée dans les territoires concernés |

### 17.4 Équipe, outils et dépendances

| ID | Risque | P / I | Mitigation préventive | Signal d'alerte et plan B |
| --- | --- | --- | --- | --- |
| R19 | **Épuisement ou abandon** : un projet de ce volume demande des années de travail en solo | E / E | Sprints de 2 semaines avec une démo, 20 à 32 h de validation par sprint (16.5), jalons visibles, une semaine de pause par trimestre ; ne jamais avoir plus de deux chantiers ouverts | Trois sprints de suite sans démo : réduire le périmètre ou chercher un second humain (16.3) |
| R20 | **Dépendance aux modèles d'IA et aux abonnements** : changement de modèle, de prix, de limites d'usage | M / M | `CLAUDE.md`, specs et ADR portables et indépendants du modèle ; tests qui garantissent la qualité quel que soit l'auteur du code | Le modèle change de comportement : réévaluer sur un ticket pilote avant de reprendre le rythme normal |
| R21 | **Dépendance à Unity** : changement de licence, de tarifs ou de version majeure | M / M | Version LTS figée, simulation en C# pur sans UnityEngine (la migration d'un moteur ne touche que la présentation), assets dans des formats ouverts | Annonce d'un changement de licence défavorable : mesurer le coût d'un portage de la couche de présentation, décision en ADR |
| R22 | **Perte de données** : disque, compte, dépôt | F / E | Dépôt distant privé, sauvegarde nocturne des assets (ils pèsent lourd), builds reproductibles, secrets hors dépôt | Une sauvegarde est restaurée en test chaque trimestre |
| R23 | **Prestataires** : retards, qualité variable, litiges de droits | M / M | Cahiers des charges avec critères d'acceptation, livraisons par étapes, cession de droits écrite, un prestataire de secours par domaine | Une livraison manquante : réattribuer et ajuster le planning de la phase |

### 17.5 Les cinq risques à surveiller en priorité

1. **R1, dérive du périmètre.** C'est le risque le plus probable et le plus coûteux ; il se traite par discipline, pas par technique.
2. **R7, dette de code généré par l'IA.** La méthode du chapitre 2 existe pour lui.
3. **R14, volume de contenu.** Se mesure au vertical slice, dès S17.
4. **R19, épuisement.** Se traite par le rythme et la visibilité des progrès.
5. **R6, déterminisme.** Si ce socle casse, tout le reste (multijoueur, replays, calibration, tests) est compromis.

**Revue.** Les cinq risques sont relus à chaque jalon avec une question simple : *la mitigation est-elle en place, et le signal d'alerte est-il au vert ?* Les risques qui passent à P=E et I=E sans mitigation active bloquent le passage au sprint suivant.

## 18. Annexes

Ces annexes sont des modèles prêts à copier dans le dépôt (`docs/modeles/`) : ils donnent à Opus un cadre identique à chaque session, ce qui réduit les dérives (chapitre 2). Les exemples chiffrés sont illustratifs : les vraies valeurs viennent des données historiques validées (chapitre 14).

### Annexe A : modèle de ticket

```text
# T-Sxx-nn : Titre court
Objectif : une phrase, observable en jeu ou par un test.
Lire d'abord : docs/sprints/Sxx.md, docs/adr/00NN-xxx.md, sim/Chemin/Fichier.cs
               (6 fichiers au plus)
Périmètre : fichiers à créer ou modifier (6 au plus) ; fichiers interdits.
Spécification : règles, formules, formats de données, cas limites.
Tests d'acceptation (écrits AVANT le code) :
  1. ...
  2. ...
Contraintes : déterminisme (Fix, PCG32 nommé, aucune API interdite),
              zéro allocation dans la boucle chaude, valeurs de jeu dans data/.
Hors périmètre : ce qu'on ne fait pas ici.
Taille : S (moins de 300 lignes) ou M (300 à 800). Au-delà, découper.
Définition de terminé : annexe D.
```

### Annexe B : consigne type pour une session Opus

```text
Tu développes un jeu de grande stratégie et de RTS tactique (1933-1980).
Unity 6 pour la présentation, simulation en C# pur et déterministe.

1. Lis CLAUDE.md, HANDOFF.md, docs/sprints/Sxx.md puis le ticket T-Sxx-nn.
   Avant tout code, résume le plan en 5 lignes.
2. Écris d'abord les tests d'acceptation du ticket. Vérifie qu'ils échouent
   pour la bonne raison.
3. Implémente le minimum qui les fait passer, dans le périmètre indiqué.
4. Lance tools/check (formatage, analyseurs, tests, validation des données).
   Corrige jusqu'au vert.
5. Si une règle est ambiguë : choisis l'option la plus simple, note-la dans
   HANDOFF.md sous « Décisions à valider », ne bloque pas.
6. Aucune valeur de jeu dans le code : tout va dans data/.
7. Termine en mettant à jour HANDOFF.md (fait, reste à faire, pièges) et
   résume en 10 lignes au plus.

Interdit dans sim/ : float, double, System.Random, DateTime.Now, Guid.NewGuid,
string.GetHashCode, tout accès à UnityEngine, itération sur un dictionnaire
non trié.
Ne modifie jamais un golden sans l'expliquer dans la PR.
```

### Annexe C : modèle de `HANDOFF.md`

```text
# HANDOFF : état au <date>, sprint Sxx

## Fait
- T-Sxx-01 (PR #n) : ...

## En cours
- Branche, état, prochaine action précise.

## Décisions à valider par l'humain
- Question, option choisie, alternative, conséquence.

## Pièges rencontrés et règles ajoutées à CLAUDE.md
- ...

## Dette connue
- Description, ticket créé (oui / non).

## Mesures
- Durée de tools/check, ticks par seconde (tactique, stratégie), mémoire.

## Prochain ticket recommandé
- T-Sxx-nn et pourquoi.
```

### Annexe D : définition de terminé

Un ticket est terminé quand **toutes** les cases sont cochées :

- Les tests d'acceptation passent, et ils ont été écrits depuis la spécification.
- `tools/check` est vert (formatage, analyseurs, tests, données).
- Aucune API interdite, aucun avertissement du compilateur nouveau.
- Les golden n'ont pas changé, ou le changement est expliqué dans la PR.
- Les valeurs de jeu sont dans `data/` avec leur schéma et leur source.
- Le texte visible est localisé (clés, aucun texte en dur).
- Les budgets de performance du chapitre 12 sont respectés sur le banc d'essai.
- Les infobulles `ExplainedValue` détaillent chaque chiffre affiché.
- La documentation du module et `HANDOFF.md` sont à jour.
- Pour une fonction visible : une démo de moins de 3 minutes l'illustre.

Un **sprint** est terminé quand ses tickets le sont, que la démo du sprint a été jouée par un humain et que les risques ont été relus (chapitre 17).

### Annexe E : squelette de `CLAUDE.md` (200 lignes au plus)

```text
# Projet : jeu de grande stratégie et RTS tactique 1933-1980

## Vision en 5 lignes
## Architecture (assemblies, flux de données) : voir docs/design/architecture.md
## Commandes
- tools/check : vérification complète avant commit
- dotnet test : tests de la simulation
- Tools.Headless simulate | calibrate | validate-data | bake-map | replay | hash | bench

## Règles non négociables
1. La simulation n'utilise ni float ni double : Fix (Q32.32).
2. Un flux aléatoire nommé par système (PCG32), jamais System.Random.
3. Itération en ordre stable (tableaux triés), jamais sur un dictionnaire.
4. Une commande est horodatée par tick ; replay = graine + commandes.
5. Aucune valeur de jeu dans le code : données JSON validées par schéma.
6. Chaque chiffre affiché a un ExplainedValue.
7. Zéro allocation dans la boucle chaude.

## Conventions
- Noms : fichiers, espaces de noms, identifiants de données (snake_case).
- Un ticket = une branche = une PR de 800 lignes au plus.

## Pièges connus (ajoutés au fil des sprints)
- ...

## Où chercher
- Specs : docs/sprints/ ; décisions : docs/adr/ ; état : HANDOFF.md
```

### Annexe F : exemples du contrat du pont (chapitre 8)

Exemple réduit d'un `BattleContext` : une rencontre entre un bataillon d'infanterie appuyé par des blindés et un bataillon adverse en défense. Les champs sont ceux du chapitre 8 ; les valeurs sont illustratives.

```json
{
  "schema_version": 3,
  "seed": 918273645,
  "region": {
    "id": "reg_ardennes_bastogne",
    "terrain": "forest_hills",
    "weather": "snow",
    "season": "winter",
    "hour": 7,
    "infrastructure": { "roads": 2, "rail": 1 },
    "fort_level": 0
  },
  "scale": { "men_per_soldier": 10, "real_vehicles_per_rts_vehicle": 3, "soldier_cap": 300, "vehicle_cap": 40 },
  "sides": [
    {
      "nation": "usa",
      "role": "defender",
      "general": "char_mcauliffe",
      "doctrine": "doc_us_combined_arms",
      "technologies": ["tech_m1_garand", "tech_m4_sherman"],
      "units": [
        {
          "uid": 4021117,
          "template": "bn_infantry_us_1944",
          "men": 640,
          "equipment": { "m1_garand": 520, "bar": 54, "bazooka": 18 },
          "training": 0.7,
          "veterancy": 1,
          "morale": 0.82,
          "supply": { "ammo": 0.9, "fuel": 0.6, "food": 0.8 }
        }
      ],
      "support": ["arty_105mm_battery"],
      "objectives": ["hold_crossroads"]
    },
    {
      "nation": "ger",
      "role": "attacker",
      "units": [ { "uid": 7790342, "template": "bn_panzergrenadier_ger_1944", "men": 710 } ],
      "objectives": ["take_crossroads"]
    }
  ]
}
```

Exemple réduit d'un `BattleReport` en retour, que l'application transactionnelle et idempotente (`ApplyReport`) traduit en pertes et en effets sur la carte :

```json
{
  "schema_version": 3,
  "context_hash": "9c1f0a47be22d3a1",
  "duration_seconds": 1260,
  "winner": "usa",
  "units": [
    {
      "uid": 4021117,
      "killed": 38,
      "wounded": 61,
      "captured": 4,
      "missing": 7,
      "equipment_lost": { "m1_garand": 41, "bazooka": 3 },
      "ammo_used": 0.35,
      "fuel_used": 0.05,
      "veterancy_gain": 0.4
    }
  ],
  "terrain": { "controlled": ["sector_crossroads"], "destroyed": ["bridge_01"] },
  "prisoners": { "ger": 63 },
  "civilians": { "casualties": 5, "displaced": 120 },
  "intel": ["identified_unit:ger:7790342"],
  "narrative": ["t=120:contact", "t=640:bridge_destroyed", "t=1260:objective_held"]
}
```

**Règles de lecture.** Les pertes du rapport sont des effectifs réels, convertis à partir des pertes RTS par l'arrondi stochastique avec reste persistant par unité (chapitre 8). Un rapport appliqué deux fois ne change rien (idempotence par `context_hash`). Un rapport dont le hash ne correspond à aucun contexte en attente est rejeté.

### Annexe G : organisation d'une division et traduction en RTS

Exemple au ratio par défaut (1 soldat RTS pour 10 hommes). Les effectifs sont ceux d'une division d'infanterie type de 1940 et servent d'ordre de grandeur ; les tableaux d'effectifs réels dépendent de la nation et de l'année (données du chapitre 14).

| Échelon | Effectif réel approximatif | Soldats RTS au ratio 1:10 | Remarque |
| --- | --- | --- | --- |
| Groupe de combat (escouade réelle) | 8 à 12 | 1 | Alloué par la méthode du plus fort reste avec reste conservé |
| Peloton | 30 à 45 | 3 à 5 | Une escouade RTS |
| Compagnie | 120 à 200 | 12 à 20 | 3 à 4 escouades RTS plus un appui |
| Bataillon | 600 à 900 | 60 à 90 | Unité de base du pont |
| Régiment | 2 000 à 3 000 | 200 à 300 | Atteint déjà le plafond de 300 |
| Division | 10 000 à 16 000 | 1 000 à 1 600 | Seule la fraction au contact entre en bataille ; au-delà du plafond, le ratio s'adapte |

**Conséquence de conception.** Une bataille engage au plus un régiment renforcé à l'échelle par défaut ; une division entière en contact passe à un ratio de 1 pour 40 ou 50 hommes, affiché au joueur, ou se résout en plusieurs batailles de secteur. Le choix est documenté dans l'ADR du pont.

### Annexe H : exemple de données d'unité et d'arme

Exemple de fichier `data/base/units/us_m4_sherman.json`. Toutes les valeurs ci-dessous sont **illustratives** : elles servent à montrer la forme des données et doivent être remplacées par des valeurs sourcées avant tout équilibrage.

```json
{
  "id": "us_m4_sherman",
  "category": "medium_tank",
  "introduced": "1942-10",
  "crew": { "commander": 1, "gunner": 1, "loader": 1, "driver": 1, "assistant_driver": 1 },
  "mobility": { "max_speed_kmh": 38, "fuel_l": 662, "ground_pressure": 0.9 },
  "armor_mm": {
    "hull_front": { "thickness": 51, "angle_deg": 56 },
    "hull_side":  { "thickness": 38, "angle_deg": 0 },
    "turret_front": { "thickness": 76, "angle_deg": 0 }
  },
  "weapons": [
    { "ref": "gun_75mm_m3", "ammo": 90, "mount": "turret" },
    { "ref": "mg_browning_m1919", "ammo": 4750, "mount": "coaxial" }
  ],
  "cost": { "command_points": 22, "manpower": 5, "fuel_per_min": 4 },
  "model": "prefab_us_m4_sherman",
  "sources": ["bib_ref_012"],
  "certainty": "probable"
}
```

Exemple d'arme avec courbe de pénétration en fonction de la distance, qui alimente la formule du chapitre 6 (`T_eff = t / cos(θ)` puis `m = P(d) × U / (T_eff × K_mat)`) :

```json
{
  "id": "gun_75mm_m3",
  "caliber_mm": 75,
  "rate_of_fire_rpm": 20,
  "muzzle_velocity_ms": 619,
  "dispersion_mrad": 2.0,
  "ammo_types": [
    { "id": "ap", "penetration_mm_by_range_m": [[100, 80], [500, 72], [1000, 63]], "explosive_kg": 0.0 },
    { "id": "he", "blast_radius_m": 8, "suppression": 0.6 }
  ],
  "sources": ["bib_ref_031"],
  "certainty": "incertain"
}
```

### Annexe I : exemple d'événement avec le DSL conditions et effets

Exécuté par le moteur d'événements du chapitre 9. Les conditions utilisent `all`, `any`, `not` ; les effets sont des opérations de données listées dans un catalogue fermé (pas de code arbitraire).

```json
{
  "id": "evt_oil_embargo_warning",
  "trigger": {
    "all": [
      { "date_after": "1940-06-01" },
      { "country_at_war": "jpn" },
      { "not": { "has_flag": { "country": "usa", "flag": "oil_embargo_announced" } } },
      { "any": [
        { "stat_below": { "country": "jpn", "stat": "oil_stock_days", "value": 90 } },
        { "world_tension_above": 40 }
      ] }
    ]
  },
  "title_key": "evt.oil_embargo_warning.title",
  "description_key": "evt.oil_embargo_warning.desc",
  "options": [
    {
      "id": "accept",
      "label_key": "evt.oil_embargo_warning.opt_accept",
      "then": [
        { "add_stat": { "country": "jpn", "stat": "stability", "value": -5 } },
        { "set_flag": { "country": "usa", "flag": "oil_embargo_announced" } }
      ]
    },
    {
      "id": "escalate",
      "label_key": "evt.oil_embargo_warning.opt_escalate",
      "then": [
        { "add_stat": { "world": true, "stat": "tension", "value": 10 } },
        { "unlock_decision": "dec_jpn_southern_resource_area" }
      ]
    }
  ],
  "sources": ["bib_ref_077"],
  "certainty": "probable"
}
```

### Annexe J : glossaire

| Terme | Définition |
| --- | --- |
| **ADR** | Architecture Decision Record : note courte datant et justifiant une décision technique |
| **Auto-résolution** | Calcul stochastique d'une bataille sans la jouer en RTS, calibré sur des simulations RTS de masse |
| **BattleContext, BattleReport** | Contrats de données du pont entre la carte stratégique et le RTS |
| **Fix** | Nombre en virgule fixe Q32.32 de la simulation, qui remplace float et double |
| **ExplainedValue** | Valeur accompagnée de la liste de ses contributeurs, source des infobulles universelles |
| **Golden** | Rejeu de référence dont la chaîne de hashs est versionnée pour détecter toute régression de simulation |
| **Lockstep** | Modèle réseau où chaque pair exécute la même simulation déterministe à partir des mêmes commandes |
| **PCG32** | Générateur pseudo-aléatoire déterministe utilisé en flux nommés |
| **PP** | Points de production, unité de la capacité industrielle par jour |
| **Plafond du pont** | Nombre maximal de soldats et de véhicules RTS par bataille (300 et 40 par défaut) |
| **Suppression** | État de contrainte d'une unité sous le feu qui réduit sa précision et sa mobilité avant la perte de moral |
| **Vertical slice** | Tranche verticale du jeu produite avec le pipeline complet pour mesurer qualité et coût avant le volume |

### Annexe K : liste de contrôle de sortie (jalon M6)

**Technique.**

- Tous les tests, golden et simulations nocturnes sont verts sur les trois derniers candidats de sortie.
- Aucun P0 ni P1 ouvert ; les P2 restants sont documentés.
- Budgets de performance tenus sur la machine minimale et la machine recommandée.
- Aucune fuite mémoire sur 3 h de jeu accéléré.
- Sauvegardes migrées depuis toutes les versions de l'alpha et de la bêta.

**Contenu.**

- Gel du contenu appliqué ; errata historiques triés ; moins de 15 % de valeurs `incertain` dans les catégories d'équilibrage.
- Traductions FR et EN complètes et relues.
- `ASSETS.md` complet ; licences vérifiées ; avis juridique sur les points du 14.6 rendu.

**Publication.**

- Page Steam, capture d'écran, bande-annonce, descriptif, configuration requise.
- Classification PEGI / ESRB déposée et obtenue.
- Succès, sauvegarde cloud, support de la manette si prévu, builds sur la branche de sortie.
- Plan de support : canal de retours, correctifs sous 48 h pour les P0, calendrier des deux premiers mois et des extensions 1945-1980.
- Sauvegarde du projet, des assets et des builds archivés hors site.
