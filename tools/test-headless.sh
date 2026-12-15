#!/usr/bin/env bash
# T-S1-11, T-S2-07, T-S2-08, T-S4-09 : test d'acceptation de Tools.Headless : verbes validate-data, replay, hash, bench, export-overlay, bake-map
# simulate duel et simulate vehicle-duel,
# sortie JSON (un document par exécution, sur stdout), option --seed, codes de sortie 0 (succès), 1 (échec), 2 (usage).
# Usage : tools/test-headless.sh   (code 0 = vert, ~10 s)
set -u -o pipefail
cd "$(git rev-parse --show-toplevel)" || exit 1
export DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1
tmp=$(mktemp -d)
trap 'rm -rf "$tmp"' EXIT
echecs=0
ko() { echo "ÉCHEC : $*"; echecs=$((echecs + 1)); }

dotnet build tools/Headless -warnaserror -v quiet -nologo >/dev/null || { echo "ÉCHEC : build de Tools.Headless"; exit 1; }
dll=$(ls artifacts/bin/Tools.Headless/debug/Tools.Headless.dll 2>/dev/null) || { echo "ÉCHEC : Tools.Headless.dll absent"; exit 1; }
th() { dotnet "$dll" "$@"; }
# champ <json> <clé> : valeur d'un champ racine (JSON strict exigé, sinon ÉCHEC).
champ() { python3 -c 'import json,sys; d=json.loads(sys.argv[1]); print(d[sys.argv[2]])' "$1" "$2" 2>/dev/null; }
json_ok() { python3 -c 'import json,sys; json.loads(sys.argv[1])' "$1" 2>/dev/null; }
usage() { # usage <description> <args…> : la ligne de commande doit être refusée avec le code 2.
  local d=$1 c
  shift
  th "$@" >/dev/null 2>&1
  c=$?
  [ $c -eq 2 ] || ko "$d : code $c (attendu 2)"
}

petit=(--entities 1000 --ticks 50)

# 1. hash : JSON, graine reprise, hash hexadécimal de 16 chiffres, déterministe, sensible à la graine et aux ticks.
a=$(th hash --seed 42 "${petit[@]}") || ko "hash : code non nul"
json_ok "$a" || ko "hash : sortie non JSON ($a)"
[ "$(champ "$a" verb)" = hash ] || ko "hash : champ verb ($a)"
[ "$(champ "$a" seed)" = 42 ] || ko "hash : champ seed ($a)"
[ "$(champ "$a" ticks)" = 50 ] || ko "hash : champ ticks ($a)"
[ "$(champ "$a" entities)" = 1000 ] || ko "hash : champ entities ($a)"
h=$(champ "$a" hash)
[[ "$h" =~ ^[0-9a-f]{16}$ ]] || ko "hash : hash non hexadécimal sur 16 chiffres ($h)"
b=$(th hash --seed 42 "${petit[@]}")
[ "$a" = "$b" ] || ko "hash : deux exécutions diffèrent"
b=$(export LC_ALL=fr_FR.UTF-8 LANG=fr_FR.UTF-8 DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=0 2>/dev/null; th hash --seed 42 "${petit[@]}" 2>/dev/null)
[ "$a" = "$b" ] || ko "hash : la culture change la sortie"
[ "$(champ "$(th hash --seed 43 "${petit[@]}")" hash)" != "$h" ] || ko "hash : autre graine, même hash"
[ "$(champ "$(th hash --seed 42 --entities 1000 --ticks 51)" hash)" != "$h" ] || ko "hash : autre nombre de ticks, même hash"
[ "$(champ "$(th hash --seed 18446744073709551615 "${petit[@]}")" seed)" = 18446744073709551615 ] || ko "hash : graine 64 bits"
d=$(th hash --ticks 2) || ko "hash : valeurs par défaut refusées"
[ "$(champ "$d" entities)" = 100000 ] || ko "hash : 100 000 entités par défaut (objectif du sprint) ($d)"
[ "$(champ "$d" seed)" = 0 ] || ko "hash : graine 0 par défaut ($d)"

# 2. bench : JSON, même hash que hash, durées entières positives.
c=$(th bench --seed 42 "${petit[@]}") || ko "bench : code non nul"
json_ok "$c" || ko "bench : sortie non JSON ($c)"
[ "$(champ "$c" verb)" = bench ] || ko "bench : champ verb ($c)"
[ "$(champ "$c" hash)" = "$h" ] || ko "bench : hash différent de celui de hash ($c)"
[[ "$(champ "$c" elapsed_us)" =~ ^[1-9][0-9]*$ ]] || ko "bench : elapsed_us ($c)"
[[ "$(champ "$c" ns_per_tick)" =~ ^[1-9][0-9]*$ ]] || ko "bench : ns_per_tick ($c)"

# 3. replay : enregistrement puis vérification ; hash final = hash ; commande altérée, entités différentes,
#    fichier tronqué ou absent : échec (code 1) en JSON.
r="$tmp/partie.gsrp"
e=$(th replay record "$r" --seed 42 "${petit[@]}") || ko "replay record : code non nul ($e)"
json_ok "$e" || ko "replay record : sortie non JSON ($e)"
[ "$(champ "$e" hash)" = "$h" ] || ko "replay record : hash final différent de hash ($e)"
[ "$(champ "$e" commands)" -gt 0 ] 2>/dev/null || ko "replay record : aucune commande enregistrée ($e)"
v=$(th replay verify "$r" --entities 1000) || ko "replay verify : replay valide refusé ($v)"
json_ok "$v" || ko "replay verify : sortie non JSON ($v)"
[ "$(champ "$v" status)" = Ok ] || ko "replay verify : statut ($v)"
[ "$(champ "$v" seed)" = 42 ] || ko "replay verify : graine lue dans l'en-tête ($v)"
[ "$(champ "$v" tick)" = 50 ] || ko "replay verify : tick de fin ($v)"
v=$(th replay verify "$r" --entities 999) && ko "replay verify : autre nombre d'entités accepté"
[ "$(champ "$v" status)" = DataHashMismatch ] || ko "replay verify : autre nombre d'entités ($v)"
cp "$r" "$tmp/altere.gsrp"
# En-tête de 44 octets, puis commandes de 52 octets ; l'argument A de la première commande est à l'octet 20.
printf '\x07' | dd of="$tmp/altere.gsrp" bs=1 seek=$((44 + 20 + 1)) conv=notrunc status=none
v=$(th replay verify "$tmp/altere.gsrp" --entities 1000) && ko "replay verify : commande altérée acceptée"
[ "$(champ "$v" status)" = HashMismatch ] || ko "replay verify : commande altérée ($v)"
head -c 30 "$r" >"$tmp/tronque.gsrp"
v=$(th replay verify "$tmp/tronque.gsrp" --entities 1000)
[ $? -eq 1 ] || ko "replay verify : fichier tronqué, code attendu 1"
json_ok "$v" && [ -n "$(champ "$v" error)" ] || ko "replay verify : fichier tronqué sans erreur JSON ($v)"
v=$(th replay verify "$tmp/absent.gsrp")
[ $? -eq 1 ] || ko "replay verify : fichier absent, code attendu 1"
json_ok "$v" || ko "replay verify : fichier absent, sortie non JSON ($v)"

# 4. validate-data : JSON, liste d'erreurs vide sur data/, non vide sur une référence cassée.
f=$(th validate-data data) || ko "validate-data : data/ refusé ($f)"
json_ok "$f" || ko "validate-data : sortie non JSON ($f)"
python3 -c 'import json,sys; d=json.loads(sys.argv[1]); assert d["verb"]=="validate-data" and d["errors"]==[] and d["files"]>0' \
  "$f" 2>/dev/null || ko "validate-data : champs verb, files, errors ($f)"
mkdir -p "$tmp/data/schemas" "$tmp/data/base/x" "$tmp/data/loc/en"
echo '{"$schema": "https://json-schema.org/draft/2020-12/schema", "type": "object", "properties": {"entries": {"type": "array", "items": {"type": "object",
  "properties": {"id": {"type": "string"}, "cible": {"type": "string", "x-ref": "unit"}}}}}}' >"$tmp/data/schemas/t.schema.json"
printf '{"entries": [\n {"id": "unit.ger.a", "cible": "unit.ger.b"}\n]}\n' >"$tmp/data/base/x/t.json"
f=$(th validate-data "$tmp/data") && ko "validate-data : référence cassée acceptée"
python3 -c 'import json,sys; e=json.loads(sys.argv[1])["errors"]; assert len(e)==1 and "t.json:2:" in e[0]' \
  "$f" 2>/dev/null || ko "validate-data : erreur JSON sans fichier:ligne ($f)"

# 6. export-overlay (T-S2-07) : PNG valide (tools/check-png.py) à la taille de la carte, JSON, octets identiques d'une
#    exécution à l'autre, sensibles à la graine, au calque et à l'observateur ; huit calques ; nord en haut.
o=$(th export-overlay height "$tmp/h.png" --profile region_profile.hilly --seed 7) || ko "export-overlay : code non nul ($o)"
json_ok "$o" || ko "export-overlay : sortie non JSON ($o)"
[ "$(champ "$o" verb)" = export-overlay ] || ko "export-overlay : champ verb ($o)"
[ "$(champ "$o" overlay)" = height ] || ko "export-overlay : champ overlay ($o)"
[ "$(champ "$o" width)" = 512 ] && [ "$(champ "$o" height)" = 512 ] || ko "export-overlay : taille ($o)"
[[ "$(champ "$o" map_hash)" =~ ^[0-9a-f]{16}$ ]] || ko "export-overlay : map_hash ($o)"
python3 tools/check-png.py --min-size 512x512 "$tmp/h.png" >/dev/null || ko "export-overlay : PNG invalide"
python3 -c 'import struct,sys; d=open(sys.argv[1],"rb").read(); assert struct.unpack(">II", d[16:24]) == (512, 512)' \
  "$tmp/h.png" 2>/dev/null || ko "export-overlay : PNG qui n'est pas de 512×512"
th export-overlay height "$tmp/h2.png" --profile region_profile.hilly --seed 7 >/dev/null
cmp -s "$tmp/h.png" "$tmp/h2.png" || ko "export-overlay : deux exécutions diffèrent"
th export-overlay height "$tmp/h3.png" --profile region_profile.hilly --seed 8 >/dev/null
cmp -s "$tmp/h.png" "$tmp/h3.png" && ko "export-overlay : autre graine, même image"
for k in grid height slope navigation cover blockers view dirty; do
  th export-overlay "$k" "$tmp/$k.png" --seed 3 >/dev/null || ko "export-overlay $k : code non nul"
  python3 tools/check-png.py "$tmp/$k.png" >/dev/null || ko "export-overlay $k : PNG invalide"
done
cmp -s "$tmp/grid.png" "$tmp/height.png" && ko "export-overlay : grille et hauteur identiques"
th export-overlay view "$tmp/v2.png" --seed 3 --at 100,400 >/dev/null || ko "export-overlay view --at : code non nul"
cmp -s "$tmp/view.png" "$tmp/v2.png" && ko "export-overlay view : autre observateur, même image"
th export-overlay dirty "$tmp/d2.png" --seed 3 --dirty 40,40 >/dev/null || ko "export-overlay dirty --dirty : code non nul"
cmp -s "$tmp/dirty.png" "$tmp/d2.png" && ko "export-overlay dirty : zone marquée sans effet"
# Nord en haut : la première rangée du PNG est la rangée y = 511 de la carte, où se trouve l'observateur (pixel rouge).
th export-overlay view "$tmp/n.png" --seed 3 --at 0,511 >/dev/null
python3 -c '
import sys, zlib
d = open(sys.argv[1], "rb").read(); i = 8; idat = b""
while i < len(d):
    n = int.from_bytes(d[i:i+4], "big"); t = d[i+4:i+8]
    if t == b"IDAT": idat += d[i+8:i+8+n]
    i += 12 + n
raw = zlib.decompress(idat); assert tuple(raw[1:4]) == (255, 0, 0), raw[1:4]' "$tmp/n.png" 2>/dev/null \
  || ko "export-overlay : la rangée y max de la carte n'est pas en haut de l'image"
v=$(th export-overlay view "$tmp/x.png" --at 600,10)
[ $? -eq 1 ] && json_ok "$v" && [ -n "$(champ "$v" error)" ] || ko "export-overlay : observateur hors carte sans erreur JSON ($v)"
v=$(th export-overlay height "$tmp/x.png" --profile region_profile.lune)
[ $? -eq 1 ] && json_ok "$v" || ko "export-overlay : profil inconnu sans erreur JSON ($v)"
v=$(th export-overlay height "$tmp/absent/x.png")
[ $? -eq 1 ] && json_ok "$v" || ko "export-overlay : dossier de sortie absent sans erreur JSON ($v)"

# 4b. bake-map (T-S2-08) : fichier .tmap (signature TMAP, en-tête JSON), même hash de carte que export-overlay,
#     octets identiques pour la même graine, autre graine autre hash ; profil inconnu et dossier absent : code 1.
m=$(th bake-map "$tmp/a.tmap" --profile region_profile.urban --seed 7) || ko "bake-map : code non nul ($m)"
json_ok "$m" || ko "bake-map : sortie non JSON ($m)"
[ "$(champ "$m" verb)" = bake-map ] || ko "bake-map : champ verb ($m)"
mh=$(champ "$m" map_hash)
[[ "$mh" =~ ^[0-9a-f]{16}$ ]] || ko "bake-map : map_hash non hexadécimal ($m)"
[ "$(champ "$m" bytes)" = "$(stat -c %s "$tmp/a.tmap")" ] || ko "bake-map : taille annoncée différente du fichier ($m)"
[ "$(head -c 4 "$tmp/a.tmap")" = TMAP ] || ko "bake-map : signature TMAP absente"
python3 -c '
import json, sys
d = open(sys.argv[1], "rb").read(); n = int.from_bytes(d[4:8], "little"); h = json.loads(d[8:8+n].decode("utf-8"))
assert h["format"] == "tmap" and h["map_hash"] == sys.argv[2] and h["seed"] == "7" and h["payload_bytes"] == len(d) - 8 - n, h
' "$tmp/a.tmap" "$mh" 2>/dev/null || ko "bake-map : en-tête JSON du fichier"
[ "$(champ "$(th export-overlay height "$tmp/u.png" --profile region_profile.urban --seed 7)" map_hash)" = "$mh" ] \
  || ko "bake-map : hash de carte différent de celui d'export-overlay"
th bake-map "$tmp/b.tmap" --profile region_profile.urban --seed 7 >/dev/null
cmp -s "$tmp/a.tmap" "$tmp/b.tmap" || ko "bake-map : même graine, fichiers différents"
[ "$(champ "$(th bake-map "$tmp/c.tmap" --profile region_profile.urban --seed 8)" map_hash)" != "$mh" ] \
  || ko "bake-map : autre graine, même hash"
v=$(th bake-map "$tmp/x.tmap" --profile region_profile.lune)
[ $? -eq 1 ] && json_ok "$v" || ko "bake-map : profil inconnu sans erreur JSON ($v)"
v=$(th bake-map "$tmp/absent/x.tmap")
[ $? -eq 1 ] && json_ok "$v" || ko "bake-map : dossier de sortie absent sans erreur JSON ($v)"

# 4b. simulate duel (T-S4-09) : JSON, champs du banc, cohérence des comptes, déterminisme, --threads sans effet sur la sortie,
#     scénario inconnu : code 1 en JSON.
z=$(th simulate duel duel.lmg_vs_riflemen --runs 2 --seed 5) || ko "simulate duel : code non nul ($z)"
json_ok "$z" || ko "simulate duel : sortie non JSON ($z)"
python3 -c '
import json,sys; d = json.loads(sys.argv[1])
assert d["verb"] == "simulate" and d["mode"] == "duel" and d["scenario"] == "duel.lmg_vs_riflemen" and d["runs"] == 2 and d["seed"] == 5, d
assert d["attacker_wins"] + d["defender_wins"] + d["draws"] == 2, d
assert abs(d["attacker_win_rate"] - d["attacker_wins"] / 2) < 0.001, d
assert 0 < d["duration_min_s"] <= d["duration_mean_s"] <= d["duration_max_s"] <= 120, d
for k in ("attacker_dead_mean", "attacker_wounded_mean", "defender_dead_mean", "defender_wounded_mean", "defender_pinned_mean_s", "frozen_max_s"):
    assert isinstance(d[k], (int, float)) and d[k] >= 0, k
assert d["defender_dead_mean"] + d["defender_wounded_mean"] <= 8 and 0 <= d["defender_pinned_runs"] <= 2, d
' "$z" 2>/dev/null || ko "simulate duel : champs ($z)"
[[ "$(champ "$z" hash)" =~ ^[0-9a-f]{16}$ ]] || ko "simulate duel : hash ($z)"
[ "$(th simulate duel duel.lmg_vs_riflemen --runs 2 --seed 5 --threads 2)" = "$z" ] || ko "simulate duel : --threads change la sortie"
[ "$(champ "$(th simulate duel duel.lmg_vs_riflemen --runs 2 --seed 6)" hash)" != "$(champ "$z" hash)" ] \
  || ko "simulate duel : autre graine, même hash"
v=$(th simulate duel duel.inconnu --runs 1)
[ $? -eq 1 ] && json_ok "$v" && [ -n "$(champ "$v" error)" ] || ko "simulate duel : scénario inconnu sans erreur JSON ($v)"

# 4c. simulate vehicle-duel (T-S5-10) : une ligne JSON par distance de la matrice (200, 500, 1 000 m), comptes cohérents,
#     --threads sans effet sur la sortie, autre graine = autre hash, scénario inconnu : code 1 en JSON.
z=$(th simulate vehicle-duel vduel.panzer_iv_vs_m42 --runs 2 --seed 5) || ko "simulate vehicle-duel : code non nul ($z)"
[ "$(printf '%s\n' "$z" | wc -l)" -eq 3 ] || ko "simulate vehicle-duel : 3 lignes attendues ($z)"
python3 -c '
import json,sys
lignes = [json.loads(l) for l in sys.argv[1].splitlines()]
assert [d["distance_m"] for d in lignes] == [200, 500, 1000], lignes
for d in lignes:
    assert d["verb"] == "simulate" and d["mode"] == "vehicle-duel" and d["scenario"] == "vduel.panzer_iv_vs_m42" and d["runs"] == 2, d
    assert d["attacker_wins"] + d["defender_wins"] + d["draws"] == 2, d
    assert 0 < d["duration_min_s"] <= d["duration_mean_s"] <= d["duration_max_s"] <= 300, d
    assert d["attacker_shots_mean"] > 0 and len(d["hash"]) == 16, d
' "$z" 2>/dev/null || ko "simulate vehicle-duel : champs ($z)"
[ "$(th simulate vehicle-duel vduel.panzer_iv_vs_m42 --runs 2 --seed 5 --threads 2)" = "$z" ] || ko "simulate vehicle-duel : --threads change la sortie"
[ "$(th simulate vehicle-duel vduel.panzer_iv_vs_m42 --runs 2 --seed 6)" != "$z" ] || ko "simulate vehicle-duel : autre graine, même sortie"
v=$(th simulate vehicle-duel vduel.inconnu --runs 1)
[ $? -eq 1 ] && json_ok "$v" && [ -n "$(champ "$v" error)" ] || ko "simulate vehicle-duel : scénario inconnu sans erreur JSON ($v)"

# 5. Lignes de commande incorrectes : code 2.
usage "sans verbe"
usage "verbe inconnu" simulate-tout
usage "option inconnue" hash --vitesse 3
usage "graine non numérique" hash --seed abc
usage "graine négative" hash --seed -1
usage "graine trop grande" hash --seed 18446744073709551616
usage "graine sans valeur" hash --seed
usage "ticks négatifs" hash --ticks -5
usage "zéro entité" hash --entities 0
usage "option en double" hash --seed 1 --seed 2
usage "--seed sur validate-data" validate-data data --seed 3
usage "replay sans sous-verbe" replay
usage "replay verify sans fichier" replay verify
usage "--seed sur replay verify (graine du fichier)" replay verify "$r" --seed 3
usage "export-overlay sans calque" export-overlay
usage "export-overlay sans fichier" export-overlay height
usage "export-overlay calque inconnu" export-overlay brouillard "$tmp/x.png"
usage "export-overlay --at mal formé" export-overlay view "$tmp/x.png" --at 10
usage "export-overlay option inconnue" export-overlay height "$tmp/x.png" --ticks 3
usage "bake-map sans fichier" bake-map
usage "bake-map deux fichiers" bake-map "$tmp/x.tmap" "$tmp/y.tmap"
usage "bake-map option inconnue" bake-map "$tmp/x.tmap" --at 1,1
usage "simulate sans mode" simulate
usage "simulate mode inconnu" simulate bataille duel.equal_riflemen
usage "simulate duel sans scénario" simulate duel
usage "simulate duel zéro tirage" simulate duel duel.equal_riflemen --runs 0
usage "simulate duel option inconnue" simulate duel duel.equal_riflemen --ticks 3
usage "simulate vehicle-duel sans scénario" simulate vehicle-duel
usage "simulate vehicle-duel zéro tirage" simulate vehicle-duel vduel.panzer_iv_vs_t_70 --runs 0
usage "simulate vehicle-duel option inconnue" simulate vehicle-duel vduel.panzer_iv_vs_t_70 --distance 500

[ $echecs -eq 0 ] && echo "test-headless : OK" || { echo "test-headless : $echecs échec(s)"; exit 1; }
