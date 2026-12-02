#!/usr/bin/env bash
# Test d'acceptation T-S0-05 : `tools/check`, point d'entrée unique de vérification.
# Spécification (roadmap, S0) : formatage, build, tests, validation des données, test de
# déterminisme, test de performance rapide ; code de sortie non nul au premier échec ;
# passe en moins de 3 minutes.
# Chaque cas tourne sur une copie du dépôt (répertoire temporaire) : le dépôt n'est jamais modifié.
# Usage : tools/test-check.sh   (code de sortie 0 = vert)
set -u
root="$(git rev-parse --show-toplevel)" || exit 1
cd "$root" || exit 1
fail=0
ko() { echo "ÉCHEC : $*"; fail=1; }
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT

# Copie du dépôt (fichiers suivis et non ignorés, plus .git pour les contrôles de branche).
copie() {
  local dst="$work/$1"
  mkdir -p "$dst"
  git ls-files -z --cached --others --exclude-standard | xargs -0 cp --parents -t "$dst" 2>/dev/null
  cp -r .git "$dst/.git"
  echo "$dst"
}

[ -x tools/check ] || { ko "tools/check absent ou non exécutable"; exit 1; }

# 1. Dépôt propre : vert, toutes les étapes dans l'ordre, moins de 3 minutes.
d="$(copie propre)"
debut=$SECONDS
( cd "$d" && tools/check ) >"$work/propre.log" 2>&1
rc=$?
duree=$((SECONDS - debut))
[ $rc -eq 0 ] || { ko "tools/check rouge sur un dépôt propre (code $rc)"; tail -30 "$work/propre.log"; }
[ $duree -lt 180 ] || ko "tools/check a pris ${duree} s (budget : 180 s)"
etapes="$(grep -o '^== [a-z-]*' "$work/propre.log" | cut -c4- | tr '\n' ' ')"
attendu="donnees depot formatage build tests determinisme perf "
[ "$etapes" = "$attendu" ] || ko "étapes « $etapes» ; attendu « $attendu»"
grep -q '^tools/check : OK' "$work/propre.log" || ko "ligne finale « tools/check : OK » absente"

# Cas d'échec : code non nul, étape fautive nommée, aucune étape lancée après elle.
echec() { # echec <nom> <étape attendue> <commande de sabotage>
  local d rc derniere
  d="$(copie "$1")"
  ( cd "$d" && eval "$3" )
  ( cd "$d" && tools/check ) >"$work/$1.log" 2>&1
  rc=$?
  derniere="$(grep -o '^== [a-z-]*' "$work/$1.log" | tail -1 | cut -c4-)"
  [ $rc -ne 0 ] || ko "$1 : tools/check vert malgré le sabotage"
  [ "$derniere" = "$2" ] || ko "$1 : arrêt attendu à l'étape $2, dernière étape lancée : ${derniere:-aucune}"
  grep -q "^tools/check : ÉCHEC à l'étape $2" "$work/$1.log" || ko "$1 : message d'échec de l'étape $2 absent"
}

# 2. Données : JSON invalide.
echec donnees donnees 'printf "{\"a\": 1,}\n" > data/base/casse.json'
# 3. Formatage : indentation fautive dans un fichier C#.
echec formatage formatage 'printf "namespace Core.Sim\n{\n        public static class Mal { }\n}\n" > sim/Core.Sim/Mal.cs'
# 4. Tests : un test NUnit rouge.
echec tests tests 'cat > tests/unit/RougeTests.cs <<EOF
using NUnit.Framework;

namespace Tests.Unit
{
    [TestFixture]
    public class RougeTests
    {
        [Test]
        public void Rouge_Toujours_Echoue()
        {
            Assert.Fail("sabotage");
        }
    }
}
EOF'

[ $fail -eq 0 ] && echo "test-check : OK (tools/check propre en ${duree} s)"
exit $fail
