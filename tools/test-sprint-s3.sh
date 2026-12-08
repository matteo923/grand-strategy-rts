#!/usr/bin/env bash
# Test d'acceptation du sprint S3 (roadmap, ch. 6, S3), écrit depuis la spécification à la clôture :
#   1. 300 soldats en mouvement : tick sous 1,5 ms (chaîne complète ordres, navigation, formations, mouvement) ;
#   2. 100 % des chemins trouvés sur 1 000 paires aléatoires (carte générée 512×512) ;
#   3. aucun chevauchement durable supérieur à 0,3 m (300 soldats, chaîne complète, et croisement de 2 × 150) ;
#   4. hash identique sur deux exécutions (chaîne complète, et mouvement avec rechargement d'un snapshot) ;
# plus l'objectif : les escouades traversent la carte en contournant les obstacles (30 escouades, 150 m), 40 soldats
# rendus dans Unity (preuve réelle : capture Soldiers.png du job CI unity, relue sur GitHub).
# Usage : tools/test-sprint-s3.sh   (code 0 = vert, ~1 min ; pas appelé par tools/check : durée et mesures chronométrées)
set -u -o pipefail
cd "$(git rev-parse --show-toplevel)" || exit 1
export DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1
echec=0
ok() { echo "OK     : $*"; }
ko() { echo "ÉCHEC  : $*"; echec=1; }
tmp=$(mktemp -d)
trap 'rm -rf "$tmp"' EXIT

dotnet build sim/Sim.sln -warnaserror -v quiet -nologo >/dev/null || { echo "ÉCHEC : build"; exit 1; }

# Joue les tests NUnit du filtre (Explicit compris : nommés par le filtre), journal détaillé dans $tmp/$1.
nunit() {
  local nom=$1 filtre=$2
  shift 2
  env "$@" dotnet test tests/unit/Tests.Unit.csproj --no-build -nologo --filter "$filtre" \
    --logger "console;verbosity=detailed" >"$tmp/$nom" 2>&1
}
mesure() { grep -h "$2" "$tmp/$1" | head -1 | sed 's/^ *//'; }

# 1. Tick sous 1,5 ms : 300 soldats, 30 escouades, chaîne complète, moyenne hors chauffe.
if nunit t1 "FullyQualifiedName~SprintS3Tests.Sprint_300SoldatsEnMouvement" \
  && nunit t1b "FullyQualifiedName~MovementTests.Step_300SoldatsEnMouvement"; then
  ok "1. tick sous 1,5 ms : $(mesure t1 'chaîne complète') | mouvement seul : $(mesure t1b '300 soldats :')"
else
  ko "1. tick sous 1,5 ms : $(mesure t1 'chaîne complète') $(grep -h -A3 'Failed ' "$tmp/t1" "$tmp/t1b" | head -4 | tr '\n' ' ')"
fi

# 2. 1 000 paires aléatoires : tous les chemins entre cellules d'une même composante trouvés, aucun entre composantes.
if nunit t2 "FullyQualifiedName~NavigationTests.Paires_CarteGeneree" NAV_PAIRS=1000 && grep -q "(1000 paires)" "$tmp/t2"; then
  ok "2. 1 000 paires aléatoires : $(mesure t2 'chemins trouvés')"
else
  ko "2. 1 000 paires aléatoires : $(mesure t2 'chemins trouvés') $(grep -h -A3 'Failed ' "$tmp/t2" | head -4 | tr '\n' ' ')"
fi

# 3. Aucun chevauchement durable > 0,3 m (plus d'une seconde d'affilée), et chevauchement final ≤ 0,3 m.
if nunit t3 "FullyQualifiedName~SprintS3Tests.Sprint_300Soldats_AucunChevauchement|FullyQualifiedName~MovementTests.Separation_300Soldats"; then
  ok "3. chevauchement : chaîne complète « $(mesure t3 '; final :') » ; croisement 2 × 150 « $(mesure t3 'chevauchement final') »"
else
  ko "3. chevauchement : $(grep -h 'plus long' "$tmp/t3" | sort -u | tr '\n' ' ')"
fi

# 4. Même hash sur deux exécutions : dans un processus (tests), puis entre deux processus distincts.
if nunit t4 "FullyQualifiedName~SprintS3Tests.Sprint_300Soldats_DeuxExecutions|FullyQualifiedName~MovementTests.Determinisme|FullyQualifiedName~NavigationTests.Determinisme|FullyQualifiedName~DemoBattleTests.Demo_FortySoldiers" \
  && nunit t4b "FullyQualifiedName~SprintS3Tests.Sprint_300Soldats_DeuxExecutions" \
  && [ -n "$(mesure t4 'hash 300')" ] && [ "$(mesure t4 'hash 300')" = "$(mesure t4b 'hash 300')" ]; then
  ok "4. même hash sur deux exécutions (300 soldats, chaîne complète ; mouvement avec snapshot ; navigation ; démo de 40) ; entre deux processus : $(mesure t4 'hash 300')"
else
  ko "4. hash : « $(mesure t4 'hash 300') » / « $(mesure t4b 'hash 300') » $(grep -h -A3 'Failed ' "$tmp/t4" "$tmp/t4b" | head -4 | tr '\n' ' ')"
fi

# Objectif : 30 escouades envoyées à 150 m arrivent toutes en 150 s, sans formation en attente.
if nunit t5 "FullyQualifiedName~SprintS3Tests.Sprint_30Escouades"; then
  ok "objectif : $(mesure t5 'escouades arrivées')"
else
  ko "objectif : traverser la carte : $(mesure t5 'escouades arrivées')"
fi

# Objectif : 40 soldats rendus dans Unity. Unity est absent du conteneur : dernier job CI avec l'étape « Capture Soldiers ».
derniere=$(gh api "repos/matteo923/grand-strategy-rts/actions/runs?status=completed&per_page=30" \
  --jq '.workflow_runs[].id' 2>/dev/null | while read -r run; do
    gh api "repos/matteo923/grand-strategy-rts/actions/runs/$run/jobs" \
      --jq ".jobs[] | select(.steps[]?.name | test(\"Capture Soldiers\")) | \"\(.conclusion) run $run\"" 2>/dev/null
  done | head -1)
case $derniere in
  success*) ok "objectif : 40 soldats rendus dans Unity, capture Soldiers.png validée par le job CI unity ($derniere)" ;;
  "") echo "ÉCART  : objectif Unity : aucun job CI avec l'étape « Capture Soldiers » relu (GitHub injoignable ou jamais lancé) — non bloquant" ;;
  *) ko "objectif : dernier job CI unity avec capture Soldiers : $derniere" ;;
esac

[ "$echec" -eq 0 ] && echo "test-sprint-s3 : VERT" || echo "test-sprint-s3 : ROUGE"
exit "$echec"
