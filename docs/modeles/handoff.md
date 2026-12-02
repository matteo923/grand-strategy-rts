<!-- Gabarit de `HANDOFF.md` : copie conforme de l'annexe C du chapitre 18 de docs/design/roadmap.md (vérifiée par tools/check-modeles.sh). -->
# Gabarit de `HANDOFF.md`

Source : annexe C, [roadmap, chapitre 18](../design/roadmap.md#18-annexes). Ne pas modifier le bloc : changer la roadmap d'abord.

Usage : `HANDOFF.md` (racine du dépôt) est réécrit à la fin de chaque ticket d'après ce
gabarit. Les sections ci-dessous sont obligatoires et dans cet ordre (`tools/check-modeles.sh`) ;
on peut en intercaler d'autres (« Décisions prises », « Commandes utiles »). Le titre peut porter un
complément après `sprint Sxx` (par exemple le dernier ticket).

```text
# HANDOFF : état au <date>, sprint Sxx

## Fait
- T-Sxx-01 (PR #n) : ...

## En cours
- Branche, état, prochaine action précise.

## Décisions à valider par l'humain
- Question, option choisie, alternative, conséquence.

## Pièges rencontrés et règles ajoutées à CLAUDE.md
- ...

## Dette connue
- Description, ticket créé (oui / non).

## Mesures
- Durée de tools/check, ticks par seconde (tactique, stratégie), mémoire.

## Prochain ticket recommandé
- T-Sxx-nn et pourquoi.
```
