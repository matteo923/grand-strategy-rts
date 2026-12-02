#!/usr/bin/env bash
# Test d'acceptation T-S0-07 : import du prompt source, chapitres, INDEX et glossaire FR/EN.
# Usage : tools/check-design-docs.sh [prompt-source.md]   (code de sortie 0 = vert)
# Avec un argument, vérifie aussi que 00-prompt-source.md est la copie conforme de ce fichier.
set -u
cd "$(git rev-parse --show-toplevel)" || exit 1
fail=0
ko() { echo "ÉCHEC : $*"; fail=1; }
D=docs/design
SRC=$D/00-prompt-source.md
CHAPITRES=(01-vision 02-boucle 03-strategie 04-recherche 05-rts 06-pont 07-chronologie 08-ia-ui-multi-mods)
MAX_LIGNES=600   # roadmap ch. 2 : une spec = 600 lignes au plus

# Section N d'un fichier : de la ligne « ## N. » jusqu'avant le « ## » suivant, blancs de fin retirés.
section() {
  awk -v n="$2" '
    /^## / { dedans = (index($0, "## " n ". ") == 1) }
    dedans { print }' "$1" | sed -e :a -e '/^\n*$/{$d;N;ba' -e '}'
}

# 1. Document source importé
if [ ! -f "$SRC" ]; then
  ko "$SRC absent"
else
  if [ $# -ge 1 ]; then cmp -s "$1" "$SRC" || ko "$SRC diffère de la source $1"; fi
  attendu="1 2 3 4 5 6 7 8 9"
  trouve=$(grep -oE '^## [0-9]+\. ' "$SRC" | grep -oE '[0-9]+' | tr '\n' ' ' | sed 's/ $//')
  [ "$trouve" = "$attendu" ] || ko "$SRC : sections numérotées « $trouve », attendu « $attendu »"
fi

# 2. Chapitres : extraits exacts des sections 1 à 8, sous la limite de taille
for i in "${!CHAPITRES[@]}"; do
  n=$((i + 1)); f=$D/${CHAPITRES[$i]}.md
  [ -f "$f" ] || { ko "chapitre absent : $f"; continue; }
  [ "$(grep -cE "^## [0-9]+\. " "$f")" -eq 1 ] || ko "$f : doit contenir exactement une section numérotée"
  grep -qE "^## $n\. " "$f" || ko "$f : section « ## $n. » absente"
  grep -q '00-prompt-source.md' "$f" || ko "$f : pas de renvoi vers 00-prompt-source.md"
  [ -f "$SRC" ] && ! diff -q <(section "$SRC" "$n") <(section "$f" "$n") >/dev/null \
    && ko "$f : la section $n diffère de $SRC"
done

# 3. Taille des specs
for f in "$D"/*.md; do
  [ "$f" = "$D/roadmap.md" ] && continue
  l=$(wc -l < "$f"); [ "$l" -le $MAX_LIGNES ] || ko "$f : $l lignes (> $MAX_LIGNES)"
done

# 4. INDEX : un lien vers chaque fichier, aucun lien relatif cassé
I=$D/INDEX.md
if [ ! -f "$I" ]; then ko "$I absent"; else
  for c in 00-prompt-source "${CHAPITRES[@]}" glossaire roadmap; do
    grep -q "](${c}.md" "$I" || ko "$I : pas de lien vers ${c}.md"
  done
fi
for f in "$D"/INDEX.md "$D"/glossaire.md "$D"/0*.md; do
  [ -f "$f" ] || continue
  while IFS= read -r lien; do
    cible=${lien%%#*}; [ -z "$cible" ] && continue
    [ -e "$(dirname "$f")/$cible" ] || ko "$f : lien cassé vers $lien"
  done < <(grep -oE '\]\([^)]+\)' "$f" | sed -E 's/^\]\((.*)\)$/\1/' | grep -vE '^[a-z]+:')
done

# 5. Glossaire FR/EN : tableau Terme FR | Term EN | Définition, termes requis, sans doublon
G=$D/glossaire.md
if [ ! -f "$G" ]; then ko "$G absent"; else
  grep -qE '^\| *Terme \(FR\) *\| *Term \(EN\) *\| *Définition *\|' "$G" || ko "$G : en-tête FR | EN | Définition absent"
  lignes=$(grep -E '^\| ' "$G" | grep -vE '^\| *(Terme \(FR\)|-)')
  [ -n "$lignes" ] || ko "$G : aucun terme"
  while IFS= read -r l; do
    [ -z "$l" ] && continue
    nb=$(awk -F'|' '{ k = 0; for (i = 2; i < NF; i++) if ($i ~ /[^ ]/) k++; print k }' <<<"$l")
    [ "$nb" -eq 3 ] || ko "$G : ligne incomplète : $l"
  done <<<"$lignes"
  fr=$(awk -F'|' '{ gsub(/^ +| +$|\*/, "", $2); print tolower($2) }' <<<"$lignes")
  doublons=$(sort <<<"$fr" | uniq -d)
  [ -z "$doublons" ] || ko "$G : termes en double : $doublons"
  for t in "adr" "arbre de focus national" "auto-résolution" "battlecontext" "battlereport" \
           "commandant de théâtre" "couverture directionnelle" "curseur d'implication tactique" \
           "engagement" "explainedvalue" "filtre d'importance" "fix" "golden" "ligne de production" \
           "lockstep" "manpower" "pause active" "pcg32" "plafond du pont" "pp" "ratio d'échelle" \
           "suppression" "tranche verticale" "vétérance"; do
    grep -qxF "$t" <<<"$fr" || ko "$G : terme requis absent : $t"
  done
fi

[ $fail -eq 0 ] && echo "check-design-docs : OK"
exit $fail
