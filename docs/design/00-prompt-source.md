# Prompt de conception : Grand Strategy + RTS tactique (1933-1980)

Dec 1, 2026 · @Matteo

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

## 2. Boucle de jeu : carte stratégique ↔ bataille RTS

Le jeu alterne deux modes qui s'alimentent l'un l'autre. Décris-moi chaque étape en détail dans le document de design.

1. **Carte stratégique (temps réel avec pause active, vitesses 1 à 5).** Je gère mon pays : politique, usines, recherche, manpower, diplomatie, ordres aux armées, aviation, marine.
2. **Contact.** Quand deux forces se rencontrent dans une région, le jeu crée un *engagement* : relief réel de la région, météo et saison, heure, fortifications, état du ravitaillement, appuis aérien/naval/artillerie disponibles, objectifs.
3. **Trois façons de le résoudre**, au choix du joueur :
   - **Jouer** la bataille en RTS tactique, en contrôle total.
   - **Superviser** : le RTS se lance avec un commandant IA ; je donne seulement des ordres généraux (attaquer, tenir, retraiter) et je peux prendre la main sur un secteur à tout moment.
   - **Auto-résoudre** : résultat instantané avec bilan détaillé des pertes, du matériel détruit et du moral.
4. **Retour.** Le résultat remonte sur la carte : pertes humaines et matérielles, vétérance gagnée, contrôle du terrain, prisonniers, butin, moral national, expérience des généraux, informations de reconnaissance.

### Règles pour que le gameplay reste agréable

- **Filtre d'importance.** Chaque engagement reçoit un score (prise d'une capitale, encerclement, débarquement, percée, usage d'une arme nucléaire tactique). Je règle le seuil à partir duquel le jeu me propose de jouer ; tout le reste est auto-résolu par défaut.
- **Temps suspendu.** En solo, la carte est en pause pendant un combat RTS, puis l'horloge avance de la durée correspondante (par exemple 6 à 24 heures).
- **Échelle contrôlée.** Un engagement RTS représente quelques bataillons à un régiment par camp (environ 100 à 300 fantassins et 10 à 40 véhicules), jamais une armée entière ; les grandes offensives se découpent en plusieurs engagements successifs.
- **Persistance totale.** Chaque unité garde son vétérance, ses pertes, son équipement et ses munitions entre la carte et le RTS.
- **Auto-résolution crédible.** Elle utilise les mêmes statistiques que le RTS (blindage, pénétration, suppression, terrain), de sorte que jouer ou ne pas jouer reste un choix de confort et non un avantage caché. Un joueur habile peut faire mieux que l'auto-résolution, mais jamais d'une manière qui rende l'auto-résolution injouable.
- **Multijoueur.** Les joueurs engagés dans une bataille la jouent en RTS (PvP ou coop) pendant que les autres attendent un temps limité configurable ; à l'expiration, l'auto-résolution prend le relais.

## 3. Couche grand strategy : gouverner une nation

Inspire-toi de Hearts of Iron IV pour la structure, en simplifiant ce que les joueurs trouvent pénible. Pour chaque système ci-dessous, donne-moi : le but, les variables, l'interface, ce que l'IA automatise, et le lien avec le RTS.

### 3.1 Nation, départ et carte

- Toutes les nations existantes en 1933 sont jouables, des grandes puissances aux petits pays, avec des scénarios de départ aux grandes dates de la période (liste au chapitre 7).
- La carte est divisée en régions groupées en états (comme dans HOI4) : relief, climat, saison, infrastructure, ville, fortifications, ressources. Les régions servent aussi de **générateur de cartes RTS**.
- Modes de jeu : historique guidé, bac à sable libre, Ironman (une seule sauvegarde), multijoueur jusqu'à 32 joueurs.

### 3.2 Politique intérieure

- **Idéologies et partis** : démocratie, fascisme, communisme, autocratie/monarchie, non-alignés et mouvements nationalistes du tiers-monde après 1945. Chaque parti a une popularité qui évolue selon les événements.
- **Stabilité, soutien à la guerre, lassitude de guerre** : trois jauges qui modifient production, recrutement et moral des troupes dans le RTS.
- **Lois** : mobilisation économique, conscription, commerce, économie de guerre, régime d'occupation, censure.
- **Cabinet** : chef d'État, ministres (industrie, armée, marine, aérien, recherche, renseignement) et conseillers avec des traits, qui changent de poste ou de camp selon la politique.
- **Arbre de focus national** (inspiré de HOI4) : chaque nation a un arbre de décisions spécifique avec des embranchements historiques et alternatifs. Un focus prend du temps, coûte des ressources et peut débloquer événements, décisions, unités ou doctrines.
- **Événements** : coups d'État, guerres civiles (Espagne 1936, Chine, Grèce 1946), révolutions, crises économiques, scissions de partis, scandales.
- **Renseignement** : réseaux d'agents, espionnage, sabotage, décodage, désinformation, contre-espionnage, opérations secrètes.

### 3.3 Diplomatie et blocs

- Alliances et blocs (Axe, Alliés, Komintern, puis OTAN, Pacte de Varsovie, non-alignés), garanties d'indépendance, traités, embargos, accords commerciaux, prêt-bail, volontaires envoyés à l'étranger.
- **Casus belli et tension mondiale** : la tension globale débloque ou verrouille des options diplomatiques et des événements.
- **Guerres par procuration** : envoyer conseillers, équipement et volontaires dans un conflit étranger (Espagne, Corée, Vietnam, Angola) sans déclarer la guerre.
- **Institutions** : Société des Nations, puis ONU et Conseil de sécurité avec droit de veto.
- **Crises à escalade** (Berlin 1948, Suez 1956, Cuba 1962) : une mini-séquence de décisions où chaque camp peut reculer, négocier ou escalader jusqu'à la dissuasion nucléaire.
- **Décolonisation** : les colonies ont leur propre loyauté et leurs mouvements d'indépendance, avec le choix de libérer, réprimer ou négocier.

### 3.4 Économie

- **Capacité industrielle** : usines civiles, usines militaires, chantiers navals, raffineries et usines synthétiques, centrales, infrastructure, forts, radars, instituts de recherche, usines d'enrichissement et bases de missiles après 1945.
- **Ressources** : acier, aluminium, tungstène, chrome, caoutchouc, charbon, pétrole et carburant, uranium. Les ressources viennent de régions et de routes commerciales, pas de récolte en RTS.
- **Lignes de production** : chaque ligne fabrique un modèle d'équipement ; son efficacité augmente tant qu'on ne change pas de modèle, ce que les joueurs apprécient. Ajouter des constructeurs d'armement, des licences de production et des contrats d'État.
- **Commerce et convois** : routes maritimes et terrestres, blocus, guerre sous-marine, embargo.
- **Guerre économique** : bombardement stratégique, sabotage, reconstruction, économie de pillage dans les territoires occupés.
- **Budget réaliste (optionnel)** : dette, inflation et aide étrangère (plan Marshall, aide soviétique), désactivable pour les joueurs qui veulent un modèle simple.

### 3.5 Manpower et recrutement

- **Réserve de manpower** par région : population mobilisable, croissance naturelle, minorités, colonies.
- **Loi de conscription** de volontaire à mobilisation totale, avec effets sur l'économie, la stabilité et la qualité des recrues.
- **Entraînement** : camps, écoles, durée de formation ; des recrues mal entraînées arrivent au RTS avec moins de précision et de moral.
- **Cadres et officiers** : un corps d'officiers limité plafonne le nombre de divisions bien commandées.
- **Pertes** : tués (perdus pour toujours), blessés (récupérables via hôpitaux), prisonniers, déserteurs. Les pertes du RTS déduisent directement la réserve de manpower.
- **Vétérans** : les survivants forment un réservoir d'unités d'élite et peuvent former des recrues.

### 3.6 Logistique et ravitaillement

- Ravitaillement distribué depuis des dépôts (ports, gares, aéroports) le long des routes et voies ferrées ; capacité de transport limitée par les camions, le carburant et l'infrastructure.
- Chaque division stocke munitions, carburant, rations et pièces détachées ; ces stocks sont importés tels quels dans le RTS (voir chapitre 6).
- Après une percée, les lignes de ravitaillement s'étirent ; couper une route ou une voie ferrée a un effet stratégique et tactique visible.

### 3.7 Armées, air, mer et autres fronts

- **Divisions par modèles** (cœur de HOI4) : le joueur compose ses divisions (bataillons d'infanterie, chars, artillerie, support), et cette composition devient l'organigramme exact utilisé dans le RTS.
- **Généraux et maréchaux** avec traits, expérience et doctrine ; commandants de théâtre qui exécutent un plan de front automatiquement (le joueur trace des flèches d'offensive ou de défense plutôt que de bouger chaque division).
- **Air** : escadrilles par type (chasse, bombardier, appui rapproché, transport, reconnaissance, hélicoptères après 1950), suprématie aérienne, missions stratégiques et tactiques.
- **Mer** : flottes, porte-avions, sous-marins, convois, débarquements amphibies, mines.
- **Armes spéciales** : parachutistes, forces spéciales, bombe atomique puis missiles et dissuasion après 1945.
- **Occupation et résistance** : garnisons nécessaires, insurrection et guérilla (résistance européenne 1940-1944, Indochine, Algérie, Vietnam, Afghanistan), jouables en RTS comme embuscades et contre-insurrection.

## 4. Arbres de recherche : national et militaire

Deux arbres distincts qui se répondent. Chaque nœud précise : coût (temps et points de recherche), prérequis, ère, effet chiffré, déblocages (bâtiment, loi, unité, capacité RTS). Donne-moi la liste complète des nœuds par branche, avec au moins 8 à 12 nœuds par branche.

### 4.1 Arbre national (économie, manpower, société)

| Branche | Contenu des nœuds | Effet sur la carte stratégique | Effet visible en RTS |
| --- | --- | --- | --- |
| Industrie | Construction civile, préfabrication, machines-outils, production de masse, automatisation, planification informatisée (après 1960) | Vitesse de construction, efficacité des usines, plafond des lignes de production | Volume des renforts, stocks de munitions |
| Ressources et énergie | Extraction, carburants synthétiques, raffinage, électrification, pétrochimie, centrales nucléaires | Rendement des ressources, dépendance aux importations | Carburant disponible, autonomie des colonnes |
| Infrastructure et logistique | Routes, rail, camionnage, ports, pipelines, ponts aériens | Capacité de ravitaillement, vitesse de déplacement | Dépôts et camions de ravitaillement sur la carte RTS, délai des renforts |
| Manpower et société | Éducation, santé, démographie, médecine de guerre, mobilisation des femmes, propagande, conditions de service | Réserve de manpower, durée d'entraînement, soutien à la guerre, récupération des blessés | Vétérance de départ des recrues, moral, survie des blessés |
| Administration | Bureaucratie, planification centrale ou économie de marché, état-major, services secrets | Stabilité, pouvoir politique, efficacité de l'espionnage | Commandement IA plus réactif, reconnaissance |
| Science, nucléaire, espace | Instituts, échanges scientifiques, espionnage industriel, recrutement de savants étrangers, fission, missiles balistiques, satellites | Nombre d'emplacements de recherche, accès aux armes nucléaires, satellites de reconnaissance | Frappes nucléaires tactiques, reconnaissance aérienne, artillerie à longue portée |

### 4.2 Arbre militaire

| Domaine | Lignées de technologie | Exemple de progression 1933 → 1980 | Effet en RTS |
| --- | --- | --- | --- |
| Infanterie | Fusils, mitrailleuses, mortiers, lance-grenades, radios, protection individuelle | Fusil à verrou → semi-automatique → fusil d'assaut → petit calibre | Portée, cadence, suppression, inventaire individuel |
| Blindés | Chars légers, moyens, lourds, chasseurs de chars, blindage incliné, canons lisses, chars de combat principaux, véhicules de combat d'infanterie | Chars légers de 1933 → Panzer IV et T-34 → Panther et IS-2 → chars de combat principaux de la Guerre froide | Pénétration, blindage par face, mobilité, nouveaux modèles débloqués |
| Artillerie et antichar | Obusiers, canons antichars, roquettes, automoteurs, lance-roquettes portatifs, missiles filoguidés | Canons antichars → bazooka et Panzerfaust → RPG-7 → missiles filoguidés | Portée, dégâts, coût en munitions |
| Aviation | Chasseurs à hélice puis à réacteur, bombardiers, appui rapproché, transport, hélicoptères, radars | Monoplans de 1936 → premiers réacteurs → chasseurs supersoniques → hélicoptères d'attaque | Appui aérien en RTS, mitraillage, bombardement, héliportage, rôle de la suprématie aérienne |
| Marine | Cuirassés, croiseurs, destroyers, porte-avions, sous-marins, lutte anti-sous-marine, missiles navals | Cuirassés → porte-avions → missiles → sous-marins nucléaires | Bombardement côtier, débarquements, soutien-feu |
| Génie et soutien | Génie de combat, déminage, ponts, fortifications, radio, radar, guerre électronique, médical | Tranchées → blockhaus → champs de mines → guerre électronique | Construction de défenses, réparation, évacuation sanitaire, brouillage |
| Nucléaire et missiles | Fission, fusion, vecteurs, missiles balistiques, défense antimissile | Bombe à fission → bombe à hydrogène → missiles intercontinentaux | Frappe tactique comme capacité rare avec conséquences stratégiques lourdes |
| Doctrines | Trois à quatre écoles par domaine (terre, air, mer) : puissance de feu, assaut de masse, guerre mobile, défense en profondeur, contre-insurrection | Les écoles se verrouillent entre elles : choisir une doctrine en ferme une autre | Capacités spéciales de commandement, style de jeu, bonus de coordination |

### 4.3 Règles de la recherche

- **Emplacements limités** : le nombre de projets en parallèle dépend des instituts, donc le joueur doit choisir et se spécialiser.
- **Rythme historique, avec marge de manœuvre** : rechercher une technologie en avance sur son époque coûte plus cher, rattraper un retard coûte moins, sans interdiction stricte.
- **Accélérations par l'action** : gagner du temps de recherche en capturant du matériel ennemi (un char capturé en RTS donne un bonus), en espionnant, en achetant une licence étrangère ou après une démonstration au combat.
- **Concepteur de matériel** : le joueur compose ses chars, avions et navires (châssis, canon, blindage, moteur) avec des compromis ; le modèle produit apparaît en RTS avec ses vraies statistiques (le système de conception de HOI4 est très apprécié).
- **Identité nationale** : chaque nation a des spécialités et des faiblesses (chaînes de blindés allemandes, marine britannique, masse soviétique, industrie américaine).
- **Partage et licences** : échanges de technologies entre alliés, vente de licences de production, transferts d'équipement vers des clients.
- **Pilote automatique de recherche** : une file recommandée que le joueur peut accepter pour ne pas se noyer dans l'arbre.
- **Lisibilité** : infobulles sur chaque nœud, filtres par domaine, par année et par effet, et prévisualisation de l'unité RTS débloquée.

## 5. Couche RTS tactique : le combat

Base-toi sur Call to Arms – Gates of Hell: Ostfront pour le réalisme et le contrôle direct, sur Company of Heroes pour la lisibilité (couverture, suppression, vétérance), et sur Men of War pour les inventaires et la destruction. Le point faible commun de ces jeux est la micro-gestion et l'IA des véhicules : la solution est une IA subordonnée solide, décrite plus bas.

### 5.1 Principes

- **Pas de base ni de récolte.** Le joueur combat avec les forces importées de la carte stratégique, plus des renforts limités par le ravitaillement et des appels de soutien.
- **Objectifs et ligne de front.** Points de capture et secteurs, avec une ligne de front dynamique pour les grandes batailles (les joueurs de Gates of Hell jugent leur mode conquête sous-exploité). Les victoires se jouent au contrôle du terrain, au moral et à l'attrition.
- **Pause tactique** en solo, avec ralenti, pour planifier sans perdre le fil des événements.

### 5.2 Contrôle et IA subordonnée

- **Trois niveaux de contrôle** utilisables à tout moment, avec basculement instantané : vue RTS (ordres de groupe), contrôle direct d'une unité à la troisième personne, vue de tireur ou de pilote dans un véhicule.
- **Ordres** : déplacements avec chemin, formations, arcs de tir, fronts de feu, tir de suppression au sol, retraite, embuscade, garnison de bâtiment, ordres de couverture.
- **L'IA subordonnée règle les défauts qui fâchent** : les chars changent d'obus (perforant ou explosif) selon la cible, présentent leur blindage frontal, évitent de tourner le dos à l'ennemi et se dégagent seuls des obstacles ; l'infanterie cherche de bonnes couvertures ; le ravitaillement en munitions se fait automatiquement depuis les camions à proximité.
- **Réglages de comportement** par unité (tir à volonté, riposte uniquement, tenir position, couvrir un secteur).
- **Aide visuelle** : au survol d'une cible, une jauge indique la chance de percer le blindage ou de toucher ; les arcs de tir, les lignes de vue et la qualité de couverture sont toujours lisibles.

### 5.3 Infanterie

- **Escouades de soldats individuels** avec rôles : fusilier, mitrailleur, tireur d'élite, lance-roquettes, médecin, opérateur radio, sapeur, officier.
- **Inventaire individuel** (munitions, grenades, trousses de soin) ; les armes tombées se ramassent, y compris celles de l'ennemi.
- **Couverture directionnelle à trois niveaux** (aucune, légère, lourde) : la protection dépend de la direction du tir et peut être détruite.
- **Suppression et moral** : le feu nourri cloue les unités au sol, les fait se replier ou déborder en panique ; une unité peut se rendre.
- **Blessures et soins** : blessés évacuables, médecin qui soigne, saignement ; les survivants soignés reviennent en manpower récupérable sur la carte.
- **Mouvements** : marche, course, rampé, positions debout et couché, jet de grenade, corps à corps.

### 5.4 Véhicules et blindés

- **Modèle de dégâts par composants** : chenilles, tourelle, canon, moteur, réservoir, munitions (risque d'explosion), équipage individualisé (pilote, tireur, chargeur, commandant) ; incendie, abandon de l'équipage, réparation, remorquage.
- **Pénétration réaliste** : épaisseur de blindage par face, angle d'impact, distance, type de munition (perforant, explosif, charge creuse, sabot en fin de période), ricochets.
- **Carburant et munitions limités**, ateliers de réparation, véhicules abandonnés qui peuvent être capturés.
- **Transport** : camions, semi-chenillés, transports blindés, véhicules de combat d'infanterie, hélicoptères de transport après 1960.
- **Antichar** : canons, bazookas, Panzerfaust, RPG-7, missiles filoguidés (le joueur doit garder la cible dans le viseur), mines.

### 5.5 Appuis : artillerie, aérien, naval

- **Artillerie** : mortiers, obusiers et lance-roquettes guidés par un observateur ou une radio, barrages, fumées.
- **Appui aérien** : bombardements, mitraillage, hélicoptères d'attaque, parachutages ; disponibilité déterminée par la suprématie aérienne et les escadrilles assignées sur la carte.
- **Appui naval** : bombardement côtier et débarquement amphibie.
- **Arme nucléaire tactique** : capacité très rare après 1950, qui termine la bataille avec des conséquences politiques lourdes.
- **Points de commandement** : gagnés en tenant des secteurs, dépensés pour appeler un appui, un renfort ou une capacité de doctrine, dans la limite des stocks réels de la nation.

### 5.6 Environnement et destruction

- Bâtiments, murs, arbres, ponts et ponts de fortune destructibles ; fossés, cratères, tranchées, champs de mines, barbelés, bunkers, fortifications construites par le génie.
- **Terrain et météo** : boue, neige, glace, pluie, brouillard, nuit ; effets sur mobilité, visibilité et acoustique.
- **Vision** : brouillard de guerre et lignes de vue réalistes, fumées, incendies.
- **Cartes** : générées à partir du relief et des bâtiments de la région stratégique, plus un éditeur de cartes complet pour les mods.

### 5.7 Vétérance et progression

- **Vétérance par unité** (jusqu'à trois niveaux) qui donne bonus et capacités, et qui persiste d'une bataille à l'autre et sur la carte stratégique.
- **Renforcer plutôt que remplacer** : retirer un peloton éprouvé à temps permet de le renforcer en conservant son expérience, au prix d'une dilution partielle.
- **Officiers nommés** : les meilleurs commandants gagnent des traits, deviennent des généraux sur la carte, et leur mort a un coût.
- **Doctrines de commandement** : capacités débloquées par l'arbre militaire (feu roulant, assaut de masse, défense en profondeur, action aéroportée).

### 5.8 Types de batailles

Assaut et défense, combat de rencontre, percée, encerclement, prise de ville, débarquement amphibie, parachutage, embuscade, raid de commandos, escorte de convoi, combat de nuit, contre-insurrection.

### 5.9 Ruptures technologiques de la période

Le RTS évolue selon trois ères tactiques : **1933-1945** (infanterie, chars, antichar, avions à hélice), **1945-1960** (premiers réacteurs, transports blindés, hélicoptères, bazookas, début des missiles), **1960-1980** (chars de combat principaux, véhicules de combat d'infanterie, missiles filoguidés, hélicoptères d'attaque, napalm, guerre électronique). Chaque ère modifie l'équilibre entre infanterie, blindés et appuis, et je veux que tu proposes des règles pour que l'infanterie reste viable en 1975.

## 6. Le pont entre les deux couches

C'est le cœur du projet. Les derniers jeux hybrides montrent le risque : quand la carte stratégique ne sert qu'à enchaîner des batailles, les joueurs la trouvent superflue, et quand l'auto-résolution s'écarte du combat joué, ils la jugent injuste. Ta conception doit éviter ces deux pièges.

### 6.1 De la carte vers le RTS

Chaque division est décomposée en bataillons, compagnies, pelotons, escouades puis soldats individuels. Un **ratio d'échelle** configurable et moddable convertit les effectifs réels en soldats RTS (par exemple 1 soldat RTS pour 10 hommes, 1 char RTS pour 3 chars réels). Le tableau ci-dessous fixe ce qui est importé.

| Donnée sur la carte stratégique | Traduction dans le RTS |
| --- | --- |
| Effectif restant de la division | Nombre de soldats et de véhicules présents |
| Équipement manquant ou ancien | Armes de qualité inférieure, moins de véhicules, absence d'armes lourdes |
| Niveau d'entraînement et vétérance | Précision, cadence, résistance à la suppression, niveau de vétérance des pelotons |
| Stocks de ravitaillement et de carburant | Munitions et carburant de départ, fréquence des camions de ravitaillement |
| Organisation et moral de la division | Moral initial et seuil de panique |
| Général et traits | Capacités de commandement, bonus de coordination |
| Doctrine et recherche | Modèles de véhicules et d'armes disponibles, capacités spéciales |
| Forts, infrastructure, ville | Tranchées, bunkers, barbelés et ponts présents sur la carte |
| Relief, saison, météo, heure | Carte, boue ou neige, visibilité, jour ou nuit |
| Suprématie aérienne et navale | Appuis disponibles et nombre d'appels |
| Renseignement et reconnaissance | Positions ennemies connues, brouillard de guerre réduit, risque d'embuscade |

### 6.2 Du RTS vers la carte

- **Pertes** : tués, blessés, prisonniers, déserteurs sont déduits du manpower ; le matériel détruit, abandonné ou capturé est retiré ou transféré.
- **Vétérance et officiers** : l'expérience gagnée est conservée ; les commandants gagnent des traits.
- **Ravitaillement** : les stocks consommés sont retirés de la carte stratégique.
- **Terrain** : un secteur conquis change de contrôle ; les ponts, voies ferrées et usines détruits en RTS abaissent l'infrastructure et la capacité industrielle de la région.
- **Politique et diplomatie** : le traitement des prisonniers et des civils influence la résistance, l'opinion publique et la tension mondiale.
- **Recherche** : le matériel ennemi capturé et les démonstrations au combat accélèrent certains projets.
- **Renforts** : pendant la bataille, les renforts arrivent selon les stocks, la distance et l'infrastructure réels.

### 6.3 Auto-résolution honnête

- Elle utilise les mêmes statistiques que le RTS : blindage et pénétration par face, suppression, terrain, moral, ravitaillement.
- Avant de la lancer, le jeu affiche une **estimation** : probabilité de victoire, fourchette de pertes, matériel en risque, avec une indication claire du degré d'incertitude.
- Elle représente un **commandant compétent moyen** : un bon joueur peut faire mieux, mais jamais d'une manière qui oblige tout le monde à jouer chaque combat.
- Les résultats d'une auto-résolution et d'un combat joué doivent être statistiquement comparables ; je veux que tu proposes une méthode de test automatique (simulations en masse) pour le vérifier.
- Un résultat détaillé est fourni après chaque auto-résolution, avec les raisons de la victoire ou de la défaite.
- Les chargements RTS doivent rester courts pour que jouer ne soit jamais une punition.

### 6.4 Curseur d'implication tactique

Au début de la partie, le joueur choisit un préréglage modifiable à tout moment :

- **Stratège** : le RTS ne se propose que pour les batailles décisives.
- **Équilibré** : le RTS est proposé pour les batailles importantes de mon théâtre principal.
- **Tacticien** : la plupart des engagements significatifs sont proposés en RTS, et l'horloge stratégique ralentit en conséquence.

### 6.5 Lien avec la progression

Un bon commandant RTS ne contourne pas la stratégie : il compense un désavantage matériel modéré mais ne peut pas annuler un déficit industriel durable. Je veux donc que tu fixes des seuils d'écart (par exemple au-delà de 3 contre 1 en blindage de qualité égale) au-delà desquels la bataille devient quasi impossible à gagner.

## 7. Chronologie 1933-1980 : ères, scénarios et factions

La période est trop longue pour un seul rythme de jeu. Chaque ère doit avoir sa propre identité : ses tensions politiques, ses économies, ses technologies et son style de combat. Le jeu propose des **scénarios de départ** à plusieurs dates, et la même partie peut aussi se jouer en campagne continue de 1933 à 1980.

| Ère | Repères historiques | Enjeux de la carte stratégique | Contenu RTS dominant |
| --- | --- | --- | --- |
| 1933-1938 : réarmement | Arrivée d'Hitler au pouvoir, guerre d'Éthiopie, guerre d'Espagne, guerre sino-japonaise, Anschluss, Munich | Économie de réarmement, focus nationaux, guerres civiles, volontaires, bascule des alliances | Conflits limités : Espagne, Chine, Éthiopie ; chars légers, infanterie, mitrailleuses |
| 1939-1945 : Seconde Guerre mondiale | Pologne, France 1940, bataille d'Angleterre, Barbarossa, Pearl Harbor, Stalingrad, Normandie, Pacifique, bombe atomique | Guerre totale, manpower, production de masse, convois, bombardement stratégique, résistance | Grandes batailles de chars et d'infanterie, débarquements, parachutages, villes, appui aérien |
| 1945-1953 : début de la Guerre froide | Plan Marshall, blocus de Berlin, OTAN, Chine communiste, Palestine, Indochine, Corée | Reconstruction, formation des blocs, décolonisation, premières bombes soviétiques, guerres par procuration | Corée : transition entre matériel de 1945 et premiers réacteurs ; hélicoptères naissants |
| 1953-1962 : course aux armements | Dien Bien Phu, Algérie, Hongrie, Suez, Spoutnik, Cuba, mur de Berlin | Dissuasion nucléaire, missiles, espace, crises à escalade, décolonisation accélérée | Contre-insurrection, opérations aéroportées, premiers transports blindés modernes |
| 1962-1975 : conflits de la détente | Vietnam, guerre des Six Jours, printemps de Prague, Yom Kippour, Inde-Pakistan | Équilibre de la terreur, guerres par procuration, crise pétrolière de 1973, opinion publique | Hélicoptères et jungle, chars de combat principaux, missiles antichars filoguidés |
| 1975-1980 : tensions finales | Chute de Saigon, Angola, révolution iranienne, Afghanistan, guerre sino-vietnamienne | Nouvelle tension, élections, instabilité au Moyen-Orient, équilibre nucléaire | Combats modérés, hélicoptères d'attaque, guerre électronique, montagnes et déserts |

### Scénarios de départ suggérés

1933, 1936, 1939, 1941, 1944, 1946, 1950, 1956, 1962, 1967, 1973 et 1979. Chaque scénario dispose d'une situation initiale historique, de pays jouables recommandés selon le niveau de difficulté et d'objectifs optionnels.

### Factions et nations

- Toutes les nations de la période sont jouables, mais **les grandes puissances et trois à cinq nations secondaires** par ère reçoivent un arbre de focus complet et des unités RTS spécifiques.
- Les autres nations utilisent des arbres génériques adaptables par région, pour que le contenu reste réalisable.
- Les listes d'unités tiennent compte des matériels réellement employés, y compris les surplus exportés après 1945.

### Conditions de victoire

Plusieurs voies coexistent : domination militaire, victoire idéologique par influence, prédominance économique, survie et prestige pour les petites nations, objectifs historiques par scénario. La partie peut continuer après 1980 en mode libre.

## 8. IA, interface, confort de jeu, multijoueur et mods

Les jeux de référence ont en commun une profondeur appréciée et des défauts récurrents : courbe d'apprentissage abrupte, tutoriels faibles, interface chargée, IA de véhicules médiocre, ralentissements en fin de partie, mécaniques de base vendues en extensions. Cette section fixe ce que le jeu doit faire pour les éviter.

### 8.1 Interface et apprentissage

- **Une carte principale** avec des panneaux contextuels, jamais plus de trois niveaux de menus pour atteindre un système.
- **Infobulles universelles** : chaque valeur affichée se survole pour montrer son calcul détaillé ; encyclopédie intégrée consultable en jeu.
- **Tutoriel jouable** progressif (cinq à sept missions courtes) : un peloton en RTS, puis une compagnie, puis la production, puis la carte et la diplomatie.
- **Mode assisté** qui automatise la production, la recherche et les ordres de théâtre pour les débutants, désactivable à tout moment.
- **Alertes filtrables**, centre de notifications, sauvegarde automatique et vitesse de jeu qui ralentit d'elle-même lors d'un événement majeur.

### 8.2 Intelligence artificielle

- **IA nationale** : politique, diplomatie, production, recherche et stratégie ; deux modes, historique guidé ou libre. Elle réagit de façon crédible quand le joueur dévie de l'histoire.
- **IA tactique RTS** : utilise la couverture, prend les flancs, concentre ses forces, bat en retraite quand elle est submergée, appelle les appuis, et ne « triche » pas sur les ressources aux niveaux de difficulté standard.
- **Difficulté** : réglée par des paramètres clairs (agressivité, efficacité, bonus visibles) et non par des avantages cachés.
- **IA alliée** : commandants de théâtre qui suivent les plans du joueur et signalent les problèmes plutôt que de se perdre.

### 8.3 Performance

- Simulation stratégique parallélisée par région ; objectif d'une partie de 1933 à 1980 qui reste fluide, ce qui est la plainte la plus fréquente en fin de partie dans HOI4.
- Combat RTS construit sur une architecture orientée données (ECS) pour tenir 60 images par seconde avec 300 fantassins et 40 véhicules sur une carte destructible.
- Budget de performance mesuré par des tests de charge automatisés à chaque étape du développement.

### 8.4 Multijoueur

- **Campagne multijoueur** jusqu'à 32 joueurs sur la carte stratégique, coopération entre alliés ou affrontement entre blocs.
- **Batailles RTS multijoueurs** : les joueurs engagés jouent leur combat en direct, les autres attendent un délai configurable avant auto-résolution.
- **Escarmouche RTS autonome** (jusqu'à 8 contre 8) avec armes et époques au choix, pour la communauté compétitive qui aime Men of War et Company of Heroes.
- Reprise en cours de partie, remplacement par l'IA et mode spectateur.

### 8.5 Mods et éditeurs

- Données de jeu (unités, techs, événements, focus, cartes) dans des fichiers texte documentés, avec éditeur de scénarios, de cartes RTS, de décors et de modèles de véhicules.
- Support Steam Workshop dès le lancement. Les communautés de Hearts of Iron IV et de Gates of Hell sont aujourd'hui portées par leurs mods, avec des dizaines de milliers de créations pour HOI4.
- Documentation publique de l'API de mod et de la structure des données.

### 8.6 Contenu et modèle de distribution

- Toutes les mécaniques centrales sont dans le jeu de base ; les extensions ajoutent des pays, des scénarios et des ères, jamais des systèmes sans lesquels le jeu est incomplet.
- Langues : français et anglais au minimum, avec une structure de localisation ouverte à la communauté.

### 8.7 Accessibilité

Mise à l'échelle de l'interface, modes daltoniens, sous-titres, pause tactique, vitesse de jeu réglable, et contrôles entièrement reconfigurables.

## 9. Livrables attendus et façon de répondre

### 9.1 Méthode de travail

- Avant de commencer, pose-moi **au plus cinq questions de cadrage** (taille de l'équipe, moteur, plateforme, budget, public visé). Si je ne réponds pas, fais des hypothèses et indique-les.
- Travaille **chapitre par chapitre**. Ne rédige jamais tout le document d'un coup : livre un chapitre, puis attends mon feu vert avant le suivant.
- Chaque chapitre contient : l'objectif, les variables avec des valeurs d'exemple chiffrées, les formules clés, l'interface, les cas limites, les risques d'équilibrage et la façon de le tester.
- Si deux idées de ce document entrent en conflit, dis-le clairement et propose un arbitrage. Signale tout système qui risque de rendre le jeu pénible ou répétitif, et propose une automatisation ou une simplification.

### 9.2 Livrables, dans l'ordre

1. **Document de design condensé** (quatre pages maximum) : piliers, boucle de jeu, périmètre minimal, ce qui est coupé de la première version.
2. **Chapitres détaillés** : carte stratégique, politique et diplomatie, économie et manpower, arbres de recherche, RTS tactique, pont entre les couches, IA, interface, multijoueur, mods.
3. **Tables de données d'exemple** au format CSV ou JSON : modèle de division, équipement, technologies, lois, unités RTS, événements, focus d'une nation.
4. **Structure de données du pont** : une description précise de l'objet « contexte de bataille » transmis de la carte au RTS (forces, stocks, terrain, météo, appuis) et du rapport de bataille renvoyé à la carte.
5. **Architecture technique** : séparation entre simulation stratégique, simulation tactique et présentation, déterminisme pour le multijoueur, sauvegardes, outils de mod.
6. **Feuille de route par tranches verticales jouables**, par exemple :
   - Un peloton en RTS avec couverture, suppression, contrôle direct et un char avec pénétration par face.
   - Une carte stratégique minimale (20 régions, une nation, production, manpower, une division).
   - Le pont : import d'un ordre de bataille dans le RTS et retour des pertes sur la carte.
   - L'auto-résolution et son calibrage par simulations en masse.
   - Les premières technologies (une trentaine) et les premières lois.
   - Politique, diplomatie et premier arbre de focus.
   - Une première ère complète, puis les suivantes, puis le multijoueur et les outils de mod.
7. **Tableau de priorités** : pour chaque fonctionnalité, sa priorité (indispensable, importante, bonus) et sa complexité estimée (faible, moyenne, élevée), avec ce qu'on peut couper pour une équipe d'une à cinq personnes.

### 9.3 Contraintes de réponse

- Réponds en français, de façon concrète, avec des chiffres et des exemples, sans remplissage.
- Distingue ce qui vient de l'histoire réelle de ce qui est un choix de gameplay.
- Ne copie pas les mécaniques des jeux de référence à l'identique : reformule-les, simplifie-les et adapte-les à cette fusion.
- Quand une donnée historique précise est incertaine (date, modèle, chiffre), signale-le au lieu de l'inventer.

## Sources (à ne pas copier dans le prompt)

Synthèse de recherches web faites le 1er décembre 2026 ; les avis de joueurs sont résumés et non chiffrés, et les extraits de recherche n'ont pas tous été ouverts en entier.

- Hearts of Iron IV : [résumé des avis Steam](https://vaporlens.app/app/394360/hearts_of_iron_iv), [Kotaku, nouvelle critique](https://kotaku.com/hearts-of-iron-iv-the-kotaku-re-review-1847022998), [PC Gamer](https://pcgamer.com/hearts-of-iron-4-review), [TechRaptor](https://techraptor.net/content/hearts-iron-iv-review)
- Mods HOI4 : [Wargamer](https://www.wargamer.com/hearts-of-iron-4/mods), [GameWatcher](https://www.gamewatcher.com/the-best-hoi-4-mods)
- Gates of Hell: Ostfront : [résumé des avis Steam](https://vaporlens.app/app/400750/call_to_arms_gates_of_hell_ostfront), [Gamepressure](https://www.gamepressure.com/games/call-to-arms-gates-of-hell-ostfront/z545ff), [Metacritic](https://www.metacritic.com/game/call-to-arms-gates-of-hell-ostfront/)
- Company of Heroes : [Kotaku](https://kotaku.com/company-of-heroes-was-the-perfect-rts-1791898789), [Giant Bomb](https://www.giantbomb.com/games/3030-18930/), [Inverse sur CoH 3](https://inverse.com/gaming/company-of-heroes-3-review), [TechRadar sur CoH 3](https://www.techradar.com/features/company-of-heroes-3-isnt-total-war-ww2-but-its-just-as-good)
- Men of War: Assault Squad 2 : [PC Gamer](https://www.pcgamer.com/uk/men-of-war-assault-squad-2-review)
- Steel Division 2 (Army General) : [Wargamer](https://www.wargamer.com/steel-division-2/review), [PC Gamer](https://www.pcgamer.com/steel-division-2-review/)
- Auto-résolution dans Total War : [discussion de joueurs sur Steam](https://steamcommunity.com/app/594570/discussions/0/1480982971175660014)
