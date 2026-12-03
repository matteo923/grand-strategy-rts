#!/usr/bin/env bash
# Test d'acceptation T-S0-08 : ADR fondateurs dans docs/adr/.
# Chaque ADR tient sur une page : titre, statut, date, Contexte, Décision, Conséquences.
# Usage : tools/check-adr.sh   (code de sortie 0 = vert)
set -u
cd "$(git rev-parse --show-toplevel)" || exit 1
fail=0
ko() { echo "ÉCHEC : $*"; fail=1; }
A=docs/adr
MAX_LIGNES=60 # « une page courte » par décision

# numéro | mots-clés exigés dans la décision (séparés par « ; », insensibles à la casse)
ATTENDUS=(
  "001|Unity;noEngineReferences;.csproj;NUnit 3;FsCheck"
  "002|Q32.32;long;PCG32;GSR0001;BannedSymbols"
  "003|lockstep;commandes;hash;ITransport"
  "004|JSON;schéma;data/schemas;source;incertain;replace"
  "005|ECS;déterminisme;tests sans éditeur;mods;tableaux"
  "006|licence;usage commercial;assets-licences.csv;Steam"
  "007|IJsonReader;StrictJsonReader;Fix;double;2020-12"
)

[ -d "$A" ] || { echo "ÉCHEC : dossier $A absent"; exit 1; }

for e in "${ATTENDUS[@]}"; do
  n=${e%%|*}
  motscles=${e#*|}
  fichiers=("$A/$n"-*.md)
  if [ ! -f "${fichiers[0]}" ]; then ko "ADR-$n absent ($A/$n-titre.md)"; continue; fi
  [ ${#fichiers[@]} -eq 1 ] || ko "ADR-$n : plusieurs fichiers (${fichiers[*]})"
  f=${fichiers[0]}
  basename "$f" | grep -qE '^[0-9]{3}-[a-z0-9-]+\.md$' || ko "$f : nom attendu NNN-titre-en-kebab.md"
  head -1 "$f" | grep -qE "^# ADR-$n : .+" || ko "$f : première ligne attendue « # ADR-$n : <titre> »"
  grep -qE '^- Statut : (proposé|accepté|remplacé par ADR-[0-9]{3}|abandonné)$' "$f" \
    || ko "$f : ligne « - Statut : proposé|accepté|… » absente"
  grep -qE '^- Date : [0-9]{4}-[0-9]{2}-[0-9]{2}$' "$f" || ko "$f : ligne « - Date : AAAA-MM-JJ » absente"
  for s in Contexte Décision Conséquences; do
    [ "$(grep -c "^## $s\$" "$f")" -eq 1 ] || ko "$f : section « ## $s » absente ou en double"
  done
  ordre=$(grep -E '^## (Contexte|Décision|Conséquences)$' "$f" | tr '\n' ' ')
  [ "$ordre" = "## Contexte ## Décision ## Conséquences " ] || ko "$f : sections dans le désordre"
  lignes=$(wc -l <"$f")
  [ "$lignes" -le $MAX_LIGNES ] || ko "$f : $lignes lignes (une page : $MAX_LIGNES au plus)"
  IFS=';' read -ra mots <<<"$motscles"
  for m in "${mots[@]}"; do
    grep -qiF -- "$m" "$f" || ko "$f : la décision doit mentionner « $m »"
  done
done

# Index : chaque ADR présent y figure avec un lien, et tous les liens relatifs des ADR sont valides.
I=$A/README.md
if [ ! -f "$I" ]; then
  ko "index $I absent"
else
  for f in "$A"/[0-9][0-9][0-9]-*.md; do
    [ -f "$f" ] || continue
    grep -qF "]($(basename "$f"))" "$I" || ko "$I : pas de lien vers $(basename "$f")"
  done
fi
for f in "$A"/*.md; do
  [ -f "$f" ] || continue
  while IFS= read -r lien; do
    cible=${lien%%#*}
    [ -z "$cible" ] && continue
    case $cible in http*://*) continue ;; esac
    [ -e "$(dirname "$f")/$cible" ] || ko "$f : lien cassé vers $cible"
  done < <(grep -oE '\]\([^)]+\)' "$f" | sed -E 's/^\]\((.*)\)$/\1/')
done

[ $fail -eq 0 ] && echo "check-adr : OK"
exit $fail
