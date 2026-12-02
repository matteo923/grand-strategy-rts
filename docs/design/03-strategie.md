# 03 : Couche grand strategy

> Extrait sans retouche de la section 3 de [00-prompt-source.md](00-prompt-source.md) (prompt de
> conception du 1er décembre 2026). Document source figé : les décisions et précisions vont dans
> les specs par système et les ADR, pas ici. Index : [INDEX.md](INDEX.md).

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
