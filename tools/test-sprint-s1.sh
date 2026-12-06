#!/usr/bin/env bash
# Test d'acceptation du sprint S1 (roadmap, ch. 5, S1), écrit depuis la spécification à la clôture :
#   1. 100 exécutions de la simulation jouet donnent le même hash ;
#   2. hash identique entre Windows et Linux (preuve réelle : jobs CI hash et hash-comparaison) ;
#   3. replay d'un million de ticks validé ;
#   4. une référence cassée dans un fichier de données est détectée par validate-data.
# Plus l'objectif : 100 000 entités, rechargement depuis un snapshot, données JSON validées, tools/check vert.
# Et le jalon M0 : replay identique bit à bit sur deux machines (golden tests/golden/, vérifié sous Windows en CI).
# Usage : tools/test-sprint-s1.sh   (code 0 = vert, ~3 min ; pas appelé par tools/check : durée)
set -u -o pipefail
cd "$(git rev-parse --show-toplevel)" || exit 1
export DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1
echec=0
ok() { echo "OK     : $*"; }
ko() { echo "ÉCHEC  : $*"; echec=1; }
tmp=$(mktemp -d)
trap 'rm -rf "$tmp"' EXIT
champ() { python3 -c 'import json,sys; d=json.loads(sys.argv[1]); print(d[sys.argv[2]])' "$1" "$2" 2>/dev/null; }

dotnet build sim/Sim.sln -warnaserror -v quiet -nologo >/dev/null || { echo "ÉCHEC : build"; exit 1; }
dll=artifacts/bin/Tools.Headless/debug/Tools.Headless.dll
th() { dotnet "$dll" "$@"; }
jouet=(--seed 1933 --entities 100000)

# 1. 100 processus, simulation jouet de 100 000 entités, 1 à 4 threads : un seul hash.
for i in $(seq 0 99); do
  champ "$(th hash "${jouet[@]}" --ticks 10 --threads $((i % 4 + 1)))" hash || echo "erreur"
done >"$tmp/cent"
n=$(sort -u "$tmp/cent" | wc -l)
if [ "$(wc -l <"$tmp/cent")" -eq 100 ] && [ "$n" -eq 1 ] && grep -qE '^[0-9a-f]{16}$' "$tmp/cent"; then
  ok "1. 100 exécutions (100 000 entités, 1 à 4 threads) : un seul hash, $(head -1 "$tmp/cent")"
else
  ko "1. 100 exécutions : $n hashs distincts ($(sort -u "$tmp/cent" | tr '\n' ' '))"
fi

# 2. Windows = Linux : harnais local vert, jobs CI branchés, et dernier passage de la comparaison sur GitHub.
if ! tools/determinisme.sh >"$tmp/harnais" 2>&1; then
  ko "2. harnais de déterminisme rouge : $(tail -1 "$tmp/harnais")"
elif ! grep -q 'windows-latest' .github/workflows/ci.yml || ! grep -q 'hash-comparaison' .github/workflows/ci.yml \
  || ! tools/check-ci.sh >/dev/null 2>&1; then
  ko "2. matrice CI Windows + Linux absente ou invalide (tools/check-ci.sh)"
else
  derniere=$(gh api "repos/matteo923/grand-strategy-rts/actions/runs?status=completed&per_page=30" \
    --jq '.workflow_runs[].id' 2>/dev/null | while read -r run; do
      gh api "repos/matteo923/grand-strategy-rts/actions/runs/$run/jobs" \
        --jq ".jobs[] | select(.name | test(\"Windows et Linux\")) | \"\(.conclusion) run $run\"" 2>/dev/null
    done | head -1)
  case $derniere in
    success*) ok "2. hash identique Windows / Linux : harnais local vert, dernier job CI de comparaison vert ($derniere)" ;;
    "") echo "ÉCART  : 2. harnais local vert, jobs CI branchés ; GitHub injoignable, comparaison CI non relue — non bloquant" ;;
    *) ko "2. dernier job CI « Hash identique sous Windows et Linux » : $derniere" ;;
  esac
fi

# 3. Replay d'un million de ticks : enregistré, vérifié (10 000 points de contrôle), altération détectée.
r=$tmp/million.gsrp
rec=$(th replay record "$r" --seed 1933 --entities 16 --ticks 1000000)
ver=$(th replay verify "$r" --entities 16)
if [ "$(champ "$rec" ticks)" = 1000000 ] && [ "$(champ "$ver" status)" = Ok ]; then
  python3 - "$r" <<'EOF'
import sys
p = sys.argv[1]
b = bytearray(open(p, "rb").read())
b[len(b) // 2] ^= 0x01
open(p, "wb").write(bytes(b))
EOF
  if th replay verify "$r" --entities 16 >/dev/null 2>&1; then
    ko "3. replay d'un million de ticks altéré accepté"
  else
    ok "3. replay d'un million de ticks validé ($(champ "$rec" checkpoints) points de contrôle), altération détectée"
  fi
else
  ko "3. replay d'un million de ticks : $ver"
fi

# 4. Référence cassée : validate-data rouge, message fichier:ligne.
d=$tmp/data
mkdir -p "$d/schemas" "$d/base/armes" "$d/base/unites" "$d/loc/en" "$d/loc/fr"
cat >"$d/schemas/weapons.schema.json" <<'EOF'
{"$schema": "https://json-schema.org/draft/2020-12/schema", "type": "object", "properties": {"entries": {"type": "array", "items": {"type": "object", "required": ["id"],
  "properties": {"id": {"type": "string"}}}}}}
EOF
cat >"$d/schemas/units.schema.json" <<'EOF'
{"$schema": "https://json-schema.org/draft/2020-12/schema", "type": "object", "properties": {"entries": {"type": "array", "items": {"type": "object", "required": ["id", "weapon"],
  "properties": {"id": {"type": "string"}, "weapon": {"type": "string", "x-ref": "weapon"}}}}}}
EOF
printf '{"entries": [{"id": "weapon.ger.mg_34"}]}\n' >"$d/base/armes/weapons.json"
printf '{"entries": [\n  {"id": "unit.ger.squad",\n   "weapon": "weapon.ger.mg_42"}\n]}\n' >"$d/base/unites/units.json"
echo '{}' >"$d/loc/en/ui.json"
echo '{}' >"$d/loc/fr/ui.json"
out=$(th validate-data "$d" 2>&1)
code=$?
if [ $code -eq 1 ] && [[ "$out" == *"units.json:3:"*"weapon.ger.mg_42"* ]]; then
  ok "4. référence cassée détectée par validate-data (units.json:3)"
else
  ko "4. référence cassée : code $code, $out"
fi

# +. Objectif : rechargement depuis un snapshot au milieu d'une partie de 100 000 entités, même hash final.
plein=$(champ "$(th hash "${jouet[@]}" --ticks 60)" hash)
recharge=$(th hash "${jouet[@]}" --ticks 60 --reload-at 30 --threads 4)
if [ -n "$plein" ] && [ "$(champ "$recharge" hash)" = "$plein" ] && [ "$(champ "$recharge" reload_at)" = 30 ]; then
  ok "+. snapshot au tick 30 rechargé dans un monde neuf (autre graine) : même hash au tick 60 ($plein)"
else
  ko "+. rechargement depuis un snapshot : $plein contre $recharge"
fi

# +. Objectif : données du dépôt chargées depuis JSON et validées ; tools/check vert (bancs compris).
if th validate-data data >/dev/null && tools/check >"$tmp/check.log" 2>&1; then
  ok "+. validate-data data vert ; tools/check vert ($(grep -o 'OK ([0-9]* s)' "$tmp/check.log" | tail -1))"
else
  ko "+. validate-data ou tools/check rouge : $(grep 'ÉCHEC' "$tmp/check.log" | tail -1)"
fi

# M0. Replay identique bit à bit sur deux machines : le replay golden (enregistré sous Linux, vérifié aussi sous Windows
# par la CI) se vérifie ici ; un replay neuf a les mêmes octets ; harnais + empreinte = tests/golden/determinisme.txt.
g=tests/golden/replay-jouet-1933-5003x300.gsrp
neuf=$tmp/neuf.gsrp
th replay record "$neuf" --seed 1933 --entities 5003 --ticks 300 --threads 4 >/dev/null
empreinte=$(sha256sum "$neuf" | cut -c1-64)
{ cat "$tmp/harnais"; echo "replay seed=1933 entities=5003 ticks=300 sha256=$empreinte"; } >"$tmp/golden"
if [ "$(champ "$(th replay verify "$g" --entities 5003)" status)" != Ok ]; then
  ko "M0. replay golden $g non vérifié"
elif [ "$(sha256sum "$g" | cut -c1-64)" != "$empreinte" ]; then
  ko "M0. replay neuf différent du golden, octet par octet"
elif ! diff -q tests/golden/determinisme.txt "$tmp/golden" >/dev/null; then
  ko "M0. sortie du harnais différente de tests/golden/determinisme.txt : $(diff tests/golden/determinisme.txt "$tmp/golden" | tr '\n' ' ')"
else
  ok "M0. replay golden vérifié, replay neuf identique octet par octet ($empreinte), hashs = golden (CI : Linux = Windows = golden)"
fi

if [ $echec -eq 0 ]; then echo "test-sprint-s1 : OK"; else echo "test-sprint-s1 : ÉCHEC"; fi
exit $echec
