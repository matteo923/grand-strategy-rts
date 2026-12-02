# 08 : IA, interface, multijoueur et mods

> Extrait sans retouche de la section 8 de [00-prompt-source.md](00-prompt-source.md) (prompt de
> conception du 1er décembre 2026). Document source figé : les décisions et précisions vont dans
> les specs par système et les ADR, pas ici. Index : [INDEX.md](INDEX.md).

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
