#!/usr/bin/env bash
# Test d'acceptation T-S0-10 : registre de licences docs/assets-licences.csv.
# Usage : tools/test-licences.sh   (code de sortie 0 = vert, < 5 s)
# Chaque cas monte un petit dépôt Git temporaire, y lance tools/check-licences.py et vérifie le code
# de sortie et le message. Cas du sprint S0 : « un fichier ajouté sans ligne de licence fait échouer la CI ».
set -u
racine="$(git rev-parse --show-toplevel)" || exit 1
controle="$racine/tools/check-licences.py"
tmp="$(mktemp -d)"
trap 'rm -rf "$tmp"' EXIT
echec=0
entete='chemin,source,licence,auteur,date,usage_commercial'

# depot <nom> : dépôt Git minimal avec un registre vide (en-tête seul) ; affiche son chemin.
depot() {
  local d="$tmp/$1"
  mkdir -p "$d/docs" "$d/unity/Assets/Game.Presentation"
  git -C "$d" init -q
  echo "$entete" >"$d/docs/assets-licences.csv"
  echo 'class A {}' >"$d/unity/Assets/Game.Presentation/A.cs"
  echo '{}' >"$d/unity/Assets/Game.Presentation/A.asmdef"
  echo 'guid' >"$d/unity/Assets/Game.Presentation/A.cs.meta"
  echo "$d"
}

# cas <libellé> <code attendu (0|1)> <motif attendu dans la sortie ou ''> <dépôt>
cas() {
  local libelle=$1 attendu=$2 motif=$3 d=$4 sortie code
  sortie="$(python3 "$controle" "$d" 2>&1)"
  code=$?
  [ $code -ne 0 ] && code=1
  if [ $code -ne "$attendu" ]; then
    echo "ÉCHEC : $libelle : code $code, attendu $attendu"
    echo "$sortie" | sed 's/^/    /'
    echec=1
  elif [ -n "$motif" ] && ! grep -qF -- "$motif" <<<"$sortie"; then
    echo "ÉCHEC : $libelle : « $motif » absent de la sortie"
    echo "$sortie" | sed 's/^/    /'
    echec=1
  else
    echo "ok : $libelle"
  fi
}

# 1. Le dépôt réel est conforme.
cas "dépôt réel conforme" 0 "" "$racine"

# 2. Registre vide et aucun asset (code, asmdef, .meta ne sont pas des assets).
d="$(depot vide)"
cas "aucun asset, registre vide" 0 "" "$d"

# 3. Un asset ajouté (même non commité) sans ligne de licence fait échouer le contrôle.
d="$(depot sans_ligne)"
mkdir -p "$d/unity/Assets/Art" && echo x >"$d/unity/Assets/Art/char.png"
cas "png sans ligne" 1 "unity/Assets/Art/char.png" "$d"

# 4. Hors de unity/Assets aussi : une police ou une géodonnée sans ligne.
d="$(depot hors_unity)"
mkdir -p "$d/data/raw" && echo x >"$d/data/raw/frontieres.shp"
cas "géodonnée hors unity sans ligne" 1 "data/raw/frontieres.shp" "$d"

# 5. Sous unity/Assets, toute extension inconnue (prefab, mat…) est un asset.
d="$(depot prefab)"
echo x >"$d/unity/Assets/Game.Presentation/Tank.prefab"
cas "prefab sans ligne" 1 "Tank.prefab" "$d"

# 6. Avec sa ligne, l'asset passe ; les fichiers ignorés par Git ne comptent pas.
d="$(depot avec_ligne)"
mkdir -p "$d/unity/Assets/Art" && echo x >"$d/unity/Assets/Art/char.png"
echo 'unity/Assets/Art/char.png,https://exemple.org/pack,CC0,Jean Exemple,2026-12-02,oui' >>"$d/docs/assets-licences.csv"
echo '*.wav' >"$d/.gitignore" && echo x >"$d/unity/Assets/Art/ignore.wav"
cas "png avec ligne, wav ignoré" 0 "" "$d"

# 7. Une ligne terminée par « / » couvre tout un dossier (pack, jeu de données).
d="$(depot dossier)"
mkdir -p "$d/unity/Assets/Pack/Sons" && echo x >"$d/unity/Assets/Pack/a.fbx" && echo x >"$d/unity/Assets/Pack/Sons/b.ogg"
echo 'unity/Assets/Pack/,Unity Asset Store,Standard Unity Asset Store EULA,Éditeur X,2026-12-02,oui' >>"$d/docs/assets-licences.csv"
cas "ligne de dossier" 0 "" "$d"

# 8. Ligne orpheline : chemin absent du dépôt.
d="$(depot orpheline)"
echo 'unity/Assets/Art/disparu.png,interne,propriétaire (projet),Équipe,2026-12-02,oui' >>"$d/docs/assets-licences.csv"
cas "ligne orpheline" 1 "disparu.png" "$d"

# 9. Usage commercial interdit ou licence refusée par l'ADR-006.
d="$(depot non_commercial)"
echo x >"$d/unity/Assets/a.png" && echo x >"$d/unity/Assets/b.png"
echo 'unity/Assets/a.png,https://exemple.org,CC BY 4.0,X,2026-12-02,non' >>"$d/docs/assets-licences.csv"
echo 'unity/Assets/b.png,https://exemple.org,CC BY-NC 4.0,X,2026-12-02,oui' >>"$d/docs/assets-licences.csv"
cas "usage commercial « non »" 1 "usage_commercial" "$d"
cas "licence CC BY-NC refusée" 1 "CC BY-NC 4.0" "$d"

# 10. Registre mal formé : en-tête, champ vide, date, doublon.
d="$(depot entete)"
echo 'chemin,source,licence,auteur,usage_commercial' >"$d/docs/assets-licences.csv"
cas "en-tête faux" 1 "en-tête" "$d"
d="$(depot champs)"
echo x >"$d/unity/Assets/a.png" && echo x >"$d/unity/Assets/b.png"
echo 'unity/Assets/a.png,,MIT,X,2026-12-02,oui' >>"$d/docs/assets-licences.csv"
echo 'unity/Assets/b.png,interne,MIT,X,02/12/2026,oui' >>"$d/docs/assets-licences.csv"
echo 'unity/Assets/b.png,interne,MIT,X,2026-12-02,oui' >>"$d/docs/assets-licences.csv"
cas "champ source vide" 1 "source" "$d"
cas "date non ISO" 1 "date" "$d"
cas "chemin en double" 1 "double" "$d"

# 11. Registre absent.
d="$(depot absent)"
rm "$d/docs/assets-licences.csv"
cas "registre absent" 1 "assets-licences.csv" "$d"

[ $echec -eq 0 ] && echo "test-licences : OK" || echo "test-licences : ÉCHEC"
exit $echec
