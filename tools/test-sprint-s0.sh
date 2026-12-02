#!/usr/bin/env bash
# Test d'acceptation du sprint S0 (roadmap, ch. 5, S0), écrit depuis la spécification à la clôture :
#   1. `tools/check` passe en moins de 3 minutes ;
#   2. un `float` ajouté dans `Core.Sim` fait échouer le build ;
#   3. un fichier ajouté sans ligne de licence fait échouer la CI ;
#   4. le build Unity vide se lance (preuve réelle : job CI `unity` ; ici, contrôle du branchement).
# Plus l'objectif du sprint : « `tools/check` […] lance une simulation vide » (écart signalé, non bloquant).
# Les cas modifient des copies du dépôt dans un répertoire temporaire, jamais le dépôt.
# Usage : tools/test-sprint-s0.sh   (code 0 = vert, ~1 min ; pas appelé par tools/check : récursion)
set -u
racine="$(git rev-parse --show-toplevel)" || exit 1
cd "$racine" || exit 1
export DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1
echec=0
ok() { echo "OK     : $*"; }
ko() { echo "ÉCHEC  : $*"; echec=1; }
tmp="$(mktemp -d)"
trap 'rm -rf "$tmp"' EXIT

copie() { # copie <nom> : fichiers suivis et non ignorés, sans .git ni artifacts ; affiche le chemin.
  local d="$tmp/$1"
  mkdir -p "$d"
  git ls-files -z --cached --others --exclude-standard | xargs -0 cp --parents -t "$d" 2>/dev/null
  echo "$d"
}

# 1. tools/check vert en moins de 180 s (mesuré de l'extérieur, pas par l'étape perf).
t0=$SECONDS
if tools/check >"$tmp/check.log" 2>&1; then
  duree=$((SECONDS - t0))
  if [ $duree -lt 180 ]; then ok "1. tools/check vert en $duree s (< 180 s)"; else ko "1. tools/check en $duree s (≥ 180 s)"; fi
else
  ko "1. tools/check rouge : $(grep 'ÉCHEC' "$tmp/check.log" | tail -1)"
fi

# 2. Un float dans Core.Sim : build rouge, diagnostic GSR0001 sur le fichier ajouté.
d="$(copie float)"
cat >"$d/sim/Core.Sim/Sprint.cs" <<'EOF'
namespace Core.Sim
{
    public static class Sprint
    {
        public static float Vitesse;
    }
}
EOF
if (cd "$d" && dotnet build sim/Core.Sim/Core.Sim.csproj -warnaserror -nologo -v quiet) >"$tmp/float.log" 2>&1; then
  ko "2. un float dans Core.Sim n'a pas fait échouer le build"
elif grep -q 'Sprint.cs(5,.*GSR0001' "$tmp/float.log"; then
  ok "2. un float dans Core.Sim fait échouer le build (GSR0001, Sprint.cs ligne 5)"
else
  ko "2. build rouge, mais pas pour le float :"; grep -m3 'error' "$tmp/float.log" | sed 's/^/    /'
fi

# 3. Un asset sans ligne de licence : le contrôle lancé par la CI (job donnees et tools/check) échoue.
d="$(copie licence)"
mkdir -p "$d/unity/Assets/Textures"
printf 'TGA' >"$d/unity/Assets/Textures/sans_licence.tga" # .tga : hors LFS, pas de filtre à installer
git -C "$d" init -q && git -C "$d" add -A
if python3 -I tools/check-licences.py "$d" >"$tmp/licence.log" 2>&1; then
  ko "3. un asset sans ligne de licence passe le contrôle"
elif ! grep -q 'sans_licence.tga' "$tmp/licence.log"; then
  ko "3. contrôle rouge sans nommer l'asset fautif"
elif ! grep -q 'tools/check-licences.py' .github/workflows/ci.yml || ! grep -q 'check-licences.py' tools/check; then
  ko "3. tools/check-licences.py n'est pas branché dans la CI et tools/check"
else
  ok "3. un asset sans ligne de licence fait échouer la CI (check-licences.py, job donnees et tools/check)"
fi

# 4. Build Unity vide : le job unity construit, lance le binaire et exige le message de fumée.
fumee='CI-SMOKE OK'
if grep -q "$fumee" unity/Assets/Game.Presentation/SmokeTest.cs \
  && grep -q -- '-ci-smoke' .github/workflows/ci.yml && grep -q "grep -q \"$fumee\"" .github/workflows/ci.yml; then
  ok "4. build Unity vide lancé par le job CI unity (« $fumee » exigé) ; Unity absent ici, preuve = run CI"
else
  ko "4. le job CI unity ne lance pas le build vide ou n'exige pas « $fumee »"
fi

# Objectif du sprint : tools/check lance une simulation vide. Headless arrive en S1 (T-S1-12).
if [ -f tools/Headless/Tools.Headless.csproj ] && grep -q 'Headless' tools/check; then
  ok "+. tools/check lance une simulation vide (Tools.Headless)"
else
  echo "ÉCART  : +. tools/check ne lance aucune simulation vide (pas de Tools.Headless avant S1) — non bloquant"
fi

if [ $echec -eq 0 ]; then echo "test-sprint-s0 : OK"; else echo "test-sprint-s0 : ÉCHEC"; fi
exit $echec
