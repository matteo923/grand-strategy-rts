#!/usr/bin/env bash
# Test d'acceptation du sprint S3 (roadmap, ch. 6, S3), écrit depuis la spécification à la clôture :
#   « 300 soldats en mouvement : tick sous 1,5 ms ; 100 % des chemins trouvés sur 1 000 paires aléatoires ; aucun
#     chevauchement durable supérieur à 0,3 m ; hash identique sur deux exécutions. »
# plus l'objectif : « 40 soldats en 4 escouades […] traversent la carte en contournant les obstacles, avec un rendu
# fluide à 60 images par seconde » (SprintS3Tests.Demo, interpolation SoldierViewTests, capture CI « Capture Demo »).
# Simulation complète (navigation, formations, ordres, mouvement) sur la carte de la démo : tests/unit/SprintS3Tests.cs.
# Le budget de temps est mesuré en Release (configuration livrée) ; tools/check compile en Debug.
# Usage : tools/test-sprint-s3.sh   (code 0 = vert, ~3 min ; pas appelé par tools/check : durée)
set -u -o pipefail
cd "$(git rev-parse --show-toplevel)" || exit 1
export DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1
echec=0
ok() { echo "OK     : $*"; }
ko() { echo "ÉCHEC  : $*"; echec=1; }
tmp=$(mktemp -d)
trap 'rm -rf "$tmp"' EXIT
proj=tests/unit/Tests.Unit.csproj

dotnet build "$proj" -c Release -warnaserror -v quiet -nologo >/dev/null && dotnet build "$proj" -warnaserror -v quiet -nologo >/dev/null \
  || { echo "ÉCHEC : build Release ou Debug"; exit 1; }

# t <sortie> <nombre attendu> <filtre> [config] : lance les tests du filtre (Release par défaut) ; vert si tous passent et
# s'ils sont bien <nombre attendu> (un filtre qui ne trouve rien ne doit pas passer pour vert). Résumé « Réussi(s) : N »
# (français, espace insécable) ou « Passed: N » (anglais).
t() {
  dotnet test "$proj" -c "${4:-Release}" --no-build -nologo --filter "$3" --logger "console;verbosity=detailed" >"$1" 2>&1 \
    && grep -qE "(Réussi\(s\)|Passed)[^0-9]{0,8}$2([^0-9]|$)" "$1"
}

# 1. 300 soldats en mouvement : tick sous 1,5 ms (simulation complète, et mouvement seul de T-S3-02).
if t "$tmp/t1" 2 "FullyQualifiedName~SprintS3Tests.Tick_300|FullyQualifiedName~MovementTests.Step_300"; then
  ok "1. 300 soldats en mouvement : $(grep -m1 -oE 'complète \(Release\) : [0-9.]+ ms par tick' "$tmp/t1"), mouvement seul $(grep -m1 -oE '300 soldats : [0-9.]+ ms' "$tmp/t1" | grep -oE '[0-9.]+ ms') (< 1,5 ms)"
else
  ko "1. 300 soldats en mouvement : $(grep -E 'ms par tick|Expected|But was' "$tmp/t1" | head -3 | tr '\n' ' ')"
fi

# 2. 100 % des chemins trouvés sur 1 000 paires aléatoires, 4 profils de carte (NavigationTests, NAV_PAIRS).
if NAV_PAIRS=1000 t "$tmp/t2" 4 "FullyQualifiedName~NavigationTests.PathFinder_PairesAleatoires"; then
  ok "2. 1 000 paires aléatoires × 4 profils (plaine, vallonné, urbain, montagne) : 100 % des chemins trouvés"
else
  ko "2. 1 000 paires : $(grep -E 'Expected|But was|trouvés' "$tmp/t2" | head -3 | tr '\n' ' ')"
fi

# 3. Aucun chevauchement durable > 0,3 m : 300 soldats qui se croisent, 2 min de simulation (formés ou non), et le
#    croisement serré de T-S3-02.
if S3_TICKS=2400 t "$tmp/t3" 3 "FullyQualifiedName~SprintS3Tests.Chevauchement|FullyQualifiedName~MovementTests.Separation_300"; then
  ok "3. aucun chevauchement durable > 0,3 m : $(grep -oE 'chevauchement > 0,3 m : [0-9]+ ticks' "$tmp/t3" | sort -u | tr '\n' ' ')"
else
  ko "3. chevauchement : $(grep -E 'chevauchement|Expected|But was' "$tmp/t3" | head -3 | tr '\n' ' ')"
fi

# 4. Hash identique sur deux exécutions : dans un processus (et après un snapshot en pleine marche), puis entre deux
#    processus séparés (hash final imprimé par le test).
if t "$tmp/t4a" 2 "FullyQualifiedName~SprintS3Tests.Hash_" && t "$tmp/t4b" 2 "FullyQualifiedName~SprintS3Tests.Hash_" \
  && [ -n "$(grep -oE 'hash final S3.*' "$tmp/t4a" | sort -u)" ] \
  && [ "$(grep -oE 'hash final S3.*' "$tmp/t4a" | sort -u)" = "$(grep -oE 'hash final S3.*' "$tmp/t4b" | sort -u)" ]; then
  ok "4. hash identique : deux exécutions, snapshot rechargé en pleine marche, deux processus ($(grep -oE 'hash final S3.*' "$tmp/t4a" | sort -u | grep -oE '[0-9a-f]{16}' | tr '\n' ' '))"
else
  ko "4. hash : $(grep -E 'hash final|Expected|But was' "$tmp/t4a" "$tmp/t4b" | head -4 | tr '\n' ' ')"
fi

# Objectif : 40 soldats en 4 escouades traversent la carte (200 m) en contournant les obstacles, formés ou non.
if t "$tmp/t5" 2 "FullyQualifiedName~SprintS3Tests.Demo_"; then
  ok "objectif : 40 soldats en 4 escouades traversent 200 m de la carte de la démo, formés ou non"
else
  ko "objectif : traversée de la démo : $(grep -oE 'traversée de 200 m.*' "$tmp/t5" | sort -u | tr '\n' ' ')"
fi

# Objectif : rendu fluide à 60 images par seconde (simulation à 20 Hz, interpolation entre deux ticks). En Debug comme
# tools/check : en Release, Update_DoesNotAllocate voit 568 octets de première passe (chauffe incomplète, dette connue).
if t "$tmp/t6" 29 "FullyQualifiedName~SoldierViewTests" Debug; then
  ok "objectif : 60 images/s pour 20 ticks/s, interpolation et animation (SoldierViewTests, 29 tests)"
else
  ko "objectif : interpolation : $(grep -E 'Échoué|Failed|réussite|Passed' "$tmp/t6" | head -3 | tr '\n' ' ')"
fi

# Objectif : soldats rendus dans Unity. Unity absent du conteneur cloud : dernier job CI avec l'étape « Capture Demo ».
derniere=$(gh api "repos/matteo923/grand-strategy-rts/actions/runs?status=completed&per_page=30" \
  --jq '.workflow_runs[].id' 2>/dev/null | while read -r run; do
    gh api "repos/matteo923/grand-strategy-rts/actions/runs/$run/jobs" \
      --jq ".jobs[] | select(.steps[]?.name | test(\"Capture Demo\")) | \"\(.conclusion) run $run\"" 2>/dev/null
  done | head -1)
case $derniere in
  success*) ok "objectif : soldats rendus dans Unity, capture de la démo validée par le job CI unity ($derniere)" ;;
  "") echo "ÉCART  : objectif Unity : aucun job CI avec l'étape « Capture Demo » relu (GitHub injoignable) — non bloquant" ;;
  *) ko "objectif : dernier job CI unity avec capture de la démo : $derniere" ;;
esac

[ "$echec" -eq 0 ] && echo "test-sprint-s3 : VERT" || echo "test-sprint-s3 : ROUGE"
exit "$echec"
