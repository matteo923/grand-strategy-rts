<!-- Définition de terminé : copie conforme de l'annexe D du chapitre 18 de docs/design/roadmap.md (vérifiée par tools/check-modeles.sh). -->
# Définition de terminé

Source : annexe D, [roadmap, chapitre 18](../design/roadmap.md#18-annexes). Ne pas modifier le texte ci-dessous : changer la roadmap d'abord.
Usage : liste à recopier dans la description de la PR et à cocher (`- [ ]`) avant la fusion.
Le résumé en 15 lignes est dans le `CLAUDE.md` racine (« Définition de « fini » »).

Un ticket est terminé quand **toutes** les cases sont cochées :

- Les tests d'acceptation passent, et ils ont été écrits depuis la spécification.
- `tools/check` est vert (formatage, analyseurs, tests, données).
- Aucune API interdite, aucun avertissement du compilateur nouveau.
- Les golden n'ont pas changé, ou le changement est expliqué dans la PR.
- Les valeurs de jeu sont dans `data/` avec leur schéma et leur source.
- Le texte visible est localisé (clés, aucun texte en dur).
- Les budgets de performance du chapitre 12 sont respectés sur le banc d'essai.
- Les infobulles `ExplainedValue` détaillent chaque chiffre affiché.
- La documentation du module et `HANDOFF.md` sont à jour.
- Pour une fonction visible : une démo de moins de 3 minutes l'illustre.

Un **sprint** est terminé quand ses tickets le sont, que la démo du sprint a été jouée par un humain et que les risques ont été relus (chapitre 17).
