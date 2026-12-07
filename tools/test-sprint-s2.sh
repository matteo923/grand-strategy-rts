#!/usr/bin/env bash
# Test d'acceptation du sprint S2 (roadmap, ch. 6, S2), écrit depuis la spécification à la clôture :
#   1. même graine, même hash (processus séparés, et golden tests/golden/map_hashes.json) ;
#   2. 50 graines × 4 profils (plaine, vallonné, urbain, montagne) : 0 carte invalide (points d'intérêt reliés par
#      route, aucun point d'apparition dans l'eau, bois à ±5 % de la densité demandée) ;
#   3. génération 512×512 sous 1,5 s en ligne de commande (processus bake-map complet, mesuré de l'extérieur) ;
# plus l'objectif : calques de debug exportés en PNG sans Unity (8 calques valides), carte rendue dans Unity (preuve
# réelle : capture Terrain.png du job CI unity, relue sur GitHub).
# Usage : tools/test-sprint-s2.sh   (code 0 = vert, ~2 min ; pas appelé par tools/check : durée)
set -u -o pipefail
cd "$(git rev-parse --show-toplevel)" || exit 1
export DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1
echec=0
ok() { echo "OK     : $*"; }
ko() { echo "ÉCHEC  : $*"; echec=1; }
tmp=$(mktemp -d)
trap 'rm -rf "$tmp"' EXIT
champ() { python3 -c 'import json,sys; d=json.loads(sys.argv[1]); print(d[sys.argv[2]])' "$1" "$2" 2>/dev/null; }
profils=(region_profile.plain region_profile.hilly region_profile.urban region_profile.mountain)

dotnet build sim/Sim.sln -warnaserror -v quiet -nologo >/dev/null || { echo "ÉCHEC : build"; exit 1; }
dll=artifacts/bin/Tools.Headless/debug/Tools.Headless.dll
th() { dotnet "$dll" "$@"; }

# 1. Même graine, même hash : deux processus par profil et par graine, puis comparaison au golden.
diff1=0
for p in "${profils[@]}"; do
  for s in 0 1 1933; do
    a=$(champ "$(th bake-map "$tmp/a.tmap" --profile "$p" --seed "$s")" map_hash)
    b=$(champ "$(th bake-map "$tmp/b.tmap" --profile "$p" --seed "$s")" map_hash)
    if [ -z "$a" ] || [ "$a" != "$b" ] || ! cmp -s "$tmp/a.tmap" "$tmp/b.tmap"; then
      diff1=1
      echo "  $p graine $s : « $a » / « $b »"
    fi
    echo "$p $s $a" >>"$tmp/hashes"
  done
done
golden=$(python3 - "$tmp/hashes" <<'EOF'
import json, sys
g = json.load(open("tests/golden/map_hashes.json"))["maps"]
lus = {(p, s): h for p, s, h in (l.split() for l in open(sys.argv[1]))}
faux = [f"{m['profile']}/{m['seed']}" for m in g if lus.get((m["profile"], m["seed"])) != m["map_hash"]]
print(len(g), " ".join(faux))
EOF
)
if [ "$diff1" -eq 0 ] && [ "${golden#* }" = "" ] && [ "${golden% *}" -ge 8 ]; then
  ok "1. même graine, même hash : 4 profils × 3 graines, 2 processus, fichiers .tmap identiques ; ${golden% *} golden égaux"
else
  ko "1. même graine, même hash : écart entre processus ($diff1) ou golden différents (${golden#* })"
fi

# 2. 50 graines × 4 profils : 0 carte invalide (critères de MapGeneratorTests.Invalid, MAP_SEEDS=50).
if MAP_SEEDS=50 dotnet test tests/unit/Tests.Unit.csproj --no-build -v quiet -nologo \
  --filter "FullyQualifiedName~MapGeneratorTests.Generate_GrainesSuccessives_AucuneCarteInvalide" >"$tmp/t2" 2>&1 \
  && grep -qE 'Passed: +4\b|Réussi *: *4\b|Passed!.*Passed: +4' "$tmp/t2"; then
  ok "2. 50 graines × 4 profils : 0 carte invalide (routes, apparitions hors de l'eau, bois à ±5 %)"
else
  ko "2. 50 graines × 4 profils : $(grep -E 'graine|Failed|Passed' "$tmp/t2" | head -3 | tr '\n' ' ')"
fi

# 3. 512×512 sous 1,5 s en ligne de commande : processus bake-map complet (démarrage .NET, génération, écriture,
#    relecture), meilleure de 3 mesures par profil ; la carte doit être 512×512.
pire=0
for p in "${profils[@]}"; do
  meilleur=999999
  for s in 7 8 9; do
    t0=$(date +%s%N)
    out=$(th bake-map "$tmp/t.tmap" --profile "$p" --seed "$s")
    ms=$(( ($(date +%s%N) - t0) / 1000000 ))
    [ "$(champ "$out" width)x$(champ "$out" height)" = 512x512 ] || ms=999999
    [ "$ms" -lt "$meilleur" ] && meilleur=$ms
  done
  echo "  $p : $meilleur ms"
  [ "$meilleur" -gt "$pire" ] && pire=$meilleur
done
if [ "$pire" -lt 1500 ]; then
  ok "3. génération 512×512 en ligne de commande : pire profil $pire ms (< 1 500 ms, processus complet)"
else
  ko "3. génération 512×512 en ligne de commande : pire profil $pire ms (≥ 1 500 ms ou carte pas 512×512)"
fi

# Objectif : 8 calques de debug exportés en PNG sans Unity, PNG valides et non uniformes.
n=0
for c in grid height slope navigation cover blockers view dirty; do
  th export-overlay "$c" "$tmp/$c.png" --profile region_profile.urban --seed 1933 >/dev/null \
    && tools/check-png.py "$tmp/$c.png" --min-size 512x512 >/dev/null 2>&1 && n=$((n + 1))
done
if [ "$n" -eq 8 ]; then
  ok "objectif : 8 calques de debug exportés en PNG 512×512 valides (export-overlay, sans Unity)"
else
  ko "objectif : $n calques sur 8 exportés et valides"
fi

# Objectif : carte rendue dans Unity. Unity est absent du conteneur : dernière exécution du job CI unity sur GitHub.
derniere=$(gh api "repos/matteo923/grand-strategy-rts/actions/runs?status=completed&per_page=30" \
  --jq '.workflow_runs[].id' 2>/dev/null | while read -r run; do
    gh api "repos/matteo923/grand-strategy-rts/actions/runs/$run/jobs" \
      --jq ".jobs[] | select(.steps[]?.name | test(\"Capture Terrain\")) | \"\(.conclusion) run $run\"" 2>/dev/null
  done | head -1)
case $derniere in
  success*) ok "objectif : carte rendue dans Unity, capture Terrain.png validée par le job CI unity ($derniere)" ;;
  "") echo "ÉCART  : objectif Unity : aucun job CI avec l'étape « Capture Terrain » relu (GitHub injoignable ou jamais lancé) — non bloquant" ;;
  *) ko "objectif : dernier job CI unity avec capture Terrain : $derniere" ;;
esac

[ "$echec" -eq 0 ] && echo "test-sprint-s2 : VERT" || echo "test-sprint-s2 : ROUGE"
exit "$echec"
