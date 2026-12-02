# Index de la conception

Point d'entrée des specs de `docs/design/`. Une spec = un fichier de 600 lignes au plus
(roadmap, ch. 2). Vérifié par `tools/check-design-docs.sh`.

## Documents de référence

| Fichier | Contenu | Statut |
| --- | --- | --- |
| [roadmap.md](roadmap.md) | Plan de production : méthode (ch. 2), architecture (ch. 3), sprints, annexes (ch. 18) | Vivant |
| [00-prompt-source.md](00-prompt-source.md) | Prompt de conception d'origine (1er décembre 2026), copie conforme | Figé |
| [glossaire.md](glossaire.md) | Glossaire français / anglais des termes du jeu et du projet | Vivant |

## Chapitres du prompt source

Extraits sans retouche de `00-prompt-source.md`, un par section. Ils servent de point de départ
aux specs par système ; ils ne se modifient pas (le test les compare à la source).

| Fichier | Section | Sujets | Assemblies concernées |
| --- | --- | --- | --- |
| [01-vision.md](01-vision.md) | 1 | Concept, six piliers, leçons des jeux de référence | Toutes |
| [02-boucle.md](02-boucle.md) | 2 | Carte ↔ bataille, trois modes de résolution, filtre d'importance, temps suspendu | `Sim.Bridge` |
| [03-strategie.md](03-strategie.md) | 3 | Nations et carte, politique, diplomatie, économie, manpower, logistique, armées | `Sim.Strategic`, `AI.Strategic` |
| [04-recherche.md](04-recherche.md) | 4 | Arbre national, arbre militaire, règles de la recherche, concepteur de matériel | `Sim.Strategic` |
| [05-rts.md](05-rts.md) | 5 | Contrôle et IA subordonnée, infanterie, véhicules, appuis, terrain, vétérance, ères tactiques | `Sim.Tactical`, `AI.Tactical` |
| [06-pont.md](06-pont.md) | 6 | Carte → RTS, RTS → carte, auto-résolution honnête, curseur d'implication | `Sim.Bridge` |
| [07-chronologie.md](07-chronologie.md) | 7 | Six ères, scénarios de départ, factions, conditions de victoire | `data/` |
| [08-ia-ui-multi-mods.md](08-ia-ui-multi-mods.md) | 8 | Interface, IA, performance, multijoueur, mods, distribution, accessibilité | `AI.*`, `Net`, `Mod.API`, `Game.Presentation` |

## Restés dans le seul document source

- **Section 9, livrables et façon de répondre** : consigne adressée au modèle pour la phase de
  conception. Les livrables correspondants sont la roadmap et ses annexes.
- **Sources** : liste des pages consultées pour les avis de joueurs (titre « à ne pas copier dans
  le prompt »).

## Specs par système (à venir)

Les specs détaillées s'ajoutent ici sprint après sprint, une ligne par fichier, avec le chapitre
du prompt source dont elles partent.
