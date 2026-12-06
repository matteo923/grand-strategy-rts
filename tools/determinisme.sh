#!/usr/bin/env bash
# T-S1-12 : harnais de déterminisme. Pour chaque configuration fixe de la simulation jouet, joue la simulation
# deux fois sans parallélisme (deux processus) et une fois avec (--threads), et compare les hashs ; enregistre un
# replay sans parallélisme et le vérifie avec (points de contrôle tous les 100 ticks), puis l'inverse.
# Sortie : une ligne par configuration, « seed=… entities=… ticks=… hash=… », identique sur tous les systèmes :
# la CI compare celle de Windows à celle de Linux (job hash-comparaison). Code 1 et message sur stderr au premier écart.
# Usage : tools/determinisme.sh [--threads N]   (défaut 4 ; Tools.Headless déjà compilé ;
#         HEADLESS=<commande> remplace Tools.Headless, pour le test tools/test-determinisme.sh)
set -u -o pipefail
cd "$(git rev-parse --show-toplevel)" || exit 1
export DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1
threads=4
if [ $# -eq 2 ] && [ "$1" = --threads ] && [[ "$2" =~ ^[1-9][0-9]*$ ]]; then
  threads=$2
elif [ $# -ne 0 ]; then
  echo "usage : tools/determinisme.sh [--threads N]" >&2
  exit 2
fi
if [ -n "${HEADLESS:-}" ]; then
  th() { "$HEADLESS" "$@"; }
else
  dll=artifacts/bin/Tools.Headless/debug/Tools.Headless.dll
  [ -f "$dll" ] || { echo "determinisme : $dll absent (dotnet build sim/Sim.sln)" >&2; exit 1; }
  th() { dotnet "$dll" "$@"; }
fi
tmp=$(mktemp -d)
trap 'rm -rf "$tmp"' EXIT
diverge() { echo "determinisme : DIVERGENCE : $*" >&2; exit 1; }
# hash_de <args…> : hash hexadécimal de la sortie JSON de `hash` (retours chariot de Windows retirés).
hash_de() {
  local out
  out=$(th hash "$@" | tr -d '\r') || diverge "hash $* : code non nul ($out)"
  out=$(sed -n 's/.*"hash": "\([0-9a-f]\{16\}\)".*/\1/p' <<<"$out")
  [ -n "$out" ] || diverge "hash $* : hash absent de la sortie"
  echo "$out"
}

# Combat long (des centaines de réapparitions : l'ordre d'application des dégâts est exercé), configuration du sprint
# (100 000 entités), graine 64 bits extrême sur un monde qui n'est pas un multiple de la taille des partitions.
for cfg in "0 20000 2000" "1933 100000 100" "18446744073709551615 5003 300"; do
  read -r seed n ticks <<<"$cfg"
  a=(--seed "$seed" --entities "$n" --ticks "$ticks")
  un=$(hash_de "${a[@]}" --threads 1) || exit 1
  deux=$(hash_de "${a[@]}" --threads 1) || exit 1
  par=$(hash_de "${a[@]}" --threads "$threads") || exit 1
  [ "$un" = "$deux" ] || diverge "seed=$seed entities=$n ticks=$ticks : deux processus donnent $un et $deux"
  [ "$un" = "$par" ] || diverge "seed=$seed entities=$n ticks=$ticks : $un sans parallélisme, $par avec $threads threads"
  echo "seed=$seed entities=$n ticks=$ticks hash=$un"
done

# Replay : chaque point de contrôle d'un côté est revérifié de l'autre.
for sens in "1 $threads" "$threads 1"; do
  read -r enr ver <<<"$sens"
  r="$tmp/t$enr.gsrp"
  th replay record "$r" --seed 1933 --entities 5003 --ticks 300 --threads "$enr" >/dev/null \
    || diverge "replay record --threads $enr : code non nul"
  out=$(th replay verify "$r" --entities 5003 --threads "$ver" | tr -d '\r') \
    || diverge "replay enregistré avec $enr thread(s), vérifié avec $ver : $out"
done
