# 04 : Arbres de recherche

> Extrait sans retouche de la section 4 de [00-prompt-source.md](00-prompt-source.md) (prompt de
> conception du 1er décembre 2026). Document source figé : les décisions et précisions vont dans
> les specs par système et les ADR, pas ici. Index : [INDEX.md](INDEX.md).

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
