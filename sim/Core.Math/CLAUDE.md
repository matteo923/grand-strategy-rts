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
- (à compléter : vecteurs, PCG32, hachage)

## Pièges connus
- Multiplication et division de `Fix` : protéger contre le dépassement ; sinus, cosinus, racines par tables ou algorithmes entiers.
- (S1) Dépassement de `Fix` : exception sous `DEBUG` seulement ; en Release, bouclage silencieux mais déterministe.
- (S1) Dans `Core.Math`, `Math` désigne cet espace de noms, pas `System.Math` (interdit ici de toute façon).
- (S1) Tables trigonométriques calculées au chargement en entiers (Q2.62) : ne jamais les remplacer par des
  valeurs tirées de `double`.

## Tests
- Unitaires NUnit dans `tests/unit/` ; propriétés FsCheck (associativité, bornes, aller-retour) dans `tests/property/`.
