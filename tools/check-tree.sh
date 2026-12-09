#!/usr/bin/env bash
# Test d'acceptation T-S0-01 : arborescence, .gitignore Unity, Git LFS, format des commits.
# Usage : tools/check-tree.sh   (code de sortie 0 = vert)
set -u
cd "$(git rev-parse --show-toplevel)" || exit 1
fail=0
ko() { echo "ÉCHEC : $*"; fail=1; }

# 1. Arborescence du chapitre 3
for d in docs/design docs/adr docs/sprints docs/journal docs/historical \
         data/base data/schemas data/loc sim tools/Headless \
         tests/unit tests/property tests/golden tests/perf tests/masse \
         unity .github/workflows; do
  [ -d "$d" ] || { ko "dossier manquant : $d"; continue; }
  # Un dossier sans fichier versionnable doit contenir .gitkeep
  if [ -z "$(find "$d" -type f ! -name .gitkeep -print -quit)" ] && [ ! -f "$d/.gitkeep" ]; then
    ko "dossier vide sans .gitkeep : $d"
  fi
done

# 2. .gitignore Unity : dossiers générés ignorés, uniquement sous unity/
for p in unity/Library/x unity/Temp/x unity/Obj/x unity/Logs/x unity/UserSettings/x \
         unity/Build/x unity/Assembly-CSharp.csproj unity/unity.sln; do
  git check-ignore -q "$p" || ko "non ignoré : $p"
done
for p in sim/Core/Core.csproj sim/Sim.sln unity/Assets/x.cs unity/Packages/manifest.json \
         unity/ProjectSettings/ProjectSettings.asset; do
  git check-ignore -q "$p" && ko "ignoré à tort : $p"
done

# 3. Git LFS pour les binaires
git lfs version >/dev/null 2>&1 || ko "git lfs absent"
for ext in fbx png wav psd FBX PNG; do
  [ "$(git check-attr filter -- "a/b.$ext" | awk '{print $NF}')" = lfs ] || ko "*.$ext non suivi par LFS"
done

# 4. Fins de ligne normalisées
[ "$(git check-attr eol -- sim/x.cs | awk '{print $NF}')" = lf ] || ko "eol=lf absent pour *.cs"

# 5. Branche main et format des commits : type(système): résumé
# (hors commits de fusion, dont le message est imposé par GitHub ou git)
# La branche main doit exister (locale ou distante) ; on peut travailler sur une branche de ticket.
git rev-parse -q --verify refs/heads/main >/dev/null || git rev-parse -q --verify refs/remotes/origin/main >/dev/null \
  || ko "branche main absente"
if git rev-parse -q --verify HEAD >/dev/null; then
  re='^(feat|fix|chore|docs|test|refactor|perf|build|ci|data)\([a-z0-9.-]+\): .+'
  # Commits déjà dans main au titre hors format (historique jamais réécrit) : squash de la PR 37, titre de PR repris par GitHub.
  exempt=" c0e2d724a4d1900dbe6f9a95597e3ce88e959035 "
  while IFS=' ' read -r h s; do
    [[ "$exempt" == *" $h "* ]] && continue
    [[ "$s" =~ $re ]] || ko "commit hors format : $s"
  done < <(git log --no-merges --format='%H %s')   # fusions exclues : GitHub en synthétise une par PR
fi

[ $fail -eq 0 ] && echo "check-tree : OK"
exit $fail
