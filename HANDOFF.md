# HANDOFF

## Dernier ticket : T-S0-01 Dépôt et arborescence (sprint S0) — terminé

**Fait**
- Dépôt Git initialisé sur la branche `main`, Git LFS 3.4.1 activé (`git lfs install --local`).
- Arborescence du chapitre 3 créée, `.gitkeep` dans chaque dossier vide.
- `.gitignore` : règles Unity limitées à `/unity/` (les `.csproj` générés par Unity sont ignorés, ceux de `sim/` et `tests/` restent versionnés) + `bin/`, `obj/` .NET.
- `.gitattributes` : `eol=lf` partout (sauf `.ps1/.cmd/.bat` en CRLF), `unityyamlmerge` pour les YAML Unity, LFS pour `*.fbx *.png *.wav *.psd` (insensible à la casse).
- Test d'acceptation : `tools/check-tree.sh` (arborescence, ignore, LFS, fins de ligne, branche, format des commits). À appeler depuis `tools/check` (T-S0-05).

**Non fait / bloquants**
- Aucun dépôt GitHub distant lié à la session : rien n'a été poussé. Ajouter le remote puis `git push -u origin main`.
- Protection de `main` : à configurer à la main sur GitHub (voir ci-dessous).
- `roadmap.md` et `prompt-source.md` absents du dossier de travail : rien à déplacer. `docs/design/roadmap.md` reste à déposer.

**Protection de `main` à configurer (GitHub → Settings → Branches / Rules)**
- Exiger une pull request avant fusion (1 approbation, revues périmées annulées).
- Exiger le passage des contrôles d'état (job de CI de T-S0-04) et une branche à jour.
- Historique linéaire ; interdire force-push et suppression ; inclure les administrateurs.

## Décisions à valider
- Le test du ticket est un script bash (`tools/check-tree.sh`), pas un test .NET : le cadre de test C# est fixé par l'ADR (T-S0-08), il n'est pas présumé ici.
- Types de commit autorisés : `feat fix chore docs test refactor perf build ci data` ; système en minuscules `[a-z0-9.-]`.
- Seuls fbx/png/wav/psd passent par LFS (liste du ticket) ; d'autres binaires (`.tga`, `.ogg`, `.exr`…) à ajouter plus tard si besoin.

## Prochain ticket
T-S0-02 `CLAUDE.md`.
