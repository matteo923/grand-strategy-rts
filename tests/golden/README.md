# Golden

Valeurs de référence comparées par les tests ; règle 8 du `CLAUDE.md` racine : aucun golden modifié sans explication
dans la PR.

- `map_hashes.json` (T-S2-08) : hash de carte (`GeneratedMap.ComputeHash`, champ `map_hash` de l'en-tête `.tmap`) des
  4 profils de région pour les graines 0 et 1. Vérifié par `TacticalMapFileTests`. Change si le générateur, les profils
  (`data/base/map/region_profiles.json`), le hash ou `StateHasher` changent. Régénérer avec
  `dotnet run --project tools/Headless -- bake-map <fichier.tmap> --profile <id> --seed <n>` (champ `map_hash`).
