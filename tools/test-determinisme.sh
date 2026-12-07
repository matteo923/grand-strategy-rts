#!/usr/bin/env bash
# T-S1-12 : test d'acceptation du harnais de déterminisme. La simulation jouet donne le même hash avec et sans
# parallélisme (option --threads de Tools.Headless), d'un processus à l'autre (100 exécutions), et un replay
# enregistré d'un côté se vérifie de l'autre ; le harnais tools/determinisme.sh imprime des lignes comparables
# entre systèmes (job CI Windows + Linux) et échoue sur toute divergence (faux Headless).
# Usage : tools/test-determinisme.sh   (code 0 = vert, ~20 s)
set -u -o pipefail
cd "$(git rev-parse --show-toplevel)" || exit 1
export DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1
tmp=$(mktemp -d)
trap 'rm -rf "$tmp"' EXIT
echecs=0
ko() { echo "ÉCHEC : $*"; echecs=$((echecs + 1)); }

# HEADLESS_COMPILE=1 : Tools.Headless vient d'être compilé (tools/check, étape build) ; pas de build concurrent.
[ -n "${HEADLESS_COMPILE:-}" ] || dotnet build tools/Headless -warnaserror -v quiet -nologo >/dev/null \
  || { echo "ÉCHEC : build de Tools.Headless"; exit 1; }
dll=$(ls artifacts/bin/Tools.Headless/debug/Tools.Headless.dll 2>/dev/null) || { echo "ÉCHEC : Tools.Headless.dll absent"; exit 1; }
th() { dotnet "$dll" "$@"; }
champ() { python3 -c 'import json,sys; d=json.loads(sys.argv[1]); print(d[sys.argv[2]])' "$1" "$2" 2>/dev/null; }
usage() { # usage <description> <args…> : la ligne de commande doit être refusée avec le code 2.
  local d=$1 c
  shift
  th "$@" >/dev/null 2>&1
  c=$?
  [ $c -eq 2 ] || ko "$d : code $c (attendu 2)"
}

# 1. --threads : même hash quel que soit le nombre de threads, y compris pour un nombre d'entités qui n'est pas
#    un multiple de la taille des partitions ; la sortie indique le nombre de threads.
for cfg in "1 1000 60" "7 5003 40" "1933 100000 20"; do
  read -r seed n ticks <<<"$cfg"
  ref=$(th hash --seed "$seed" --entities "$n" --ticks "$ticks" --threads 1) || ko "hash --threads 1 : code non nul ($cfg)"
  h=$(champ "$ref" hash)
  [[ "$h" =~ ^[0-9a-f]{16}$ ]] || ko "hash --threads 1 : hash absent ($ref)"
  [ "$(champ "$ref" threads)" = 1 ] || ko "hash : champ threads absent ou faux ($ref)"
  for t in 2 3 8; do
    o=$(th hash --seed "$seed" --entities "$n" --ticks "$ticks" --threads "$t") || ko "hash --threads $t : code non nul ($cfg)"
    [ "$(champ "$o" threads)" = "$t" ] || ko "hash --threads $t : champ threads ($o)"
    [ "$(champ "$o" hash)" = "$h" ] || ko "hash ($cfg) : --threads $t donne $(champ "$o" hash), --threads 1 donne $h"
  done
done
d=$(th hash --ticks 1 --entities 10) || ko "hash sans --threads refusé"
[ "$(champ "$d" threads)" = 1 ] || ko "hash : un seul thread par défaut ($d)"
b=$(th bench --seed 1 --entities 1000 --ticks 60 --threads 4) || ko "bench --threads 4 : code non nul"
[ "$(champ "$b" hash)" = "$(champ "$(th hash --seed 1 --entities 1000 --ticks 60)" hash)" ] || ko "bench --threads 4 : hash différent"

# 2. Replay enregistré sans parallélisme, vérifié avec (points de contrôle tous les 100 ticks), et inversement.
r="$tmp/seq.gsrp"
th replay record "$r" --seed 5 --entities 3000 --ticks 450 --threads 1 >/dev/null || ko "replay record --threads 1"
v=$(th replay verify "$r" --entities 3000 --threads 4) || ko "replay séquentiel vérifié en parallèle : $v"
[ "$(champ "$v" status)" = Ok ] || ko "replay séquentiel vérifié en parallèle : statut ($v)"
r="$tmp/par.gsrp"
th replay record "$r" --seed 5 --entities 3000 --ticks 450 --threads 4 >/dev/null || ko "replay record --threads 4"
cmp -s "$r" "$tmp/seq.gsrp" || ko "replay : fichiers différents avec et sans parallélisme"
th replay verify "$r" --entities 3000 --threads 1 >/dev/null || ko "replay parallèle vérifié en séquentiel"

# 3. Critère du sprint : 100 exécutions (100 processus, 1 à 4 threads) donnent le même hash.
for i in $(seq 1 100); do
  champ "$(th hash --seed 1933 --entities 2000 --ticks 30 --threads $((i % 4 + 1)))" hash
done | sort -u >"$tmp/cent"
[ "$(wc -l <"$tmp/cent")" -eq 1 ] || ko "100 exécutions : $(wc -l <"$tmp/cent") hashs distincts"

# 4. Lignes de commande incorrectes.
usage "zéro thread" hash --threads 0
usage "threads non numérique" hash --threads abc
usage "threads sans valeur" hash --threads
usage "--threads sur validate-data" validate-data data --threads 2

# 5. Harnais : vert sur le dépôt, sortie comparable entre systèmes (une ligne par configuration, sans CR,
#    identique d'une exécution à l'autre), et la configuration du sprint (100 000 entités) en fait partie.
h1=$(tools/determinisme.sh 2>"$tmp/err") || ko "harnais rouge sur le dépôt : $(cat "$tmp/err")"
h2=$(tools/determinisme.sh 2>/dev/null)
[ -n "$h1" ] && [ "$h1" = "$h2" ] || ko "harnais : deux exécutions impriment des lignes différentes"
# DETERMINISME_SORTIE=<fichier> : sortie du harnais gardée pour l'étape determinisme de tools/check (vert seulement).
if [ -n "${DETERMINISME_SORTIE:-}" ] && [ -n "$h1" ] && [ "$h1" = "$h2" ]; then printf '%s\n' "$h1" >"$DETERMINISME_SORTIE"; fi
grep -q $'\r' <<<"$h1" && ko "harnais : retour chariot dans la sortie"
grep -vqE '^seed=[0-9]+ entities=[0-9]+ ticks=[0-9]+ hash=[0-9a-f]{16}$' <<<"$h1" && ko "harnais : ligne mal formée ($h1)"
grep -qE '^seed=1933 entities=100000 ' <<<"$h1" || ko "harnais : configuration du sprint absente ($h1)"

# 6. Le harnais détecte une divergence (faux Headless de la variable HEADLESS) : selon le nombre de threads,
#    d'un processus à l'autre, ou au replay. Il échoue alors avec un message.
cat >"$tmp/faux" <<'EOF'
#!/usr/bin/env bash
# Faux Tools.Headless : $FAUX = threads | processus | replay (où injecter la divergence).
threads=1 verb=$1 h=0123456789abcdef
[ "$1" = replay ] && verb=replay-$2
while [ $# -gt 0 ]; do [ "$1" = --threads ] && threads=$2; shift; done
[ "$FAUX" = threads ] && [ "$threads" != 1 ] && h=fedcba9876543210
if [ "$FAUX" = processus ]; then n=$(cat "$COMPTEUR" 2>/dev/null || echo 0); echo $((n + 1)) >"$COMPTEUR"; h=$(printf '%016x' "$n"); fi
case $verb in
  hash) echo "{\"verb\": \"hash\", \"threads\": $threads, \"hash\": \"$h\"}" ;;
  replay-record) echo "{\"verb\": \"replay\", \"hash\": \"$h\"}" ;;
  replay-verify) [ "$FAUX" = replay ] && { echo '{"verb": "replay", "status": "HashMismatch"}'; exit 1; }
    echo '{"verb": "replay", "status": "Ok"}' ;;
esac
EOF
chmod +x "$tmp/faux"
for mode in threads processus replay; do
  rm -f "$tmp/compteur"
  out=$(FAUX=$mode COMPTEUR="$tmp/compteur" HEADLESS="$tmp/faux" tools/determinisme.sh 2>&1) && ko "harnais aveugle : divergence ($mode) acceptée"
  [ -n "$out" ] || ko "harnais : divergence ($mode) sans message"
done
out=$(FAUX=aucun HEADLESS="$tmp/faux" tools/determinisme.sh 2>&1) || ko "harnais : faux Headless cohérent refusé ($out)"

[ $echecs -eq 0 ] && echo "test-determinisme : OK" || { echo "test-determinisme : $echecs échec(s)"; exit 1; }
