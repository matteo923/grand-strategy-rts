#!/usr/bin/env bash
# T-S1-08 : test d'acceptation du verbe `validate-data` de Tools.Headless (critère du sprint S1 : « une référence
# cassée dans un fichier de données est détectée par validate-data »). Arbre jouet dans un dossier temporaire.
# Usage : tools/test-validate-data.sh   (code 0 = vert)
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
vd() { dotnet artifacts/bin/Tools.Headless/debug/Tools.Headless.dll validate-data "$@"; }

d="$tmp/data"
mkdir -p "$d/schemas" "$d/base/armes" "$d/base/unites" "$d/loc/fr" "$d/loc/en"
cat >"$d/schemas/weapons.schema.json" <<'EOF'
{
  "$schema": "https://json-schema.org/draft/2020-12/schema",
  "type": "object",
  "properties": {"entries": {"type": "array", "items": {"type": "object", "required": ["id", "name"],
    "properties": {"id": {"type": "string"}, "name": {"type": "string", "x-loc": true}}}}}
}
EOF
cat >"$d/schemas/units.schema.json" <<'EOF'
{
  "$schema": "https://json-schema.org/draft/2020-12/schema",
  "type": "object",
  "properties": {"entries": {"type": "array", "items": {"type": "object", "required": ["id", "weapon"],
    "properties": {"id": {"type": "string"}, "weapon": {"type": "string", "x-ref": "weapon"}}}}}
}
EOF
printf '{"entries": [\n  {"id": "weapon.ger.mg_34", "name": "weapon.ger.mg_34.name"}\n]}\n' >"$d/base/armes/weapons.json"
printf '{"entries": [\n  {"id": "unit.ger.squad",\n   "weapon": "weapon.ger.mg_34"}\n]}\n' >"$d/base/unites/units.json"
echo '{"weapon.ger.mg_34.name": "MG 34"}' >"$d/loc/fr/weapons.json"
echo '{"weapon.ger.mg_34.name": "MG 34"}' >"$d/loc/en/weapons.json"

out=$(vd "$d" 2>&1) || ko "arbre valide refusé : $out"
sed -i 's/weapon.ger.mg_34"}/weapon.ger.mg_42"}/' "$d/base/unites/units.json"
out=$(vd "$d" 2>&1) && ko "référence cassée acceptée"
[[ "$out" == *"$d/base/unites/units.json:3:"*"weapon.ger.mg_42"* ]] || ko "référence cassée : message sans fichier:ligne ($out)"
printf '\xef\xbb\xbf{}\n' >"$d/loc/fr/bom.json"
out=$(vd "$d" 2>&1) && ko "BOM accepté"
[[ "$out" == *"$d/loc/fr/bom.json:1:1:"* ]] || ko "BOM : message sans fichier:ligne ($out)"
printf '{"a": "\xff"}\n' >"$d/loc/fr/bom.json"
out=$(vd "$d" 2>&1) && ko "UTF-8 invalide accepté"
[[ "$out" == *"$d/loc/fr/bom.json:1:1:"* ]] || ko "UTF-8 invalide : message sans fichier:ligne ($out)"
vd "$tmp/absent" >/dev/null 2>&1 && ko "dossier absent accepté"
vd data >/dev/null || ko "data/ du dépôt refusé"

[ $echecs -eq 0 ] && echo "test-validate-data : OK" || { echo "test-validate-data : $echecs échec(s)"; exit 1; }
