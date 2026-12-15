#!/usr/bin/env bash
# Test d'acceptation du sprint S5 (roadmap, ch. 6, S5), écrit depuis la spécification à la clôture :
#   « Les cas de référence de pénétration donnent exactement les résultats attendus. Un char moyen à canon long bat un char
#     léger à 500 m dans au moins 90 % des duels. Un tir de flanc perce à chaque fois que P(d) dépasse l'épaisseur effective.
#     40 véhicules en mouvement : tick sous 2 ms. »
# Objectif : « Un char moyen affronte un char léger et un canon antichar ; chaque tir est résolu par face de blindage, angle,
#   distance et type d'obus, avec un modèle de dégâts par composants et par membre d'équipage. »
# Mesures : tests des tickets (golden de T-S5-03, tir de flanc, banc de T-S5-10, 40 véhicules de T-S5-05) et SprintS5Tests
# (objectif de bout en bout, flanc au tirage nominal, 40 véhicules avec toute la chaîne), en Release ; `simulate vehicle-duel`
# sur S5_DUELS duels (1 000 par défaut). Pas de Python : JSON lu par grep (PC de l'utilisateur sans Python).
# Usage : tools/test-sprint-s5.sh   (code 0 = vert, ~1 min sur 16 fils ; pas appelé par tools/check : durée)
set -u -o pipefail
cd "$(git rev-parse --show-toplevel)" || exit 1
export DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1
echec=0
ok() { echo "OK     : $*"; }
ko() { echo "ÉCHEC  : $*"; echec=1; }
tmp=$(mktemp -d)
trap 'rm -rf "$tmp"' EXIT
proj=tests/unit/Tests.Unit.csproj
runs=${S5_DUELS:-1000}
threads=$(nproc 2>/dev/null || echo 4)

dotnet build "$proj" -c Release -warnaserror -v quiet -nologo >/dev/null \
  && dotnet build tools/Headless -c Release -warnaserror -v quiet -nologo >/dev/null \
  || { echo "ÉCHEC : build Release"; exit 1; }

# t <sortie> <nombre attendu> <filtre> : tests du filtre en Release, DUELS=$runs ; vert si tous passent et s'ils sont
# bien <nombre attendu> (un filtre vide ne passe pas pour vert).
t() {
  DUELS=$runs dotnet test "$proj" -c Release --no-build -nologo --filter "$3" --logger "console;verbosity=detailed" >"$1" 2>&1 \
    && grep -qE "(Réussi\(s\)|Passed)[^0-9]{0,8}$2([^0-9]|$)" "$1"
}
passe() { grep -qE "(Réussi|Passed) $1" "$tmp/tests"; }
ligne() { grep -m1 -oE "$1.*" "$tmp/tests"; }
rouge() { grep -A3 -E "$1" "$tmp/tests" | grep -E "Expected|But was|Attendu|Mais" | head -2 | tr '\n' ' '; }

filtre="FullyQualifiedName~SprintS5Tests|FullyQualifiedName~BallisticsTests.Golden_|FullyQualifiedName~BallisticsTests.ResolveShot_TirDeFlanc"
filtre="$filtre|FullyQualifiedName~PenetrationChanceTests.Estimate_TirDeFlanc|FullyQualifiedName~VehicleDuelBenchTests.Sprint_"
filtre="$filtre|FullyQualifiedName~VehicleMovementTests.Step_40"
t "$tmp/tests" 8 "$filtre" || ko "tests du sprint : $(grep -E 'Réussi\(s\)|Passed:|Échec\(s\)|Failed:' "$tmp/tests" | tr '\n' ' ')"

# 1. Cas de référence : golden de T-S5-03 vert, fichier inchangé depuis son ajout (aucune retouche pour faire passer).
ajout=$(git log --diff-filter=A --format=%h -- tests/golden/penetration_cases.json | tail -1)
cas=$(grep -c '"outcome"' tests/golden/penetration_cases.json || true)
if passe Golden_CasDeReference && [ -n "$ajout" ] && git diff --quiet "$ajout" -- tests/golden/penetration_cases.json; then
  ok "1. cas de référence de pénétration : golden vert ($cas cas), inchangé depuis $ajout"
else
  ko "1. cas de référence : $(rouge Golden_) (ajout ${ajout:-absent})"
fi

# 2. Char moyen à canon long contre char léger à 500 m : au moins 90 % de victoires, nuls comptés comme défaites.
dotnet run --project tools/Headless -c Release --no-build -- simulate vehicle-duel vduel.panzer_iv_vs_t_70 --runs "$runs" \
  --threads "$threads" >"$tmp/duel.json" 2>&1 || ko "simulate vehicle-duel : $(head -c 300 "$tmp/duel.json")"
l500=$(grep '"distance_m": 500,' "$tmp/duel.json")
gagne=$(echo "$l500" | grep -oE '"attacker_wins": [0-9]+' | grep -oE '[0-9]+$')
matrice=$(grep -oE '"distance_m": [0-9]+|"attacker_win_rate": [0-9.]+' "$tmp/duel.json" | grep -oE '[0-9.]+$' | paste -sd' ' -)
if [ -n "${gagne:-}" ] && [ $((gagne * 10)) -ge $((runs * 9)) ] && passe Sprint_CharMoyenBatCharLeger; then
  ok "2. Panzer IV contre T-70 à 500 m : $gagne victoires sur $runs (distance / taux : $matrice) ; $(ligne 'S5 critère 2')"
else
  ko "2. Panzer IV contre T-70 à 500 m : ${gagne:-?} sur $runs ; $(rouge Sprint_CharMoyenBatCharLeger)"
fi

# 3. Tir de flanc : percé dès que P(d) × U_min dépasse T_eff × K (tir réel, T-S5-03), et à la lettre au tirage nominal U = 1.
if passe ResolveShot_TirDeFlanc && passe Sprint_TirDeFlanc_AuTirageNominal && passe Estimate_TirDeFlanc_Certain; then
  ok "3. tir de flanc : percé à chaque fois (ResolveShot, 3 obus × 20 distances × 5 angles × 8 graines) ; $(ligne 'S5 critère 3')"
else
  ko "3. tir de flanc : $(rouge TirDeFlanc)"
fi

# 4. 40 véhicules en mouvement : tick moyen sous 2 ms, mouvement seul (T-S5-05) et toute la chaîne (SprintS5Tests).
mouv=$(grep -m1 -oE '40 véhicules : [0-9.,]+ ms par tick' "$tmp/tests")
if passe Step_40VehiculesEnMouvement_SousDeux && passe Sprint_40VehiculesEnMouvement; then
  ok "4. 40 véhicules en mouvement (Release) : mouvement seul ${mouv#40 véhicules : } ; $(ligne 'S5 critère 4')"
else
  ko "4. 40 véhicules : $(rouge 40Vehicules) $(ligne 'S5 critère 4')"
fi

# Objectif : Panzer IV contre T-70 et M-42, chaque coup au but recalculé par face, angle, distance et obus.
if passe Objectif_CharMoyen; then
  ok "objectif : $(ligne 'S5 objectif')"
else
  ko "objectif : $(rouge Objectif_) $(ligne 'S5 objectif')"
fi

# Objectif : scène lisible dans Unity. Unity absent ici : dernier job CI avec l'étape « Capture Demo » (vues de véhicules
# ajoutées seules à la scène de démo, T-S5-09 et T-S5-10).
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

[ "$echec" -eq 0 ] && echo "test-sprint-s5 : VERT" || echo "test-sprint-s5 : ROUGE"
exit "$echec"
