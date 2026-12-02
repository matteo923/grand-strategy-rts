# ADR-002 : nombres en point fixe Q32.32 et aléatoire PCG32

- Statut : accepté
- Date : 2026-12-02
- Ticket : T-S0-08 (garde-fous : T-S0-06 ; implémentation : T-S1-01)

## Contexte
Le lockstep, les replays et les sauvegardes exigent qu'une même entrée donne le même état, au bit
près, sur toutes les machines, tous les compilateurs et toutes les versions. Les flottants IEEE
ne le garantissent pas en C# (précision intermédiaire, JIT, fonctions mathématiques de la
bibliothèque standard, `MathF`). `System.Random` change d'algorithme entre versions de .NET.

## Décision
- Dans `sim/`, toute valeur de gameplay est un entier ou un `Fix` : Q32.32 stocké dans un `long`
  (32 bits de partie entière signée, 32 bits de fraction, résolution 2^-32).
- Multiplication et division protégées contre le dépassement ; dépassement détecté dans les
  builds de test. Conversions explicites uniquement.
- Sinus, cosinus, `Atan2` par tables ; racine carrée par algorithme entier (Newton).
- Aucun `float` ni `double` dans `sim/` : les flottants n'existent que dans la présentation,
  qui convertit `Fix` en `float` pour l'affichage, jamais l'inverse vers la simulation.
- Aléatoire : PCG32, un flux nommé par système (`tir`, `ia`, `evenements`, `carte`…), graine et
  état dans le snapshot. `System.Random` interdit.
- Horloge réelle, `Guid.NewGuid` et `string.GetHashCode` interdits ; hachage maison stable.
- Application au build, en erreur : `Microsoft.CodeAnalysis.BannedApiAnalyzers` 3.3.4 avec
  `sim/BannedSymbols.txt` (RS0030), complété par l'analyseur maison `tools/Analyzers`
  (GSR0001 : `float`/`double` sous toutes leurs formes ; GSR0002 : `UnityEngine`/`UnityEditor`),
  car la 3.3.4 ne voit ni les déclarations `float` ni les espaces de noms.

## Conséquences
- Un `float` ajouté dans `Core.Sim` fait échouer le build (`tools/test-analyseurs.sh`).
- Plage d'environ ±2,1 milliards et précision de 2,3e-10 : suffisant pour des mètres, des heures
  et des quantités économiques ; les grandeurs plus grandes passent en entiers 64 bits.
- Coût CPU de la multiplication 128 bits à surveiller dans les boucles chaudes (budgets ch. 12).
- Toute nouvelle API interdite doit avoir son cas dans `tools/test-analyseurs.sh` : une ligne mal
  écrite de `BannedSymbols.txt` est ignorée en silence.
- Les tests (`tests/`) peuvent utiliser `double` pour comparer `Fix` à une référence.
