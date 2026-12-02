<!-- Gabarit de ticket : copie conforme de l'annexe A du chapitre 18 de docs/design/roadmap.md (vérifiée par tools/check-modeles.sh). -->
# Gabarit de ticket

Source : annexe A, [roadmap, chapitre 18](../design/roadmap.md#18-annexes). Ne pas modifier le bloc : changer la roadmap d'abord.

Usage : copier le bloc ci-dessous dans le brief du sprint (`docs/sprints/Sxx.md`) ou dans la
description de l'issue, puis remplacer chaque champ. Un ticket = une branche = une PR.
La définition de terminé est dans [termine.md](termine.md).

```text
# T-Sxx-nn : Titre court
Objectif : une phrase, observable en jeu ou par un test.
Lire d'abord : docs/sprints/Sxx.md, docs/adr/00NN-xxx.md, sim/Chemin/Fichier.cs
               (6 fichiers au plus)
Périmètre : fichiers à créer ou modifier (6 au plus) ; fichiers interdits.
Spécification : règles, formules, formats de données, cas limites.
Tests d'acceptation (écrits AVANT le code) :
  1. ...
  2. ...
Contraintes : déterminisme (Fix, PCG32 nommé, aucune API interdite),
              zéro allocation dans la boucle chaude, valeurs de jeu dans data/.
Hors périmètre : ce qu'on ne fait pas ici.
Taille : S (moins de 300 lignes) ou M (300 à 800). Au-delà, découper.
Définition de terminé : annexe D.
```
