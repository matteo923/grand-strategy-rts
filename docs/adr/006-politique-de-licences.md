# ADR-006 : politique de licences des assets et des données externes

- Statut : accepté
- Date : 2026-12-02
- Ticket : T-S0-08 (registre et contrôle en CI : T-S0-10)

## Contexte
Le projet utilisera des assets achetés, générés par IA puis retouchés, des polices, des sons,
de la musique et des jeux de données géographiques et historiques. Diffusion prévue : d'abord
entre amis, avec une publication sur Steam toujours possible (décision du 2026-12-02). Un seul
asset sans droit d'usage commercial bloquerait une sortie Steam (risque R17, ch. 17).

## Décision
- Toute ressource d'origine externe (modèle, texture, son, musique, police, image, données de
  carte ou historiques, bibliothèque de code) exige une licence autorisant l'usage commercial
  dans un jeu vendu, la modification et la redistribution sous forme compilée.
- Refusées : licences non commerciales (CC BY-NC…), « usage personnel », sans licence écrite,
  partage à l'identique contaminant (CC BY-SA, GPL) pour les assets et le code embarqué, sauf
  ADR dédié. Acceptées : domaine public, CC0, CC BY (attribution dans les mentions), MIT, BSD,
  Apache 2.0, zlib, licences commerciales de marketplace (Unity Asset Store, etc.) et achats
  avec contrat.
- Registre unique : `docs/assets-licences.csv` (chemin, source, licence, auteur, date, usage
  commercial). Il remplace le `ASSETS.md` cité dans la roadmap ; le fichier de mentions tierces
  (S42) en sera généré. Aucun asset n'entre dans le dépôt sans sa ligne : la CI échoue sinon.
- Génération assistée par IA : outil, date et conditions d'utilisation de l'outil notés dans le
  registre ; retouche humaine avant intégration ; jamais de reproduction d'assets de jeux existants.
- Les jeux de données sont inscrits avec le texte de leur licence avant tout usage (S28).
- Le code du projet reste privé ; les dépendances NuGet et Unity suivent la même règle.

## Conséquences
- Ajouter un asset demande une ligne de registre et une vérification humaine de la licence.
- Les marques actuelles, personnes réelles et symboles sensibles relèvent d'un avis juridique
  avant la phase 6 (ch. 14.6) : hors du périmètre de ce registre.
- Retrait immédiat de tout asset dont la licence devient douteuse, consigné dans le registre.
