#!/usr/bin/env bash
# T-S1-13 : test d'acceptation des bancs d'essai. Les mesures sont décrites dans tests/perf/ (scénarios fixes et
# fichier de référence JSON par machine) ; tools/perf.py échoue si un scénario régresse de plus de 10 %.
# Un faux Tools.Headless (variable HEADLESS) fixe les durées pour tester le seuil sans dépendre de la machine.
# Usage : tools/test-perf.sh   (code 0 = vert, ~10 s)
set -u -o pipefail
cd "$(git rev-parse --show-toplevel)" || exit 1
export DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1
tmp=$(mktemp -d)
trap 'rm -rf "$tmp"' EXIT
echecs=0
ko() { echo "ÉCHEC : $*"; echecs=$((echecs + 1)); }
champ() { python3 -c 'import json,sys; d=json.loads(sys.argv[1]); print(d[sys.argv[2]])' "$1" "$2" 2>/dev/null; }

# 1. Les fichiers du dépôt : scénarios fixes, tolérance de 10 %, référence complète pour au moins une machine.
python3 - <<'EOF' || ko "tests/perf/ : scénarios ou référence invalides"
import glob, json, re, sys
s = json.load(open("tests/perf/scenarios.json", encoding="utf-8"))
assert s["tolerance_percent"] == 10, "tolérance de 10 %"
ids = [x["id"] for x in s["scenarios"]]
assert ids and len(set(ids)) == len(ids), "identifiants uniques"
assert any(x["entities"] == 100000 for x in s["scenarios"]), "scénario de 100 000 entités (objectif du sprint)"
refs = glob.glob("tests/perf/baseline.*.json")
assert refs, "aucun fichier de référence"
for f in refs:
    b = json.load(open(f, encoding="utf-8"))
    assert f == "tests/perf/baseline.%s.json" % b["machine"], f
    assert sorted(m["id"] for m in b["measurements"]) == sorted(ids), f
    for m in b["measurements"]:
        assert isinstance(m["ns_per_tick"], int) and m["ns_per_tick"] > 0, f
        assert re.fullmatch("[0-9a-f]{16}", m["hash"]), f
EOF
grep -q 'tools/perf.py' tools/check || ko "tools/check : l'étape perf ne lance pas tools/perf.py"

# 2. bench --repeat N : N parties dans le même processus, meilleure durée retenue, même hash que hash.
# HEADLESS_COMPILE=1 : Tools.Headless vient d'être compilé (tools/check, étape build) ; pas de build concurrent.
[ -n "${HEADLESS_COMPILE:-}" ] || dotnet build tools/Headless -warnaserror -v quiet -nologo >/dev/null \
  || { echo "ÉCHEC : build de Tools.Headless"; exit 1; }
dll=artifacts/bin/Tools.Headless/debug/Tools.Headless.dll
th() { dotnet "$dll" "$@"; }
petit=(--seed 7 --entities 1000 --ticks 50)
h=$(champ "$(th hash "${petit[@]}")" hash)
r=$(th bench "${petit[@]}" --repeat 3) || ko "bench --repeat : code non nul"
[ "$(champ "$r" repeat)" = 3 ] || ko "bench --repeat : champ repeat ($r)"
[ "$(champ "$r" hash)" = "$h" ] || ko "bench --repeat : hash différent de celui de hash ($r)"
[[ "$(champ "$r" ns_per_tick)" =~ ^[1-9][0-9]*$ ]] || ko "bench --repeat : ns_per_tick ($r)"
[ "$(champ "$(th bench "${petit[@]}")" repeat)" = 1 ] || ko "bench : repeat vaut 1 par défaut"
for refus in "bench --repeat 0" "hash --repeat 2" "replay record $tmp/x --repeat 2"; do
  # shellcheck disable=SC2086
  th $refus >/dev/null 2>&1
  [ $? -eq 2 ] || ko "« $refus » : code 2 attendu"
done

# 3. Comparaison à la référence, avec un faux Headless : durée NS_<entités>, hash HASH, appels notés dans APPELS.
cat >"$tmp/faux" <<'EOF'
#!/usr/bin/env bash
echo "$*" >>"$APPELS"
[ -n "${PANNE:-}" ] && { echo '{"verb": "bench", "error": "panne"}'; exit 1; }
n=0
a=("$@")
for ((i = 0; i < ${#a[@]}; i++)); do [ "${a[i]}" = --entities ] && n=${a[i + 1]}; done
v=NS_$n
echo "{\"verb\": \"bench\", \"entities\": $n, \"hash\": \"${HASH:-00000000000000aa}\", \"ns_per_tick\": ${!v}}"
EOF
chmod +x "$tmp/faux"
d=$tmp/perf
mkdir -p "$d"
cat >"$d/scenarios.json" <<'EOF'
{"tolerance_percent": 10, "scenarios": [
  {"id": "petit", "seed": 3, "entities": 10, "ticks": 40, "repeat": 2},
  {"id": "grand", "seed": 1933, "entities": 20, "ticks": 50, "repeat": 4}]}
EOF
reference() { # reference <ns petit> <ns grand> [hash] : écrit la référence de la machine « test ».
  printf '{"machine": "test", "measurements": [{"id": "grand", "hash": "%s", "ns_per_tick": %s}, {"id": "petit", "hash": "%s", "ns_per_tick": %s}]}\n' \
    "${3:-00000000000000aa}" "$2" "${3:-00000000000000aa}" "$1" >"$d/baseline.test.json"
}
perf() { # perf <ns petit> <ns grand> [options…] : code de tools/perf.py, sortie dans $out.
  local a=$1 b=$2
  shift 2
  : >"$tmp/appels"
  out=$(APPELS="$tmp/appels" NS_10=$a NS_20=$b HEADLESS="$tmp/faux" tools/perf.py --dir "$d" --machine test "$@" 2>&1)
}
attendu() { # attendu <code> <description> <ns petit> <ns grand> [options…]
  local c=$1 desc=$2
  shift 2
  perf "$@"
  local r=$?
  [ $r -eq "$c" ] || ko "$desc : code $r (attendu $c) : $out"
}
reference 1000 2000
attendu 0 "durées égales à la référence" 1000 2000
grep -q -- '--seed 3 --entities 10 --ticks 40 --repeat 2' "$tmp/appels" || ko "scénario petit mal transmis : $(cat "$tmp/appels")"
grep -q -- '--seed 1933 --entities 20 --ticks 50 --repeat 4' "$tmp/appels" || ko "scénario grand mal transmis"
grep -q '^bench ' "$tmp/appels" || ko "verbe bench non utilisé"
attendu 0 "+9 %" 1090 2000
attendu 0 "+10 % tout juste" 1100 2200
attendu 1 "+11 % sur petit" 1110 2000
grep -q 'petit' <<<"$out" || ko "régression sans le nom du scénario : $out"
grep -qi 'régression' <<<"$out" || ko "régression sans le mot « régression » : $out"
attendu 1 "+10,05 % sur grand" 1000 2201
attendu 0 "deux fois plus rapide" 500 1000
HASH=00000000000000bb attendu 1 "hash changé (le scénario ne mesure plus la même chose)" 1000 2000
PANNE=1 attendu 1 "Headless en échec" 1000 2000
attendu 0 "machine sans référence : comparaison sautée" 1000 9999 --machine autre
grep -qi 'aucune référence' <<<"$out" || ko "machine sans référence : message absent : $out"
printf '{"machine": "test", "measurements": [{"id": "petit", "hash": "00000000000000aa", "ns_per_tick": 1000}]}\n' >"$d/baseline.test.json"
attendu 1 "référence sans le scénario grand" 1000 2000
reference 1000 2000
python3 - "$d/baseline.test.json" <<'EOF'
import json, sys
b = json.load(open(sys.argv[1]))
b["measurements"].append({"id": "ancien", "hash": "00000000000000aa", "ns_per_tick": 5})
json.dump(b, open(sys.argv[1], "w"))
EOF
attendu 1 "référence avec un scénario inconnu" 1000 2000
echo '{"machine": "test", "measurements": [' >"$d/baseline.test.json"
attendu 1 "référence mal formée" 1000 2000
reference 1000 2000.5
attendu 1 "ns_per_tick non entier dans la référence" 1000 2000
reference 1000 2000
sed -i 's/"tolerance_percent": 10/"tolerance_percent": 20/' "$d/scenarios.json"
attendu 0 "+15 % avec une tolérance de 20 % lue dans scenarios.json" 1150 2000
sed -i 's/"tolerance_percent": 20/"tolerance_percent": 10/' "$d/scenarios.json"

# 4. --update écrit la référence de la machine à partir des mesures ; la comparaison suivante est verte.
rm -f "$d/baseline.test.json"
attendu 0 "--update" 1234 5678 --update
python3 - "$d/baseline.test.json" <<'EOF' || ko "--update : référence écrite incorrecte"
import json, sys
b = json.load(open(sys.argv[1], encoding="utf-8"))
assert b["machine"] == "test"
m = {x["id"]: x for x in b["measurements"]}
assert m["petit"]["ns_per_tick"] == 1234 and m["grand"]["ns_per_tick"] == 5678, m
assert m["petit"]["hash"] == "00000000000000aa", m
assert [x["id"] for x in b["measurements"]] == sorted(m), "mesures triées par identifiant"
EOF
attendu 0 "comparaison après --update" 1234 5678
attendu 1 "régression après --update" 1234 6300
attendu 2 "option inconnue" 1000 2000 --vite

[ $echecs -eq 0 ] && echo "test-perf : OK" || { echo "test-perf : $echecs échec(s)"; exit 1; }
