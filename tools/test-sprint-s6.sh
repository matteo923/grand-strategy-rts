#!/usr/bin/env bash
# Test d'acceptation du sprint S6 (roadmap, ch. 6, S6), écrit depuis la spécification à la clôture :
#   « Bascule de vue sous 200 ms. Latence d'entrée (clic, tick de simulation) sous 100 ms. Un replay d'une session avec contrôle
#     direct est identique bit à bit. L'unité contrôlée qui meurt renvoie la caméra sur son escouade sans plantage. »
# Objectif : « Le joueur passe en moins de 200 ms de la vue RTS au contrôle d'un soldat à la troisième personne, puis à la visée
#   du tireur d'un char, et revient, sans que la simulation ne saute. »
# Mesures : SprintS6Tests (boucle d'images de la démo rejouée sans Unity : 30, 60 et 144 images/s) et tests des tickets
# (DirectControlTests, ShoulderCameraTests, TacticalPauseTests, VehicleCrewControlTests), en Release ; objectif de bout en bout
# (soldat puis tireur de char, T-S6-03) dans SprintS6Tests. Tickets T-S6-01 à T-S6-09 cherchés dans
# `git log origin/main`. Pas de Python (PC de l'utilisateur sans Python).
# Usage : tools/test-sprint-s6.sh   (code 0 = vert, ~1 min ; pas appelé par tools/check)
set -u -o pipefail
cd "$(git rev-parse --show-toplevel)" || exit 1
export DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1
echec=0
ok() { echo "OK     : $*"; }
ko() { echo "ÉCHEC  : $*"; echec=1; }
ecart() { echo "ÉCART  : $*"; }
tmp=$(mktemp -d)
trap 'rm -rf "$tmp"' EXIT
proj=tests/unit/Tests.Unit.csproj

# 0. Tickets du sprint fusionnés dans main.
git fetch -q origin main 2>/dev/null || ecart "origin injoignable : git log origin/main tel qu'il est en local"
sujets=$(git log origin/main --format=%s)
manque=""
for n in 01 02 03 04 05 06 07 08 09; do
  grep -qF "(T-S6-$n)" <<<"$sujets" || manque="$manque T-S6-$n"
done
if [ -z "$manque" ]; then ok "0. tickets T-S6-01 à T-S6-09 dans origin/main"; else ko "0. tickets absents de origin/main :$manque"; fi

dotnet build "$proj" -c Release -warnaserror -v quiet -nologo >/dev/null || { echo "ÉCHEC : build Release"; exit 1; }

filtre="FullyQualifiedName~SprintS6Tests|FullyQualifiedName~DirectControlTests.Move_|FullyQualifiedName~DirectControlTests.Death_"
filtre="$filtre|FullyQualifiedName~DirectControlTests.Replay_|FullyQualifiedName~ShoulderCameraTests.Settings_FromData_SwitchUnder200ms"
filtre="$filtre|FullyQualifiedName~ShoulderCameraTests.Blend_|FullyQualifiedName~TacticalPauseTests.Pause_"
filtre="$filtre|FullyQualifiedName~VehicleCrewControlTests.Replay_|FullyQualifiedName~VehicleCrewControlTests.KnockedOut_"
dotnet test "$proj" -c Release --no-build -nologo --filter "$filtre" --logger "console;verbosity=detailed" >"$tmp/tests" 2>&1 \
  && grep -qE "(Réussi\(s\)|Passed)[^0-9]{0,8}18([^0-9]|$)" "$tmp/tests" \
  || ko "tests du sprint : $(grep -E 'Réussi\(s\)|Passed:|Échec\(s\)|Failed:' "$tmp/tests" | tr '\n' ' ')"
passe() { grep -qE "(Réussi|Passed) $1" "$tmp/tests"; }
lignes() { grep -oE "$1.*" "$tmp/tests" | sort -u | sed 's/^/         /'; }
rouge() { grep -A3 -E "(Échoué|Failed) $1" "$tmp/tests" | grep -E "Expected|But was|Attendu|Mais" | head -2 | tr '\n' ' '; }

# 1. Bascule de vue RTS → épaule → RTS sous 200 ms, simulation sans saut (pas de ticks perdus, aucun soldat ne bondit).
if passe 'Critere1_BasculeRtsEpauleRts_Sous200ms_SansSautDeSimulation\(60\)' && passe 'Critere1_.*\(30\)' && passe 'Critere1_.*\(144\)' \
  && passe Settings_FromData_SwitchUnder200ms && passe Blend_DoneWithinBlendSeconds; then
  ok "1. bascule RTS ↔ épaule sous 200 ms, sans saut de simulation :"; lignes 'S6 critère 1 \('
else
  ko "1. bascule : $(rouge Critere1_) $(rouge Settings_) $(rouge Blend_)"
fi

# 2. Latence d'entrée (clic → tick joué, geste lu au début de l'image compris) sous 100 ms, à 60 images/s et plus (budget ch. 12).
if passe 'Critere2_LatenceEntree_ClicEtControleDirect_Sous100ms\(60\)' && passe 'Critere2_.*\(144\)' \
  && passe Move_ControlledSoldierFollowsInputInSameTick; then
  ok "2. latence d'entrée sous 100 ms à 60 et 144 images/s :"; lignes 'S6 critère 2 \('
  ecart "2. mesures hors critère (30 images/s, ralenti ; non bloquant) :"; lignes 'S6 critère 2 ralenti'
else
  ko "2. latence : $(rouge Critere2_)"
fi

# 3. Replay d'une session avec contrôle direct identique bit à bit.
if passe Critere3_ReplaySessionAvecControleDirect && passe Replay_SessionWithDirectControl_BitIdentical \
  && passe Pause_OrderStampedOnCurrentTick; then
  ok "3. replay avec contrôle direct (bascule de soldat, pause, snapshot) identique bit à bit :"; lignes 'S6 critère 3'
else
  ko "3. replay : $(rouge Critere3_) $(rouge Replay_)"
fi

# 4. L'unité contrôlée qui meurt renvoie la caméra sur son escouade sans plantage.
if passe Critere4_MortDeLUniteControlee && passe Death_ReleasesControl_SquadKeepsItsOrders; then
  ok "4. mort du soldat tenu : contrôle rendu, caméra sur l'escouade :"; lignes 'S6 critère 4'
else
  ko "4. mort du soldat tenu : $(rouge Critere4_) $(rouge Death_)"
fi

# Objectif : RTS → soldat → tireur de char → RTS sous 200 ms chaque fois, sans saut (T-S6-03), replay du char identique et char
# hors de combat relâché ; T-S6-03 doit être dans origin/main.
if passe Objectif_RtsSoldatTireurDeCharRetour && passe Replay_SessionWithCrewControl && passe KnockedOut_ReleasedWithoutCrash \
  && grep -qF "(T-S6-03)" <<<"$sujets"; then
  ok "objectif : RTS → soldat → tireur de char → RTS :"; lignes "S6 objectif"
elif passe Objectif_RtsSoldatTireurDeCharRetour; then
  ko "objectif vert sur cette branche, mais T-S6-03 absent de origin/main :"; lignes "S6 objectif"
else
  ko "objectif : $(rouge Objectif_)"
fi

# Objectif : scène lisible dans Unity. Unity absent ici : dernier job CI avec l'étape « Capture Demo ».
derniere=$(gh api "repos/matteo923/grand-strategy-rts/actions/runs?status=completed&per_page=30" \
  --jq '.workflow_runs[].id' 2>/dev/null | while read -r run; do
    gh api "repos/matteo923/grand-strategy-rts/actions/runs/$run/jobs" \
      --jq ".jobs[] | select(.steps[]?.name | test(\"Capture Demo\")) | \"\(.conclusion) run $run\"" 2>/dev/null
  done | head -1)
case $derniere in
  success*) ok "objectif : démo rendue dans Unity, capture validée par le job CI unity ($derniere)" ;;
  "") ecart "objectif Unity : aucun job CI avec l'étape « Capture Demo » relu (GitHub injoignable) — non bloquant" ;;
  *) ko "objectif : dernier job CI unity avec capture de la démo : $derniere" ;;
esac

[ "$echec" -eq 0 ] && echo "test-sprint-s6 : VERT" || echo "test-sprint-s6 : ROUGE"
exit "$echec"
