# 06 : Pont entre les deux couches

> Extrait sans retouche de la section 6 de [00-prompt-source.md](00-prompt-source.md) (prompt de
> conception du 1er décembre 2026). Document source figé : les décisions et précisions vont dans
> les specs par système et les ADR, pas ici. Index : [INDEX.md](INDEX.md).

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
