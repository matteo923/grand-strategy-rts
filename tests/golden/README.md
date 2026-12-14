# Golden

Valeurs de référence comparées par les tests ; règle 8 du `CLAUDE.md` racine : aucun golden modifié sans explication
dans la PR.

- `map_hashes.json` (T-S2-08) : hash de carte (`GeneratedMap.ComputeHash`, champ `map_hash` de l'en-tête `.tmap`) des
  4 profils de région pour les graines 0 et 1. Vérifié par `TacticalMapFileTests`. Change si le générateur, les profils
  (`data/base/map/region_profiles.json`), le hash ou `StateHasher` changent. Régénérer avec
  `dotnet run --project tools/Headless -- bake-map <fichier.tmap> --profile <id> --seed <n>` (champ `map_hash`).
- `penetration_cases.json` (T-S5-03) : tableau des cas de référence de `Ballistics.Penetrate` (obus jouets, tirage U donné :
  distance dans et hors table, angles de 0 à 85°, surcalibre, ricochet du perforant et de la charge creuse, explosif, trois
  aciers, face ouverte). Issue exacte, marge m à 1e-3 près, valeurs attendues calculées à la main hors C#. Vérifié par
  `BallisticsTests`. Change si les formules ou les règles (`data/base/vehicles/ballistics.json`) changent ; recalculer les
  valeurs attendues hors du code, jamais les recopier depuis la sortie du test.
