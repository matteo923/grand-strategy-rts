# 05 : Couche RTS tactique

> Extrait sans retouche de la section 5 de [00-prompt-source.md](00-prompt-source.md) (prompt de
> conception du 1er décembre 2026). Document source figé : les décisions et précisions vont dans
> les specs par système et les ADR, pas ici. Index : [INDEX.md](INDEX.md).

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
