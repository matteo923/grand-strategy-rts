# Note de session : 2026-12-08, T-S3-07 partie a démo jouable (40 soldats dans Unity)

## Contexte
- L'utilisateur n'avait rien à voir dans Unity après trois sprints (scène vide). Décision : règle 10 (chaque ticket visible),
  T-S3-07 avancé en version minimale juste après T-S3-02 (PR 21, fusionnée).

## Plan (5 lignes)
1. `InfantrySimulation` : soldats + mouvement derrière `ISimulation`, ordres `Move` en commandes.
2. Mise en place en données (`infantry_demo.json`) : 4 escouades de 10 au centre de la carte, cellules libres.
3. `SoldierDemoView` : 20 ticks/s, boîtes interpolées, sélection au cadre, clic droit, double clic = course.
4. Menu « GSR > Démo jouable » : scène `Demo.unity` avec carte, caméra RTS et soldats.
5. Capture CI de la démo + miniature base64 dans le journal pour la voir depuis le conteneur.

## Fait
- Sim, données, 9 tests NUnit, vue Unity, menu, capture CI (`-captureDemoOut`). `tools/check` vert (112 s).

## Décisions à valider
- Voir `HANDOFF.md`, entrée (T-S3-07a).

## Pièges rencontrés
- Artefacts CI illisibles depuis le conteneur (proxy) : miniature `CAPTURE-B64` dans le journal du job `unity`.
- Push forcé refusé après une fusion par rebase : nouvelle branche `claude/<sujet>-<horodatage>`.

## Mesures
- `tools/check` 112 s ; 9 tests ajoutés ; ~1 000 lignes neuves.

## Suite
- L'utilisateur essaie la démo dans l'éditeur. T-S3-03 Navigation ensuite (contournement des obstacles, visible dans la démo).
