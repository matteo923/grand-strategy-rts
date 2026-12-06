# Golden (références figées)

Un golden ne change jamais sans explication dans la PR (interdit 8 de `CLAUDE.md`). Ajoutés à la clôture de S1.

- `determinisme.txt` : sortie attendue de `tools/determinisme.sh`, suivie de l'empreinte SHA-256 d'un replay enregistré
  (`replay record --seed 1933 --entities 5003 --ticks 300`). La CI (job `hash-comparaison`) exige Linux = Windows = ce
  fichier ; `tools/test-sprint-s1.sh` le compare à la machine locale.
- `replay-jouet-1933-5003x300.gsrp` : ce replay, enregistré sous Linux (simulation jouet version 2, 300 ticks, 30
  commandes, 3 points de contrôle). La CI le vérifie sous Linux et sous Windows (`replay verify … --entities 5003`).

Mise à jour, seulement quand les règles de la simulation jouet changent (nouvelle version de `ToyWorld`) :
`tools/determinisme.sh > tests/golden/determinisme.txt`, puis `replay record` du fichier ci-dessus et ajout de sa ligne
`replay seed=1933 entities=5003 ticks=300 sha256=<empreinte>`.
