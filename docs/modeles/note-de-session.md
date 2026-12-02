<!-- Gabarit de note de session : pas d'annexe dans la roadmap ; tiré des annexes B et C du chapitre 18 (vérifié par tools/check-modeles.sh). -->
# Gabarit de note de session

Une note par session de travail d'Opus, rangée dans `docs/journal/` sous le nom
`AAAA-MM-JJ-t-sxx-nn.md` (date de la session, ticket en minuscules ; suffixe `-2`, `-3`… si plusieurs
sessions le même jour sur le même ticket). Le titre et les sections du bloc sont obligatoires et dans
cet ordre (`tools/check-modeles.sh`) ; la date du titre est celle du nom de fichier.

La note garde la trace de la séance ; [HANDOFF.md](../../HANDOFF.md) ([gabarit](handoff.md)) reste
l'état courant du projet. Ce qui doit survivre à la session (décision à valider, piège, mesure) est
reporté dans `HANDOFF.md` ; un piège qui devient une règle va aussi dans `CLAUDE.md`.
Pas d'identifiant de modèle ni de donnée personnelle dans la note.

```text
# Note de session : <AAAA-MM-JJ>, T-Sxx-nn <titre court du ticket>

## Contexte
- Branche, commit de départ, sprint (docs/sprints/Sxx.md), ADR lus.

## Plan (5 lignes)
1. ...

## Fait
- Fichiers créés ou modifiés, tests d'acceptation (rouges d'abord, puis verts).

## Décisions à valider
- Question, option choisie, alternative, conséquence (reportées dans HANDOFF.md).

## Pièges rencontrés
- Symptôme, cause, contournement ; règle ajoutée à CLAUDE.md (oui / non).

## Mesures
- Durée de tools/check, taille de la PR (lignes neuves, fichiers modifiés).

## Suite
- Prochaine action précise, prochain ticket recommandé.
```
