# ADR-004 : valeurs de jeu en JSON validé par schéma

- Statut : accepté
- Date : 2026-12-02
- Ticket : T-S0-08 (validateur provisoire : T-S0-04 ; registre et lecteur : T-S1-07)

## Contexte
Le jeu est modable et repose sur des milliers de valeurs historiques qui doivent être sourcées,
relues par un humain et équilibrées sans recompiler. Une valeur codée en dur ne se mode pas,
ne se source pas et se perd dans les revues. Les extensions jusqu'en 1980 ajoutent du contenu,
jamais de systèmes : tout ce qui varie doit donc être une donnée.

## Décision
- Aucune valeur numérique de gameplay dans le code : tout vient de `data/`.
- Format : JSON strict, UTF-8 sans BOM, clés uniques. CSV autorisé pour les tables (Core.Data).
- Un fichier `data/base/<domaine>/<nom>.json` a son schéma `data/schemas/<nom>.schema.json`
  (JSON Schema) ; un fichier sans schéma ou qui ne le respecte pas est refusé par la validation.
- Chaque donnée chiffrée historique porte une source (`sources`, renvoi vers la bibliographie de
  `docs/historical/`) et une certitude (`certain`, `probable`, `incertain`). Jamais de chiffre
  inventé : sans source, la valeur est marquée `incertain`.
- Identifiants stables en `snake_case` à points (`unit.ger.panzer_iv_f2`), convertis en entiers
  triés au chargement ; la simulation ne manipule que ces entiers.
- Mods : `mods/<id>/` superposé à `data/base/`, fusion par identifiant avec `replace`, `merge`,
  `remove` ; mêmes schémas, même validation.
- Textes visibles : clés de localisation dans `data/loc/<langue>/` (FR et EN dès le départ).
- Les nombres décimaux des fichiers sont convertis en `Fix` au chargement par un algorithme
  entier, jamais via `double` ([ADR-002](002-point-fixe-q32-32.md)).

## Conséquences
- La validation fait partie de `tools/check` et de la CI : `tools/validate-data.py` en attendant
  le verbe `validate-data` de `Tools.Headless` (S1).
- Le choix de la bibliothèque JSON et de la version de JSON Schema est un ADR de T-S1-07.
- Les schémas sont la documentation des moddeurs (documentation générée par `Mod.API`).
- Le chargement coûte du temps au démarrage : cache binaire envisageable, avec le JSON comme source.
- Une release ne peut contenir plus de 15 % de valeurs `incertain` dans les catégories
  d'équilibrage (ch. 14) : le validateur les compte.
