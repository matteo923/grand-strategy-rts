# 02 : Boucle de jeu

> Extrait sans retouche de la section 2 de [00-prompt-source.md](00-prompt-source.md) (prompt de
> conception du 1er décembre 2026). Document source figé : les décisions et précisions vont dans
> les specs par système et les ADR, pas ici. Index : [INDEX.md](INDEX.md).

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
