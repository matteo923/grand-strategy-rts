# Glossaire français / anglais

Termes du jeu et du projet, par ordre alphabétique du terme français. La colonne anglaise donne le
terme à employer dans le code, les identifiants de données et la traduction EN. Sources : annexe J
de la [roadmap](roadmap.md#annexe-j--glossaire) et [prompt source](00-prompt-source.md).
Un terme nouveau s'ajoute ici avant d'apparaître dans une spec ou une clé de localisation.

| Terme (FR) | Term (EN) | Définition |
| --- | --- | --- |
| ADR | ADR (Architecture Decision Record) | Note courte qui date et justifie une décision technique (`docs/adr/`) |
| Arbre de focus national | National focus tree | Arbre de décisions propre à une nation ; un focus prend du temps, coûte des ressources et débloque événements, décisions, unités ou doctrines |
| Auto-résolution | Auto-resolve | Calcul stochastique d'une bataille sans la jouer en RTS, avec les mêmes statistiques, calibré sur des simulations RTS de masse |
| BattleContext | BattleContext | Contrat de données du pont, de la carte vers le RTS : forces, stocks, terrain, météo, appuis |
| BattleReport | BattleReport | Contrat de données du pont, du RTS vers la carte : pertes, matériel, vétérance, terrain, stocks consommés |
| Commandant de théâtre | Theater commander | Commandant IA qui exécute un plan de front tracé par le joueur (flèches d'offensive ou de défense) |
| Concepteur de matériel | Equipment designer | Outil de composition des chars, avions et navires (châssis, canon, blindage, moteur) ; le modèle produit apparaît en RTS avec ses statistiques |
| Couverture directionnelle | Directional cover | Protection à trois niveaux (aucune, légère, lourde) qui dépend de la direction du tir et peut être détruite |
| Curseur d'implication tactique | Tactical involvement slider | Préréglage (Stratège, Équilibré, Tacticien) qui fixe quelles batailles sont proposées en RTS |
| Division par modèle | Division template | Composition de bataillons définie par le joueur ; elle devient l'organigramme exact utilisé en RTS |
| Doctrine | Doctrine | École de combat par domaine (terre, air, mer) ; en choisir une en ferme d'autres et débloque des capacités de commandement |
| Engagement | Engagement | Rencontre de deux forces dans une région de la carte, résolue en RTS joué, supervisé ou auto-résolu |
| Ère tactique | Tactical era | Période d'équilibre du RTS : 1933-1945, 1945-1960, 1960-1980 |
| ExplainedValue | ExplainedValue | Valeur accompagnée de la liste de ses contributeurs, source des infobulles universelles |
| Filtre d'importance | Importance filter | Score attribué à chaque engagement ; au-delà du seuil réglé par le joueur, le jeu propose de le jouer en RTS |
| Fix | Fix | Nombre en virgule fixe Q32.32 de la simulation, qui remplace `float` et `double` |
| Golden | Golden | Rejeu de référence dont la chaîne de hashs est versionnée pour détecter toute régression de simulation |
| Ligne de production | Production line | Ligne d'usine qui fabrique un modèle d'équipement ; son efficacité croît tant qu'on ne change pas de modèle |
| Lockstep | Lockstep | Modèle réseau où chaque pair exécute la même simulation déterministe à partir des mêmes commandes |
| Manpower | Manpower | Réserve d'hommes mobilisables d'une région ou d'une nation ; les pertes du RTS la réduisent directement |
| Pause active | Active pause | Temps réel de la carte stratégique, suspendable à tout moment, avec des vitesses 1 à 5 |
| Pause tactique | Tactical pause | Pause du RTS en solo, avec ralenti, pour donner des ordres |
| PCG32 | PCG32 | Générateur pseudo-aléatoire déterministe utilisé en flux nommés par système |
| Plafond du pont | Bridge cap | Nombre maximal de soldats et de véhicules RTS par bataille (300 et 40 par défaut) |
| Points de commandement | Command points | Points gagnés en tenant des secteurs en RTS, dépensés pour appeler un appui, un renfort ou une capacité de doctrine |
| PP | PP (production points) | Points de production, unité de la capacité industrielle par jour |
| Ratio d'échelle | Scale ratio | Conversion moddable des effectifs réels en éléments RTS (par exemple 1 soldat RTS pour 10 hommes) |
| Superviser | Supervise | Mode de résolution où un commandant IA joue la bataille RTS sur ordres généraux du joueur, qui peut reprendre un secteur |
| Suppression | Suppression | État de contrainte d'une unité sous le feu qui réduit sa précision et sa mobilité avant la perte de moral |
| Temps suspendu | Suspended time | En solo, la carte reste en pause pendant une bataille RTS puis avance de la durée correspondante |
| Tranche verticale | Vertical slice | Tranche du jeu produite avec le pipeline complet pour mesurer qualité et coût avant le volume |
| Vétérance | Veterancy | Expérience d'une unité (jusqu'à trois niveaux) qui donne des bonus et persiste entre carte et RTS |
