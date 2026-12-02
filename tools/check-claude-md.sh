#!/usr/bin/env bash
# Test d'acceptation T-S0-02 : CLAUDE.md racine et squelettes par assembly.
# Usage : tools/check-claude-md.sh   (code de sortie 0 = vert)
set -u
cd "$(git rev-parse --show-toplevel)" || exit 1
fail=0
ko() { echo "ÉCHEC : $*"; fail=1; }

# Vérifie que chaque lien Markdown relatif d'un fichier pointe vers un chemin existant.
check_links() {
  local f=$1 dir target
  dir=$(dirname "$f")
  while IFS= read -r target; do
    target=${target%%#*}
    [ -z "$target" ] && continue
    case "$target" in http*|mailto:*) continue ;; esac
    [ -e "$dir/$target" ] || ko "$f : lien cassé vers $target"
  done < <(grep -o '\](\([^)]*\))' "$f" | sed 's/^](//; s/)$//')
}

# 1. CLAUDE.md racine
root=CLAUDE.md
if [ ! -f "$root" ]; then
  ko "CLAUDE.md racine absent"
else
  n=$(wc -l < "$root")
  [ "$n" -le 200 ] || ko "CLAUDE.md fait $n lignes (200 au plus)"
  for s in "## Le jeu" "## Commandes" "## Architecture" "## Interdits" \
           "## Conventions de nommage" "## Définition de « fini »" "## Pièges connus" "## Où chercher"; do
    grep -qF "$s" "$root" || ko "CLAUDE.md : section manquante « $s »"
  done
  # Commandes : build, test, check, headless
  for c in "dotnet build" "dotnet test" "tools/check" "Tools.Headless"; do
    grep -qF "$c" "$root" || ko "CLAUDE.md : commande manquante « $c »"
  done
  # Interdits du chapitre 2 (et de l'annexe B)
  for i in float double System.Random DateTime.Now Guid.NewGuid string.GetHashCode \
           UnityEngine dictionnaire allocation "valeur numérique de gameplay" \
           "test existant" "refactor hors"; do
    grep -qiF "$i" "$root" || ko "CLAUDE.md : interdit manquant « $i »"
  done
  # Renvois vers la roadmap (ch. 2 méthode, ch. 3 architecture)
  grep -qF "](docs/design/roadmap.md)" "$root" || ko "CLAUDE.md : lien vers docs/design/roadmap.md manquant"
  grep -qiF "chapitre 2" "$root" || ko "CLAUDE.md : renvoi au chapitre 2 manquant"
  grep -qiF "chapitre 3" "$root" || ko "CLAUDE.md : renvoi au chapitre 3 manquant"
  # Section architecture : 15 lignes non vides au plus
  a=$(awk '/^## Architecture/{on=1;next} /^## /{on=0} on && NF' "$root" | wc -l)
  [ "$a" -le 15 ] || ko "CLAUDE.md : architecture en $a lignes (15 au plus)"
  # Le jeu : 10 lignes non vides au plus
  g=$(awk '/^## Le jeu/{on=1;next} /^## /{on=0} on && NF' "$root" | wc -l)
  [ "$g" -le 10 ] || ko "CLAUDE.md : le jeu en $g lignes (10 au plus)"
  check_links "$root"
fi

# 2. Un CLAUDE.md par assembly (chapitre 3)
for p in sim/Core.Math sim/Core.Data sim/Core.Sim sim/Sim.Tactical sim/Sim.Strategic \
         sim/Sim.Bridge sim/AI.Tactical sim/AI.Strategic sim/Net sim/Mod.API \
         tools/Headless unity; do
  f=$p/CLAUDE.md
  [ -f "$f" ] || { ko "squelette manquant : $f"; continue; }
  n=$(wc -l < "$f")
  [ "$n" -le 80 ] || ko "$f fait $n lignes (80 au plus)"
  for s in "## Rôle" "## Dépendances" "## Conventions" "## Pièges connus" "## Tests"; do
    grep -qF "$s" "$f" || ko "$f : section manquante « $s »"
  done
  grep -qF "CLAUDE.md" "$f" || ko "$f : pas de renvoi au CLAUDE.md racine"
  check_links "$f"
done

[ $fail -eq 0 ] && echo "check-claude-md : OK"
exit $fail
