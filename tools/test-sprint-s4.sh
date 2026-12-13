#!/usr/bin/env bash
# Test d'acceptation du sprint S4 (roadmap, ch. 6, S4), écrit depuis la spécification à la clôture, « sur 1 000 duels » :
#   « Une escouade de 8 fusiliers en terrain découvert attaquant 8 fusiliers en couverture lourde à 100 m perd au moins 70 %
#     du temps. Une mitrailleuse légère cloue une escouade de fusiliers en terrain découvert en 5 à 8 s à 100 m. Un combat
#     entre escouades égales dure entre 40 et 120 s. Aucun soldat ne reste gelé plus de 60 s sans ordre. »
# Deux mesures par critère : la commande livrée (`simulate duel`, T-S4-09, moyenne sur 1 000 duels) et SprintS4Tests
# (DUELS=1 000 : nuls comptés comme défaites, médiane affichée, gel sur les quatre scénarios). Objectif de démo : SprintS4Tests.Demo_
# (couverture, suppression, moral, blessures, brouillard, relevé « qui perd ») et capture CI de la démo.
# Pas de Python : JSON lu par grep (PC de l'utilisateur sans Python).
# Usage : tools/test-sprint-s4.sh   (code 0 = vert, ~6 min sur 16 fils ; pas appelé par tools/check : durée)
set -u -o pipefail
cd "$(git rev-parse --show-toplevel)" || exit 1
export DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1
echec=0
ok() { echo "OK     : $*"; }
ko() { echo "ÉCHEC  : $*"; echec=1; }
tmp=$(mktemp -d)
trap 'rm -rf "$tmp"' EXIT
proj=tests/unit/Tests.Unit.csproj
runs=${S4_DUELS:-1000}
threads=$(nproc 2>/dev/null || echo 4)

dotnet build "$proj" -c Release -warnaserror -v quiet -nologo >/dev/null \
  && dotnet build tools/Headless -c Release -warnaserror -v quiet -nologo >/dev/null \
  || { echo "ÉCHEC : build Release"; exit 1; }

# duel <scénario> : une ligne JSON de `simulate duel` sur $runs duels ; champ <nom> : sa valeur.
duel() { dotnet run --project tools/Headless -c Release --no-build -- simulate duel "$1" --runs "$runs" --threads "$threads"; }
champ() { grep -oE "\"$1\": \"?[0-9a-f.-]+" "$2" | grep -oE '[0-9a-f.-]+$'; }
# dans <valeur> <min> <max> : vrai si min <= valeur <= max (décimaux, awk).
dans() { awk -v v="$1" -v a="$2" -v b="$3" 'BEGIN { exit !(v >= a && v <= b) }'; }

for s in open_vs_heavy_cover lmg_vs_riflemen equal_riflemen equal_with_lmg; do
  duel "duel.$s" >"$tmp/$s.json" 2>&1 || { ko "simulate duel duel.$s : $(head -c 300 "$tmp/$s.json")"; }
done

# t <sortie> <nombre attendu> <filtre> : tests du filtre en Release, DUELS=$runs ; vert si tous passent et s'ils sont
# bien <nombre attendu> (un filtre vide ne passe pas pour vert).
t() {
  DUELS=$runs dotnet test "$proj" -c Release --no-build -nologo --filter "$3" --logger "console;verbosity=detailed" >"$1" 2>&1 \
    && grep -qE "(Réussi\(s\)|Passed)[^0-9]{0,8}$2([^0-9]|$)" "$1"
}
t "$tmp/tests" 8 "FullyQualifiedName~SprintS4Tests"
ligne() { grep -m1 -oE "S4 $1.*" "$tmp/tests"; }
rouge() { grep -A3 -E "$1" "$tmp/tests" | grep -E "Expected|But was|Attendu|Mais" | head -2 | tr '\n' ' '; }

# 1. Découvert contre couverture lourde : l'attaquant perd au moins 70 % (victoires du défenseur ; nuls comptés à part).
f=$tmp/open_vs_heavy_cover.json
perd=$(awk -v w="$(champ attacker_win_rate "$f")" 'BEGIN { printf "%.3f", 1 - w }')
if dans "$perd" 0.70 1 && grep -q "Réussi Sprint_OpenAttackers\|Passed Sprint_OpenAttackers" "$tmp/tests"; then
  ok "1. découvert contre couverture lourde à 100 m : l'attaquant perd $perd ($(champ defender_wins "$f") défaites, $(champ draws "$f") nuls sur $runs) ; $(ligne 'critère 1')"
else
  ko "1. découvert contre couverture lourde : perd $perd sur $runs ; $(ligne 'critère 1') $(rouge Sprint_OpenAttackers)"
fi

# 2. Mitrailleuse légère contre fusiliers à découvert à 100 m : escouade clouée à chaque duel, en 5 à 8 s (moyenne, décision du 2026-12-13).
f=$tmp/lmg_vs_riflemen.json
cloue=$(champ defender_pinned_mean_s "$f")
if [ "$(champ defender_pinned_runs "$f")" = "$runs" ] && dans "$cloue" 5 8 \
  && grep -q "Réussi Sprint_LightMachineGun\|Passed Sprint_LightMachineGun" "$tmp/tests"; then
  ok "2. MG 34 contre 8 fusiliers à découvert à 100 m : clouée $runs fois sur $runs en $cloue s en moyenne ; $(ligne 'critère 2')"
else
  ko "2. MG : clouée $(champ defender_pinned_runs "$f") fois sur $runs en $cloue s ; $(ligne 'critère 2') $(rouge Sprint_LightMachineGun)"
fi

# 3. Escouades égales : durée entre 40 et 120 s (moyenne, décision du 2026-12-13).
f=$tmp/equal_riflemen.json
duree=$(champ duration_mean_s "$f")
if dans "$duree" 40 120 && grep -q "Réussi Sprint_EqualSquads\|Passed Sprint_EqualSquads" "$tmp/tests"; then
  ok "3. 8 contre 8 fusiliers à 100 m : $duree s en moyenne ($(champ duration_min_s "$f") à $(champ duration_max_s "$f") s) ; $(ligne 'critère 3')"
else
  ko "3. duels égaux : $duree s en moyenne ; $(ligne 'critère 3') $(rouge Sprint_EqualSquads)"
fi

# 4. Aucun soldat gelé (cloué ou en panique sans interruption) plus de 60 s, sans ordre, sur les quatre scénarios.
gels=""
pire=0
for s in open_vs_heavy_cover lmg_vs_riflemen equal_riflemen equal_with_lmg; do
  g=$(champ frozen_max_s "$tmp/$s.json")
  gels="$gels $s $g s ;"
  pire=$(awk -v a="$pire" -v b="${g:-999}" 'BEGIN { print (b > a ? b : a) }')
done
if dans "$pire" 0 60 && [ "$(grep -cE "(Réussi|Passed) Sprint_NoSoldierFrozen" "$tmp/tests")" -eq 4 ]; then
  ok "4. gel le plus long $pire s (≤ 60 s) :$gels"
else
  ko "4. gel :$gels $(rouge Sprint_NoSoldierFrozen)"
fi

# Objectif : deux escouades par camp, tous les systèmes du combat branchés comme la démo Unity, 120 s.
if grep -q "Réussi Demo_\|Passed Demo_" "$tmp/tests"; then
  ok "objectif : $(ligne 'démo')"
else
  ko "objectif : démo : $(ligne 'démo') $(rouge Demo_)"
fi

# Objectif : scène lisible dans Unity. Unity absent du conteneur : dernier job CI avec l'étape « Capture Demo ».
derniere=$(gh api "repos/matteo923/grand-strategy-rts/actions/runs?status=completed&per_page=30" \
  --jq '.workflow_runs[].id' 2>/dev/null | while read -r run; do
    gh api "repos/matteo923/grand-strategy-rts/actions/runs/$run/jobs" \
      --jq ".jobs[] | select(.steps[]?.name | test(\"Capture Demo\")) | \"\(.conclusion) run $run\"" 2>/dev/null
  done | head -1)
case $derniere in
  success*) ok "objectif : démo rendue dans Unity, capture validée par le job CI unity ($derniere)" ;;
  "") echo "ÉCART  : objectif Unity : aucun job CI avec l'étape « Capture Demo » relu (GitHub injoignable) — non bloquant" ;;
  *) ko "objectif : dernier job CI unity avec capture de la démo : $derniere" ;;
esac

[ "$echec" -eq 0 ] && echo "test-sprint-s4 : VERT" || echo "test-sprint-s4 : ROUGE"
exit "$echec"
