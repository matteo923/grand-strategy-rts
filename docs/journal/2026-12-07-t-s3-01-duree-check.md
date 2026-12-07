# Note de session : 2026-12-07, T-S3-01 Durée de tools/check sous le budget de 180 s

## Contexte
- Branche `claude/eager-brown-1p2u1f`, partie de `main` à `afa837f` ; sprint S3 (`docs/sprints/S3.md`). Hors ticket :
  le contrôle de durée de `tools/check` (180 s) a cassé la CI sur des runners lents (239 à 245 s, jobs 146341744624,
  146362273523, commit `60622fa`). Décision prise par délégation : budget maintenu et bloquant.

## Plan (5 lignes)
1. Mesurer chaque étape et chaque test de script (local, 2 cœurs, journaux CI lents et rapides).
2. Lancer NUnit et les tests de scripts en parallèle, sorties imprimées dans l'ordre.
3. Supprimer les builds redondants des scripts (`HEADLESS_COMPILE=1` quand `tools/check` vient de compiler).
4. Ne recompiler que ce que l'étape `determinisme` compare ; ne pas rejouer le harnais déjà joué.
5. Mesurer avant/après à froid, `tools/check` et `tools/test-check.sh` verts, `HANDOFF.md`.

## Fait
- `tools/check` : étape `tests` en parallèle (scripts en `nice -n 19`), recompilations limitées aux assemblies de `sim/`
  (filtre de solution temporaire), sortie du harnais reprise de `test-determinisme.sh`.
- `tools/test-{validate-data,headless,determinisme,perf}.sh` : build sauté si `HEADLESS_COMPILE` ; `test-determinisme.sh`
  écrit la sortie du harnais dans `DETERMINISME_SORTIE` (seulement si deux exécutions identiques) ; `test-validate-data.sh`
  appelle la DLL.
- Contrôles : `tools/check` vert, `tools/test-check.sh` vert, script saboté → échec à l'étape `tests`.

## Décisions à valider
- Harnais non rejoué par l'étape `determinisme` ; recompilations sans les tests ni `Tools.Headless` ; NUnit en parallèle
  avec priorité ; budget relatif à la vitesse de la machine si un runner lent dépasse encore (reportées dans HANDOFF.md).

## Pièges rencontrés
- Mesures faussées par une quinzaine de serveurs `VBCSCompiler` et nœuds MSBuild restés actifs (`dotnet build-server
  shutdown` ne les arrêtait pas) : mesurer après `pkill -f dotnet`. Règle ajoutée à CLAUDE.md : non.
- En parallèle sans priorité, `Generate_512` (chronométré, < 1,5 s par carte) double de durée sur 2 cœurs : risque sur
  runner lent ; d'où `nice -n 19` pour les scripts.
- `tools/check-ci.sh` exige le texte `dotnet test "$sln"` dans `tools/check` : fonction `nunit` plutôt qu'une chaîne.

## Mesures
- 2 cœurs à froid : 114-115 s → 73-74 s ; 4 cœurs : 54 s. Projection runner lent : ~150 à 160 s (239 avant).

## Suite
- Vérifier la durée sur le job CI `tools/check` de la PR (relancer jusqu'à tomber sur un runner lent si besoin).
- Prochain ticket : T-S3-02 Mouvement.
