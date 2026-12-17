# Véhicules et obus d'essai (S5) : table historique

Table source des chiffres de `data/base/vehicles/vehicles.json` et de `data/base/weapons/shells.json` (T-S5-01),
selon la règle de données historiques de S5 et l'[ADR-004](../adr/004-donnees-json-avec-schema.md).

**À relire par l'humain.** Aucun ouvrage n'est consultable depuis le dépôt : chaque chiffre ci-dessous est une valeur
usuelle des fiches techniques, citée de mémoire, ou une valeur de conception. Tous sont donc `incertain` tant qu'un
humain ne les a pas vérifiés dans la référence indiquée (colonne « Référence présumée » : ouvrage où le chiffre devrait
se trouver, **non consulté**). Une ligne vérifiée passe à `probable` ou `certain` avec la page exacte, et l'entrée JSON
avec elle.

Conventions :
- **Pente** : inclinaison de la plaque par rapport à sa position de référence (verticale pour l'avant, les flancs et
  l'arrière ; horizontale pour le toit et le plancher). Avant : plaque principale (plaque du pilote, pas le nez).
- **Matériau** : acier homogène laminé partout faute de source sur le traitement des plaques (`rolled`).
- **Pénétration** : la roadmap veut la pénétration à 0°. Les tables allemandes usuelles sont données contre une plaque
  inclinée à 30° ; elles sont ramenées à 0° par le modèle du jeu lui-même (`T_eff = t / cos θ`, soit ÷ cos 30° ≈ × 1,155),
  arrondies au mm. Les tables soviétiques usuelles sont données à incidence normale et reprises telles quelles.
- **Valeur de conception** : chiffre sans équivalent historique (vitesse d'une pièce poussée à bras, répartition des
  coups entre types d'obus) ; jamais présenté comme historique.

## Bibliographie présumée (à vérifier)
- [JD] T. L. Jentz, H. L. Doyle, *Panzer Tracts* (n° 4 pour le Pz.Kpfw. IV, n° 13 pour les automitrailleuses légères,
  n° 15 pour les semi-chenillés) ; tables de pénétration allemandes à 30°.
- [Z] M. Svirin, S. Zaloga et autres monographies du T-70 et du 45 mm M-42 ; tables soviétiques à incidence normale.
- [FT] Fiches techniques usuelles (encyclopédies de matériels) : masses, moteurs, vitesses, dotations.

## `vehicle.ger.panzer_iv_f2` : Pz.Kpfw. IV Ausf. F2 (char moyen à canon long, 1942)

| Grandeur | Valeur | Unité | Référence présumée | Certitude |
|---|---|---|---|---|
| Masse en ordre de combat | 23,6 | t | [JD] | incertain |
| Moteur Maybach HL 120 TRM | 300 | PS | [JD] | incertain |
| Vitesse sur route / tout terrain | 40 / 20 | km/h | [JD] / conception | incertain |
| Coque avant (plaque du pilote) | 50 à 9° | mm | [JD] | incertain |
| Coque flancs / arrière | 30 à 0° / 20 à 10° | mm | [JD] | incertain |
| Coque toit / plancher | 11 / 10 | mm | [JD] | incertain |
| Tourelle avant / flancs / arrière / toit | 50 à 11° / 30 à 25° / 30 à 15° / 10 | mm | [JD] | incertain |
| Équipage | 5 (chef, tireur, chargeur, pilote, radio) | | [JD] | incertain |
| Canon 7,5 cm KwK 40 L/43 : coups emportés | 87 (44 Pzgr. 39, 43 Sprgr. 34) | | [JD] ; répartition : conception | incertain |
| Deux MG 34 (coaxiale, coque) : cartouches | 3 192 (1 596 chacune) | | [JD] ; répartition : conception | incertain |

## `vehicle.sov.t_70` : T-70 (char léger, 1942)

| Grandeur | Valeur | Unité | Référence présumée | Certitude |
|---|---|---|---|---|
| Masse en ordre de combat | 9,2 | t | [Z] | incertain |
| Moteurs 2 × GAZ-202 | 140 (2 × 70) | ch | [Z] | incertain |
| Vitesse sur route / tout terrain | 45 / 24 | km/h | [Z] / conception | incertain |
| Coque avant (plaque supérieure) | 35 à 60° | mm | [Z] | incertain |
| Coque flancs / arrière | 15 à 0° / 25 à 45° | mm | [Z] | incertain |
| Coque toit / plancher | 10 / 6 | mm | [Z] | incertain |
| Tourelle avant / flancs / arrière / toit | 35 à 30° / 35 à 25° / 35 à 25° / 10 | mm | [Z] | incertain |
| Équipage | 2 (chef-tireur-chargeur en tourelle, pilote) | | [Z] | incertain |
| Canon 45 mm 20-K : coups emportés | 90 (45 BR-240, 45 O-240) | | [Z] ; répartition : conception | incertain |
| Mitrailleuse coaxiale DT : cartouches | 945 | | [Z] | incertain |

## `vehicle.sov.m42_45mm` : canon antichar de 45 mm modèle 1942 (M-42), tracté

| Grandeur | Valeur | Unité | Référence présumée | Certitude |
|---|---|---|---|---|
| Masse en batterie | 0,625 | t | [Z] | incertain |
| Moteur | aucun (tracté) | | | certain |
| Vitesse poussé à bras, sur route / tout terrain | 4 / 3 | km/h | conception | incertain |
| Bouclier (face avant) | 7 à 0° | mm | [Z] | incertain |
| Autres faces | 0 | mm | conception (affût ouvert) | incertain |
| Servants | 6 (chef, pointeur, chargeur, 3 pourvoyeurs) | | [Z] | incertain |
| Coups à la pièce | 60 (30 BR-240, 30 O-240) | | conception | incertain |

## `vehicle.ger.opel_blitz` : Opel Blitz 3 t (camion)

| Grandeur | Valeur | Unité | Référence présumée | Certitude |
|---|---|---|---|---|
| Masse à vide | 3,3 | t | [FT] | incertain |
| Moteur Opel six cylindres 3,6 l | 75 | PS | [FT] | incertain |
| Vitesse sur route / tout terrain | 80 / 30 | km/h | [FT] / conception | incertain |
| Blindage | aucun (0 partout) | mm | [FT] | certain |
| Équipage | 1 (pilote) | | [FT] | incertain |

## `vehicle.ger.sdkfz_251_1_c` : Sd.Kfz. 251/1 Ausf. C (semi-chenillé)

| Grandeur | Valeur | Unité | Référence présumée | Certitude |
|---|---|---|---|---|
| Masse en ordre de combat | 7,8 | t | [JD] | incertain |
| Moteur Maybach HL 42 TUKRM | 100 | PS | [JD] | incertain |
| Vitesse sur route / tout terrain | 52,5 / 25 | km/h | [JD] / conception | incertain |
| Coque avant / flancs / arrière | 14,5 à 30° / 8 à 35° / 8 à 30° | mm | [JD] | incertain |
| Toit / plancher | 0 (caisse ouverte) / 0 | mm | [JD] | incertain |
| Équipage | 2 (chef, pilote), sans les 10 passagers | | [JD] | incertain |
| Deux MG 34 (avant, arrière) : cartouches | 2 010 (1 005 chacune) | | [JD] ; répartition : conception | incertain |

## `vehicle.ger.sdkfz_222` : Sd.Kfz. 222 (voiture blindée légère)

| Grandeur | Valeur | Unité | Référence présumée | Certitude |
|---|---|---|---|---|
| Masse en ordre de combat | 4,8 | t | [JD] | incertain |
| Moteur Horch V8 3,8 l | 90 | PS | [JD] | incertain |
| Vitesse sur route / tout terrain | 85 / 40 | km/h | [JD] / conception | incertain |
| Coque avant / flancs / arrière | 14,5 à 35° / 8 à 35° / 8 à 30° | mm | [JD] | incertain |
| Coque toit / plancher | 0 (ouvert) / 5 | mm | [JD] / conception | incertain |
| Tourelle avant / flancs / arrière / toit | 8 à 35° / 8 à 35° / 8 à 35° / 0 (grillage) | mm | [JD] | incertain |
| Équipage | 3 (chef et tireur en tourelle, pilote) | | [JD] | incertain |
| Canon 2 cm KwK 30 : coups emportés | 180 (90 Pzgr., 90 Sprgr.) | | [JD] ; répartition : conception | incertain |
| MG 34 coaxiale : cartouches | 1 050 | | [JD] | incertain |

## Obus

Pénétration à 0° en mm aux distances de la roadmap (100 / 500 / 1 000 / 1 500 / 2 000 m).

| Obus | Type | Calibre | Table source | Pénétration à 0° retenue | Référence présumée | Certitude |
|---|---|---|---|---|---|---|
| `shell.ger.pzgr39_kwk40_l43` : Pzgr. 39 tiré par la KwK 40 L/43 | perforant | 75 | 98 / 91 / 82 / 72 / 63 à 30° | 113 / 105 / 95 / 83 / 73 | [JD] | incertain |
| `shell.ger.sprgr34_75` : Sprgr. 34 | explosif | 75 | aucune (calibre) | — | [JD] | incertain |
| `shell.sov.br240_20k` : BR-240 tiré par le 20-K | perforant | 45 | 50 / 43 / 35 / 29 / 24 à 0° | 50 / 43 / 35 / 29 / 24 | [Z] (100, 1 500 et 2 000 m extrapolés) | incertain |
| `shell.sov.br240_m42` : BR-240 tiré par le M-42 | perforant | 45 | 68 / 61 / 51 / 43 / 36 à 0° | 68 / 61 / 51 / 43 / 36 | [Z] (100, 1 500 et 2 000 m extrapolés) | incertain |
| `shell.sov.o240_45` : O-240 (20-K et M-42) | explosif | 45 | aucune (calibre) | — | [Z] | incertain |
| `shell.ger.pzgr_kwk30` : Pzgr. tiré par la 2 cm KwK 30 | perforant | 20 | 20 / 14 / 9 / 6 / 4 à 30° | 23 / 16 / 10 / 7 / 5 | [JD] (1 000 m et au-delà extrapolés) | incertain |
| `shell.ger.sprgr_kwk30` : Sprgr. de 2 cm | explosif | 20 | aucune (calibre) | — | [JD] | incertain |

## Géométrie (T-S5-02) : dimensions hors tout

Chiffres de `data/base/vehicles/vehicle_geometry.json`. Seules la longueur de caisse (sans le canon), la largeur et la
hauteur hors tout sont historiques (citées de mémoire, **non vérifiées**, donc `incertain`). Sont des **valeurs de
conception**, jamais historiques : le partage de la hauteur entre coque et tourelle (hauteur de coque + hauteur de
tourelle = hauteur hors tout), les dimensions et le décalage de la tourelle, et toute la disposition interne (boîtes
des composants et des postes). La coque d'une pièce tractée est sa boîte hors tout (flèches ouvertes comprises).

| Géométrie | Longueur × largeur × hauteur hors tout | Coque / tourelle (hauteur, conception) | Référence présumée | Certitude |
|---|---|---|---|---|
| `geometry.ger.panzer_iv_f2` | 5,92 × 2,88 × 2,68 m (caisse sans canon) | 1,75 / 0,93 m | [JD] | incertain |
| `geometry.sov.t_70` | 4,29 × 2,35 × 2,04 m | 1,45 / 0,59 m | [Z] | incertain |
| `geometry.sov.m42_45mm` | 4,88 × 1,63 × 1,20 m (en batterie) | 1,20 m, sans tourelle | [Z] | incertain |
| `geometry.ger.opel_blitz` | 6,02 × 2,27 × 2,18 m (cabine, sans bâche) | 2,18 m, sans tourelle | [FT] | incertain |
| `geometry.ger.sdkfz_251_1_c` | 5,80 × 2,10 × 1,75 m | 1,75 m, sans tourelle | [JD] | incertain |
| `geometry.ger.sdkfz_222` | 4,80 × 1,95 × 2,00 m | 1,45 / 0,55 m | [JD] | incertain |

## Mouvement (T-S5-05) : carburant

Chiffres de `data/base/vehicles/mobility.json` (`fuel`). Contenance et autonomie sur route et en tout terrain sont des
valeurs usuelles des fiches techniques, citées de mémoire (**non vérifiées**, donc `incertain`) ; la consommation au
kilomètre en est **déduite** (contenance ÷ autonomie), arrondie. Une autonomie tout terrain absente des fiches est une
valeur de conception (marquée). Pas de consommation à l'arrêt ni selon la vitesse. Le reste de `mobility.json`
(multiplicateurs de sol, accélération et pente selon le rapport puissance-masse, braquage, embourbement, écrasement) est
une **valeur de conception**, jamais historique.

| Véhicule | Contenance | Autonomie route / tout terrain | Consommation retenue route / tout terrain | Référence présumée | Certitude |
|---|---|---|---|---|---|
| `vehicle.ger.panzer_iv_f2` | 470 L | 200 / 130 km | 2,35 / 3,6 L/km | [JD] | incertain |
| `vehicle.sov.t_70` | 440 L | 360 / 220 km (tout terrain : conception) | 1,22 / 2,0 L/km | [Z] | incertain |
| `vehicle.ger.opel_blitz` | 82 L | 300 / 180 km (tout terrain : conception) | 0,27 / 0,45 L/km | [FT] | incertain |
| `vehicle.ger.sdkfz_251_1_c` | 160 L | 300 / 150 km | 0,53 / 1,07 L/km | [JD] | incertain |
| `vehicle.ger.sdkfz_222` | 110 L | 300 / 180 km | 0,37 / 0,61 L/km | [JD] | incertain |

## Tourelle et tir (T-S5-06)

Chiffres de `data/base/vehicles/gunnery.json` (`guns`). Les limites d'élévation sont des valeurs usuelles des fiches
techniques, citées de mémoire (**non vérifiées**, donc `incertain`). La vitesse de rotation, l'arc d'une pièce tractée et
la cadence pratique sont des **ordres de grandeur** de mémoire (rotation électrique du Pz.Kpfw. IV, manuelle du T-70 ;
cadence pratique de l'ordre de 10 coups par minute pour le 75 mm) ou des valeurs de conception (marquées) : `incertain`.
Sont des **valeurs de conception**, jamais historiques : le rechargement sans chargeur dédié, la position de la bouche du
canon, le temps de visée et la dispersion selon l'entraînement, le changement d'obus (2 s, roadmap), la tolérance de
pointage et le prolongement du tir.

| Canon (véhicule) | Rotation | Arc | Élévation | Rechargement avec / sans chargeur | Référence présumée | Certitude |
|---|---|---|---|---|---|---|
| 7,5 cm KwK 40 L/43 (`vehicle.ger.panzer_iv_f2`) | 14 °/s (électrique) | 360° | −8° / +20° | 6 / 12 s (sans : conception) | [JD] | incertain |
| 45 mm 20-K (`vehicle.sov.t_70`) | 10 °/s (manuelle, conception) | 360° | −6° / +20° | 6 / 9 s (tourelle monoplace : toujours sans chargeur dédié) | [Z] | incertain |
| 45 mm M-42 (`vehicle.sov.m42_45mm`) | 10 °/s (conception) | 60° | −8° / +25° | 4 / 8 s (sans : conception) | [Z] | incertain |
| 2 cm KwK 30 (`vehicle.ger.sdkfz_222`) | 20 °/s (conception) | 360° | −7° / +80° | 0,5 / 0,5 s (chargeurs de 10 coups ignorés) | [JD] | incertain |

## Vitesses initiales (T-S6-03)

Chiffres de `data/base/vehicles/gun_sight.json` (`muzzle_velocity_m_s`), qui donnent la chute de l'obus tiré en contrôle
direct et les repères de la lunette. Valeurs usuelles des fiches techniques, citées de mémoire (**non vérifiées**, donc
`incertain`) ; celle de l'obus explosif de 2 cm est un ordre de grandeur. La traînée de l'air est ignorée (parabole dans le
vide, valeur de conception) : les chutes réelles sont plus fortes aux grandes distances.

| Canon (véhicule) | Obus perforant | Obus explosif | Référence présumée | Certitude |
|---|---|---|---|---|
| 7,5 cm KwK 40 L/43 (`vehicle.ger.panzer_iv_f2`) | Pzgr. 39 : 740 m/s | Sprgr. 34 : 485 m/s | [FT] | incertain |
| 45 mm 20-K (`vehicle.sov.t_70`) | BR-240 : 760 m/s | O-240 : 335 m/s | [FT] | incertain |
| 45 mm M-42 (`vehicle.sov.m42_45mm`) | BR-240 : 870 m/s | O-240 : 335 m/s | [FT] | incertain |
| 2 cm KwK 30 (`vehicle.ger.sdkfz_222`) | Pzgr. : 780 m/s | Sprgr. : 900 m/s (ordre de grandeur) | [FT] | incertain |

## Antichar d'infanterie et mines (T-S5-07)

Chiffres de `data/base/weapons/anti_tank.json` et des obus `shell.sov.b32_ptrd`, `shell.ger.rpzb_54` et `shell.sov.tm_41`
de `shells.json`. Les pénétrations sont des valeurs usuelles citées de mémoire (**non vérifiées**, donc `incertain`).
Sont des **valeurs de conception**, jamais historiques : le temps de visée, les coups portés par l'équipe, la dispersion,
la hauteur de la bouche, la profondeur de la mine et le **calibre équivalent** de la charge de mine (le modèle explosif
de T-S5-03 tire la pénétration du calibre : 100 mm × 0,2 = 20 mm, de quoi percer un plancher de 6 à 10 mm).

| Arme ou mine | Obus | Pénétration à 0° retenue | Portée | Cadence | Référence présumée | Certitude |
|---|---|---|---|---|---|---|
| Fusil antichar PTRD-41 (`antitank.sov.ptrd_41`) | B-32, 14,5 mm, perforant | 40 / 25 / 15 / 9 / 5 (100 m usuel ; au-delà extrapolé) | 500 m | 6 s | [Z] | incertain |
| Raketenpanzerbüchse 54 (`antitank.ger.rpzb_54`) | roquette de 88 mm, charge creuse | 160 constant | 150 m | 10 s (conception) | [FT] | incertain |
| Mine TM-41 (`antitank.sov.tm_41`) | charge explosive, calibre équivalent 100 mm (conception) | 20 (calibre × 0,2) | sous le véhicule | une fois | [FT] (4 kg d'explosif, non utilisé par le modèle) | incertain |
