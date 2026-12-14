# Core.Math

Squelette (T-S0-02) : à compléter quand l'assembly prend forme. Règles générales :
[CLAUDE.md racine](../../CLAUDE.md) ; architecture : chapitre 3 de la [roadmap](../../docs/design/roadmap.md).

## Rôle
- Point fixe `Fix` (Q32.32 dans un `long`), vecteurs, géométrie, RNG PCG32, hachage, tables trigonométriques.

## Dépendances
- Autorisées : aucune.
- Aucune référence Unity (`noEngineReferences: true`) ; aucune dépendance vers une couche supérieure.

## Conventions
- Espace de noms racine : `Core.Math`.
- Interdits du `CLAUDE.md` racine (float, double, System.Random, horloge, dictionnaire non trié…).
- `Fix` (T-S1-01) : Q32.32, champ `Raw` ; `*` et `/` arrondis au plus proche ; conversions explicites seulement
  (`(Fix)int`, `(int)fix` tronque vers zéro, `FromRatio`, `FromRaw`). `FixMath` : `Sqrt`, `Sin`, `Cos`, `Atan2`.
- `UInt128Ops` (interne) : produit 64 x 64 et division 128 / 64 (netstandard2.1 n'a pas `UInt128`).
- Vecteurs et géométrie (T-S1-02) : `FVec2`, `FVec3` (opérateurs, `Dot`, `Cross`, `Length`, `Normalized`),
  `FBounds2` (boîte alignée, bords inclus), `Geometry` (`SegmentSegment`, `SegmentCircle`, `PointInPolygon`, bord
  dedans), `GridTraversal` (DDA d'Amanatides-Woo, struct sans allocation, coin traversé : x avant y).
- `OrientedBox` (T-S5-02) : boîte 3D à cap (rotation autour de z), `IntersectSegment` par plaques avec bornes en fractions
  comparées par produits croisés (une seule division, à la fin) ; face d'entrée `BoxFace` (`Inside` si départ dedans).
- `Pcg32` (T-S1-03) : classe (jamais de copie de flux), identique à pcg-c-basic ; `ForStream(graine, nom)` pour chaque
  système, `NextUInt(borne)` par rejet, `NextInt`, `NextFix` [0, 1), `Shuffle` (Fisher-Yates), `Save`/`Restore`
  (`Pcg32State`, incrément impair).
- Hachage (T-S1-04) : `XxHash64.Hash(octets, graine)` identique à `XXH64` de xxhash.c ; `StateHasher` (classe) =
  xxHash64 en flux, `Write` en little-endian à largeur fixe (`int` 4, `long` 8, `bool` 1, `Fix` = `Raw`, chaîne =
  longueur + UTF-16), `Digest()` non destructif, `Reset(graine)`. Écrire les champs dans un ordre fixe, trié par identifiant.

## Pièges connus
- Multiplication et division de `Fix` : protéger contre le dépassement ; sinus, cosinus, racines par tables ou algorithmes entiers.
- (S1) Dépassement de `Fix` : exception sous `DEBUG` seulement ; en Release, bouclage silencieux mais déterministe.
- (S1) Dans `Core.Math`, `Math` désigne cet espace de noms, pas `System.Math` (interdit ici de toute façon).
- (S1) Tables trigonométriques calculées au chargement en entiers (Q2.62) : ne jamais les remplacer par des
  valeurs tirées de `double`.
- (S1) Domaine de la géométrie : coordonnées et différences sous 2^15 (produits sous 2^31). Au-delà, `Fix` déborde
  (exception en Debug). Ne pas écrire de discriminant b^2 - 4ac : projeter sur la droite (voir `SegmentCircle`).
- (S1) Décisions géométriques par signes de produits vectoriels, pas par division : la division arrondit au plus proche
  (ex. `GridTraversal.CellOf` corrige `Floor(v / c)`).
- (S1) Dérivation de `Pcg32.ForStream` (FNV-1a 64 du nom, SplitMix64) figée : la modifier change toutes les parties
  et tous les replays. Ne jamais utiliser `string.GetHashCode` (RS0030) ni `%` sans rejet pour un tirage borné.
- (S1) xxHash64 : `PRIME64_1` vaut `0x9E3779B185EBCA87` (…791), pas 11400714785074694797 (…797, constante du générateur
  de tampon de `xsum_sanity_check`). Constantes en hexadécimal, comme dans xxhash.h.
- (S1) Format d'écriture de `StateHasher` figé : le changer change tous les hashs d'état, golden et replays.

## Tests
- Unitaires NUnit dans `tests/unit/` ; propriétés FsCheck (associativité, bornes, aller-retour) dans `tests/property/`.
