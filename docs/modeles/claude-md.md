<!-- Gabarit de `CLAUDE.md` : copie conforme de l'annexe E du chapitre 18 de docs/design/roadmap.md (vérifiée par tools/check-modeles.sh). -->
# Gabarit de `CLAUDE.md`

Source : annexe E, [roadmap, chapitre 18](../design/roadmap.md#18-annexes). Ne pas modifier le bloc : changer la roadmap d'abord.

Usage : squelette du `CLAUDE.md` racine (200 lignes au plus, `tools/check-claude-md.sh`). Les
`CLAUDE.md` d'assembly (`sim/<Assembly>/`, `tools/Headless/`, `unity/`) suivent les sections
Rôle, Dépendances, Conventions, Pièges connus, Tests. Note : `docs/design/architecture.md` n'existe
pas encore ; le `CLAUDE.md` racine renvoie au chapitre 3 de la roadmap.

```text
# Projet : jeu de grande stratégie et RTS tactique 1933-1980

## Vision en 5 lignes
## Architecture (assemblies, flux de données) : voir docs/design/architecture.md
## Commandes
- tools/check : vérification complète avant commit
- dotnet test : tests de la simulation
- Tools.Headless simulate | calibrate | validate-data | bake-map | replay | hash | bench

## Règles non négociables
1. La simulation n'utilise ni float ni double : Fix (Q32.32).
2. Un flux aléatoire nommé par système (PCG32), jamais System.Random.
3. Itération en ordre stable (tableaux triés), jamais sur un dictionnaire.
4. Une commande est horodatée par tick ; replay = graine + commandes.
5. Aucune valeur de jeu dans le code : données JSON validées par schéma.
6. Chaque chiffre affiché a un ExplainedValue.
7. Zéro allocation dans la boucle chaude.

## Conventions
- Noms : fichiers, espaces de noms, identifiants de données (snake_case).
- Un ticket = une branche = une PR de 800 lignes au plus.

## Pièges connus (ajoutés au fil des sprints)
- ...

## Où chercher
- Specs : docs/sprints/ ; décisions : docs/adr/ ; état : HANDOFF.md
```
